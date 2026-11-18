using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.SupplierContract;

public sealed class SupplierContractQueryService(AppDbContext context, HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : ISupplierContractQueryService
{
    public async Task<SupplierContractIndexViewModel> GetIndexAsync(int? supplierId, CancellationToken cancellationToken = default, bool paginate = true)
    {
        var query = context.SupplierContracts.AsNoTracking();
        if (supplierId.HasValue)
            query = query.Where(contract => contract.SupplierId == supplierId.Value);

        var search = pagination?.Value("q").ToLowerInvariant() ?? "";
        if (search != "") query = query.Where(c =>
            ("sc-" + c.Id.ToString() + " " + c.Supplier.Name + " " + c.Project.Name + " " + (c.Unit == null ? "" : c.Unit.Name)).ToLower().Contains(search)
            || c.Services.Any(service => service.TypeOfService.Name.ToLower().Contains(search))
            || (c.TypeOfService != null && c.TypeOfService.Name.ToLower().Contains(search)));
        var location = pagination?.Value("location").ToLowerInvariant() ?? "";
        if (location != "") query = query.Where(c => (c.Project.Name + " " + (c.Unit == null ? "" : c.Unit.Name)).ToLower().Contains(location));
        var serviceName = pagination?.Value("service").ToLowerInvariant() ?? "";
        if (serviceName != "") query = query.Where(c => c.Services.Any(service => service.TypeOfService.Name.ToLower().Contains(serviceName))
            || (c.TypeOfService != null && c.TypeOfService.Name.ToLower().Contains(serviceName)));
        switch (pagination?.Value("status"))
        {
            case "active": query = query.Where(c => !c.IsDeleted && !c.IsClosed); break;
            case "closed": query = query.Where(c => !c.IsDeleted && c.IsClosed); break;
            case "archived": query = query.Where(c => c.IsDeleted); break;
        }
        if (pagination?.Value("scope") == "unit") query = query.Where(c => c.UnitId != null);
        if (pagination?.Value("scope") == "property") query = query.Where(c => c.UnitId == null);
        if (pagination?.Date("endFrom") is DateTime endFrom) query = query.Where(c => c.EndDate >= endFrom);
        if (pagination?.Date("endTo") is DateTime endTo) query = query.Where(c => c.EndDate.Date <= endTo);
        if (pagination?.Amount("min") is decimal min) query = query.Where(c => c.Amount >= min);
        if (pagination?.Amount("max") is decimal max) query = query.Where(c => c.Amount <= max);
        if (paginate && pagination != null) query = await pagination.ApplyAsync(query.OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id), cancellationToken);
        return new SupplierContractIndexViewModel
        {
            SupplierId = supplierId,
            SupplierOptions = await GetSuppliersAsync(cancellationToken),
            Contracts = await query.OrderByDescending(contract => contract.StartDate)
                .ThenByDescending(contract => contract.Id)
                .Select(contract => new SupplierContractIndexRowViewModel(
                    contract.Id,
                    contract.Supplier.Name,
                    contract.Services.Any() ? string.Join(", ", contract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : contract.TypeOfService == null ? "Legacy service unspecified" : contract.TypeOfService.Name,
                    contract.Project.Name,
                    contract.Unit == null ? string.Empty : contract.Unit.Name,
                    contract.StartDate,
                    contract.EndDate,
                    contract.Amount,
                    contract.Expensess.Where(expense => !expense.IsDeleted).Sum(expense => (decimal?)expense.Amount) ?? 0m,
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
                    contract.IsDeleted))
                .ToListAsync(cancellationToken)
        };
    }

    public async Task<CreateSupplierContractPageViewModel> GetCreateAsync(int? supplierId, CancellationToken cancellationToken = default)
    {
        var validSupplierId = supplierId.HasValue && await context.Suppliers.AsNoTracking()
            .AnyAsync(supplier => supplier.Id == supplierId.Value && !supplier.IsDeleted, cancellationToken)
                ? supplierId.Value
                : 0;
        var model = new CreateSupplierContractPageViewModel
        {
            SupplierId = validSupplierId,
            SupplierIsPreselected = validSupplierId > 0
        };
        await PopulateOptionsAsync(model, cancellationToken);
        return model;
    }

    public async Task<EditSupplierContractPageViewModel?> GetEditAsync(int contractId, CancellationToken cancellationToken = default)
    {
        var model = await context.SupplierContracts.AsNoTracking()
            .Where(contract => contract.Id == contractId && !contract.IsDeleted)
            .Select(contract => new EditSupplierContractPageViewModel
            {
                Id = contract.Id,
                SupplierId = contract.SupplierId,
                TypeOfServiceId = contract.TypeOfServiceId,
                TypeOfServiceIds = contract.Services.Select(link => link.TypeOfServiceId).ToList(),
                ProjectId = contract.ProjectId,
                UnitId = contract.UnitId,
                IsUnitSpecific = contract.UnitId.HasValue,
                CoverageType = contract.CoverageType,
                StartDate = contract.StartDate,
                EndDate = contract.EndDate,
                Amount = contract.Amount,
                NumberOfPayments = contract.NOOfPayment,
                ExistingAttachmentKey = contract.CopyAtt,
                IsClosed = contract.IsClosed
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (model is null) return null;
        if (model.TypeOfServiceIds.Count == 0 && model.TypeOfServiceId.HasValue)
            model.TypeOfServiceIds.Add(model.TypeOfServiceId.Value);
        await PopulateOptionsAsync(model, cancellationToken);
        return model;
    }

    public async Task<SupplierContractDetailsViewModel?> GetDetailsAsync(int contractId, CancellationToken cancellationToken = default)
    {
        var contract = await context.SupplierContracts.AsNoTracking()
            .Where(item => item.Id == contractId)
            .Select(item => new
            {
                item.Id,
                item.SupplierId,
                SupplierName = item.Supplier.Name,
                ServiceName = item.Services.Any() ? string.Join(", ", item.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : item.TypeOfService == null ? "Legacy service unspecified" : item.TypeOfService.Name,
                item.ProjectId,
                ProjectName = item.Project.Name,
                item.UnitId,
                UnitName = item.Unit == null ? string.Empty : item.Unit.Name,
                item.StartDate,
                item.EndDate,
                ContractAmount = item.Amount,
                NumberOfPayments = item.NOOfPayment,
                item.IsClosed,
                item.IsDeleted,
                AttachmentKey = item.CopyAtt
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (contract is null) return null;

        var expenses = await context.Expenses.AsNoTracking()
            .Where(expense => !expense.IsDeleted && expense.SupplierContractId == contractId)
            .OrderBy(expense => expense.Date).ThenBy(expense => expense.Id)
            .Select(expense => new SupplierContractExpenseRowViewModel(
                expense.Id,
                expense.Date,
                expense.Description,
                expense.Amount,
                expense.IsDone,
                expense.BankAccounts == null ? string.Empty : expense.BankAccounts.AccountName,
                expense.ReceiptAtt != string.Empty,
                expense.ApprovalAtt != string.Empty,
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                context.BankAccountTransactions.Any(posting =>
                    posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
            .ToListAsync(cancellationToken);
        var total = expenses.Sum(expense => expense.Amount);
        var paid = expenses.Where(expense => expense.Status == ExpenseReportingStatus.Paid)
            .Sum(expense => expense.Amount);
        var pending = expenses.Where(expense => expense.Status == ExpenseReportingStatus.Pending)
            .Sum(expense => expense.Amount);

        return new SupplierContractDetailsViewModel
        {
            Id = contract.Id,
            SupplierId = contract.SupplierId,
            SupplierName = contract.SupplierName,
            ServiceName = contract.ServiceName,
            ProjectId = contract.ProjectId,
            ProjectName = contract.ProjectName,
            UnitId = contract.UnitId,
            UnitName = contract.UnitName,
            StartDate = contract.StartDate,
            EndDate = contract.EndDate,
            ContractAmount = contract.ContractAmount,
            NumberOfPayments = contract.NumberOfPayments,
            IsClosed = contract.IsClosed,
            IsArchived = contract.IsDeleted,
            AttachmentKey = contract.AttachmentKey,
            TotalExpenses = total,
            TotalPaid = paid,
            Outstanding = pending,
            Expenses = expenses
        };
    }

    public async Task PopulateOptionsAsync(SupplierContractFormViewModel model, CancellationToken cancellationToken = default)
    {
        model.HasLegacyUnspecifiedService = model.Id > 0 && await context.SupplierContracts.AsNoTracking()
            .AnyAsync(contract => contract.Id == model.Id && contract.TypeOfServiceId == null && !contract.Services.Any(), cancellationToken);
        model.SupplierOptions = await GetSuppliersAsync(cancellationToken);
        model.ProjectOptions = await context.Projects.AsNoTracking()
            .Where(project => !project.IsDeleted)
            .OrderBy(project => project.Name)
            .Select(project => new SupplierContractOptionViewModel(project.Id, project.Name))
            .ToListAsync(cancellationToken);
        model.ServiceOptions = model.SupplierId > 0
            ? await GetSupplierServicesAsync(model.SupplierId, cancellationToken)
            : [];
        model.UnitOptions = model.ProjectId > 0
            ? await GetProjectUnitsAsync(model.ProjectId, cancellationToken)
            : [];
    }

    public async Task<IReadOnlyList<SupplierContractOptionViewModel>> GetSupplierServicesAsync(int supplierId, CancellationToken cancellationToken = default) =>
        await context.SupplierServices.AsNoTracking()
            .Where(link => !link.IsDeleted
                && link.SupplierId == supplierId
                && !link.Supplier.IsDeleted
                && !link.TypeOfService.IsDeleted)
            .OrderBy(link => link.TypeOfService.Name)
            .Select(link => new SupplierContractOptionViewModel(link.TypeOfServiceId, link.TypeOfService.Name))
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SupplierContractOptionViewModel>> GetProjectUnitsAsync(int projectId, CancellationToken cancellationToken = default) =>
        await context.Units.AsNoTracking()
            .Where(unit => !unit.IsDeleted && unit.ProjectId == projectId && !unit.Project.IsDeleted)
            .OrderBy(unit => unit.Name)
            .Select(unit => new SupplierContractOptionViewModel(unit.Id, unit.Name))
            .ToListAsync(cancellationToken);

    public Task<bool> SupplierOffersServiceAsync(int supplierId, int serviceId, CancellationToken cancellationToken = default) =>
        context.SupplierServices.AsNoTracking().AnyAsync(link =>
            !link.IsDeleted
            && link.SupplierId == supplierId
            && link.TypeOfServiceId == serviceId
            && !link.Supplier.IsDeleted
            && !link.TypeOfService.IsDeleted, cancellationToken);

    public Task<bool> ProjectExistsAsync(int projectId, CancellationToken cancellationToken = default) =>
        context.Projects.AsNoTracking().AnyAsync(project => project.Id == projectId && !project.IsDeleted, cancellationToken);

    public Task<bool> UnitBelongsToProjectAsync(int unitId, int projectId, CancellationToken cancellationToken = default) =>
        context.Units.AsNoTracking().AnyAsync(unit =>
            unit.Id == unitId && !unit.IsDeleted && unit.ProjectId == projectId && !unit.Project.IsDeleted,
            cancellationToken);

    public Task<string?> GetAttachmentKeyAsync(int contractId, CancellationToken cancellationToken = default) =>
        context.SupplierContracts.AsNoTracking()
            .Where(contract => contract.Id == contractId)
            .Select(contract => contract.CopyAtt)
            .SingleOrDefaultAsync(cancellationToken);

    private Task<List<SupplierContractOptionViewModel>> GetSuppliersAsync(CancellationToken cancellationToken) =>
        context.Suppliers.AsNoTracking()
            .Where(supplier => !supplier.IsDeleted)
            .OrderBy(supplier => supplier.Name)
            .Select(supplier => new SupplierContractOptionViewModel(supplier.Id, supplier.Name))
            .ToListAsync(cancellationToken);
}
