using HossamFullAuth.Models.Enums;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Project")]
    public class Project : BaseModel
    {
        public string Name { get; set; }
        public string? ImagePath { get; set; }
        public string Address { get; set; }
        public Emirate Emirates { get; set; }
        public string PrpNo { get; set; }
        public string LandNo { get; set; }

        public string PlotNo { get; set; }
        public string ElectricityAndWaterAcoount { get; set; }
        public TypeOfProject TypeOfProject { get; set; }
        // Planned/capacity value entered for the property. It is not the current row count.
        public int NoofUnits { get; set; }
        // Legacy denormalized compatibility value. New read models should count active Unit rows.
        public int UnitsCount { get; set; }
        //relation//
        // Compatibility mirror of the first/primary ProjectOwner. ProjectOwner is the
        // authoritative model for modern ownership and percentage calculations.
        [ForeignKey("Owner")]
        public int? OwnerId { get; set; }
        public Owner? Owner { get; set; }
        [ForeignKey("BankAccounts")]
        public int? BankAccountsId { get; set; }

        public BankAccounts? BankAccounts { get; set; }

        //_______________
        public ICollection<Unit> Units { get; set; }
        public ICollection<ProjectOwner> ProjectOwners { get; set; }
        public ICollection<PropertyBankAccount> PropertyBankAccounts { get; set; }
        public Project()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            Units = new HashSet<Unit>();
            ProjectOwners = new HashSet<ProjectOwner>();
            PropertyBankAccounts = new HashSet<PropertyBankAccount>();
        }

    }
}
