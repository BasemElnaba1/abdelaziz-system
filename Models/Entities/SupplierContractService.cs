namespace HossamFullAuth.Models.Entities;

public sealed class SupplierContractService
{
    public int SupplierContractId { get; set; }
    public SupplierContract SupplierContract { get; set; } = null!;
    public int TypeOfServiceId { get; set; }
    public TypeOfService TypeOfService { get; set; } = null!;
}
