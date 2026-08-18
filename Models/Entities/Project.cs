using HossamFullAuth.Models.Enums;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Project")]
    public class Project : BaseModel
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public Emirate Emirates { get; set; }
        public string PrpNo { get; set; }
        public string LandNo { get; set; }

        public string PlotNo { get; set; }
        public string ElectricityAndWaterAcoount { get; set; }
        public TypeOfProject TypeOfProject { get; set; }
        public int NoofUnits { get; set; }
        public int UnitsCount { get; set; }
        //relation//
        [ForeignKey("Owner")]
        public int? OwnerId { get; set; }
        public Owner? Owner { get; set; }
        [ForeignKey("BankAccounts")]
        public int? BankAccountsId { get; set; }

        public BankAccounts? BankAccounts { get; set; }

        //_______________
        public ICollection<Unit> Units { get; set; }
        public ICollection<ProjectOwner> ProjectOwners { get; set; }
        public Project()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            Units = new HashSet<Unit>();
            ProjectOwners = new HashSet<ProjectOwner>();
        }

    }
}
