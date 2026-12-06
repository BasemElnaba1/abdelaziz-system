using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.FinancialReconciliation;

/// <summary>
/// Composes diagnostic evidence for records selected by the authoritative
/// collection evaluator. This service is deliberately read-only.
/// </summary>
public sealed class FinancialReconciliationService : IFinancialReconciliationService
{
    private const int DefaultPageSize = 100;
    private const int MaximumPageSize = 100;
    private readonly AppDbContext _context;
    private readonly HossamFullAuth.Services.Pagination.ListPagination? _pagination;
    private readonly IPaymentFinancialCollectionEvaluator _evaluator;

    public FinancialReconciliationService(
        AppDbContext context,
        IPaymentFinancialCollectionEvaluator evaluator,
        HossamFullAuth.Services.Pagination.ListPagination? pagination = null)
    {
        _context = context;
        _pagination = pagination;
        _evaluator = evaluator;
    }

    public async Task<FinancialReconciliationIndexViewModel> GetIndexAsync(
        FinancialReconciliationQuery query,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Normalize(query);

        var statuses = PaymentCollectionQuery.Build(_context);
        var reasonQuery = PaymentReviewReasonQuery.Build(_context);
        var review = BaseCandidateQuery().Where(c => statuses.Any(e => e.PaymentId == c.PaymentId && e.Status == FinancialCollectionStatus.ReviewRequired));
        var projects = await review.Select(c => new { c.ProjectId, c.ProjectName }).Distinct().OrderBy(c => c.ProjectName)
            .Select(c => new ReconciliationFilterOption(c.ProjectId, c.ProjectName)).ToListAsync(cancellationToken);
        var contracts = await review.Select(c => new { c.ContractId, c.ContractReference }).Distinct().OrderBy(c => c.ContractReference)
            .Select(c => new ReconciliationFilterOption(c.ContractId, c.ContractReference)).ToListAsync(cancellationToken);
        var tenants = await review.Select(c => new { c.TenantId, c.TenantName }).Distinct().OrderBy(c => c.TenantName)
            .Select(c => new ReconciliationFilterOption(c.TenantId, c.TenantName)).ToListAsync(cancellationToken);
        var codes = await reasonQuery.Where(r => review.Any(c => c.PaymentId == r.PaymentId)).Select(r => r.ReasonCode).Distinct().OrderBy(r => r).ToListAsync(cancellationToken);
        var reasons = codes.Select(code => new ReconciliationReasonOption(code, HumanizeCode(code))).ToList();
        var filtered = review;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            filtered = filtered.Where(c => c.PaymentId.ToString().Contains(term) || c.PaymentReference.ToLower().Contains(term)
                || c.ContractReference.ToLower().Contains(term) || c.TenantName.ToLower().Contains(term) || c.ChequeNumber != null && c.ChequeNumber.ToLower().Contains(term));
        }
        if (query.ProjectId.HasValue) filtered = filtered.Where(c => c.ProjectId == query.ProjectId);
        if (query.ContractId.HasValue) filtered = filtered.Where(c => c.ContractId == query.ContractId);
        if (query.TenantId.HasValue) filtered = filtered.Where(c => c.TenantId == query.TenantId);
        if (query.PaymentMethod.HasValue) filtered = filtered.Where(c => c.PaymentMethod == query.PaymentMethod);
        if (query.PaymentState.HasValue) filtered = filtered.Where(c => c.PaymentState == query.PaymentState);
        if (query.ChequeStatus.HasValue) filtered = filtered.Where(c => c.ChequeStatus == query.ChequeStatus);
        if (query.Provenance.HasValue) filtered = query.Provenance == ReconciliationProvenanceFilter.V2
            ? filtered.Where(c => c.WorkflowGeneration == PaymentWorkflowGeneration.V2) : filtered.Where(c => c.WorkflowGeneration != PaymentWorkflowGeneration.V2);
        if (!string.IsNullOrWhiteSpace(query.ReasonCode)) filtered = filtered.Where(c => reasonQuery.Any(r => r.PaymentId == c.PaymentId && r.ReasonCode == query.ReasonCode));
        if (query.MinimumAmount.HasValue) filtered = filtered.Where(c => c.Amount >= query.MinimumAmount);
        if (query.MaximumAmount.HasValue) filtered = filtered.Where(c => c.Amount <= query.MaximumAmount);
        if (query.DueFrom.HasValue) filtered = filtered.Where(c => c.DueDate.Date >= query.DueFrom.Value.Date);
        if (query.DueTo.HasValue) filtered = filtered.Where(c => c.DueDate.Date <= query.DueTo.Value.Date);
        var summary = await filtered.GroupBy(c => 1).Select(g => new FinancialReconciliationSummaryViewModel(
            g.Count(), g.Sum(c => c.Amount), g.Count(c => c.WorkflowGeneration != PaymentWorkflowGeneration.V2),
            g.Count(c => c.WorkflowGeneration == PaymentWorkflowGeneration.V2), g.Count(c => c.PaymentMethod == TypeOfPayment.Cheque)))
            .SingleOrDefaultAsync(cancellationToken) ?? new FinancialReconciliationSummaryViewModel(0, 0, 0, 0, 0);
        var count = summary.RecordsRequiringReview;
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)query.PageSize));
        query.Page = Math.Min(query.Page, totalPages);
        _pagination?.Set(count);
        var candidates = await filtered.OrderByDescending(c => c.DueDate).ThenByDescending(c => c.PaymentId)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        var evaluations = await _evaluator.EvaluateManyAsync(candidates.Select(c => c.PaymentId).ToArray(), cancellationToken);
        var pageItems = candidates.Select(c => new ReviewCandidate(c, evaluations[c.PaymentId])).ToList();
        var ids = candidates.Select(c => c.PaymentId).ToArray();
        var caseRows = await _context.FinancialReconciliationCases.AsNoTracking().Where(c => !c.IsDeleted && ids.Contains(c.PaymentId))
            .Select(c => new CaseReference(c.Id, c.PaymentId, c.Status, c.ProposedDecision, c.CreateDate)).ToListAsync(cancellationToken);
        var casesByPayment = caseRows.GroupBy(c => c.PaymentId).ToDictionary(g => g.Key,
            g => g.OrderByDescending(c => IsActiveCase(c.Status)).ThenByDescending(c => c.CreateDate).ThenByDescending(c => c.Id).Select(ToCaseLink).First());
        var pagePaymentIds = pageItems.Select(item => item.Candidate.PaymentId).ToArray();
        var pageChequeIds = pageItems
            .Where(item => item.Candidate.ChequeId.HasValue)
            .Select(item => item.Candidate.ChequeId!.Value)
            .ToArray();
        var journalReferences = pageItems.Count == 0
            ? []
            : await _context.ChequeSettlementJournals
                .AsNoTracking()
                .Where(journal => pagePaymentIds.Contains(journal.PaymentId)
                                  || pageChequeIds.Contains(journal.ChequeId))
                .Select(journal => new JournalReference(journal.PaymentId, journal.ChequeId))
                .ToListAsync(cancellationToken);

        var rows = pageItems.Select(item =>
        {
            var presentation = Present(
                item.Candidate.PaymentState,
                item.Candidate.ChequeStatus,
                item.Candidate.WorkflowGeneration,
                item.Evaluation);
            var journalCount = journalReferences.Count(journal =>
                journal.PaymentId == item.Candidate.PaymentId
                || item.Candidate.ChequeId.HasValue && journal.ChequeId == item.Candidate.ChequeId.Value);
            return new FinancialReconciliationRowViewModel(
                item.Candidate.PaymentId,
                item.Candidate.PaymentReference,
                item.Candidate.ContractId,
                item.Candidate.ContractReference,
                item.Candidate.TenantName,
                item.Candidate.ProjectName,
                item.Candidate.UnitName,
                item.Candidate.PaymentMethod,
                item.Candidate.Amount,
                item.Candidate.DueDate,
                item.Candidate.PaymentState,
                WorkflowLabel(item.Candidate.WorkflowGeneration),
                presentation.Group,
                presentation.GroupLabel,
                "Requires Review",
                item.Candidate.ChequeNumber,
                item.Candidate.ChequeStatus,
                journalCount switch { 0 => "No journal evidence", 1 => "One journal record", _ => $"{journalCount} journal records" },
                casesByPayment.GetValueOrDefault(item.Candidate.PaymentId),
                item.Evaluation.ReasonCode,
                presentation.Category,
                presentation.Explanation,
                presentation.RecommendedAction);
        }).ToList();

        return new FinancialReconciliationIndexViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            query,
            summary,
            rows,
            projects,
            contracts,
            tenants,
            reasons,
            query.Page,
            query.PageSize,
            count,
            totalPages);
    }

    public async Task<FinancialReconciliationDetailsViewModel?> GetDetailsAsync(
        int paymentId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        var candidate = await BaseCandidateQuery()
            .SingleOrDefaultAsync(item => item.PaymentId == paymentId, cancellationToken);
        if (candidate == null)
            return null;

        var evaluations = await _evaluator.EvaluateManyAsync([paymentId], cancellationToken);
        if (!evaluations.TryGetValue(paymentId, out var evaluation)
            || evaluation.Status != FinancialCollectionStatus.ReviewRequired)
        {
            return null;
        }

        var journals = await _context.ChequeSettlementJournals
            .AsNoTracking()
            .Where(journal => journal.PaymentId == paymentId
                              || candidate.ChequeId.HasValue && journal.ChequeId == candidate.ChequeId.Value)
            .OrderBy(journal => journal.SettlementDate)
            .Select(journal => new ReconciliationSettlementJournalViewModel(
                journal.Id,
                journal.PaymentId,
                journal.ChequeId,
                journal.BankAccountId,
                journal.BankAccount.AccountName,
                journal.Amount,
                journal.SettlementType,
                journal.SettlementDate,
                journal.CreateDate,
                journal.CreatedByUser))
            .ToListAsync(cancellationToken);

        var ownership = candidate.ChequeId.HasValue
            ? new ReconciliationOwnershipEvidenceViewModel(
                true,
                await _context.Payments.AsNoTracking().CountAsync(
                    payment => !payment.IsDeleted && payment.ChqeueId == candidate.ChequeId, cancellationToken),
                await _context.Deposits.AsNoTracking().CountAsync(
                    deposit => !deposit.IsDeleted && deposit.ChequeId == candidate.ChequeId, cancellationToken),
                await _context.Refunds.AsNoTracking().CountAsync(
                    refund => !refund.IsDeleted && refund.ChqeueId == candidate.ChequeId, cancellationToken))
            : new ReconciliationOwnershipEvidenceViewModel(false, 0, 0, 0);

        var accountContexts = new Dictionary<int, List<string>>();
        AddAccountContext(accountContexts, candidate.ChequeBankAccountId, "Cheque account");
        AddAccountContext(accountContexts, candidate.BatchBankAccountId, "Submission account");
        AddAccountContext(accountContexts, candidate.ProjectBankAccountId, "Project financial context");
        foreach (var journal in journals)
            AddAccountContext(accountContexts, journal.BankAccountId, "Settlement journal account");

        var accountIds = accountContexts.Keys.ToArray();
        var accounts = await _context.BankAccounts
                .AsNoTracking()
                .Where(account => accountIds.Contains(account.Id))
                .OrderBy(account => account.AccountName)
                .Select(account => new { account.Id, account.AccountName, account.AccountValue })
                .ToListAsync(cancellationToken);
        var bankEvidence = accounts.Select(account => new ReconciliationBankAccountEvidenceViewModel(
            account.Id,
            string.Join("; ", accountContexts[account.Id].Distinct()),
            account.AccountName,
            account.AccountValue)).ToList();

        var presentation = Present(
            candidate.PaymentState,
            candidate.ChequeStatus,
            candidate.WorkflowGeneration,
            evaluation);
        var caseReference = await _context.FinancialReconciliationCases
            .AsNoTracking()
            .Where(item => !item.IsDeleted && item.PaymentId == paymentId)
            .OrderByDescending(item => item.Status == FinancialReconciliationCaseStatus.Draft
                                       || item.Status == FinancialReconciliationCaseStatus.PendingApproval
                                       || item.Status == FinancialReconciliationCaseStatus.Approved)
            .ThenByDescending(item => item.CreateDate)
            .Select(item => new CaseReference(
                item.Id,
                item.PaymentId,
                item.Status,
                item.ProposedDecision,
                item.CreateDate))
            .FirstOrDefaultAsync(cancellationToken);
        var hasAccountConflict = evaluation.ReasonCode == "SETTLEMENT_ACCOUNT_MISMATCH"
                                 || Conflicts(candidate.ChequeBankAccountId, candidate.BatchBankAccountId)
                                 || Conflicts(candidate.ProjectBankAccountId,
                                     candidate.BatchBankAccountId ?? candidate.ChequeBankAccountId);
        var settlementMessage = journals.Count > 0
            ? "Financial posting evidence exists. The evaluator did not accept all stored evidence as authoritative proof of collection; review the journal details below."
            : candidate.WorkflowGeneration == PaymentWorkflowGeneration.V2
                ? "Expected settlement evidence is missing. Investigate system integrity before any manual financial correction."
                : "No settlement journal exists. This record predates the settlement journal, so absence of a journal does not prove that no historical posting occurred. Historical posting cannot be determined automatically.";

        ReconciliationChequeEvidenceViewModel? cheque = null;
        if (candidate.ChequeId.HasValue)
        {
            cheque = new ReconciliationChequeEvidenceViewModel(
                candidate.ChequeId.Value,
                candidate.ChequeNumber ?? "—",
                candidate.IssuingBank ?? "—",
                candidate.ChequeAmount ?? 0m,
                candidate.ChequeStatus ?? Models.Enums.ChequeStatus.Received,
                candidate.ChequeReceivedDate ?? default,
                candidate.SentToBankDate,
                candidate.ClearanceDate,
                candidate.ReturnedDate,
                candidate.ReturnReason,
                candidate.BatchId,
                candidate.BatchReference,
                candidate.BatchBankAccountName ?? candidate.ChequeBankAccountName,
                candidate.ChequeAmount == candidate.Amount,
                candidate.HasChequeCopy,
                candidate.HasCollectionDocument,
                candidate.HasBankStatement,
                candidate.HasBatchReceipt);
        }

        return new FinancialReconciliationDetailsViewModel(
            DashboardNavigation.CreateShell(userName, "FinancialReconciliation"),
            candidate.PaymentId,
            candidate.PaymentReference,
            candidate.ContractId,
            candidate.ContractReference,
            candidate.TenantId,
            candidate.TenantName,
            candidate.ProjectId,
            candidate.ProjectName,
            candidate.UnitId,
            candidate.UnitName,
            candidate.Amount,
            candidate.DueDate,
            candidate.PaymentMethod,
            candidate.PaymentState,
            WorkflowLabel(candidate.WorkflowGeneration),
            "Requires Review",
            evaluation.ReasonCode,
            evaluation.Reason,
            presentation.Category,
            presentation.Explanation,
            presentation.RecommendedAction,
            presentation.Group,
            presentation.GroupLabel,
            evaluation.CollectionDate,
            evaluation.HasWarning,
            cheque,
            journals,
            settlementMessage,
            bankEvidence,
            hasAccountConflict,
            "Current Bank Account balances are contextual only. They do not prove whether this individual Payment was or was not posted.",
            ownership,
            caseReference == null ? null : ToCaseLink(caseReference));
    }

    private IQueryable<Candidate> BaseCandidateQuery() => _context.Payments
        .AsNoTracking()
        .Where(payment => !payment.IsDeleted)
        .Select(payment => new Candidate
        {
            PaymentId = payment.Id,
            PaymentReference = "Payment #" + payment.Id,
            ContractId = payment.ContractId,
            ContractReference = string.IsNullOrEmpty(payment.Contract.InvoiceNo)
                ? "Contract #" + payment.ContractId
                : payment.Contract.InvoiceNo,
            TenantId = payment.Contract.TenantId,
            TenantName = (payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName).Trim(),
            UnitId = payment.Contract.UnitId,
            UnitName = payment.Contract.Unit.Name,
            ProjectId = payment.Contract.Unit.ProjectId,
            ProjectName = payment.Contract.Unit.Project.Name,
            ProjectBankAccountId = payment.Contract.Unit.Project.BankAccountsId,
            PaymentMethod = payment.TypeOfPayment,
            Amount = payment.Amount,
            DueDate = payment.Date,
            PaymentState = payment.State,
            WorkflowGeneration = payment.WorkflowGeneration,
            ChequeId = payment.ChqeueId,
            ChequeNumber = payment.Chqeue == null ? null : payment.Chqeue.ChequeNo,
            IssuingBank = payment.Chqeue == null ? null : payment.Chqeue.BankName,
            ChequeAmount = payment.Chqeue == null ? null : payment.Chqeue.Amount,
            ChequeStatus = payment.Chqeue == null ? null : payment.Chqeue.Status,
            ChequeReceivedDate = payment.Chqeue == null ? null : payment.Chqeue.ReceivedDate,
            SentToBankDate = payment.Chqeue == null ? null : payment.Chqeue.DateInsideAccount,
            ClearanceDate = payment.Chqeue == null ? null : payment.Chqeue.DateOfCollect,
            ReturnedDate = payment.Chqeue == null ? null : payment.Chqeue.ReturnedDate,
            ReturnReason = payment.Chqeue == null ? null : payment.Chqeue.ReturnReason,
            ChequeBankAccountId = payment.Chqeue == null ? null : payment.Chqeue.BankAccountsId,
            ChequeBankAccountName = payment.Chqeue == null || payment.Chqeue.BankAccounts == null
                ? null
                : payment.Chqeue.BankAccounts.AccountName,
            BatchId = payment.Chqeue == null ? null : payment.Chqeue.ChequeBankBatchId,
            BatchReference = payment.Chqeue == null || payment.Chqeue.BankBatch == null
                ? null
                : payment.Chqeue.BankBatch.BatchNumber,
            BatchBankAccountId = payment.Chqeue == null || payment.Chqeue.BankBatch == null
                ? null
                : payment.Chqeue.BankBatch.BankAccountsId,
            BatchBankAccountName = payment.Chqeue == null || payment.Chqeue.BankBatch == null
                ? null
                : payment.Chqeue.BankBatch.BankAccounts.AccountName,
            HasChequeCopy = payment.Chqeue != null && !string.IsNullOrEmpty(payment.Chqeue.CopyAtt),
            HasCollectionDocument = payment.Chqeue != null && !string.IsNullOrEmpty(payment.Chqeue.DateOfCollectAtt),
            HasBankStatement = payment.Chqeue != null && !string.IsNullOrEmpty(payment.Chqeue.BankStateAtt),
            HasBatchReceipt = payment.Chqeue != null && payment.Chqeue.BankBatch != null
                              && !string.IsNullOrEmpty(payment.Chqeue.BankBatch.BankReceiptAttachment)
        });

    internal static ReconciliationPresentation Present(
        State paymentState,
        ChequeStatus? chequeStatus,
        PaymentWorkflowGeneration? workflowGeneration,
        FinancialCollectionEvaluation evaluation)
    {
        var isV2 = workflowGeneration == PaymentWorkflowGeneration.V2;
        var group = isV2
            ? ReconciliationReviewGroup.CurrentWorkflowIntegrityReview
            : ReconciliationReviewGroup.HistoricalReview;
        var groupLabel = isV2 ? "Current Workflow Integrity Review" : "Historical Review";

        if (evaluation.ReasonCode == "LEGACY_CHEQUE_AMBIGUOUS")
        {
            return (paymentState, chequeStatus) switch
            {
                (State.ClearPayment, Models.Enums.ChequeStatus.SentToBank) => new(
                    ReconciliationReasonCategory.LegacyChequeStatusConflict,
                    group, groupLabel,
                    "The payment is marked financially clear, but the linked cheque is still recorded as sent to the bank. Historical posting evidence is insufficient to safely complete the cheque automatically.",
                    "Verify the bank result and whether the amount was previously posted before completing reconciliation."),
                (State.ClearPayment, Models.Enums.ChequeStatus.Received) => new(
                    ReconciliationReasonCategory.LegacyChequeStatusConflict,
                    group, groupLabel,
                    "The payment is marked clear while the cheque is recorded only as received. Confirm the physical cheque and bank result before reconciliation.",
                    "Confirm whether the physical cheque was received and whether it was submitted and cleared."),
                (State.ClearPayment, Models.Enums.ChequeStatus.Withdrawn) => new(
                    ReconciliationReasonCategory.LegacyCollectionUnverified,
                    group, groupLabel,
                    "The cheque is recorded as withdrawn, but this historical payment predates authoritative settlement evidence. Collection cannot be confirmed automatically.",
                    "Compare bank evidence and historical account records before recording any reconciliation decision."),
                (State.BouncePayment, Models.Enums.ChequeStatus.Received) => new(
                    ReconciliationReasonCategory.ReturnedStateConflict,
                    group, groupLabel,
                    "The payment is marked bounced while the cheque is recorded only as received. The historical bank result cannot be inferred safely.",
                    "Confirm whether the cheque was actually returned by the bank and obtain return evidence."),
                (State.PendingPayment, Models.Enums.ChequeStatus.Received) => new(
                    ReconciliationReasonCategory.LegacyCollectionUnverified,
                    group, groupLabel,
                    "A received cheque is linked to a legacy pending obligation, but its physical and financial history cannot be confirmed automatically.",
                    "Confirm whether a physical cheque actually exists before any relationship is changed."),
                _ => new(
                    ReconciliationReasonCategory.LegacyCollectionUnverified,
                    group, groupLabel,
                    "This payment was created before the current cheque settlement workflow. Its historical financial posting cannot be confirmed automatically.",
                    "Review the cheque, bank evidence, and historical account records before making any correction.")
            };
        }

        var category = evaluation.ReasonCode switch
        {
            "UNKNOWN_WORKFLOW_GENERATION" => ReconciliationReasonCategory.UnknownWorkflowProvenance,
            "CHEQUE_AMOUNT_MISMATCH" or "SETTLEMENT_AMOUNT_MISMATCH" => ReconciliationReasonCategory.AmountMismatch,
            "SETTLEMENT_ACCOUNT_MISMATCH" => ReconciliationReasonCategory.BankAccountConflict,
            "MULTIPLE_CHEQUE_OWNERSHIP" or "DUPLICATE_SETTLEMENT_JOURNAL" => ReconciliationReasonCategory.MultipleFinancialOwners,
            "MISSING_CHEQUE" or "JOURNAL_WITHOUT_CHEQUE" or "MISSING_METHOD_RELATIONSHIP"
                or "METHOD_FOREIGN_KEY_MISMATCH" or "COMPETING_METHOD_RELATIONSHIPS" or "METHOD_TYPE_MISMATCH"
                => ReconciliationReasonCategory.MethodRelationshipConflict,
            "INVALID_CHEQUE_LIFECYCLE" when chequeStatus == Models.Enums.ChequeStatus.Returned
                => ReconciliationReasonCategory.ReturnedStateConflict,
            "INVALID_CHEQUE_LIFECYCLE" => chequeStatus == Models.Enums.ChequeStatus.Withdrawn
                ? ReconciliationReasonCategory.MissingSettlementEvidence
                : ReconciliationReasonCategory.PaymentChequeStateConflict,
            "SETTLEMENT_JOURNAL_DELETED" or "SETTLEMENT_PAYMENT_MISMATCH" or "SETTLEMENT_CHEQUE_MISMATCH"
                or "SETTLEMENT_TYPE_MISMATCH" or "SETTLEMENT_DATE_MISMATCH"
                => ReconciliationReasonCategory.MissingSettlementEvidence,
            _ => ReconciliationReasonCategory.OtherIntegrityReview
        };
        var action = category switch
        {
            ReconciliationReasonCategory.MissingSettlementEvidence => "Investigate system integrity before any manual financial correction.",
            ReconciliationReasonCategory.AmountMismatch => "Compare the Payment, Cheque, and settlement amounts against source evidence.",
            ReconciliationReasonCategory.BankAccountConflict => "Verify the submission and settlement accounts; do not choose an account automatically.",
            ReconciliationReasonCategory.MultipleFinancialOwners => "Identify the intended financial owner before any relationship is changed.",
            ReconciliationReasonCategory.MethodRelationshipConflict => "Verify the Payment method and linked method record before any correction.",
            ReconciliationReasonCategory.ReturnedStateConflict => "Verify the bank return evidence and the Payment state.",
            ReconciliationReasonCategory.UnknownWorkflowProvenance => "Establish the record's provenance from historical evidence before reconciliation.",
            _ => "Review the stored Payment, Cheque, and settlement evidence before any correction."
        };
        return new ReconciliationPresentation(category, group, groupLabel, evaluation.Reason, action);
    }

    private static void Normalize(FinancialReconciliationQuery query)
    {
        query.Page = Math.Max(1, query.Page);
        query.PageSize = query.PageSize is 20 or 50 or 100 ? query.PageSize : DefaultPageSize;
        if (query.MinimumAmount < 0)
            query.MinimumAmount = 0;
        if (query.MaximumAmount < 0)
            query.MaximumAmount = 0;
        if (query.MinimumAmount.HasValue && query.MaximumAmount.HasValue
                                         && query.MinimumAmount > query.MaximumAmount)
        {
            (query.MinimumAmount, query.MaximumAmount) = (query.MaximumAmount, query.MinimumAmount);
        }
        if (query.DueFrom.HasValue && query.DueTo.HasValue && query.DueFrom > query.DueTo)
            (query.DueFrom, query.DueTo) = (query.DueTo, query.DueFrom);
    }

    private static string WorkflowLabel(PaymentWorkflowGeneration? generation) =>
        generation == PaymentWorkflowGeneration.V2 ? "V2" : "Legacy / Unknown";

    private static string HumanizeCode(string code) =>
        string.Join(' ', code.Split('_').Select(word =>
            word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));

    private static bool Conflicts(int? first, int? second) =>
        first.HasValue && second.HasValue && first.Value != second.Value;

    private static void AddAccountContext(Dictionary<int, List<string>> contexts, int? id, string context)
    {
        if (!id.HasValue)
            return;
        if (!contexts.TryGetValue(id.Value, out var values))
        {
            values = [];
            contexts[id.Value] = values;
        }
        values.Add(context);
    }

    private sealed record ReviewCandidate(Candidate Candidate, FinancialCollectionEvaluation Evaluation);
    private sealed record JournalReference(int PaymentId, int ChequeId);
    private sealed record CaseReference(
        int Id,
        int PaymentId,
        FinancialReconciliationCaseStatus Status,
        FinancialReconciliationDecision ProposedDecision,
        DateTime CreateDate);

    private static bool IsActiveCase(FinancialReconciliationCaseStatus status) =>
        status is FinancialReconciliationCaseStatus.Draft
            or FinancialReconciliationCaseStatus.PendingApproval
            or FinancialReconciliationCaseStatus.Approved;

    private static FinancialReconciliationCaseLinkViewModel ToCaseLink(CaseReference item) =>
        new(item.Id, item.Status, item.ProposedDecision, IsActiveCase(item.Status));

    internal sealed record ReconciliationPresentation(
        ReconciliationReasonCategory Category,
        ReconciliationReviewGroup Group,
        string GroupLabel,
        string Explanation,
        string RecommendedAction);

    private sealed class Candidate
    {
        public int PaymentId { get; init; }
        public string PaymentReference { get; init; } = string.Empty;
        public int ContractId { get; init; }
        public string ContractReference { get; init; } = string.Empty;
        public int TenantId { get; init; }
        public string TenantName { get; init; } = string.Empty;
        public int UnitId { get; init; }
        public string UnitName { get; init; } = string.Empty;
        public int ProjectId { get; init; }
        public string ProjectName { get; init; } = string.Empty;
        public int? ProjectBankAccountId { get; init; }
        public TypeOfPayment PaymentMethod { get; init; }
        public decimal Amount { get; init; }
        public DateTime DueDate { get; init; }
        public State PaymentState { get; init; }
        public PaymentWorkflowGeneration? WorkflowGeneration { get; init; }
        public int? ChequeId { get; init; }
        public string? ChequeNumber { get; init; }
        public string? IssuingBank { get; init; }
        public decimal? ChequeAmount { get; init; }
        public ChequeStatus? ChequeStatus { get; init; }
        public DateTime? ChequeReceivedDate { get; init; }
        public DateTime? SentToBankDate { get; init; }
        public DateTime? ClearanceDate { get; init; }
        public DateTime? ReturnedDate { get; init; }
        public string? ReturnReason { get; init; }
        public int? ChequeBankAccountId { get; init; }
        public string? ChequeBankAccountName { get; init; }
        public int? BatchId { get; init; }
        public string? BatchReference { get; init; }
        public int? BatchBankAccountId { get; init; }
        public string? BatchBankAccountName { get; init; }
        public bool HasChequeCopy { get; init; }
        public bool HasCollectionDocument { get; init; }
        public bool HasBankStatement { get; init; }
        public bool HasBatchReceipt { get; init; }
    }
}
