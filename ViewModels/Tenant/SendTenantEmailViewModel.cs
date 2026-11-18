using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Tenant;

public sealed class SendTenantEmailViewModel
{
    [Range(1, int.MaxValue)]
    public int TenantId { get; set; }

    public int? ContractId { get; set; }

    [Required, StringLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(10000)]
    public string Message { get; set; } = string.Empty;
}
