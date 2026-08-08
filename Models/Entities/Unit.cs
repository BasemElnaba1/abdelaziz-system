using HossamFullAuth.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Unit")]
    public class Unit:BaseModel
    {
        public string Name { get; set; }
        public int NumberOfRooms { get; set; }
        public string TawtheeqNo { get; set; }
        public string PremiseNo { get; set; }
        public string FloorNo { get; set; }
        public UnitState State { get; set; }

        public TypeOfUnit TypeOfUnit { get; set; }

        //relation//
        [ForeignKey("Project")]
        public int ProjectId { get; set; }
        public Project Project { get; set; }

        //[ForeignKey("Contract")]
        //public int? ContractId { get; set; }
        //public Contract Contract { get; set; }
    }
}