using HossamFullAuth.ViewModels.Installment;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Installment
{
    public interface IInstallmentManagerService
    {
        bool CreateNew(CreateInstallmentViewModel newDairy);
        List<ViewInstallmentViewModel> GetAllInstallments();
        ViewInstallmentViewModel? Get(int id);
        bool Edit(ViewInstallmentViewModel installment, string mapPath);
        bool Delete(int id);
        IEnumerable<CustomizeInstallmentViewModel> GetAllInstallmentsToJson();
        ViewInstallmentViewModel? GetIncludeAll(int id);
        ViewInstallmentViewModel? GetForEdit(int id);
        ViewInstallmentViewModel? GetForPayment(int id);
        bool Pay(ViewInstallmentViewModel installment, string mapPath);
        bool Check(int installmentId, int installmentBankAccountsId);
    }
}
