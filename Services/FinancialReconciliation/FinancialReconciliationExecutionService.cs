using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.FinancialReconciliation;

public sealed class FinancialReconciliationExecutionService : IFinancialReconciliationExecutionService
{
    private readonly AppDbContext _context;
    private readonly IPaymentFinancialCollectionEvaluator _evaluator;
    private readonly ICurrentUser _currentUser;

    public FinancialReconciliationExecutionService(
        AppDbContext context,
        IPaymentFinancialCollectionEvaluator evaluator,
        ICurrentUser currentUser)
    {
        _context = context;
        _evaluator = evaluator;
        _currentUser = currentUser;
    }

    public async Task<FinancialReconciliationExecutionPreviewViewModel?> GetPreviewAsync(
        int caseId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized()) return null;
        var item = await LoadCaseAsync(caseId, tracking: false, cancellationToken);
        if (item == null) return null;

        var context = await BuildValidationContextAsync(item, cancellationToken);
        var blocker = Validate(item, context);
        var outcome = OutcomeFor(item.ProposedDecision);
        var account = context.BankAccount;
        var isPosting = item.ProposedDecision == FinancialReconciliationDecision.ConfirmClearanceRequiresPosting;
        var isReturned = item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned;
        var isPlaceholder = item.ProposedDecision == FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists;
        var proposedPaymentState = isReturned
            ? State.BouncePayment
            : isPlaceholder ? State.PendingPayment : State.ClearPayment;
        var proposedChequeStatus = isPlaceholder
            ? (ChequeStatus?)null
            : isReturned ? ChequeStatus.Returned : ChequeStatus.Withdrawn;

        return new FinancialReconciliationExecutionPreviewViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            item.Id,
            item.PaymentId,
            item.ChequeId,
            item.ProposedDecision,
            outcome,
            item.SnapshotPaymentAmount,
            item.Payment.State,
            proposedPaymentState,
            item.Payment.Chqeue?.Status,
            proposedChequeStatus,
            account?.Id,
            account?.AccountName,
            account?.AccountValue,
            isPosting ? item.SnapshotPaymentAmount : 0m,
            item.ProposedSettlementDate,
            item.ProposedReturnDate,
            item.ProposedReturnReason,
            item.Evidence.Where(evidence => !evidence.IsDeleted)
                .Select(evidence => evidence.EvidenceType).Distinct().OrderBy(type => type).ToList(),
            item.ApprovedByUser ?? "Unknown",
            item.ApprovedDate ?? default,
            isPosting,
            blocker == null,
            blocker,
            new FinancialReconciliationExecutionForm
            {
                CaseId = item.Id,
                CaseVersion = item.Version,
                PaymentVersion = item.Payment.Version,
                ChequeVersion = item.Payment.Chqeue?.Version,
                BankAccountVersion = account?.Version
            });
    }

    public async Task<FinancialReconciliationExecutionOperationResult> ExecuteAsync(
        FinancialReconciliationExecutionForm form,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized()) return Failure(FinancialReconciliationExecutionOperationStatus.Unauthorized,
            "Administrator access is required.");
        if (!form.ConfirmExecution)
            return Failure(FinancialReconciliationExecutionOperationStatus.ValidationFailed,
                "Explicit execution confirmation is required.");
        if (form.CaseVersion == Guid.Empty || form.PaymentVersion == Guid.Empty)
            return Concurrency();

        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            var item = await LoadCaseAsync(form.CaseId, tracking: true, cancellationToken);
            if (item == null)
                return Failure(FinancialReconciliationExecutionOperationStatus.NotFound,
                    "The reconciliation case was not found.");
            if (item.Execution != null || item.Status == FinancialReconciliationCaseStatus.Executed)
                return Failure(FinancialReconciliationExecutionOperationStatus.AlreadyExecuted,
                    "This reconciliation case has already been executed. No additional financial change was made.",
                    item.Execution?.Id);
            if (item.Status != FinancialReconciliationCaseStatus.Approved)
                return Failure(FinancialReconciliationExecutionOperationStatus.NotApproved,
                    "Only an Approved reconciliation case can be executed.");
            if (item.Version != form.CaseVersion
                || item.Payment.Version != form.PaymentVersion
                || item.Payment.Chqeue != null && item.Payment.Chqeue.Version != form.ChequeVersion)
                return Concurrency();

            var validationContext = await BuildValidationContextAsync(item, cancellationToken);
            if (validationContext.BankAccount != null
                && validationContext.BankAccount.Version != form.BankAccountVersion)
                return Concurrency();
            var blocker = Validate(item, validationContext);
            if (blocker != null)
            {
                var status = IsExecutable(item.ProposedDecision)
                    ? FinancialReconciliationExecutionOperationStatus.ValidationFailed
                    : FinancialReconciliationExecutionOperationStatus.NonExecutableDecision;
                return Failure(status, blocker);
            }

            var payment = item.Payment;
            var cheque = payment.Chqeue!;
            var account = validationContext.BankAccount;
            var paymentBefore = payment.State;
            var chequeBefore = cheque.Status;
            var outcome = OutcomeFor(item.ProposedDecision)!.Value;
            ChequeSettlementJournal? journal = null;
            decimal? balanceBefore = null;
            decimal? balanceAfter = null;

            switch (item.ProposedDecision)
            {
                case FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted:
                    payment.State = State.ClearPayment;
                    cheque.Status = ChequeStatus.Withdrawn;
                    cheque.DateOfCollect = item.ProposedSettlementDate!.Value.Date;
                    cheque.ReturnedDate = null;
                    cheque.ReturnReason = string.Empty;
                    cheque.BankAccountsId = item.ProposedBankAccountId;
                    break;

                case FinancialReconciliationDecision.ConfirmClearanceRequiresPosting:
                    payment.State = State.ClearPayment;
                    cheque.Status = ChequeStatus.Withdrawn;
                    cheque.DateOfCollect = item.ProposedSettlementDate!.Value.Date;
                    cheque.ReturnedDate = null;
                    cheque.ReturnReason = string.Empty;
                    cheque.BankAccountsId = account!.Id;
                    balanceBefore = account.AccountValue;
                    account.AccountValue += payment.Amount;
                    balanceAfter = account.AccountValue;
                    journal = new ChequeSettlementJournal
                    {
                        ChequeId = cheque.Id,
                        PaymentId = payment.Id,
                        BankAccountId = account.Id,
                        Amount = payment.Amount,
                        SettlementType = ChequeSettlementType.Clearance,
                        SettlementDate = item.ProposedSettlementDate.Value.Date,
                        RequiresBankAccountTransaction = true,
                        CreatedByUser = _currentUser.UserId!,
                        UpdatedByUser = _currentUser.UserId!
                    };
                    _context.ChequeSettlementJournals.Add(journal);
                    break;

                case FinancialReconciliationDecision.ConfirmChequeReturned:
                    payment.State = State.BouncePayment;
                    cheque.Status = ChequeStatus.Returned;
                    cheque.DateOfCollect = null;
                    cheque.ReturnedDate = item.ProposedReturnDate!.Value.Date;
                    cheque.ReturnReason = item.ProposedReturnReason.Trim();
                    break;

                case FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists:
                    payment.State = State.PendingPayment;
                    payment.ChqeueId = null;
                    payment.Chqeue = null!;
                    break;

                default:
                    return Failure(FinancialReconciliationExecutionOperationStatus.NonExecutableDecision,
                        "This approved decision has no automatic financial execution path.");
            }

            item.Status = FinancialReconciliationCaseStatus.Executed;
            var execution = new FinancialReconciliationExecution
            {
                ReconciliationCase = item,
                Payment = payment,
                PaymentId = payment.Id,
                Cheque = cheque,
                ChequeId = cheque.Id,
                BankAccount = account,
                BankAccountId = account?.Id,
                Decision = item.ProposedDecision,
                FinancialOutcome = outcome,
                Amount = payment.Amount,
                ConfirmedSettlementDate = item.ProposedSettlementDate,
                ConfirmedReturnDate = item.ProposedReturnDate,
                ConfirmedReturnReason = item.ProposedReturnReason,
                SettlementJournal = journal,
                PaymentStateBefore = paymentBefore,
                PaymentStateAfter = payment.State,
                ChequeStatusBefore = chequeBefore,
                ChequeStatusAfter = item.ProposedDecision == FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
                    ? null
                    : cheque.Status,
                BankBalanceBefore = balanceBefore,
                BankBalanceAfter = balanceAfter,
                ExecutedDate = DateTime.UtcNow,
                ExecutedByUser = _currentUser.UserId!,
                CreatedByUser = _currentUser.UserId!,
                UpdatedByUser = _currentUser.UserId!
            };
            _context.FinancialReconciliationExecutions.Add(execution);
            if (outcome == FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation)
            {
                _context.BankAccountTransactions.Add(
                    new BankAccountTransaction
                    {
                        BankAccount = account!,
                        BankAccountId = account!.Id,
                        TransactionType = BankAccountTransactionType.ReconciliationChequePosting,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = payment.Amount,
                        BalanceBefore = balanceBefore!.Value,
                        BalanceAfter = balanceAfter!.Value,
                        TransactionDate = item.ProposedSettlementDate!.Value.Date,
                        Description = $"Reconciliation posting for Payment #{payment.Id}",
                        Payment = payment,
                        PaymentId = payment.Id,
                        Cheque = cheque,
                        ChequeId = cheque.Id,
                        ChequeSettlementJournal = journal!,
                        FinancialReconciliationExecution = execution,
                        CreatedByUser = _currentUser.UserId!,
                        UpdatedByUser = _currentUser.UserId!
                    });
            }
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new FinancialReconciliationExecutionOperationResult(
                FinancialReconciliationExecutionOperationStatus.Succeeded,
                ExecutionId: execution.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            await SafeRollbackAsync(transaction, cancellationToken);
            _context.ChangeTracker.Clear();
            return Concurrency();
        }
        catch (DbUpdateException exception) when (IsUniquenessConflict(exception))
        {
            await SafeRollbackAsync(transaction, cancellationToken);
            _context.ChangeTracker.Clear();
            return Failure(FinancialReconciliationExecutionOperationStatus.AlreadyExecuted,
                "This case or Cheque was executed by another request. No additional financial change was made.");
        }
        catch (DbUpdateException)
        {
            await SafeRollbackAsync(transaction, cancellationToken);
            _context.ChangeTracker.Clear();
            return Failure(FinancialReconciliationExecutionOperationStatus.ValidationFailed,
                "The reconciliation execution could not be committed. Every proposed change was rolled back.");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            await SafeRollbackAsync(transaction, cancellationToken);
            _context.ChangeTracker.Clear();
            return Concurrency();
        }
        catch
        {
            await SafeRollbackAsync(transaction, cancellationToken);
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<FinancialReconciliationHistoryViewModel> GetHistoryAsync(
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
            return new FinancialReconciliationHistoryViewModel(
                DashboardNavigation.CreateShell(userName, "FinancialReconciliation"), []);
        var records = await _context.FinancialReconciliationCases.AsNoTracking()
            .Where(item => !item.IsDeleted
                           && (item.Status == FinancialReconciliationCaseStatus.Approved
                               || item.Status == FinancialReconciliationCaseStatus.Executed
                               || item.Status == FinancialReconciliationCaseStatus.Rejected
                               || item.Status == FinancialReconciliationCaseStatus.Cancelled))
            .OrderByDescending(item => item.Execution == null
                ? item.ApprovedDate ?? item.CreateDate
                : item.Execution.ExecutedDate)
            .Select(item => new FinancialReconciliationHistoryRowViewModel(
                item.Id,
                item.PaymentId,
                item.ChequeId,
                item.Status,
                item.ProposedDecision,
                item.Execution == null ? null : (FinancialReconciliationOutcome?)item.Execution.FinancialOutcome,
                item.SnapshotPaymentAmount,
                item.CreateDate,
                item.ApprovedDate,
                item.Execution == null ? null : item.Execution.ExecutedDate,
                item.Execution == null ? null : item.Execution.ExecutedByUser))
            .ToListAsync(cancellationToken);
        return new FinancialReconciliationHistoryViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"), records);
    }

    private async Task<FinancialReconciliationCase?> LoadCaseAsync(
        int caseId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        IQueryable<FinancialReconciliationCase> query = _context.FinancialReconciliationCases
            .Include(item => item.Evidence)
            .Include(item => item.Execution)
            .Include(item => item.Payment)
                .ThenInclude(payment => payment.Chqeue)
                    .ThenInclude(cheque => cheque!.BankBatch)
            .Include(item => item.Payment)
                .ThenInclude(payment => payment.Chqeue)
                    .ThenInclude(cheque => cheque!.BankAccounts);
        if (!tracking) query = query.AsNoTracking();
        return await query.SingleOrDefaultAsync(item => !item.IsDeleted && item.Id == caseId, cancellationToken);
    }

    private async Task<ExecutionValidationContext> BuildValidationContextAsync(
        FinancialReconciliationCase item,
        CancellationToken cancellationToken)
    {
        var payment = item.Payment;
        var chequeId = payment.ChqeueId;
        var evaluations = await _evaluator.EvaluateManyAsync([payment.Id], cancellationToken);
        evaluations.TryGetValue(payment.Id, out var evaluation);
        var journals = await _context.ChequeSettlementJournals.AsNoTracking()
            .Where(journal => journal.PaymentId == payment.Id
                              || chequeId.HasValue && journal.ChequeId == chequeId.Value)
            .OrderBy(journal => journal.Id)
            .ToListAsync(cancellationToken);
        var journalFacts = journals.Select(journal => new ReconciliationJournalFact(
            journal.Id,
            journal.PaymentId,
            journal.ChequeId,
            journal.BankAccountId,
            journal.Amount,
            journal.SettlementType,
            journal.SettlementDate,
            journal.IsDeleted)).ToList();
        var facts = new ReconciliationFinancialFacts(
            payment.Id,
            payment.Amount,
            payment.State,
            payment.WorkflowGeneration,
            chequeId,
            payment.Chqeue?.Amount,
            payment.Chqeue?.Status,
            payment.Chqeue?.ReceivedDate,
            payment.Chqeue?.DateInsideAccount,
            payment.Chqeue?.DateOfCollect,
            payment.Chqeue?.ReturnedDate,
            payment.Chqeue?.ReturnReason,
            payment.Chqeue?.BankAccountsId,
            payment.Chqeue?.ChequeBankBatchId,
            evaluation ?? new FinancialCollectionEvaluation(
                payment.Id,
                FinancialCollectionStatus.ReviewRequired,
                "EVALUATOR_UNAVAILABLE",
                "The evaluator did not return a result."),
            journalFacts);
        var paymentLinks = 0;
        var depositLinks = 0;
        var refundLinks = 0;
        if (chequeId.HasValue)
        {
            paymentLinks = await _context.Payments.AsNoTracking().CountAsync(
                record => !record.IsDeleted && record.ChqeueId == chequeId, cancellationToken);
            depositLinks = await _context.Deposits.AsNoTracking().CountAsync(
                record => !record.IsDeleted && record.ChequeId == chequeId, cancellationToken);
            refundLinks = await _context.Refunds.AsNoTracking().CountAsync(
                record => !record.IsDeleted && record.ChqeueId == chequeId, cancellationToken);
        }
        BankAccounts? account = null;
        if (item.ProposedBankAccountId.HasValue)
        {
            account = await _context.BankAccounts.SingleOrDefaultAsync(
                record => record.Id == item.ProposedBankAccountId.Value, cancellationToken);
        }
        return new ExecutionValidationContext(
            facts,
            journals,
            paymentLinks,
            depositLinks,
            refundLinks,
            account);
    }

    private static string? Validate(
        FinancialReconciliationCase item,
        ExecutionValidationContext context)
    {
        if (item.Execution != null || item.Status == FinancialReconciliationCaseStatus.Executed)
            return "This reconciliation case has already been executed.";
        if (item.Status != FinancialReconciliationCaseStatus.Approved)
            return "Only an Approved reconciliation case can be executed.";
        if (!IsExecutable(item.ProposedDecision))
            return "This approved decision has no automatic financial execution path.";
        if (!item.SnapshotExecutionFactsCaptured)
            return "Execution blocked — case requires a new approved reconciliation decision with typed execution facts.";
        if (item.Payment.WorkflowGeneration.HasValue)
            return "Automatic approved reconciliation execution is limited to historical or unknown workflow Payments. Current-workflow integrity repair remains blocked.";
        if (item.Payment.TypeOfPayment != TypeOfPayment.Cheque)
            return "The approved Payment is no longer a Cheque obligation.";
        if (context.Facts.Evaluation.Status != FinancialCollectionStatus.ReviewRequired)
            return "The current evaluator result is no longer Requires Review. Execution was stopped.";
        if (item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
            && context.Journals.Count > 0)
            return "Historical financial reversal is required and is outside the supported reconciliation execution scope.";
        var stale = FinancialReconciliationSnapshotGuard.Compare(item, context.Facts);
        if (stale.Count > 0)
            return "Financial state has changed since approval: " + string.Join(' ', stale);
        var cheque = item.Payment.Chqeue;
        if (cheque == null || item.ChequeId != cheque.Id || item.Payment.ChqeueId != cheque.Id || cheque.IsDeleted)
            return "The approved Payment/Cheque relationship is unavailable or changed.";
        if (item.Payment.Amount != cheque.Amount || item.Payment.Amount != item.SnapshotPaymentAmount)
            return "Payment, Cheque, and approved amounts must match exactly.";
        if (context.PaymentLinks != 1 || context.DepositLinks != 0 || context.RefundLinks != 0)
            return "The Cheque has another Payment, Deposit, or Refund owner and cannot be reconciled automatically.";
        if (context.Journals.Count > 0)
            return item.ProposedDecision == FinancialReconciliationDecision.ConfirmChequeReturned
                ? "Historical financial reversal is required and is outside the supported reconciliation execution scope."
                : "Conflicting SettlementJournal evidence exists. Execution was stopped.";

        var evidenceTypes = item.Evidence.Where(evidence => !evidence.IsDeleted)
            .Select(evidence => evidence.EvidenceType).ToHashSet();
        var clearanceEvidence = evidenceTypes.Any(type => type is
            FinancialReconciliationEvidenceType.BankStatement
            or FinancialReconciliationEvidenceType.BankReceipt
            or FinancialReconciliationEvidenceType.CollectionProof
            or FinancialReconciliationEvidenceType.AccountantConfirmation);

        switch (item.ProposedDecision)
        {
            case FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted:
                if (item.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted)
                    return "Historical-already-posted execution requires posting knowledge to be Confirmed Already Posted.";
                if (item.Payment.State != State.ClearPayment)
                    return "Historical-already-posted execution requires the Payment to remain Collected.";
                return ValidateClearance(item, cheque, context.BankAccount, clearanceEvidence);

            case FinancialReconciliationDecision.ConfirmClearanceRequiresPosting:
                if (item.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedNotPosted)
                    return "Posting execution requires posting knowledge to be Confirmed Not Posted.";
                if (item.Payment.State is not (State.PendingPayment or State.ClearPayment))
                    return "The Payment state cannot be safely changed to collected.";
                return ValidateClearance(item, cheque, context.BankAccount, clearanceEvidence);

            case FinancialReconciliationDecision.ConfirmChequeReturned:
                if (item.PostingKnowledge == FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted)
                    return "Historical financial reversal is required and is outside the supported reconciliation execution scope.";
                if (item.Payment.State == State.BouncePayment)
                {
                    if (item.PostingKnowledge is not (FinancialReconciliationPostingKnowledge.NotApplicable
                        or FinancialReconciliationPostingKnowledge.ConfirmedNotPosted))
                        return "Returned reconciliation has invalid posting knowledge.";
                }
                else if (item.PostingKnowledge != FinancialReconciliationPostingKnowledge.ConfirmedNotPosted)
                {
                    return "A Payment not already marked Returned requires posting knowledge to be Confirmed Not Posted before no-reversal return execution.";
                }
                if (cheque.Status is not (ChequeStatus.SentToBank or ChequeStatus.Returned)
                    || !cheque.DateInsideAccount.HasValue)
                    return "The Cheque has no safe bank-submission lifecycle for a returned result.";
                if (!item.ProposedReturnDate.HasValue || item.ProposedReturnDate.Value.Date > DateTime.UtcNow.Date
                    || string.IsNullOrWhiteSpace(item.ProposedReturnReason)
                    || item.ProposedReturnReason.Trim().Length < 5)
                    return "Approved return date and reason are required.";
                if (!evidenceTypes.Any(type => type is FinancialReconciliationEvidenceType.ReturnDocument
                    or FinancialReconciliationEvidenceType.BankStatement))
                    return "Approved bank return evidence is required.";
                return null;

            case FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists:
                if (item.PostingKnowledge != FinancialReconciliationPostingKnowledge.NotApplicable)
                    return "Placeholder removal requires Posting Knowledge to be Not Applicable.";
                if (item.Payment.State != State.PendingPayment || cheque.Status != ChequeStatus.Received)
                    return "Placeholder removal requires a pending legacy Payment and Received Cheque placeholder.";
                if (cheque.DateInsideAccount.HasValue || cheque.DateOfCollect.HasValue || cheque.ReturnedDate.HasValue
                    || cheque.BankAccountsId.HasValue || cheque.ChequeBankBatchId.HasValue
                    || !string.IsNullOrWhiteSpace(cheque.CopyAtt)
                    || !string.IsNullOrWhiteSpace(cheque.DateOfCollectAtt)
                    || !string.IsNullOrWhiteSpace(cheque.BankStateAtt))
                    return "The linked Cheque contains physical or banking evidence and cannot be removed as a placeholder.";
                if (item.Notes.Trim().Length < 20)
                    return "Approved explanatory notes are required for placeholder removal.";
                return null;

            default:
                return "This approved decision has no automatic financial execution path.";
        }
    }

    private static string? ValidateClearance(
        FinancialReconciliationCase item,
        Cheque cheque,
        BankAccounts? account,
        bool hasEvidence)
    {
        if (!hasEvidence) return "Approved clearance evidence is required.";
        if (!item.ProposedSettlementDate.HasValue || item.ProposedSettlementDate.Value.Date > DateTime.UtcNow.Date)
            return "An approved actual settlement date is required.";
        if (account == null || account.IsDeleted || account.Id != item.ProposedBankAccountId)
            return "The approved Bank Account is unavailable or inactive.";
        if (cheque.Status is not (ChequeStatus.SentToBank or ChequeStatus.Withdrawn)
            || !cheque.DateInsideAccount.HasValue)
            return "The Cheque has no safe bank-submission lifecycle for clearance.";
        if (cheque.BankAccountsId.HasValue && cheque.BankAccountsId != account.Id)
            return "The Cheque account conflicts with the approved reconciliation account.";
        if (cheque.BankBatch is { IsDeleted: true })
            return "The historical bank batch is deleted and cannot support automatic execution.";
        if (cheque.BankBatch != null && cheque.BankBatch.BankAccountsId != account.Id)
            return "The historical bank batch account conflicts with the approved reconciliation account.";
        return null;
    }

    private bool IsAuthorized() =>
        _currentUser.IsAuthenticated
        && !string.IsNullOrWhiteSpace(_currentUser.UserId)
        && _currentUser.IsInRole(ApplicationRoles.Admin);

    private static bool IsExecutable(FinancialReconciliationDecision decision) =>
        OutcomeFor(decision).HasValue;

    private static FinancialReconciliationOutcome? OutcomeFor(FinancialReconciliationDecision decision) =>
        decision switch
        {
            FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted =>
                FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted,
            FinancialReconciliationDecision.ConfirmClearanceRequiresPosting =>
                FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation,
            FinancialReconciliationDecision.ConfirmChequeReturned =>
                FinancialReconciliationOutcome.ConfirmedReturned,
            FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists =>
                FinancialReconciliationOutcome.PlaceholderRemovedNoCollection,
            _ => null
        };

    private static bool IsUniquenessConflict(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: 19 } sqlite
        && (sqlite.Message.Contains("FinancialReconciliationExecution.FinancialReconciliationCaseId",
                StringComparison.OrdinalIgnoreCase)
            || sqlite.Message.Contains("ChequeSettlementJournal.ChequeId", StringComparison.OrdinalIgnoreCase));

    private static async Task SafeRollbackAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        try { await transaction.RollbackAsync(cancellationToken); }
        catch (InvalidOperationException) { }
    }

    private static FinancialReconciliationExecutionOperationResult Failure(
        FinancialReconciliationExecutionOperationStatus status,
        string error,
        int? executionId = null) => new(status, error, executionId);

    private static FinancialReconciliationExecutionOperationResult Concurrency() =>
        Failure(FinancialReconciliationExecutionOperationStatus.ConcurrencyConflict,
            "The approved case or financial records changed. Nothing was executed; reload the preview.");

    private sealed record ExecutionValidationContext(
        ReconciliationFinancialFacts Facts,
        IReadOnlyList<ChequeSettlementJournal> Journals,
        int PaymentLinks,
        int DepositLinks,
        int RefundLinks,
        BankAccounts? BankAccount);
}
