using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities
{
    [Table("TenantIdentification")]
    public class TenantIdentification : BaseModel
    {

        public Enums.Type Type { get; set; }
        [ForeignKey("Tenant")] public int TenantId { get; set; }
        public Tenant Tenant { get; set; }
        public Enums.Identification Identification { get; set; }
        [Required] public string Number { get; set; }
        public string AttachmentDocument { get; set; }

    }
}