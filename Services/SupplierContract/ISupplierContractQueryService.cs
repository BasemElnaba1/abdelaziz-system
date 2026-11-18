using HossamFullAuth.ViewModels.SupplierContractViewModel;

namespace HossamFullAuth.Services.SupplierContract;

public interface ISupplierContractQueryService
{
    Task<SupplierContractIndexViewModel> GetIndexAsync(int? supplierId, CancellationToken cancellationToken = default, bool paginate = true);
    Task<CreateSupplierContractPageViewModel> GetCreateAsync(int? supplierId, CancellationToken cancellationToken = default);
    Task<EditSupplierContractPageViewModel?> GetEditAsync(int contractId, CancellationToken cancellationToken = default);
    Task<SupplierContractDetailsViewModel?> GetDetailsAsync(int contractId, CancellationToken cancellationToken = default);
    Task PopulateOptionsAsync(SupplierContractFormViewModel model, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierContractOptionViewModel>> GetSupplierServicesAsync(int supplierId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierContractOptionViewModel>> GetProjectUnitsAsync(int projectId, CancellationToken cancellationToken = default);
    Task<bool> SupplierOffersServiceAsync(int supplierId, int serviceId, CancellationToken cancellationToken = default);
    Task<bool> ProjectExistsAsync(int projectId, CancellationToken cancellationToken = default);
    Task<bool> UnitBelongsToProjectAsync(int unitId, int projectId, CancellationToken cancellationToken = default);
    Task<string?> GetAttachmentKeyAsync(int contractId, CancellationToken cancellationToken = default);
}
