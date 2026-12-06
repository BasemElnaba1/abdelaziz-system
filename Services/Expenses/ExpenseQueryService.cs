using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Expenses;

public sealed class ExpenseQueryService(
    AppDbContext context,
    IBankAccountSelectionService? bankAccountSelectionService = null,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : IExpenseQueryService
{
    private const int DefaultPageSize = 100;

    public async Task<ExpenseIndexViewModel> GetIndexAsync(
        ExpenseIndexQuery query,
        CancellationToken cancellationToken = default, bool paginate = true)
    {
        ArgumentNullException.ThrowIfNull(query);
        var normalizedSearch = query.Search?.Trim() ?? string.Empty;
        var expenses = context.Expenses.AsNoTracking()
            .Where(expense => !expense.IsDeleted);

        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            var pattern = $"%{normalizedSearch}%";
            expenses = expenses.Where(expense =>
                EF.Functions.Like(expense.Description, pattern)
                || expense.SupplierContractId != null
                && (EF.Functions.Like(expense.SupplierContract.Supplier.Name, pattern)
                    || EF.Functions.Like(expense.SupplierContract.Project.Name, pattern)
                    || expense.SupplierContract.Unit != null
                    && EF.Functions.Like(expense.SupplierContract.Unit.Name, pattern)
                    || expense.SupplierContract.Services.Any(link => EF.Functions.Like(link.TypeOfService.Name, pattern))
                    || expense.SupplierContract.TypeOfService != null
                    && EF.Functions.Like(expense.SupplierContract.TypeOfService.Name, pattern))
                || expense.RequestId != null
                && (EF.Functions.Like(expense.Request.UniqueColm, pattern)
                    || EF.Functions.Like(expense.Request.Supplier.Name, pattern)
                    || EF.Functions.Like(expense.Request.Project.Name, pattern)
                    || expense.Request.Unit != null
                    && EF.Functions.Like(expense.Request.Unit.Name, pattern)
                    || expense.Request.Tenant != null && EF.Functions.Like(expense.Request.Tenant.FirstName + " " + expense.Request.Tenant.LastName, pattern)
                    || EF.Functions.Like(expense.Request.TypeOfService.Name, pattern)));
        }

        if (query.TenantId.HasValue)
            expenses = expenses.Where(expense => expense.RequestId != null && expense.Request.TenantId == query.TenantId);
        if (query.ProjectId.HasValue)
            expenses = expenses.Where(expense =>
                expense.SupplierContractId != null
                    ? expense.SupplierContract.ProjectId == query.ProjectId.Value
                    : expense.Request.ProjectId == query.ProjectId.Value);
        if (query.UnitId.HasValue)
            expenses = expenses.Where(expense =>
                expense.SupplierContractId != null
                    ? expense.SupplierContract.UnitId == query.UnitId.Value
                    : expense.Request.UnitId == query.UnitId.Value);
        if (query.SupplierId.HasValue)
            expenses = expenses.Where(expense =>
                expense.SupplierContractId != null
                    ? expense.SupplierContract.SupplierId == query.SupplierId.Value
                    : expense.Request.SupplierId == query.SupplierId.Value);
        if (query.ServiceId.HasValue)
            expenses = expenses.Where(expense =>
                expense.SupplierContractId != null
                    ? (expense.SupplierContract.Services.Any(link => link.TypeOfServiceId == query.ServiceId.Value)
                        || !expense.SupplierContract.Services.Any() && expense.SupplierContract.TypeOfServiceId == query.ServiceId.Value)
                    : expense.Request.TypeOfServiceId == query.ServiceId.Value);

        expenses = query.Source switch
        {
            ExpenseSourceFilter.SupplierContract => expenses.Where(expense => expense.SupplierContractId != null),
            ExpenseSourceFilter.Request => expenses.Where(expense => expense.RequestId != null),
            _ => expenses
        };
        expenses = query.Status switch
        {
            ExpensePaymentStatusFilter.Paid => expenses.Where(expense =>
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                && !context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)),
            ExpensePaymentStatusFilter.PaymentReversed => expenses.Where(expense =>
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)),
            ExpensePaymentStatusFilter.RequiresReview => expenses.Where(expense =>
                expense.IsDone
                && !context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                && !context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)),
            ExpensePaymentStatusFilter.Pending => expenses.Where(expense =>
                !expense.IsDone
                && !context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                && !context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)),
            _ => expenses
        };

        if (query.FromDate.HasValue)
        {
            var fromDate = query.FromDate.Value.Date;
            expenses = expenses.Where(expense => expense.Date >= fromDate);
        }
        if (query.ToDate.HasValue)
        {
            var toDateExclusive = query.ToDate.Value.Date == DateTime.MaxValue.Date
                ? DateTime.MaxValue
                : query.ToDate.Value.Date.AddDays(1);
            expenses = expenses.Where(expense => expense.Date < toDateExclusive);
        }

        var summary = await expenses
            .GroupBy(_ => 1)
            .Select(group => new ExpenseSummaryViewModel(
                group.Sum(expense => expense.Amount),
                group.Sum(expense =>
                    context.BankAccountTransactions.Any(posting =>
                        posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                    && !context.BankAccountTransactions.Any(posting =>
                        posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                        ? expense.Amount : 0m),
                group.Sum(expense =>
                    !expense.IsDone
                    && !context.BankAccountTransactions.Any(posting =>
                        posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                    && !context.BankAccountTransactions.Any(posting =>
                        posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                        ? expense.Amount : 0m),
                group.Count()))
            .SingleOrDefaultAsync(cancellationToken)
            ?? new ExpenseSummaryViewModel(0, 0, 0, 0);

        var pageSize = query.PageSize is 20 or 50 or 100 ? query.PageSize : DefaultPageSize;
        pagination?.Set(summary.ExpenseCount);
        var totalPages = Math.Max(1, (int)Math.Ceiling(summary.ExpenseCount / (decimal)pageSize));
        var page = Math.Clamp(query.Page, 1, totalPages);
        var ordered = expenses.OrderByDescending(expense => expense.Date).ThenByDescending(expense => expense.Id);
        var selected = paginate ? ordered.Skip((page - 1) * pageSize).Take(pageSize) : ordered;
        var rows = await selected.Select(expense => new ExpenseListItemViewModel(
                expense.Id,
                expense.SupplierContractId != null
                    ? "SC-" + expense.SupplierContractId
                    : expense.Request.UniqueColm,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.Name
                    : expense.Request.Supplier.Name,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.Services.Any() ? string.Join(", ", expense.SupplierContract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : expense.SupplierContract.TypeOfService == null
                        ? "Service unspecified"
                        : expense.SupplierContract.TypeOfService.Name
                    : expense.Request.TypeOfService.Name,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.ProjectId
                    : expense.Request.ProjectId ?? 0,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.Project.Name
                    : expense.Request.Project == null ? "Property unavailable" : expense.Request.Project.Name,
                expense.SupplierContractId != null
                    ? !expense.SupplierContract.Project.IsDeleted
                    : expense.Request.Project != null && !expense.Request.Project.IsDeleted,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.UnitId
                    : expense.Request.UnitId,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.Unit == null ? string.Empty : expense.SupplierContract.Unit.Name
                    : expense.Request.Unit == null ? string.Empty : expense.Request.Unit.Name,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.Unit != null && !expense.SupplierContract.Unit.IsDeleted
                    : expense.Request.Unit != null && !expense.Request.Unit.IsDeleted,
                expense.SupplierContractId != null
                    ? ExpenseSourceType.SupplierContract
                    : ExpenseSourceType.Request,
                expense.Date,
                expense.Amount,
                expense.IsDone,
                expense.SupplierContractId != null
                    ? expense.SupplierContract.IsDeleted
                    : expense.Request.IsDeleted,
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal))
                { DueDate = expense.DueDate, BankName = expense.BankName, BankAccountNumber = expense.BankAccountNumber, ChequeNumber = expense.ChequeNumber })
            .ToListAsync(cancellationToken);

        var projects = await context.Projects.AsNoTracking()
            .Where(project => !project.IsDeleted)
            .OrderBy(project => project.Name)
            .Select(project => new ExpenseOptionViewModel(project.Id, project.Name))
            .ToListAsync(cancellationToken);
        var unitsQuery = context.Units.AsNoTracking().Where(unit => !unit.IsDeleted);
        if (query.ProjectId.HasValue)
            unitsQuery = unitsQuery.Where(unit => unit.ProjectId == query.ProjectId.Value);
        var units = await unitsQuery.OrderBy(unit => unit.Name)
            .Select(unit => new ExpenseOptionViewModel(unit.Id, unit.Name))
            .ToListAsync(cancellationToken);
        var suppliers = await context.Suppliers.AsNoTracking()
            .Where(supplier => !supplier.IsDeleted)
            .OrderBy(supplier => supplier.Name)
            .Select(supplier => new ExpenseOptionViewModel(supplier.Id, supplier.Name))
            .ToListAsync(cancellationToken);
        var services = await context.TypeOfServices.AsNoTracking()
            .Where(service => !service.IsDeleted)
            .OrderBy(service => service.Name)
            .Select(service => new ExpenseOptionViewModel(service.Id, service.Name))
            .ToListAsync(cancellationToken);

        return new ExpenseIndexViewModel
        {
            Filters = new ExpenseIndexQuery
            {
                Search = normalizedSearch,
                ProjectId = query.ProjectId,
                UnitId = query.UnitId,
                TenantId = query.TenantId,
                SupplierId = query.SupplierId,
                ServiceId = query.ServiceId,
                Source = query.Source,
                Status = query.Status,
                FromDate = query.FromDate?.Date,
                ToDate = query.ToDate?.Date,
                Page = page,
                PageSize = pageSize
            },
            Summary = summary,
            Expenses = rows,
            Projects = projects,
            Units = units,
            Suppliers = suppliers,
            Services = services,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            HasFilters = !string.IsNullOrWhiteSpace(normalizedSearch)
                         || query.ProjectId.HasValue
                         || query.TenantId.HasValue
                         || query.UnitId.HasValue
                         || query.SupplierId.HasValue
                         || query.ServiceId.HasValue
                         || query.Source != ExpenseSourceFilter.All
                         || query.Status != ExpensePaymentStatusFilter.All
                         || query.FromDate.HasValue
                         || query.ToDate.HasValue
        };
    }

    public async Task<ExpenseDetailsViewModel?> GetDetailsAsync(
        int expenseId,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Expenses.AsNoTracking()
            .Where(expense => expense.Id == expenseId && !expense.IsDeleted)
            .Select(expense => new
            {
                expense.Id,
                expense.Version,
                expense.Amount,
                expense.Date,
                expense.Description,
                expense.Notes, expense.DueDate, expense.BankName, expense.BankAccountNumber, expense.ChequeNumber,
                TenantId = expense.RequestId != null ? expense.Request.TenantId : null,
                TenantName = expense.RequestId != null && expense.Request.Tenant != null ? expense.Request.Tenant.FirstName + " " + expense.Request.Tenant.LastName : "Not recorded",
                CanOpenTenant = expense.RequestId != null && expense.Request.Tenant != null && !expense.Request.Tenant.IsDeleted,
                AssignedSupplierContractId = expense.RequestId != null ? expense.Request.AssignedSupplierContractId : null,
                PaymentDate = context.BankAccountTransactions.Where(p => p.ExpenseId == expense.Id && p.TransactionType == BankAccountTransactionType.ExpensePayment).Select(p => (DateTime?)p.TransactionDate).FirstOrDefault(),
                expense.IsDone,
                HasPaymentPosting = context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                HasReversalPosting = context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal),
                BankAccountName = expense.BankAccounts == null ? string.Empty : expense.BankAccounts.AccountName,
                expense.ReceiptAtt,
                expense.ApprovalAtt,
                IsContract = expense.SupplierContractId != null,
                SourceId = expense.SupplierContractId ?? expense.RequestId!.Value,
                SourceReference = expense.SupplierContractId != null
                    ? "SC-" + expense.SupplierContractId
                    : expense.Request.UniqueColm,
                SourceArchived = expense.SupplierContractId != null
                    ? expense.SupplierContract.IsDeleted
                    : expense.Request.IsDeleted,
                SupplierId = expense.SupplierContractId != null
                    ? expense.SupplierContract.SupplierId
                    : expense.Request.SupplierId,
                SupplierName = expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.Name
                    : expense.Request.Supplier.Name,
                SupplierPhone = expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.PhoneNumber
                    : expense.Request.Supplier.PhoneNumber,
                SupplierPhone2 = expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.PhoneNumber2
                    : expense.Request.Supplier.PhoneNumber2,
                SupplierEmail = expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.Email
                    : expense.Request.Supplier.Email,
                SupplierArchived = expense.SupplierContractId != null
                    ? expense.SupplierContract.Supplier.IsDeleted
                    : expense.Request.Supplier.IsDeleted,
                ServiceName = expense.SupplierContractId != null
                    ? expense.SupplierContract.Services.Any() ? string.Join(", ", expense.SupplierContract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : expense.SupplierContract.TypeOfService == null
                        ? "Service unspecified"
                        : expense.SupplierContract.TypeOfService.Name
                    : expense.Request.TypeOfService.Name,
                ProjectId = expense.SupplierContractId != null
                    ? expense.SupplierContract.ProjectId
                    : expense.Request.ProjectId ?? 0,
                ProjectName = expense.SupplierContractId != null
                    ? expense.SupplierContract.Project.Name
                    : expense.Request.Project == null ? "Property unavailable" : expense.Request.Project.Name,
                ProjectArchived = expense.SupplierContractId != null
                    ? expense.SupplierContract.Project.IsDeleted
                    : expense.Request.Project == null || expense.Request.Project.IsDeleted,
                UnitId = expense.SupplierContractId != null
                    ? expense.SupplierContract.UnitId
                    : expense.Request.UnitId,
                UnitName = expense.SupplierContractId != null
                    ? expense.SupplierContract.Unit == null ? string.Empty : expense.SupplierContract.Unit.Name
                    : expense.Request.Unit == null ? string.Empty : expense.Request.Unit.Name,
                UnitArchived = expense.SupplierContractId != null
                    ? expense.SupplierContract.Unit != null && expense.SupplierContract.Unit.IsDeleted
                    : expense.Request.Unit != null && expense.Request.Unit.IsDeleted,
                ContractStart = expense.SupplierContractId == null
                    ? (DateTime?)null
                    : expense.SupplierContract.StartDate,
                ContractEnd = expense.SupplierContractId == null
                    ? (DateTime?)null
                    : expense.SupplierContract.EndDate,
                AgreementValue = expense.SupplierContractId == null
                    ? (decimal?)null
                    : expense.SupplierContract.Amount,
                RequestDescription = expense.RequestId == null ? string.Empty : expense.Request.Description,
                RequestDate = expense.RequestId == null ? (DateTime?)null : expense.Request.Date
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null) return null;

        return new ExpenseDetailsViewModel
        {
            Id = row.Id,
            Version = row.Version,
            SourceReference = row.SourceReference,
            SourceType = row.IsContract ? ExpenseSourceType.SupplierContract : ExpenseSourceType.Request,
            SourceId = row.SourceId,
            SourceArchived = row.SourceArchived,
            CanOpenSource = row.IsContract || !row.SourceArchived,
            Amount = row.Amount,
            Date = row.Date,
            Description = row.Description, Notes = row.Notes,
            DueDate = row.DueDate, BankName = row.BankName, BankAccountNumber = row.BankAccountNumber, ChequeNumber = row.ChequeNumber,
            TenantId = row.TenantId, TenantName = row.TenantName, CanOpenTenant = row.CanOpenTenant,
            AssignedSupplierContractId = row.AssignedSupplierContractId, PaymentDate = row.PaymentDate,
            IsDone = row.IsDone,
            HasPaymentPosting = row.HasPaymentPosting,
            HasReversalPosting = row.HasReversalPosting,
            BankAccountName = row.BankAccountName,
            SupplierId = row.SupplierId ?? 0,
            SupplierName = row.SupplierName,
            SupplierPhone = row.SupplierPhone,
            SupplierPhone2 = row.SupplierPhone2,
            SupplierEmail = row.SupplierEmail,
            CanOpenSupplier = !row.SupplierArchived,
            ServiceName = row.ServiceName,
            ProjectId = row.ProjectId,
            ProjectName = row.ProjectName,
            CanOpenProject = !row.ProjectArchived,
            UnitId = row.UnitId,
            UnitName = row.UnitName,
            CanOpenUnit = row.UnitId.HasValue && !row.UnitArchived,
            ContractStartDate = row.ContractStart,
            ContractEndDate = row.ContractEnd,
            AgreementValue = row.AgreementValue,
            RequestDescription = row.RequestDescription,
            RequestDate = row.RequestDate,
            HasReceipt = !string.IsNullOrWhiteSpace(row.ReceiptAtt),
            HasApproval = !string.IsNullOrWhiteSpace(row.ApprovalAtt)
        };
    }

    public async Task<ExpenseAttachmentLookup?> GetAttachmentAsync(
        int expenseId,
        ExpenseAttachmentType attachmentType,
        CancellationToken cancellationToken = default)
    {
        var key = await context.Expenses.AsNoTracking()
            .Where(expense => expense.Id == expenseId && !expense.IsDeleted)
            .Select(expense => attachmentType == ExpenseAttachmentType.Receipt
                ? expense.ReceiptAtt
                : expense.ApprovalAtt)
            .SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(key)
            ? null
            : new ExpenseAttachmentLookup(key, $"EXP-{expenseId}", attachmentType);
    }

    public async Task<ExpenseEditPageViewModel?> GetEditPageAsync(
        int expenseId,
        EditExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default)
    {
        var expense = await GetDetailsAsync(expenseId, cancellationToken);
        if (expense is null) return null;

        form ??= new EditExpenseOperationViewModel
        {
            Id = expense.Id,
            Version = expense.Version,
            Amount = expense.Amount,
            Date = expense.Date,
            Description = expense.Description, Notes = expense.Notes,
            DueDate = expense.DueDate, BankName = expense.BankName, BankAccountNumber = expense.BankAccountNumber, ChequeNumber = expense.ChequeNumber
        };
        form.Id = expense.Id;
        return new ExpenseEditPageViewModel { Expense = expense, Form = form };
    }

    public async Task<ExpensePayPageViewModel?> GetPayPageAsync(
        int expenseId,
        ClearExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default)
    {
        var expense = await GetDetailsAsync(expenseId, cancellationToken);
        if (expense is null) return null;

        form ??= new ClearExpenseOperationViewModel
        {
            Id = expense.Id,
            Version = expense.Version
        };
        form.Id = expense.Id;

        var accounts = expense.IsPaid || expense.SourceArchived || expense.ProjectId <= 0
            ? []
            : await GetAllowedAccountsAsync(expense.ProjectId, cancellationToken);
        form.BankAccountId = accounts.SingleOrDefault()?.Id ?? 0;
        return new ExpensePayPageViewModel
        {
            Expense = expense,
            Form = form,
            BankAccounts = accounts
        };
    }

    public async Task<ExpenseReversePaymentPageViewModel?> GetReversePaymentPageAsync(
        int expenseId,
        UnclearExpenseOperationViewModel? form = null,
        CancellationToken cancellationToken = default)
    {
        var expense = await GetDetailsAsync(expenseId, cancellationToken);
        if (expense is null) return null;
        form ??= new UnclearExpenseOperationViewModel
        {
            Id = expense.Id,
            Version = expense.Version
        };
        form.Id = expense.Id;
        return new ExpenseReversePaymentPageViewModel { Expense = expense, Form = form };
    }

    private async Task<IReadOnlyList<ExpenseBankAccountOptionViewModel>> GetAllowedAccountsAsync(
        int projectId,
        CancellationToken cancellationToken)
    {
        var selector = bankAccountSelectionService ?? new BankAccountSelectionService(context);
        var accounts = await selector.GetForProjectAsync(projectId, cancellationToken);
        return accounts.Select(account => new ExpenseBankAccountOptionViewModel(
                account.Id,
                account.DisplayName,
                account.CurrentBalance))
            .ToList();
    }
}
