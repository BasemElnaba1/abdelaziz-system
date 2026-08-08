using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.ViewModels.Payment
{
    public class EditPaymentNotesViewModel : EditContractNotesViewModel
    {
        public int PaymentId { get; set; }
    }
}