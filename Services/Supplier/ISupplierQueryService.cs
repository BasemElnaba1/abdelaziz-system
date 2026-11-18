using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.Services.Supplier;

public interface ISupplierQueryService
{
    Task<SupplierIndexViewModel> GetIndexAsync(
        string? search,
        int? serviceTypeId,
        CancellationToken cancellationToken = default);

    Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        CancellationToken cancellationToken = default);

    Task<SupplierDetailsViewModel?> GetDetailsAsync(
        int supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default);

    Task<EditSupplierViewModel?> GetEditAsync(
        int supplierId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierServiceOptionViewModel>> GetServiceOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<bool> ServiceTypesExistAsync(
        IEnumerable<int> serviceTypeIds,
        CancellationToken cancellationToken = default);
}
