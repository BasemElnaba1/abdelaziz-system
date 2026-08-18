using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Project;

public sealed record ProjectIndexViewModel(
    IReadOnlyList<ViewProjectViewModel> Projects,
    IReadOnlyList<Emirate> Locations);
