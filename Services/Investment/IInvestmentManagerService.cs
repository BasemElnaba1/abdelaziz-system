using HossamFullAuth.ViewModels.Investment;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Investment
{
    public interface IInvestmentManagerService
    {
        CreateInvestmentViewModel? BuildCreateViewModel();
        void PrepareCreateViewModel(CreateInvestmentViewModel viewModel);
        InvestmentOperationResult CreateNew(CreateInvestmentViewModel newInvestment, InvestmentInstallmentSubmission submission);
        List<ViewInvestmentViewModel> GetAllInvestments();
        ViewInvestmentViewModel? Get(int id);
        void Edit(EditInvestmentViewModel investment);
        bool Delete(int id);
        ViewInvestmentViewModel? GetIncludeAll(int id);
    }
}
