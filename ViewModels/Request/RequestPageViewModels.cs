using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Supplier;

namespace HossamFullAuth.ViewModels.Request;

public sealed record RequestLookupOptions(
    IReadOnlyList<ViewProjectViewModel> Projects,
    IReadOnlyList<ViewSupplierViewModel> Suppliers);

public sealed record RequestReportResult(
    IReadOnlyList<ViewRequestReportViewModel> Items,
    decimal Total);
