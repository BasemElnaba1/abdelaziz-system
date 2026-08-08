using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("TaxSetting")]
    public class Tax : BaseModel
    {
        [ForeignKey("Owner")] public int OwnerId { get; set; }

        public Owner Owner { get; set; }
        [DataType(DataType.Date)] public DateTime To { get; set; }
        [DataType(DataType.Date)] public DateTime From { get; set; }
    }
}