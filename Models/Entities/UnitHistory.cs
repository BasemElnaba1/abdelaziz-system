using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities
{
    [Table("UnitHistory")]

    public class UnitHistory:BaseModel
    {
        //-----------------
        [ForeignKey("Unit")]
        public int UnitId { get; set; }
        public Unit Unit { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        public UnitState State { get; set; }
    }
}