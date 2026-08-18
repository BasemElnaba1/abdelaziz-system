using HossamFullAuth.ViewModels.Project;

namespace HossamFullAuth.ViewModels.Unit;

public sealed record UnitIndexViewModel(
    ViewProjectViewModel? Property,
    IReadOnlyList<ViewUnitViewModel> Units,
    int RemainingCapacity,
    IReadOnlyList<string> Floors,
    IReadOnlyList<ViewProjectViewModel> Properties,
    UnitSummaryViewModel Summary);

public sealed record UnitSummaryViewModel(
    int Total,
    int Occupied,
    int Vacant,
    int Floors);
