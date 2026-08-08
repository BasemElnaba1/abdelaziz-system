using HossamFullAuth.ViewModels.Investment;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Investment
{
    public interface IInvestmentManagerService
    {
        bool CreateNew(CreateInvestmentViewModel newDairy);
        List<ViewInvestmentViewModel> GetAllInvestments();
        ViewInvestmentViewModel Get(int id);
        void Edit(EditInvestmentViewModel investment);
        bool Delete(int id);
        ViewInvestmentViewModel GetIncludeAll(int id);
    }
}
