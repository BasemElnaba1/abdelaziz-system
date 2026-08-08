using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("EmailContractHistory")]
    public class EmailContractHistory : BaseModel
    {
        [ForeignKey("Contract")] public int ContractId { get; set; }
        public Contract Contract { get; set; }
        public string Mail { get; set; }
        public string Title { get; set; }
        [ForeignKey("Tenant")] public int TenantId { get; set; }
        public Tenant Tenant { get; set; }
    }
}
