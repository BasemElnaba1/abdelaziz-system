using System;
using HossamFullAuth.ViewModels.TaxPayment;
using System.Collections.Generic;

namespace HossamFullAuth.Services.TaxPayment
{
    public interface ITaxPaymentManagerService
    {
        bool CreateNew(CreateTaxPaymentViewModel newTax);
        List<ViewTaxPaymentViewModel> GetAllTaxPayments();
        ViewTaxPaymentViewModel? Get(int id);
        ViewTaxPaymentViewModel? GetPayable(int id);
        void Edit(EditTaxPaymentViewModel taxPayment);
        bool Delete(int id);
        void Generate(ICollection<Models.Entities.Payment> resultContractPayments, int ownerId, DateTime startDate, DateTime endDate);

        IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsNotPay();
        void PayTax(int id);
        IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsByOwner(int id);
        bool AddAttachment(EditTaxPaymentViewModel viewModel,string path);
        bool Pay(EditTaxPaymentViewModel model, string mapPath);
        bool EditDate(EditTaxPaymentViewModel model);
    }
}
