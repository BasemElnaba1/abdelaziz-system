using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Close")]
    public class CloseContract:BaseModel
    {
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string WaterAndElectriyBillAtt { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string ExpensesBillAtt { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string ContractClosingFormAtt { get; set; }
        [ForeignKey("Contract")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int ContractId { get; set; }
        public Contract Contract { get; set; }
    }
}