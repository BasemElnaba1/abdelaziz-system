using HossamFullAuth.ViewModels.Cheque;

namespace HossamFullAuth.Services.Cheques;

public interface IChequeManagerService
{
    IReadOnlyList<ViewChequeViewModel> GetAll();
    ChequeIndexViewModel GetIndexPage(DateTime asOf);
    ViewChequeViewModel? Get(int id);
    int? Create(CreateChequeViewModel viewModel);
    bool Edit(ViewChequeViewModel viewModel);
}
