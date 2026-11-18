using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using HossamFullAuth.ViewModels.UI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Services.FinancialReconciliation;

public sealed class FinancialReconciliationCaseService : IFinancialReconciliationCaseService
{
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".jpg", ".jpeg", ".png" };

    private readonly AppDbContext _context;
    private readonly IPaymentFinancialCollectionEvaluator _evaluator;
    private readonly ICurrentUser _currentUser;
    private readonly IFileStorageService _fileStorage;
    private readonly FileStorageOptions _fileOptions;

    public FinancialReconciliationCaseService(
        AppDbContext context,
        IPaymentFinancialCollectionEvaluator evaluator,
        ICurrentUser currentUser,
        IFileStorageService fileStorage,
        IOptions<FileStorageOptions> fileOptions)
    {
        _context = context;
        _evaluator = evaluator;
        _currentUser = currentUser;
        _fileStorage = fileStorage;
        _fileOptions = fileOptions.Value;
    }

    public async Task<FinancialReconciliationCaseOperationResult> CreateAsync(
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;

        var current = await LoadCurrentStateAsync(paymentId, cancellationToken);
        if (current == null)
            return Failure(FinancialReconciliationCaseOperationStatus.NotFound, "The Payment was not found.");
        if (current.Evaluation.Status != FinancialCollectionStatus.ReviewRequired)
        {
            return Failure(
                FinancialReconciliationCaseOperationStatus.NotReviewCandidate,
                "A reconciliation case can only be created for a Payment that currently requires review.");
        }

        try
        {
            var existing = await _context.FinancialReconciliationCases
                .AsNoTracking()
                .Where(item => !item.IsDeleted
                               && item.PaymentId == paymentId
                               && (item.Status == FinancialReconciliationCaseStatus.Draft
                                   || item.Status == FinancialReconciliationCaseStatus.PendingApproval
                                   || item.Status == FinancialReconciliationCaseStatus.Approved))
                .Select(item => item.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing > 0)
            {
                return new FinancialReconciliationCaseOperationResult(
                    FinancialReconciliationCaseOperationStatus.DuplicateActiveCase,
                    "This Payment already has an active reconciliation case.",
                    existing);
            }

            var issue = DeriveIssue(current);
            var userId = _currentUser.UserId!;
            var reconciliationCase = new FinancialReconciliationCase
            {
                PaymentId = paymentId,
                ChequeId = current.ChequeId,
                IssueType = issue,
                ProposedDecision = FinancialReconciliationDecision.NoDecision,
                PostingKnowledge = FinancialReconciliationPostingKnowledge.Unknown,
                Notes = string.Empty,
                Status = FinancialReconciliationCaseStatus.Draft,
                SnapshotPaymentAmount = current.PaymentAmount,
                SnapshotPaymentState = current.PaymentState,
                SnapshotWorkflowGeneration = current.WorkflowGeneration,
                SnapshotChequeId = current.ChequeId,
                SnapshotChequeAmount = current.ChequeAmount,
                SnapshotChequeStatus = current.ChequeStatus,
                SnapshotChequeBankAccountId = current.ChequeBankAccountId,
                SnapshotChequeBankBatchId = current.ChequeBankBatchId,
                SnapshotChequeSentToBankDate = current.ChequeSentToBankDate,
                SnapshotChequeCollectedDate = current.ChequeCollectedDate,
                SnapshotChequeReturnedDate = current.ChequeReturnedDate,
                SnapshotChequeReturnReason = current.ChequeReturnReason ?? string.Empty,
                SnapshotEvaluatorStatus = current.Evaluation.Status,
                SnapshotEvaluatorReasonCode = current.Evaluation.ReasonCode,
                SnapshotEvaluatorReason = current.Evaluation.Reason,
                SnapshotSettlementJournalCount = current.Journals.Count,
                SnapshotSettlementJournalFingerprint = FinancialReconciliationSnapshotGuard.Fingerprint(current.Journals),
                SnapshotExecutionFactsCaptured = true,
                CreatedByUser = userId,
                UpdatedByUser = userId
            };
            _context.FinancialReconciliationCases.Add(reconciliationCase);
            await _context.SaveChangesAsync(cancellationToken);
            return FinancialReconciliationCaseOperationResult.Success(reconciliationCase.Id);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true)
        {
            _context.ChangeTracker.Clear();
            var existing = await _context.FinancialReconciliationCases
                .AsNoTracking()
                .Where(item => !item.IsDeleted && item.PaymentId == paymentId
                               && (item.Status == FinancialReconciliationCaseStatus.Draft
                                   || item.Status == FinancialReconciliationCaseStatus.PendingApproval
                                   || item.Status == FinancialReconciliationCaseStatus.Approved))
                .Select(item => (int?)item.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return new FinancialReconciliationCaseOperationResult(
                FinancialReconciliationCaseOperationStatus.DuplicateActiveCase,
                "This Payment already has an active reconciliation case.",
                existing);
        }
    }

    public async Task<FinancialReconciliationCaseDetailsViewModel?> GetDetailsAsync(
        int caseId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (Authorize() != null) return null;
        var item = await _context.FinancialReconciliationCases
            .AsNoTracking()
            .Where(reconciliationCase => !reconciliationCase.IsDeleted && reconciliationCase.Id == caseId)
            .Select(reconciliationCase => new
            {
                Case = reconciliationCase,
                ProposedBankAccountName = reconciliationCase.ProposedBankAccount == null
                    ? null
                    : reconciliationCase.ProposedBankAccount.AccountName,
                Execution = reconciliationCase.Execution == null
                    ? null
                    : new FinancialReconciliationExecutionViewModel(
                        reconciliationCase.Execution.Id,
                        reconciliationCase.Execution.FinancialOutcome,
                        reconciliationCase.Execution.Amount,
                        reconciliationCase.Execution.ConfirmedSettlementDate,
                        reconciliationCase.Execution.ConfirmedReturnDate,
                        reconciliationCase.Execution.ConfirmedReturnReason,
                        reconciliationCase.Execution.BankAccountId,
                        reconciliationCase.Execution.BankAccount == null
                            ? null
                            : reconciliationCase.Execution.BankAccount.AccountName,
                        reconciliationCase.Execution.SettlementJournalId,
                        reconciliationCase.Execution.PaymentStateBefore,
                        reconciliationCase.Execution.PaymentStateAfter,
                        reconciliationCase.Execution.ChequeStatusBefore,
                        reconciliationCase.Execution.ChequeStatusAfter,
                        reconciliationCase.Execution.BankBalanceBefore,
                        reconciliationCase.Execution.BankBalanceAfter,
                        reconciliationCase.Execution.ExecutedDate,
                        reconciliationCase.Execution.ExecutedByUser),
                Evidence = reconciliationCase.Evidence
                    .OrderBy(evidence => evidence.CreateDate)
                    .Select(evidence => new FinancialReconciliationEvidenceViewModel(
                        evidence.Id,
                        evidence.EvidenceType,
                        evidence.OriginalFileName,
                        evidence.ContentType,
                        evidence.Notes,
                        evidence.CreateDate,
                        evidence.CreatedByUser))
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (item == null) return null;

        var current = await LoadCurrentStateAsync(item.Case.PaymentId, cancellationToken);
        var staleReasons = item.Case.Status == FinancialReconciliationCaseStatus.Executed
            ? []
            : FinancialReconciliationSnapshotGuard.Compare(item.Case, current);
        var accounts = await _context.BankAccounts.AsNoTracking()
            .Where(account => !account.IsDeleted)
            .OrderBy(account => account.AccountName)
            .Select(account => new ReconciliationFilterOption(account.Id, account.AccountName))
            .ToListAsync(cancellationToken);
        var isProposer = string.Equals(item.Case.CreatedByUser, _currentUser.UserId, StringComparison.Ordinal)
                         || string.Equals(item.Case.SubmittedByUser, _currentUser.UserId, StringComparison.Ordinal);
        var isDraft = item.Case.Status == FinancialReconciliationCaseStatus.Draft;
        var isPending = item.Case.Status == FinancialReconciliationCaseStatus.PendingApproval;
        var snapshot = new FinancialReconciliationCaseSnapshotViewModel(
            item.Case.SnapshotPaymentAmount,
            item.Case.SnapshotPaymentState,
            WorkflowLabel(item.Case.SnapshotWorkflowGeneration),
            item.Case.SnapshotChequeId,
            item.Case.SnapshotChequeAmount,
            item.Case.SnapshotChequeStatus,
            item.Case.SnapshotChequeBankAccountId,
            item.Case.SnapshotChequeBankBatchId,
            item.Case.SnapshotChequeSentToBankDate,
            item.Case.SnapshotChequeCollectedDate,
            item.Case.SnapshotChequeReturnedDate,
            item.Case.SnapshotChequeReturnReason,
            item.Case.SnapshotEvaluatorStatus.ToString(),
            item.Case.SnapshotEvaluatorReasonCode,
            item.Case.SnapshotEvaluatorReason,
            item.Case.SnapshotSettlementJournalCount);
        var live = current == null
            ? new FinancialReconciliationCurrentStateViewModel(
                0m, default, "Unavailable", null, null, null,
                "Unavailable", "PAYMENT_UNAVAILABLE", 0)
            : new FinancialReconciliationCurrentStateViewModel(
                current.PaymentAmount,
                current.PaymentState,
                WorkflowLabel(current.WorkflowGeneration),
                current.ChequeId,
                current.ChequeAmount,
                current.ChequeStatus,
                current.Evaluation.Status.ToString(),
                current.Evaluation.ReasonCode,
                current.Journals.Count);

        return new FinancialReconciliationCaseDetailsViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            item.Case.Id,
            item.Case.Version,
            item.Case.PaymentId,
            item.Case.ChequeId,
            item.Case.Status,
            StatusLabel(item.Case.Status),
            item.Case.CreateDate,
            item.Case.CreatedByUser,
            item.Case.SubmittedDate,
            item.Case.SubmittedByUser,
            item.Case.ApprovedDate,
            item.Case.ApprovedByUser,
            item.Case.RejectedDate,
            item.Case.RejectedByUser,
            item.Case.RejectionReason,
            item.Case.CancelledDate,
            item.Case.CancelledByUser,
            item.Case.IssueType,
            item.Case.ProposedDecision,
            item.Case.PostingKnowledge,
            item.Case.ProposedBankAccountId,
            item.ProposedBankAccountName,
            item.Case.ProposedSettlementDate,
            item.Case.ProposedReturnDate,
            item.Case.ProposedReturnReason,
            item.Case.Notes,
            snapshot,
            live,
            staleReasons.Count > 0,
            staleReasons,
            item.Evidence,
            accounts,
            isDraft && staleReasons.Count == 0,
            isDraft && staleReasons.Count == 0,
            isDraft && staleReasons.Count == 0,
            isPending && staleReasons.Count == 0 && !isProposer,
            isPending,
            isDraft,
            isPending && isProposer,
            item.Case.Status == FinancialReconciliationCaseStatus.Approved
                && item.Case.SnapshotExecutionFactsCaptured
                && IsExecutable(item.Case.ProposedDecision)
                && staleReasons.Count == 0
                && item.Execution == null,
            ExecutionUnavailableReason(item.Case, staleReasons, item.Execution != null),
            item.Execution,
            new FinancialReconciliationDecisionForm
            {
                CaseId = item.Case.Id,
                Version = item.Case.Version,
                IssueType = item.Case.IssueType,
                ProposedDecision = item.Case.ProposedDecision,
                PostingKnowledge = item.Case.PostingKnowledge,
                ProposedBankAccountId = item.Case.ProposedBankAccountId,
                ProposedSettlementDate = item.Case.ProposedSettlementDate,
                ProposedReturnDate = item.Case.ProposedReturnDate,
                ProposedReturnReason = item.Case.ProposedReturnReason,
                Notes = item.Case.Notes
            },
            new FinancialReconciliationEvidenceUploadForm
            {
                CaseId = item.Case.Id,
                Version = item.Case.Version
            },
            new FinancialReconciliationTransitionForm { CaseId = item.Case.Id, Version = item.Case.Version },
            new FinancialReconciliationRejectionForm { CaseId = item.Case.Id, Version = item.Case.Version });
    }

    public async Task<FinancialReconciliationCaseOperationResult> UpdateDecisionAsync(
        FinancialReconciliationDecisionForm form,
        CancellationToken cancellationToken = default)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;
        if (form.Version == Guid.Empty)
            return Concurrency();
        if (!Enum.IsDefined(form.IssueType)
            || !Enum.IsDefined(form.ProposedDecision)
            || !Enum.IsDefined(form.PostingKnowledge))
        {
            return Validation("The selected reconciliation values are invalid.");
        }
        if ((form.Notes?.Length ?? 0) > 4000)
            return Validation("Reconciliation notes cannot exceed 4000 characters.");
        if ((form.ProposedReturnReason?.Length ?? 0) > 1000)
            return Validation("The proposed return reason cannot exceed 1000 characters.");

        var item = await _context.FinancialReconciliationCases
            .SingleOrDefaultAsync(reconciliationCase => !reconciliationCase.IsDeleted
                                                        && reconciliationCase.Id == form.CaseId,
                cancellationToken);
        if (item == null) return NotFound();
        if (item.Status != FinancialReconciliationCaseStatus.Draft)
            return InvalidTransition("Only Draft cases can be edited.");
        var stale = await IsStaleAsync(item, cancellationToken);
        if (stale.Count > 0) return Stale(stale);

        var current = await LoadCurrentStateAsync(item.PaymentId, cancellationToken);
        if (current == null) return Stale(["The source Payment is unavailable."]);
        var derivedIssue = DeriveIssue(current);
        if (form.IssueType != derivedIssue && form.IssueType != FinancialReconciliationIssueType.Other)
            return Validation("Issue Type must match the evaluator-derived issue or be classified as Other.");
        var combinationError = ValidateDecisionIssueCombination(form.IssueType, form.ProposedDecision, current.ChequeId);
        if (combinationError != null) return Validation(combinationError);
        if (form.ProposedBankAccountId.HasValue
            && !await _context.BankAccounts.AsNoTracking().AnyAsync(
                account => account.Id == form.ProposedBankAccountId && !account.IsDeleted,
                cancellationToken))
        {
            return Validation("The proposed destination Bank Account is unavailable or inactive.");
        }

        SetOriginalVersion(item, form.Version);
        item.IssueType = form.IssueType;
        item.ProposedDecision = form.ProposedDecision;
        item.PostingKnowledge = form.PostingKnowledge;
        var isClearance = form.ProposedDecision is
            FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
            or FinancialReconciliationDecision.ConfirmClearanceRequiresPosting;
        item.ProposedBankAccountId = isClearance ? form.ProposedBankAccountId : null;
        item.ProposedSettlementDate = isClearance ? form.ProposedSettlementDate?.Date : null;
        item.ProposedReturnDate = form.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
            ? form.ProposedReturnDate?.Date
            : null;
        item.ProposedReturnReason = form.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
            ? form.ProposedReturnReason?.Trim() ?? string.Empty
            : string.Empty;
        item.Notes = form.Notes?.Trim() ?? string.Empty;
        return await SaveAsync(item.Id, cancellationToken);
    }

    public async Task<FinancialReconciliationCaseOperationResult> AddEvidenceAsync(
        FinancialReconciliationEvidenceUploadForm form,
        CancellationToken cancellationToken = default)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;
        if (form.Version == Guid.Empty) return Concurrency();
        if (!Enum.IsDefined(form.EvidenceType) || form.File == null)
            return Validation("Select a valid evidence type and file.");
        if ((form.Notes?.Length ?? 0) > 1000)
            return Validation("Evidence notes cannot exceed 1000 characters.");
        if (form.File.ContentType.Length > 100)
            return Validation("The evidence content type is invalid.");
        var extension = Path.GetExtension(form.File.FileName);
        if (!AllowedExtensions.Contains(extension))
            return Validation("This file type is not allowed.");
        if (form.File.Length <= 0)
            return Validation("The file is empty.");
        if (form.File.Length > _fileOptions.MaxFileSizeBytes)
            return Validation("The file is too large.");

        var item = await _context.FinancialReconciliationCases
            .SingleOrDefaultAsync(reconciliationCase => !reconciliationCase.IsDeleted
                                                        && reconciliationCase.Id == form.CaseId,
                cancellationToken);
        if (item == null) return NotFound();
        if (item.Status != FinancialReconciliationCaseStatus.Draft)
            return InvalidTransition("Evidence can only be added while the case is Draft.");
        var stale = await IsStaleAsync(item, cancellationToken);
        if (stale.Count > 0) return Stale(stale);

        string? storageKey = null;
        try
        {
            storageKey = _fileStorage.Save(form.File, "financial-reconciliation");
            SetOriginalVersion(item, form.Version);
            item.UpdatedDate = DateTime.UtcNow;
            _context.FinancialReconciliationEvidence.Add(new FinancialReconciliationEvidence
            {
                ReconciliationCaseId = item.Id,
                EvidenceType = form.EvidenceType,
                StorageKey = storageKey,
                OriginalFileName = SafeFileName(form.File.FileName),
                ContentType = form.File.ContentType,
                Notes = form.Notes?.Trim() ?? string.Empty,
                CreatedByUser = _currentUser.UserId!,
                UpdatedByUser = _currentUser.UserId!
            });
            var result = await SaveAsync(item.Id, cancellationToken);
            if (!result.Succeeded) _fileStorage.Delete(storageKey);
            return result;
        }
        catch (FileValidationException exception)
        {
            if (storageKey != null) _fileStorage.Delete(storageKey);
            return Validation(exception.Message);
        }
        catch
        {
            if (storageKey != null) _fileStorage.Delete(storageKey);
            throw;
        }
    }

    public Task<FinancialReconciliationCaseOperationResult> SubmitAsync(
        FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken = default) =>
        TransitionDraftAsync(form, submit: true, cancellationToken);

    public async Task<FinancialReconciliationCaseOperationResult> ApproveAsync(
        FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken = default)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;
        var item = await LoadForTransitionAsync(form.CaseId, form.Version, cancellationToken);
        if (item.Result != null) return item.Result;
        var reconciliationCase = item.Case!;
        if (reconciliationCase.Status != FinancialReconciliationCaseStatus.PendingApproval)
            return InvalidTransition("Only Pending Approval cases can be approved.");
        if (string.Equals(reconciliationCase.CreatedByUser, _currentUser.UserId, StringComparison.Ordinal)
            || string.Equals(reconciliationCase.SubmittedByUser, _currentUser.UserId, StringComparison.Ordinal))
        {
            return Failure(
                FinancialReconciliationCaseOperationStatus.SeparationOfDutiesViolation,
                "The administrator who created the case cannot approve it.");
        }
        var stale = await IsStaleAsync(reconciliationCase, cancellationToken);
        if (stale.Count > 0) return Stale(stale);
        var validation = await ValidateForSubmissionAsync(reconciliationCase, cancellationToken);
        if (validation != null) return Validation(validation);

        reconciliationCase.Status = FinancialReconciliationCaseStatus.Approved;
        reconciliationCase.ApprovedDate = DateTime.UtcNow;
        reconciliationCase.ApprovedByUser = _currentUser.UserId;
        return await SaveAsync(reconciliationCase.Id, cancellationToken);
    }

    public async Task<FinancialReconciliationCaseOperationResult> RejectAsync(
        FinancialReconciliationRejectionForm form,
        CancellationToken cancellationToken = default)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;
        if (string.IsNullOrWhiteSpace(form.RejectionReason) || form.RejectionReason.Trim().Length < 5)
            return Validation("A meaningful rejection reason is required.");
        var item = await LoadForTransitionAsync(form.CaseId, form.Version, cancellationToken);
        if (item.Result != null) return item.Result;
        var reconciliationCase = item.Case!;
        if (reconciliationCase.Status != FinancialReconciliationCaseStatus.PendingApproval)
            return InvalidTransition("Only Pending Approval cases can be rejected.");

        reconciliationCase.Status = FinancialReconciliationCaseStatus.Rejected;
        reconciliationCase.RejectedDate = DateTime.UtcNow;
        reconciliationCase.RejectedByUser = _currentUser.UserId;
        reconciliationCase.RejectionReason = form.RejectionReason.Trim();
        return await SaveAsync(reconciliationCase.Id, cancellationToken);
    }

    public Task<FinancialReconciliationCaseOperationResult> CancelAsync(
        FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken = default) =>
        TransitionDraftAsync(form, submit: false, cancellationToken);

    public async Task<FinancialReconciliationEvidenceDownload?> GetEvidenceAsync(
        int caseId,
        int evidenceId,
        CancellationToken cancellationToken = default)
    {
        if (Authorize() != null) return null;
        return await _context.FinancialReconciliationEvidence
            .AsNoTracking()
            .Where(evidence => !evidence.IsDeleted
                               && evidence.Id == evidenceId
                               && evidence.ReconciliationCaseId == caseId
                               && !evidence.ReconciliationCase.IsDeleted)
            .Select(evidence => new FinancialReconciliationEvidenceDownload(
                evidence.StorageKey,
                evidence.OriginalFileName))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task<FinancialReconciliationCaseOperationResult> TransitionDraftAsync(
        FinancialReconciliationTransitionForm form,
        bool submit,
        CancellationToken cancellationToken)
    {
        var authorization = Authorize();
        if (authorization != null) return authorization;
        var item = await LoadForTransitionAsync(form.CaseId, form.Version, cancellationToken);
        if (item.Result != null) return item.Result;
        var reconciliationCase = item.Case!;
        if (reconciliationCase.Status != FinancialReconciliationCaseStatus.Draft)
            return InvalidTransition("Only Draft cases can perform this transition.");

        if (submit)
        {
            var stale = await IsStaleAsync(reconciliationCase, cancellationToken);
            if (stale.Count > 0) return Stale(stale);
            var validation = await ValidateForSubmissionAsync(reconciliationCase, cancellationToken);
            if (validation != null) return Validation(validation);
            reconciliationCase.Status = FinancialReconciliationCaseStatus.PendingApproval;
            reconciliationCase.SubmittedDate = DateTime.UtcNow;
            reconciliationCase.SubmittedByUser = _currentUser.UserId;
        }
        else
        {
            reconciliationCase.Status = FinancialReconciliationCaseStatus.Cancelled;
            reconciliationCase.CancelledDate = DateTime.UtcNow;
            reconciliationCase.CancelledByUser = _currentUser.UserId;
        }

        return await SaveAsync(reconciliationCase.Id, cancellationToken);
    }

    private async Task<string?> ValidateForSubmissionAsync(
        FinancialReconciliationCase item,
        CancellationToken cancellationToken)
    {
        if (item.ProposedDecision is FinancialReconciliationDecision.NoDecision
            or FinancialReconciliationDecision.RequiresFurtherEvidence
            or FinancialReconciliationDecision.RejectReconciliation)
        {
            return "Select a final typed reconciliation decision before submission.";
        }
        if (item.PostingKnowledge == FinancialReconciliationPostingKnowledge.Unknown)
            return "Posting knowledge must be explicitly recorded before submission.";
        var combination = ValidateDecisionIssueCombination(item.IssueType, item.ProposedDecision, item.ChequeId);
        if (combination != null) return combination;

        if (!item.SnapshotExecutionFactsCaptured)
            return "Execution-critical source facts were not captured for this case. Cancel/recreate and obtain a new approval.";

        var current = await LoadCurrentStateAsync(item.PaymentId, cancellationToken);
        if (current == null)
            return "The source Payment is unavailable.";

        var requiredPosting = item.ProposedDecision switch
        {
            FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted =>
                FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
            FinancialReconciliationDecision.ConfirmClearanceRequiresPosting =>
                FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
            FinancialReconciliationDecision.ConfirmChequeReturned
                when current.PaymentState == State.BouncePayment && current.Journals.Count == 0 =>
                FinancialReconciliationPostingKnowledge.NotApplicable,
            FinancialReconciliationDecision.ConfirmChequeReturned =>
                FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
            _ => FinancialReconciliationPostingKnowledge.NotApplicable
        };
        if (item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
            && (current.Journals.Count > 0
                || item.PostingKnowledge == FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted))
        {
            return "Historical financial reversal is required and is outside the supported reconciliation execution scope.";
        }
        if (item.PostingKnowledge != requiredPosting)
            return $"{ReconciliationCasePresentation.Decision(item.ProposedDecision)} requires Posting Knowledge to be {ReconciliationCasePresentation.PostingKnowledge(requiredPosting)}.";

        if (item.ProposedDecision is
            FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
            or FinancialReconciliationDecision.ConfirmClearanceRequiresPosting)
        {
            if (!item.ProposedBankAccountId.HasValue)
                return "An approved Bank Account is required for a clearance reconciliation decision.";
            var accountExists = await _context.BankAccounts.AsNoTracking().AnyAsync(
                account => account.Id == item.ProposedBankAccountId && !account.IsDeleted,
                cancellationToken);
            if (!accountExists)
                return "The proposed destination Bank Account is unavailable or inactive.";
            if (!item.ProposedSettlementDate.HasValue)
                return "The confirmed actual settlement date is required for a clearance decision.";
            if (item.ProposedSettlementDate.Value.Date > DateTime.UtcNow.Date)
                return "The confirmed settlement date cannot be in the future.";
            if (current.ChequeReceivedDate.HasValue
                && item.ProposedSettlementDate.Value.Date < current.ChequeReceivedDate.Value.Date)
                return "The confirmed settlement date cannot be before the Cheque received date.";
            if (current.ChequeSentToBankDate.HasValue
                && item.ProposedSettlementDate.Value.Date < current.ChequeSentToBankDate.Value.Date)
                return "The confirmed settlement date cannot be before the sent-to-bank date.";
        }

        if (item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned)
        {
            if (!item.ProposedReturnDate.HasValue)
                return "The confirmed actual return date is required.";
            if (item.ProposedReturnDate.Value.Date > DateTime.UtcNow.Date)
                return "The confirmed return date cannot be in the future.";
            if (current.ChequeReceivedDate.HasValue
                && item.ProposedReturnDate.Value.Date < current.ChequeReceivedDate.Value.Date)
                return "The confirmed return date cannot be before the Cheque received date.";
            if (current.ChequeSentToBankDate.HasValue
                && item.ProposedReturnDate.Value.Date < current.ChequeSentToBankDate.Value.Date)
                return "The confirmed return date cannot be before the sent-to-bank date.";
            if (string.IsNullOrWhiteSpace(item.ProposedReturnReason)
                || item.ProposedReturnReason.Trim().Length < 5)
                return "A meaningful confirmed bank return reason is required.";
        }

        var evidenceTypes = await _context.FinancialReconciliationEvidence
            .AsNoTracking()
            .Where(evidence => !evidence.IsDeleted && evidence.ReconciliationCaseId == item.Id)
            .Select(evidence => evidence.EvidenceType)
            .ToListAsync(cancellationToken);
        var hasClearanceEvidence = evidenceTypes.Any(type => type is
            FinancialReconciliationEvidenceType.BankStatement
            or FinancialReconciliationEvidenceType.BankReceipt
            or FinancialReconciliationEvidenceType.CollectionProof
            or FinancialReconciliationEvidenceType.AccountantConfirmation);
        if ((item.ProposedDecision is FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
                or FinancialReconciliationDecision.ConfirmClearanceRequiresPosting)
            && !hasClearanceEvidence)
        {
            return "Clearance decisions require a bank statement, bank receipt, collection proof, or accountant confirmation.";
        }
        if (item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
            && !evidenceTypes.Any(type => type is FinancialReconciliationEvidenceType.ReturnDocument
                or FinancialReconciliationEvidenceType.BankStatement))
        {
            return "Confirming a returned cheque requires return evidence or a supporting bank statement.";
        }
        if ((item.ProposedDecision is FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
                or FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect)
            && item.Notes.Trim().Length < 20)
        {
            return "This decision requires explanatory notes of at least 20 characters.";
        }
        return null;
    }

    private static string? ValidateDecisionIssueCombination(
        FinancialReconciliationIssueType issue,
        FinancialReconciliationDecision decision,
        int? chequeId)
    {
        if (decision == FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
            && issue is not (FinancialReconciliationIssueType.LegacyCollectionUnverified
                or FinancialReconciliationIssueType.LegacyChequeStatusConflict
                or FinancialReconciliationIssueType.LegacyPlaceholderCheque
                or FinancialReconciliationIssueType.Other))
        {
            return "Historical clearance can only be proposed for a historical or Other issue classification.";
        }
        if (decision == FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
            && (chequeId == null || issue is not (FinancialReconciliationIssueType.LegacyPlaceholderCheque
                or FinancialReconciliationIssueType.LegacyCollectionUnverified
                or FinancialReconciliationIssueType.Other)))
        {
            return "No-physical-cheque confirmation is only valid for a linked legacy placeholder-like issue.";
        }
        if (decision == FinancialReconciliationDecision.ConfirmChequeReturned && chequeId == null)
            return "A returned-cheque decision requires a linked Cheque.";
        return null;
    }

    private async Task<(FinancialReconciliationCase? Case, FinancialReconciliationCaseOperationResult? Result)>
        LoadForTransitionAsync(int caseId, Guid version, CancellationToken cancellationToken)
    {
        if (version == Guid.Empty) return (null, Concurrency());
        var item = await _context.FinancialReconciliationCases
            .SingleOrDefaultAsync(reconciliationCase => !reconciliationCase.IsDeleted
                                                        && reconciliationCase.Id == caseId,
                cancellationToken);
        if (item == null) return (null, NotFound());
        SetOriginalVersion(item, version);
        return (item, null);
    }

    private async Task<FinancialReconciliationCaseOperationResult> SaveAsync(
        int caseId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return FinancialReconciliationCaseOperationResult.Success(caseId);
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return Concurrency();
        }
        catch (DbUpdateException exception) when (
            exception.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true)
        {
            _context.ChangeTracker.Clear();
            return Failure(
                FinancialReconciliationCaseOperationStatus.DuplicateActiveCase,
                "This Payment already has an active reconciliation case.");
        }
    }

    private async Task<List<string>> IsStaleAsync(
        FinancialReconciliationCase item,
        CancellationToken cancellationToken)
    {
        var current = await LoadCurrentStateAsync(item.PaymentId, cancellationToken);
        return FinancialReconciliationSnapshotGuard.Compare(item, current);
    }

    private async Task<ReconciliationFinancialFacts?> LoadCurrentStateAsync(
        int paymentId,
        CancellationToken cancellationToken)
    {
        var payment = await _context.Payments.AsNoTracking()
            .Where(item => item.Id == paymentId && !item.IsDeleted)
            .Select(item => new
            {
                item.Id,
                item.Amount,
                item.State,
                item.WorkflowGeneration,
                item.ChqeueId,
                ChequeAmount = item.Chqeue == null ? null : (decimal?)item.Chqeue.Amount,
                ChequeStatus = item.Chqeue == null ? null : (ChequeStatus?)item.Chqeue.Status,
                ChequeReceivedDate = item.Chqeue == null ? null : (DateTime?)item.Chqeue.ReceivedDate,
                ChequeSentToBankDate = item.Chqeue == null ? null : item.Chqeue.DateInsideAccount,
                ChequeCollectedDate = item.Chqeue == null ? null : item.Chqeue.DateOfCollect,
                ChequeReturnedDate = item.Chqeue == null ? null : item.Chqeue.ReturnedDate,
                ChequeReturnReason = item.Chqeue == null ? null : item.Chqeue.ReturnReason,
                ChequeBankAccountId = item.Chqeue == null ? null : item.Chqeue.BankAccountsId,
                ChequeBankBatchId = item.Chqeue == null ? null : item.Chqeue.ChequeBankBatchId
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (payment == null) return null;
        var evaluations = await _evaluator.EvaluateManyAsync([paymentId], cancellationToken);
        if (!evaluations.TryGetValue(paymentId, out var evaluation)) return null;
        var journals = await _context.ChequeSettlementJournals.AsNoTracking()
            .Where(journal => journal.PaymentId == paymentId
                              || payment.ChqeueId.HasValue && journal.ChequeId == payment.ChqeueId.Value)
            .OrderBy(journal => journal.Id)
            .Select(journal => new ReconciliationJournalFact(
                journal.Id,
                journal.PaymentId,
                journal.ChequeId,
                journal.BankAccountId,
                journal.Amount,
                journal.SettlementType,
                journal.SettlementDate,
                journal.IsDeleted))
            .ToListAsync(cancellationToken);
        return new ReconciliationFinancialFacts(
            payment.Id,
            payment.Amount,
            payment.State,
            payment.WorkflowGeneration,
            payment.ChqeueId,
            payment.ChequeAmount,
            payment.ChequeStatus,
            payment.ChequeReceivedDate,
            payment.ChequeSentToBankDate,
            payment.ChequeCollectedDate,
            payment.ChequeReturnedDate,
            payment.ChequeReturnReason,
            payment.ChequeBankAccountId,
            payment.ChequeBankBatchId,
            evaluation,
            journals);
    }

    private static FinancialReconciliationIssueType DeriveIssue(ReconciliationFinancialFacts current)
    {
        if (current.WorkflowGeneration != PaymentWorkflowGeneration.V2
            && current.PaymentState == State.PendingPayment
            && current.ChequeStatus == ChequeStatus.Received)
        {
            return FinancialReconciliationIssueType.LegacyPlaceholderCheque;
        }
        var presentation = FinancialReconciliationService.Present(
            current.PaymentState,
            current.ChequeStatus,
            current.WorkflowGeneration,
            current.Evaluation);
        return presentation.Category switch
        {
            ReconciliationReasonCategory.LegacyChequeStatusConflict => FinancialReconciliationIssueType.LegacyChequeStatusConflict,
            ReconciliationReasonCategory.LegacyCollectionUnverified => FinancialReconciliationIssueType.LegacyCollectionUnverified,
            ReconciliationReasonCategory.MissingSettlementEvidence => FinancialReconciliationIssueType.MissingSettlementEvidence,
            ReconciliationReasonCategory.PaymentChequeStateConflict => FinancialReconciliationIssueType.PaymentChequeStateConflict,
            ReconciliationReasonCategory.AmountMismatch => FinancialReconciliationIssueType.AmountMismatch,
            ReconciliationReasonCategory.BankAccountConflict => FinancialReconciliationIssueType.BankAccountConflict,
            ReconciliationReasonCategory.MultipleFinancialOwners => FinancialReconciliationIssueType.MultipleFinancialOwners,
            ReconciliationReasonCategory.ReturnedStateConflict => FinancialReconciliationIssueType.ReturnedStateConflict,
            ReconciliationReasonCategory.MethodRelationshipConflict => FinancialReconciliationIssueType.MethodRelationshipConflict,
            ReconciliationReasonCategory.UnknownWorkflowProvenance => FinancialReconciliationIssueType.UnknownWorkflowProvenance,
            _ => FinancialReconciliationIssueType.Other
        };
    }

    private FinancialReconciliationCaseOperationResult? Authorize() =>
        _currentUser.IsAuthenticated
        && !string.IsNullOrWhiteSpace(_currentUser.UserId)
        && _currentUser.IsInRole(ApplicationRoles.Admin)
            ? null
            : Failure(FinancialReconciliationCaseOperationStatus.Unauthorized, "Administrator access is required.");

    private void SetOriginalVersion(FinancialReconciliationCase item, Guid version) =>
        _context.Entry(item).Property(reconciliationCase => reconciliationCase.Version).OriginalValue = version;

    private static string SafeFileName(string value)
    {
        var normalized = value.Replace('\\', '/');
        var safe = Path.GetFileName(normalized);
        if (string.IsNullOrWhiteSpace(safe)) return "evidence";
        return safe.Length <= 255 ? safe : safe[..255];
    }

    private static string WorkflowLabel(PaymentWorkflowGeneration? workflow) =>
        workflow == PaymentWorkflowGeneration.V2 ? "V2" : "Legacy / Unknown";

    private static string StatusLabel(FinancialReconciliationCaseStatus status) => status switch
    {
        FinancialReconciliationCaseStatus.PendingApproval => "Pending Approval",
        FinancialReconciliationCaseStatus.Approved => "Approved — awaiting reconciliation execution",
        _ => status.ToString()
    };

    private static FinancialReconciliationCaseOperationResult Failure(
        FinancialReconciliationCaseOperationStatus status,
        string error) => new(status, error);
    private static FinancialReconciliationCaseOperationResult NotFound() =>
        Failure(FinancialReconciliationCaseOperationStatus.NotFound, "The reconciliation case was not found.");
    private static FinancialReconciliationCaseOperationResult Validation(string error) =>
        Failure(FinancialReconciliationCaseOperationStatus.ValidationFailed, error);
    private static FinancialReconciliationCaseOperationResult InvalidTransition(string error) =>
        Failure(FinancialReconciliationCaseOperationStatus.InvalidTransition, error);
    private static FinancialReconciliationCaseOperationResult Concurrency() =>
        Failure(FinancialReconciliationCaseOperationStatus.ConcurrencyConflict,
            "The reconciliation case changed while you were working. Reload it and review the current state.");
    private static FinancialReconciliationCaseOperationResult Stale(IEnumerable<string> reasons) =>
        Failure(FinancialReconciliationCaseOperationStatus.StaleCase,
            "Financial state has changed since this case was created. " + string.Join(' ', reasons));

    private static bool IsExecutable(FinancialReconciliationDecision decision) => decision is
        FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted
        or FinancialReconciliationDecision.ConfirmClearanceRequiresPosting
        or FinancialReconciliationDecision.ConfirmChequeReturned
        or FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists;

    private static string? ExecutionUnavailableReason(
        FinancialReconciliationCase item,
        IReadOnlyCollection<string> staleReasons,
        bool hasExecution)
    {
        if (hasExecution || item.Status == FinancialReconciliationCaseStatus.Executed) return null;
        if (item.Status != FinancialReconciliationCaseStatus.Approved) return null;
        if (!IsExecutable(item.ProposedDecision))
            return "This approved decision has no automatic financial execution path.";
        if (!item.SnapshotExecutionFactsCaptured)
            return "Execution blocked — this case requires a new approved reconciliation decision with typed execution facts.";
        return staleReasons.Count > 0
            ? "Execution blocked because the approved financial snapshot is stale."
            : null;
    }

}
