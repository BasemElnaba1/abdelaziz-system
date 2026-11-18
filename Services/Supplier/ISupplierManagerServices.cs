using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.Services.Supplier;

public interface ISupplierManagerServices
{
    Task<SupplierIndexViewModel> GetIndexAsync(string? search, int? serviceTypeId, CancellationToken cancellationToken = default);
    Task<SupplierDetailsViewModel?> GetDetailsAsync(int supplierId, CancellationToken cancellationToken = default);
    Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default);
    Task<EditSupplierViewModel?> GetEditAsync(int supplierId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierServiceOptionViewModel>> GetServiceOptionsAsync(CancellationToken cancellationToken = default);
    Task<SupplierOperationResult> CreateAsync(CreateSupplierViewModel model, CancellationToken cancellationToken = default);
    Task<SupplierOperationResult> EditAsync(EditSupplierViewModel model, CancellationToken cancellationToken = default);
    SupplierOperationResult Delete(int supplierId);
}
