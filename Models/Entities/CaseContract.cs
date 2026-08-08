using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace HossamFullAuth.Models.Entities
{
    [Table("Case")]
    public class CaseContract:BaseModel
    {
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string ContractCasingFormAtt { get; set; }
        [ForeignKey("Contract")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int ContractId { get; set; }
        public Contract Contract { get; set; }
    }
}
