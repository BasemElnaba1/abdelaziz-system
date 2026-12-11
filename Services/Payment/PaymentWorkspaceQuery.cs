using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Pagination;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Services.Payment;

public sealed class PaymentWorkspaceQuery(AppDbContext db, ListPagination pagination,
    IPaymentFinancialCollectionEvaluator evaluator, IUnitOfWork unitOfWork)
{
    public async Task<PaymentIndexViewModel> GetAsync(string? stage, bool includeSummary, CancellationToken ct, bool paginate = true)
    {
        stage = stage is "upcoming" or "ready" or "batches" or "cleared" or "returned" ? stage : "all";
        var summary = includeSummary ? await SummaryAsync(ct) : new PaymentSummaryViewModel(0, 0, 0, 0, 0, 0);
        var model = new PaymentIndexViewModel([], [], summary) { Stage = stage };
        if (stage == "batches") return model with { BankBatches = await BatchesAsync(ct, paginate) };
        if (stage is "ready" or "cleared" or "returned") return model with { Cheques = await ChequesAsync(stage, ct, paginate) };
        return model with { Payments = await PaymentsAsync(stage, ct, paginate) };
    }

    public async Task<IReadOnlyList<AccountOption>> AccountOptionsAsync(CancellationToken ct) =>
        await db.BankAccounts.AsNoTracking().Where(a => !a.IsDeleted).OrderBy(a => a.AccountName).ThenBy(a => a.Id)
            .Select(a => new AccountOption(a.Id, a.AccountName)).ToListAsync(ct);
    public sealed record AccountOption(int Id, string Name);

    public async Task<IReadOnlyList<PropertyOption>> PropertyOptionsAsync(CancellationToken ct) =>
        await db.Projects.AsNoTracking().Where(p => !p.IsDeleted).OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new PropertyOption(p.Id, p.Name)).ToListAsync(ct);
    public sealed record PropertyOption(int Id, string Name);

    public async Task<IReadOnlyList<UnitOption>> UnitOptionsAsync(int? propertyId, CancellationToken ct) =>
        await db.Units.AsNoTracking()
            .Where(u => !u.IsDeleted && !u.Project.IsDeleted && (!propertyId.HasValue || u.ProjectId == propertyId.Value))
            .OrderBy(u => u.Project.Name).ThenBy(u => u.Name).ThenBy(u => u.Id)
            .Select(u => new UnitOption(u.Id, u.Name, u.ProjectId, u.Project.Name)).ToListAsync(ct);
    public sealed record UnitOption(int Id, string Name, int ProjectId, string ProjectName);

    public async Task<PaymentSummaryViewModel> SummaryAsync(CancellationToken ct)
    {
        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        var next = month.AddMonths(1);
        var propertyId = pagination.Number("property");
        string? selectedPropertyName = null;
        if (propertyId.HasValue)
        {
            selectedPropertyName = await db.Projects.AsNoTracking()
                .Where(p => p.Id == propertyId.Value && !p.IsDeleted)
                .Select(p => p.Name)
                .SingleOrDefaultAsync(ct);
        }

        var query = from p in db.Payments.Where(p => !p.IsDeleted && (!propertyId.HasValue || p.Contract.Unit.ProjectId == propertyId.Value))
                    join e in PaymentCollectionQuery.Build(db) on p.Id equals e.PaymentId
                    select new
                    {
                        p.Amount,
                        p.Date,
                        p.TypeOfPayment,
                        CashNotDeposited = p.Cash != null && !p.Cash.IsDeleted && !p.Cash.DateInsideAccount.HasValue,
                        e.Status,
                        e.CollectionDate
                    };
        var totals = await query.GroupBy(x => 1).Select(g => new
        {
            Collected = g.Sum(x => x.Status == FinancialCollectionStatus.Collected && x.CollectionDate >= month && x.CollectionDate < next ? x.Amount : 0),
            Outstanding = g.Sum(x => x.Status == FinancialCollectionStatus.Outstanding || x.Status == FinancialCollectionStatus.AwaitingChequeClearance || x.Status == FinancialCollectionStatus.Returned ? x.Amount : 0),
            Awaiting = g.Count(x => x.Status == FinancialCollectionStatus.AwaitingChequeClearance),
            Overdue = g.Count(x => x.Status == FinancialCollectionStatus.Outstanding && x.Date < today),
            Returned = g.Count(x => x.Status == FinancialCollectionStatus.Returned),
            Review = g.Count(x => x.Status == FinancialCollectionStatus.ReviewRequired),
            CashOnHand = g.Sum(x => x.Status == FinancialCollectionStatus.Collected && x.TypeOfPayment == TypeOfPayment.Cash && x.CashNotDeposited ? x.Amount : 0m)
        }).SingleOrDefaultAsync(ct);

        var openLegalQuery = db.LegalCases.AsNoTracking()
            .Where(lc => !lc.IsDeleted
                         && lc.Status == LegalCaseStatus.Open
                         && !lc.Contract.IsDeleted
                         && (!propertyId.HasValue || lc.Contract.Unit.ProjectId == propertyId.Value));
        var legalActionContractsCount = await openLegalQuery
            .Select(lc => lc.ContractId)
            .Distinct()
            .CountAsync(ct);
        var legalFrozenTotal = await db.Payments.AsNoTracking()
            .Where(p => !p.IsDeleted
                        && p.State == State.FrozenLegal
                        && !p.Contract.IsDeleted
                        && p.LegalCase != null && !p.LegalCase.IsDeleted && p.LegalCase.Status == LegalCaseStatus.Open
                        && (!propertyId.HasValue || p.Contract.Unit.ProjectId == propertyId.Value))
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        return totals == null
            ? new(0, 0, 0, 0, 0, 0, 0m, selectedPropertyName, legalActionContractsCount, legalFrozenTotal)
            : new(totals.Collected, totals.Outstanding, totals.Awaiting, totals.Overdue, totals.Returned, totals.Review, totals.CashOnHand, selectedPropertyName, legalActionContractsCount, legalFrozenTotal);
    }

    private IQueryable<PaymentEntity> FilterPayments(IQueryable<PaymentEntity> query)
    {
        foreach (var term in pagination.Value("q").ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            query = query.Where(p => (p.Contract.Tenant.FirstName + " " + p.Contract.Tenant.LastName + " " + p.Contract.InvoiceNo + " " + p.Contract.TawtheeqNo + " " + p.Contract.Unit.Name + " " + p.Contract.Unit.Project.Name + " " + (p.Chqeue == null ? "" : p.Chqeue.ChequeNo)).ToLower().Contains(term));
        var tenant = pagination.Value("tenant").ToLower();
        if (tenant != "") query = query.Where(p => (p.Contract.Tenant.FirstName + " " + p.Contract.Tenant.LastName + " " + p.Contract.TenantId).ToLower().Contains(tenant));
        var contract = pagination.Value("contract").ToLower();
        if (contract != "") query = query.Where(p => (p.Contract.InvoiceNo + " " + p.Contract.TawtheeqNo + " " + p.ContractId).ToLower().Contains(contract));
        if (pagination.Number("property") is int propertyId) query = query.Where(p => p.Contract.Unit.ProjectId == propertyId);
        if (pagination.Number("unit") is int unitId) query = query.Where(p => p.Contract.UnitId == unitId);
        var location = pagination.Value("location").ToLower();
        if (location != "") query = query.Where(p => (p.Contract.Unit.Project.Name + " " + p.Contract.Unit.Name).ToLower().Contains(location));
        var cheque = pagination.Value("cheque").ToLower();
        if (cheque != "") query = query.Where(p => p.Chqeue != null && p.Chqeue.ChequeNo.ToLower().Contains(cheque));
        if (decimal.TryParse(pagination.Value("min"), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var min)) query = query.Where(p => p.Amount >= min);
        if (decimal.TryParse(pagination.Value("max"), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var max)) query = query.Where(p => p.Amount <= max);
        if (DateTime.TryParse(pagination.Value("from"), out var from)) query = query.Where(p => p.Date >= from.Date);
        if (DateTime.TryParse(pagination.Value("to"), out var to)) { var end = to.Date.AddDays(1); query = query.Where(p => p.Date < end); }
        if (Enum.TryParse<TypeOfPayment>(pagination.Value("method"), out var method)) query = query.Where(p => p.TypeOfPayment == method);
        return query;
    }

    private async Task<IReadOnlyList<CustomizeViewPaymentViewModel>> PaymentsAsync(string stage, CancellationToken ct, bool paginate)
    {
        var query = FilterPayments(db.Payments.AsNoTracking().Where(p => !p.IsDeleted));
        var status = pagination.Value("status");
        if (status == "" && stage == "upcoming") status = "Upcoming";
        var today = DateTime.Today;
        var horizon = today.AddDays(31);
        if (status is not "" and not "all")
        {
            var states = PaymentCollectionQuery.Build(db);
            query = query.Where(p => states.Any(e => e.PaymentId == p.Id &&
                (status == "Upcoming" && (e.Status == FinancialCollectionStatus.Outstanding && p.Date >= today.AddDays(1)
                    || e.Status == FinancialCollectionStatus.AwaitingChequeClearance && p.Chqeue!.Status == ChequeStatus.Received && p.Date >= horizon && !p.Chqeue.ChequeBankBatchId.HasValue)
                || status == "Pending" && e.Status == FinancialCollectionStatus.Outstanding && p.Date >= today
                || status == "Overdue" && e.Status == FinancialCollectionStatus.Outstanding && p.Date < today
                || status == "ChequeReceived" && e.Status == FinancialCollectionStatus.AwaitingChequeClearance && p.Chqeue!.Status == ChequeStatus.Received
                || status == "AwaitingBankClearance" && e.Status == FinancialCollectionStatus.AwaitingChequeClearance && p.Chqeue!.Status != ChequeStatus.Received
                || status == "Collected" && e.Status == FinancialCollectionStatus.Collected
                || status == "CashOnHand" && e.Status == FinancialCollectionStatus.Collected && p.TypeOfPayment == TypeOfPayment.Cash && p.Cash != null && p.Cash.DateInsideAccount == null
                || status == "TransferredToBank" && e.Status == FinancialCollectionStatus.Collected && p.TypeOfPayment == TypeOfPayment.Cash && p.Cash != null && p.Cash.DateInsideAccount != null
                || status == "Returned" && e.Status == FinancialCollectionStatus.Returned
                || status == "ReviewRequired" && e.Status == FinancialCollectionStatus.ReviewRequired)));
        }
        else
        {
            var activeStates = PaymentCollectionQuery.Build(db);
            query = query.Where(p => activeStates.Any(e => e.PaymentId == p.Id &&
                (e.Status == FinancialCollectionStatus.Outstanding
                 || e.Status == FinancialCollectionStatus.AwaitingChequeClearance
                 || e.Status == FinancialCollectionStatus.Collected
                 || e.Status == FinancialCollectionStatus.Returned
                 || e.Status == FinancialCollectionStatus.ReviewRequired)));
        }
        var ordered = pagination.Value("sort") == "oldest" ? query.OrderBy(p => p.Date).ThenBy(p => p.Id) : query.OrderByDescending(p => p.Date).ThenByDescending(p => p.Id);
        var page = paginate ? await pagination.ApplyAsync(ordered, ct) : ordered;
        var entities = await page.Include(p => p.Contract.Tenant).Include(p => p.Contract.Unit.Project.BankAccounts)
            .Include(p => p.Contract.Unit.Project.Owner).Include(p => p.Contract.Deposit)
            .Include(p => p.Chqeue).Include(p => p.Cash).Include(p => p.Transfer).ToListAsync(ct);
        var evaluations = await evaluator.EvaluateManyAsync(entities.Select(p => p.Id).ToArray(), ct);
        return entities.Select(entity =>
        {
            var p = entity.CustomizeViewPaymentViewModel();
            var e = evaluations[entity.Id];
            p.FinancialCollectionStatus = e.Status;
            p.FinancialCollectionDate = e.CollectionDate;
            p.Presentation = PaymentPresentationModel.Create(p.State, p.TypeOfPayment, p.Date, today,
                p.Cash != null || p.Transfer != null || p.Cheque != null, p.Cheque?.Status, p.HasReliableChequeWorkflow, p.Cheque != null, e.Status);
            p.StatusBadge = p.Presentation.StatusBadge;
            return p;
        }).ToList();
    }

    private async Task<ChequeIndexViewModel> ChequesAsync(string stage, CancellationToken ct, bool paginate)
    {
        var today = DateTime.Today;
        var horizon = today.AddDays(31);
        var related = db.Payments.Where(p => !p.IsDeleted && !p.Contract.IsDeleted);
        var query = db.Cheques.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new
        {
            Cheque = c,
            Due = related.Where(p => p.ChqeueId == c.Id).Select(p => (DateTime?)p.Date).Min(),
            Ready = c.Status == ChequeStatus.Received && !c.ChequeBankBatchId.HasValue && c.ReceivedDate < today.AddDays(1)
                && (!related.Any(p => p.ChqeueId == c.Id) || related.Where(p => p.ChqeueId == c.Id).Min(p => p.Date) < horizon)
        });
        var status = pagination.Value("status");
        if (status == "") status = stage == "ready" ? "ReadyForBank" : stage == "cleared" ? "Withdrawn" : "Returned";
        if (status == "ReadyForBank") query = query.Where(x => x.Ready);
        else if (Enum.TryParse<ChequeStatus>(status, out var state)) query = query.Where(x => x.Cheque.Status == state);
        var matchingPayments = FilterPayments(related);
        var relatedFilters = new[] {"tenant", "contract", "location", "property", "unit"}.Any(key => pagination.Value(key) != "");
        var propertyIdFilter = pagination.Number("property");
        var unitIdFilter = pagination.Number("unit");
        if (relatedFilters) query = query.Where(x => matchingPayments.Any(p => p.ChqeueId == x.Cheque.Id)
            || db.Contracts.Any(c => !c.IsDeleted && c.Deposit.ChequeId == x.Cheque.Id
                && (!propertyIdFilter.HasValue || c.Unit.ProjectId == propertyIdFilter.Value)
                && (!unitIdFilter.HasValue || c.UnitId == unitIdFilter.Value)
                && (pagination.Value("tenant") == "" || (c.Tenant.FirstName + " " + c.Tenant.LastName + " " + c.TenantId).ToLower().Contains(pagination.Value("tenant").ToLower()))
                && (pagination.Value("contract") == "" || (c.InvoiceNo + " " + c.Id).ToLower().Contains(pagination.Value("contract").ToLower()))
                && (pagination.Value("location") == "" || (c.Unit.Project.Name + " " + c.Unit.Name).ToLower().Contains(pagination.Value("location").ToLower()))));
        foreach (var term in pagination.Value("q").ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            query = query.Where(x => (x.Cheque.ChequeNo + " " + x.Cheque.BankName).ToLower().Contains(term)
                || related.Any(p => p.ChqeueId == x.Cheque.Id && (p.Contract.Tenant.FirstName + " " + p.Contract.Tenant.LastName + " " + p.Contract.InvoiceNo + " " + p.Contract.Unit.Project.Name + " " + p.Contract.Unit.Name).ToLower().Contains(term))
                || db.Contracts.Any(c => !c.IsDeleted && c.Deposit.ChequeId == x.Cheque.Id && (c.Tenant.FirstName + " " + c.Tenant.LastName + " " + c.InvoiceNo + " " + c.Unit.Project.Name + " " + c.Unit.Name).ToLower().Contains(term)));
        var cheque = pagination.Value("cheque").ToLower();
        if (cheque != "") query = query.Where(x => x.Cheque.ChequeNo.ToLower().Contains(cheque));
        if (pagination.Number("account") is int account) query = query.Where(x => x.Cheque.BankAccountsId == account);
        if (decimal.TryParse(pagination.Value("min"), out var min)) query = query.Where(x => x.Cheque.Amount >= min);
        if (decimal.TryParse(pagination.Value("max"), out var max)) query = query.Where(x => x.Cheque.Amount <= max);
        if (DateTime.TryParse(pagination.Value("from"), out var from)) query = query.Where(x => x.Due >= from.Date);
        if (DateTime.TryParse(pagination.Value("to"), out var to)) { var end = to.Date.AddDays(1); query = query.Where(x => x.Due < end); }
        var ordered = query.OrderByDescending(x => x.Cheque.ReceivedDate).ThenByDescending(x => x.Cheque.Id);
        var page = paginate ? await pagination.ApplyAsync(ordered, ct) : ordered;
        var rows = await page.Select(x => new { x.Cheque, x.Due, x.Ready, AccountName = x.Cheque.BankAccounts == null ? "" : x.Cheque.BankAccounts.AccountName }).ToListAsync(ct);
        var links = unitOfWork.ChequeRepository.GetRelatedRecordsForCheques(rows.Select(x => x.Cheque.Id).ToArray());
        var cheques = rows.Select(x =>
        {
            var c = x.Cheque.ChequeModelToViewModel();
            c.BankAccountName = x.AccountName;
            c.DueDate = x.Due;
            c.IsReadyForBank = x.Ready;
            c.RelatedRecords = (links.GetValueOrDefault(c.Id) ?? []).Select(r => new ChequeRelatedRecordViewModel(r.PaymentId, r.ContractId, r.ContractReference, r.TenantId, r.TenantName, r.ProjectName, r.UnitName, r.DueDate)).ToList();
            return c;
        }).ToList();
        return new(cheques, paginate ? pagination.Model!.TotalRecords : cheques.Count, 0, 0, [], cheques.Where(c => c.IsReadyForBank).ToList());
    }

    private async Task<IReadOnlyList<ChequeBankBatchListItemViewModel>> BatchesAsync(CancellationToken ct, bool paginate)
    {
        var query = db.ChequeBankBatches.AsNoTracking().Where(b => !b.IsDeleted).Select(b => new
        {
            b.Id, b.BatchNumber, b.SubmissionDate, Account = b.BankAccounts.AccountName,
            Count = b.Cheques.Count(c => !c.IsDeleted),
            Total = b.Cheques.Where(c => !c.IsDeleted).Sum(c => (decimal?)c.Amount) ?? 0,
            Status = b.Cheques.Count(c => !c.IsDeleted && c.Status == ChequeStatus.SentToBank) == b.Cheques.Count(c => !c.IsDeleted)
                ? ChequeBankBatchStatus.Submitted : b.Cheques.Any(c => !c.IsDeleted && c.Status == ChequeStatus.SentToBank)
                ? ChequeBankBatchStatus.PartiallyProcessed : ChequeBankBatchStatus.Completed
        });
        if (Enum.TryParse<ChequeBankBatchStatus>(pagination.Value("batchStatus"), out var status)) query = query.Where(b => b.Status == status);
        var q = pagination.Value("q").ToLower();
        if (q != "") query = query.Where(b => (b.BatchNumber + " " + b.Account).ToLower().Contains(q));
        var ordered = query.OrderByDescending(b => b.SubmissionDate).ThenByDescending(b => b.Id);
        var page = paginate ? await pagination.ApplyAsync(ordered, ct) : ordered;
        return await page.Select(b => new ChequeBankBatchListItemViewModel(b.Id, b.BatchNumber, b.SubmissionDate, b.Account, b.Count, b.Total, b.Status)).ToListAsync(ct);
    }
}
