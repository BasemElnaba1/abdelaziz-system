using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Contract
{
    public class EditContractNotesViewModel
    {
        [Required] public int Id { get; set; }
        [DataType(DataType.MultilineText)]
        public string Notes { get; set; }
    }
}