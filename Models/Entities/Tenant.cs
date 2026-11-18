using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("Tenant")]
    public class Tenant : BaseModel
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public Enums.Type Type { get; set; }
        public string PhoneNo { get; set; }
        public string OfficeNumber { get; set; }

        [EmailAddress] [Required] public string Email { get; set; }

        [ForeignKey(nameof(ApplicationUser))]
        public string? ApplicationUserId { get; set; }
        public Models.Users? ApplicationUser { get; set; }

        //relation//
        public  ICollection<Contract> Contracts { get; set; }
        public  ICollection<TenantIdentification> TenantIdentifications { get; set; }

        //ctor//
        public Tenant()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            TenantIdentifications = new HashSet<TenantIdentification>();
            // ReSharper disable once VirtualMemberCallInConstructor
            Contracts = new HashSet<Contract>();
        }

    }
}
