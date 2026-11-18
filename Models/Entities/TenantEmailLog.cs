using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HossamFullAuth.Models.Entities;

[Table("TenantEmailLog")]
public sealed class TenantEmailLog
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public int? ContractId { get; set; }
    public Contract? Contract { get; set; }

    public int TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, StringLength(320)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string Type { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    public string Message { get; set; } = string.Empty;

    public DateTime SentAt { get; set; }
    public bool Success { get; set; }

    [StringLength(1000)]
    public string? Error { get; set; }
}
