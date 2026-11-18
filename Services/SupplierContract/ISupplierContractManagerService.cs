using HossamFullAuth.ViewModels.SupplierContractViewModel;

namespace HossamFullAuth.Services.SupplierContract;

public interface ISupplierContractManagerService
{
    Task<SupplierContractIndexViewModel> GetIndexAsync(int? supplierId, CancellationToken cancellationToken = default);
    Task<CreateSupplierContractPageViewModel> GetCreateAsync(int? supplierId, CancellationToken cancellationToken = default);
    Task<EditSupplierContractPageViewModel?> GetEditAsync(int contractId, CancellationToken cancellationToken = default);
    Task<SupplierContractDetailsViewModel?> GetDetailsAsync(int contractId, CancellationToken cancellationToken = default);
    Task PopulateOptionsAsync(SupplierContractFormViewModel model, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierContractOptionViewModel>> GetSupplierServicesAsync(int supplierId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierContractOptionViewModel>> GetProjectUnitsAsync(int projectId, CancellationToken cancellationToken = default);
    Task<SupplierContractOperationResult> CreateAsync(CreateSupplierContractPageViewModel model, CancellationToken cancellationToken = default);
    Task<SupplierContractOperationResult> EditAsync(EditSupplierContractPageViewModel model, CancellationToken cancellationToken = default);
    SupplierContractOperationResult Close(int contractId);
    SupplierContractOperationResult Delete(int contractId);
    Task<string?> GetAttachmentKeyAsync(int contractId, CancellationToken cancellationToken = default);
    List<ViewSupplierContractViewModel> GetSupplierContractToClose(DateTime now, DateTime addMonths);
}
