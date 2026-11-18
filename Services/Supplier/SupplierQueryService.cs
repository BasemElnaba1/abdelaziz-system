using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Supplier;
using HossamFullAuth.ViewModels.UI;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Supplier;

public sealed class SupplierQueryService(AppDbContext context, HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : ISupplierQueryService
{
    public async Task<SupplierIndexViewModel> GetIndexAsync(
        string? search,
        int? serviceTypeId,
        CancellationToken cancellationToken = default)
    {
        var normalizedSearch = search?.Trim();
        var query = context.Suppliers.AsNoTracking().Where(supplier => !supplier.IsDeleted);

        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            var pattern = $"%{normalizedSearch}%";
            query = query.Where(supplier =>
                EF.Functions.Like(supplier.Name, pattern)
                || EF.Functions.Like(supplier.PhoneNumber, pattern)
                || EF.Functions.Like(supplier.PhoneNumber2, pattern)
                || EF.Functions.Like(supplier.Email, pattern));
        }

        if (serviceTypeId.HasValue)
        {
            query = query.Where(supplier => supplier.SupplierServices.Any(link =>
                !link.IsDeleted
                && link.TypeOfServiceId == serviceTypeId.Value
                && !link.TypeOfService.IsDeleted));
        }

        if (pagination != null) query = await pagination.ApplyAsync(query.OrderBy(s => s.Name).ThenBy(s => s.Id), cancellationToken);
        var rows = await query
            .OrderBy(supplier => supplier.Name).ThenBy(supplier => supplier.Id)
            .Select(supplier => new SupplierIndexProjection(
                supplier.Id,
                supplier.Name,
                supplier.PhoneNumber,
                supplier.PhoneNumber2,
                supplier.Email,
                context.SupplierContracts.Count(contract =>
                    contract.SupplierId == supplier.Id),
                context.Expenses
                    .Where(expense => !expense.IsDeleted
                        && ((expense.SupplierContractId != null
                             && expense.SupplierContract.SupplierId == supplier.Id)
                            || (expense.RequestId != null
                                && expense.Request.SupplierId == supplier.Id)))
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m,
                context.Expenses
                    .Where(expense => !expense.IsDeleted
                        && context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                        && !context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                        && ((expense.SupplierContractId != null
                             && expense.SupplierContract.SupplierId == supplier.Id)
                            || (expense.RequestId != null
                                && expense.Request.SupplierId == supplier.Id)))
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m,
                context.Expenses
                    .Where(expense => !expense.IsDeleted
                        && !expense.IsDone
                        && !context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                                || posting.TransactionType == BankAccountTransactionType.ExpenseReversal))
                        && ((expense.SupplierContractId != null
                             && expense.SupplierContract.SupplierId == supplier.Id)
                            || (expense.RequestId != null
                                && expense.Request.SupplierId == supplier.Id)))
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m))
            .ToListAsync(cancellationToken);

        var supplierIds = rows.Select(row => row.Id).ToArray();
        var serviceLinks = supplierIds.Length == 0
            ? []
            : await context.SupplierServices.AsNoTracking()
                .Where(link => !link.IsDeleted
                    && supplierIds.Contains(link.SupplierId)
                    && !link.TypeOfService.IsDeleted)
                .OrderBy(link => link.TypeOfService.Name)
                .Select(link => new { link.SupplierId, link.TypeOfService.Name })
                .ToListAsync(cancellationToken);
        var servicesBySupplier = serviceLinks
            .GroupBy(link => link.SupplierId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group
                .Select(link => link.Name).Distinct().ToList());

        return new SupplierIndexViewModel
        {
            Search = normalizedSearch ?? string.Empty,
            ServiceTypeId = serviceTypeId,
            ServiceOptions = await GetServiceOptionsAsync(cancellationToken),
            Suppliers = rows.Select(row => new SupplierIndexRowViewModel(
                row.Id,
                row.Name,
                row.PhoneNumber,
                row.PhoneNumber2,
                row.Email,
                servicesBySupplier.GetValueOrDefault(row.Id, []),
                row.TotalContracts,
                row.TotalExpenses,
                row.TotalPaid,
                row.Outstanding,
                true)).ToList()
        };
    }

    public async Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        CancellationToken cancellationToken = default) =>
        await GetDetailsAsync(supplierId, null, null, cancellationToken);

    public async Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default)
    {
        var supplier = await context.Suppliers.AsNoTracking()
            .Where(item => item.Id == supplierId && !item.IsDeleted)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.AccNO,
                item.PhoneNumber,
                item.PhoneNumber2,
                item.Email,
                item.Address,
                item.BankName,
                item.CreateDate
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (supplier is null) return null;

        var services = await context.SupplierServices.AsNoTracking()
            .Where(link => link.SupplierId == supplierId
                && !link.IsDeleted
                && !link.TypeOfService.IsDeleted)
            .OrderBy(link => link.TypeOfService.Name)
            .Select(link => link.TypeOfService.Name)
            .Distinct()
            .ToListAsync(cancellationToken);

        var contracts = await context.SupplierContracts.AsNoTracking()
            .Where(contract => contract.SupplierId == supplierId)
            .OrderByDescending(contract => contract.StartDate)
            .Select(contract => new SupplierContractSummaryViewModel(
                contract.Id,
                contract.ProjectId,
                contract.TypeOfServiceId,
                contract.Services.Any() ? string.Join(", ", contract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : contract.TypeOfService == null
                    ? "Legacy service unspecified"
                    : contract.TypeOfService.Name,
                contract.UnitId,
                contract.Unit == null ? string.Empty : contract.Unit.Name,
                contract.StartDate,
                contract.EndDate,
                contract.Amount,
                contract.Expensess.Count(expense => !expense.IsDeleted),
                contract.Expensess.Where(expense => !expense.IsDeleted)
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m,
                contract.Expensess.Where(expense => !expense.IsDeleted
                        && context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                        && !context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && posting.TransactionType == BankAccountTransactionType.ExpenseReversal))
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m,
                contract.Expensess.Where(expense => !expense.IsDeleted
                        && !expense.IsDone
                        && !context.BankAccountTransactions.Any(posting =>
                            posting.ExpenseId == expense.Id
                            && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                                || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
                    .Sum(expense => (decimal?)expense.Amount) ?? 0m,
                contract.IsClosed,
                contract.Project.Name,
                contract.IsDeleted))
            .ToListAsync(cancellationToken);

        var hasExpenseFilter = fromDate.HasValue
            && toDate.HasValue
            && fromDate.Value.Date <= toDate.Value.Date;
        var expenseQuery = context.Expenses.AsNoTracking()
            .Where(expense => !expense.IsDeleted
                && ((expense.SupplierContractId != null
                     && expense.SupplierContract.SupplierId == supplierId)
                    || (expense.RequestId != null
                        && expense.Request.SupplierId == supplierId)));
        if (hasExpenseFilter)
        {
            var fromInclusive = fromDate!.Value.Date;
            var toExclusive = toDate!.Value.Date == DateTime.MaxValue.Date
                ? DateTime.MaxValue
                : toDate.Value.Date.AddDays(1);
            expenseQuery = expenseQuery.Where(expense =>
                expense.Date >= fromInclusive && expense.Date < toExclusive);
        }

        var expenses = await expenseQuery
            .OrderByDescending(expense => expense.Date)
            .Select(expense => new SupplierExpenseSummaryViewModel(
                expense.Id,
                expense.Date,
                expense.RequestId != null
                    ? (expense.Request.Project != null ? expense.Request.Project.Name : string.Empty)
                    : expense.SupplierContract.Project.Name,
                expense.RequestId != null && expense.Request.Unit != null
                    ? expense.Request.Unit.Name
                    : expense.SupplierContractId != null && expense.SupplierContract.Unit != null
                        ? expense.SupplierContract.Unit.Name
                        : string.Empty,
                expense.RequestId != null
                    ? expense.Request.TypeOfService.Name
                    : expense.SupplierContract.Services.Any() ? string.Join(", ", expense.SupplierContract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : expense.SupplierContract.TypeOfService == null
                        ? "Legacy service unspecified"
                        : expense.SupplierContract.TypeOfService.Name,
                expense.Description,
                expense.Amount,
                expense.IsDone,
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal),
                expense.RequestId,
                expense.RequestId == null ? string.Empty : expense.Request.UniqueColm,
                expense.SupplierContractId))
            .ToListAsync(cancellationToken);

        var requests = await context.Requests.AsNoTracking()
            .Where(request => request.SupplierId == supplierId && !request.IsDeleted)
            .OrderByDescending(request => request.Date)
            .Select(request => new SupplierRequestProjection(
                request.Id,
                request.Date,
                request.ProjectId,
                request.Project != null ? request.Project.Name : string.Empty,
                request.UnitId,
                request.Unit != null ? request.Unit.Name : string.Empty,
                request.TypeOfService.Name,
                request.Description,
                request.State, request.PendingVerificationAt))
            .ToListAsync(cancellationToken);

        var workedLocations = contracts
            .Select(contract => new SupplierWorkedLocationViewModel(
                contract.ProjectId,
                contract.ProjectName,
                contract.UnitId,
                contract.UnitName,
                "Contract"))
            .Concat(requests
                .Where(request => request.ProjectId.HasValue)
                .Select(request => new SupplierWorkedLocationViewModel(
                    request.ProjectId!.Value,
                    request.ProjectName,
                    request.UnitId,
                    request.UnitName,
                    "Request")))
            .GroupBy(location => new { location.ProjectId, location.UnitId })
            .Select(group => group.First())
            .OrderBy(location => location.ProjectName)
            .ThenBy(location => location.UnitName)
            .ToList();

        var activity = new List<SupplierActivityViewModel>
        {
            new(supplier.CreateDate, "Supplier recorded", "Supplier profile was created.", "Recorded")
        };
        activity.AddRange(contracts.Select(contract => new SupplierActivityViewModel(
            contract.StartDate,
            "Contract started",
            $"{contract.ProjectName} · contract #{contract.Id}",
            contract.IsArchived ? "Archived" : contract.IsClosed ? "Closed" : "Active")));
        activity.AddRange(requests.Select(request => new SupplierActivityViewModel(
            request.Date,
            "Service request",
            $"{request.ServiceName} · {request.ProjectName}{FormatUnit(request.UnitName)}",
            HossamFullAuth.Services.Request.RequestLifecycle.Present(request.State, request.PendingVerificationAt).Label)));
        activity.AddRange(expenses.Select(expense => new SupplierActivityViewModel(
            expense.Date,
            "Expense recorded",
            $"{expense.ProjectName}{FormatUnit(expense.UnitName)} · {FinancialUiPresentation.Aed(expense.Amount)}",
            expense.StatusLabel)));

        var totalExpenses = expenses.Sum(expense => expense.Amount);
        var totalPaid = expenses.Where(expense => expense.IsPaid).Sum(expense => expense.Amount);
        var outstanding = expenses.Where(expense => expense.IsPending).Sum(expense => expense.Amount);
        var propertiesWorkedOn = workedLocations
            .Select(location => location.ProjectId)
            .Distinct()
            .Count();
        var unitsWorkedOn = workedLocations
            .Where(location => location.UnitId.HasValue)
            .Select(location => location.UnitId!.Value)
            .Distinct()
            .Count();
        return new SupplierDetailsViewModel
        {
            Id = supplier.Id,
            Name = supplier.Name,
            AccNO = supplier.AccNO,
            PhoneNumber = supplier.PhoneNumber,
            PhoneNumber2 = supplier.PhoneNumber2,
            Email = supplier.Email,
            Address = supplier.Address,
            BankName = supplier.BankName,
            IsActive = true,
            FromDate = fromDate,
            ToDate = toDate,
            IsExpenseFilterApplied = hasExpenseFilter,
            Services = services,
            TotalContracts = contracts.Count,
            TotalAgreementValue = contracts.Sum(contract => contract.Amount),
            TotalExpenses = totalExpenses,
            TotalPaid = totalPaid,
            OutstandingAmount = outstanding,
            PropertiesWorkedOn = propertiesWorkedOn,
            UnitsWorkedOn = unitsWorkedOn,
            Contracts = contracts,
            Expenses = expenses,
            WorkedLocations = workedLocations,
            Activity = activity.OrderByDescending(item => item.Date).ToList()
        };
    }

    public async Task<EditSupplierViewModel?> GetEditAsync(
        int supplierId,
        CancellationToken cancellationToken = default)
    {
        var model = await context.Suppliers.AsNoTracking()
            .Where(supplier => supplier.Id == supplierId && !supplier.IsDeleted)
            .Select(supplier => new EditSupplierViewModel
            {
                Id = supplier.Id,
                Name = supplier.Name,
                AccNO = supplier.AccNO,
                PhoneNumber = supplier.PhoneNumber,
                PhoneNumber2 = supplier.PhoneNumber2,
                Email = supplier.Email,
                Address = supplier.Address,
                BankName = supplier.BankName
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (model is null) return null;

        model.SelectedServiceTypeIds = await context.SupplierServices.AsNoTracking()
            .Where(link => link.SupplierId == supplierId && !link.IsDeleted)
            .Select(link => link.TypeOfServiceId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        model.ServiceOptions = await GetServiceOptionsAsync(cancellationToken);
        return model;
    }

    public async Task<IReadOnlyList<SupplierServiceOptionViewModel>> GetServiceOptionsAsync(
        CancellationToken cancellationToken = default) =>
        await context.TypeOfServices.AsNoTracking()
            .Where(service => !service.IsDeleted)
            .OrderBy(service => service.Name)
            .Select(service => new SupplierServiceOptionViewModel(service.Id, service.Name))
            .ToListAsync(cancellationToken);

    public async Task<bool> ServiceTypesExistAsync(
        IEnumerable<int> serviceTypeIds,
        CancellationToken cancellationToken = default)
    {
        var ids = serviceTypeIds.Distinct().ToArray();
        if (ids.Length == 0) return false;
        return await context.TypeOfServices.AsNoTracking()
            .CountAsync(service => !service.IsDeleted && ids.Contains(service.Id), cancellationToken)
            == ids.Length;
    }

    private static string FormatUnit(string unitName) =>
        string.IsNullOrWhiteSpace(unitName) ? string.Empty : $" · Unit {unitName}";

    private sealed record SupplierIndexProjection(
        int Id,
        string Name,
        string PhoneNumber,
        string PhoneNumber2,
        string Email,
        int TotalContracts,
        decimal TotalExpenses,
        decimal TotalPaid,
        decimal Outstanding);

    private sealed record SupplierRequestProjection(
        int Id,
        DateTime Date,
        int? ProjectId,
        string ProjectName,
        int? UnitId,
        string UnitName,
        string ServiceName,
        string Description,
        StateOfRequest State, DateTime? PendingVerificationAt);
}
