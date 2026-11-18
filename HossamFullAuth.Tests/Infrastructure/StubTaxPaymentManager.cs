using HossamFullAuth.Models.Entities;
using HossamFullAuth.Services.TaxPayment;
using HossamFullAuth.ViewModels.TaxPayment;

namespace HossamFullAuth.Tests.Infrastructure;

public sealed class StubTaxPaymentManager(bool throwOnGenerate = false) : ITaxPaymentManagerService
{
    public int GenerateCalls { get; private set; }

    public void Generate(
        ICollection<Payment> resultContractPayments,
        int ownerId,
        DateTime startDate,
        DateTime endDate)
    {
        GenerateCalls++;
        if (throwOnGenerate)
        {
            throw new TestPersistenceException("Forced tax-generation failure.");
        }
    }

    public bool CreateNew(CreateTaxPaymentViewModel newTax) => throw new NotSupportedException();
    public List<ViewTaxPaymentViewModel> GetAllTaxPayments() => throw new NotSupportedException();
    public ViewTaxPaymentViewModel? Get(int id) => throw new NotSupportedException();
    public ViewTaxPaymentViewModel? GetPayable(int id) => throw new NotSupportedException();
    public void Edit(EditTaxPaymentViewModel taxPayment) => throw new NotSupportedException();
    public bool Delete(int id) => throw new NotSupportedException();
    public IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsNotPay() => throw new NotSupportedException();
    public void PayTax(int id) => throw new NotSupportedException();
    public IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsByOwner(int id) => throw new NotSupportedException();
    public bool AddAttachment(EditTaxPaymentViewModel viewModel, string path) => throw new NotSupportedException();
    public bool Pay(EditTaxPaymentViewModel model, string mapPath) => throw new NotSupportedException();
    public bool EditDate(EditTaxPaymentViewModel model) => throw new NotSupportedException();
}
