using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace HossamFullAuth.Models.Entities
{
    [Table("MultiUnit")]
    public class MultiUnit : BaseModel
    {
        [ForeignKey("Contract")]
        public int ContractId { get; set; }
        public Contract Contract { get; set; }

        ////
        [ForeignKey("Unit")]
        public int UnitId { get; set; }
        public Unit Unit { get; set; }

    }
}
