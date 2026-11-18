using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.Services.Supplier;

public sealed class SupplierManagerServices(
    IUnitOfWork unitOfWork,
    ISupplierQueryService queries,
    ILogger<SupplierManagerServices> logger) : ISupplierManagerServices
{
    public Task<SupplierIndexViewModel> GetIndexAsync(string? search, int? serviceTypeId, CancellationToken cancellationToken = default) =>
        queries.GetIndexAsync(search, serviceTypeId, cancellationToken);

    public Task<SupplierDetailsViewModel?> GetDetailsAsync(int supplierId, CancellationToken cancellationToken = default) =>
        queries.GetDetailsAsync(supplierId, cancellationToken);

    public Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default) =>
        queries.GetDetailsAsync(supplierId, fromDate, toDate, cancellationToken);

    public Task<EditSupplierViewModel?> GetEditAsync(int supplierId, CancellationToken cancellationToken = default) =>
        queries.GetEditAsync(supplierId, cancellationToken);

    public Task<IReadOnlyList<SupplierServiceOptionViewModel>> GetServiceOptionsAsync(CancellationToken cancellationToken = default) =>
        queries.GetServiceOptionsAsync(cancellationToken);

    public async Task<SupplierOperationResult> CreateAsync(CreateSupplierViewModel model, CancellationToken cancellationToken = default)
    {
        var serviceIds = NormalizeServiceIds(model.SelectedServiceTypeIds);
        if (!await queries.ServiceTypesExistAsync(serviceIds, cancellationToken))
            return SupplierOperationResult.Failure("Select at least one valid service type.");

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var supplier = unitOfWork.SupplierRepository.Add(new Models.Entities.Supplier
            {
                Name = model.Name.Trim(),
                AccNO = model.AccNO?.Trim() ?? string.Empty,
                PhoneNumber = model.PhoneNumber.Trim(),
                PhoneNumber2 = model.PhoneNumber2?.Trim() ?? string.Empty,
                Email = model.Email?.Trim() ?? string.Empty,
                Address = model.Address?.Trim() ?? string.Empty,
                BankName = model.BankName?.Trim() ?? string.Empty
            });
            unitOfWork.CommitChanges();
            AddServiceLinks(supplier.Id, serviceIds);
            unitOfWork.CommitChanges();
            transaction.Commit();
            return SupplierOperationResult.Success(supplier.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception, "Supplier creation rolled back for {SupplierName}", model.Name);
            throw;
        }
    }

    public async Task<SupplierOperationResult> EditAsync(EditSupplierViewModel model, CancellationToken cancellationToken = default)
    {
        var supplier = unitOfWork.SupplierRepository.Get(model.Id);
        if (supplier is null || supplier.IsDeleted)
            return SupplierOperationResult.Failure("Supplier was not found.");

        var serviceIds = NormalizeServiceIds(model.SelectedServiceTypeIds);
        if (!await queries.ServiceTypesExistAsync(serviceIds, cancellationToken))
            return SupplierOperationResult.Failure("Select at least one valid service type.");

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            supplier.Name = model.Name.Trim();
            supplier.AccNO = model.AccNO?.Trim() ?? string.Empty;
            supplier.PhoneNumber = model.PhoneNumber.Trim();
            supplier.PhoneNumber2 = model.PhoneNumber2?.Trim() ?? string.Empty;
            supplier.Email = model.Email?.Trim() ?? string.Empty;
            supplier.Address = model.Address?.Trim() ?? string.Empty;
            supplier.BankName = model.BankName?.Trim() ?? string.Empty;

            SynchronizeServiceLinks(model.Id, serviceIds);
            unitOfWork.CommitChanges();
            transaction.Commit();
            return SupplierOperationResult.Success(model.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception, "Supplier update rolled back for supplier {SupplierId}", model.Id);
            throw;
        }
    }

    public SupplierOperationResult Delete(int supplierId)
    {
        var supplier = unitOfWork.SupplierRepository.Get(supplierId);
        if (supplier is null || supplier.IsDeleted)
            return SupplierOperationResult.Failure("Supplier was not found or is already deleted.");

        if (unitOfWork.SupplierContractRepository.HasActiveForSupplier(supplierId)
            || unitOfWork.RequestRepository.HasActiveForSupplier(supplierId))
        {
            return SupplierOperationResult.Failure("This supplier has active contracts or requests and cannot be deleted.");
        }

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            foreach (var link in unitOfWork.SupplierServiceRepository.GetServicesForSupplier(supplierId))
                unitOfWork.SupplierServiceRepository.SoftDelete(link.Id);

            if (!unitOfWork.SupplierRepository.SoftDelete(supplierId))
                return SupplierOperationResult.Failure("Supplier could not be deleted.");

            unitOfWork.CommitChanges();
            transaction.Commit();
            return SupplierOperationResult.Success(supplierId);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception, "Supplier deletion rolled back for supplier {SupplierId}", supplierId);
            throw;
        }
    }

    private void AddServiceLinks(int supplierId, IEnumerable<int> serviceTypeIds)
    {
        foreach (var serviceTypeId in serviceTypeIds)
        {
            unitOfWork.SupplierServiceRepository.Add(new SupplierServices
            {
                SupplierId = supplierId,
                TypeOfServiceId = serviceTypeId
            });
        }
    }

    private void SynchronizeServiceLinks(int supplierId, IReadOnlySet<int> selectedServiceTypeIds)
    {
        var linksByService = unitOfWork.SupplierServiceRepository
            .FindIncludingDeleted(link => link.SupplierId == supplierId)
            .GroupBy(link => link.TypeOfServiceId)
            .ToDictionary(group => group.Key, group => group.OrderBy(link => link.Id).ToList());

        foreach (var (serviceTypeId, links) in linksByService)
        {
            if (!selectedServiceTypeIds.Contains(serviceTypeId))
            {
                foreach (var activeLink in links.Where(link => !link.IsDeleted))
                    unitOfWork.SupplierServiceRepository.SoftDelete(activeLink.Id);

                continue;
            }

            var retainedLink = links.FirstOrDefault(link => !link.IsDeleted) ?? links[0];
            if (retainedLink.IsDeleted)
                unitOfWork.SupplierServiceRepository.Restore(retainedLink.Id);

            foreach (var duplicate in links.Where(link => link.Id != retainedLink.Id && !link.IsDeleted))
                unitOfWork.SupplierServiceRepository.SoftDelete(duplicate.Id);
        }

        AddServiceLinks(
            supplierId,
            selectedServiceTypeIds.Where(serviceTypeId => !linksByService.ContainsKey(serviceTypeId)));
    }

    private static HashSet<int> NormalizeServiceIds(IEnumerable<int>? ids) =>
        ids?.Where(id => id > 0).ToHashSet() ?? [];
}
