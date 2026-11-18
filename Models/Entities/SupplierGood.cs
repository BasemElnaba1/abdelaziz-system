using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Models.Entities;

public sealed class SupplierGood
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public int TypeOfServiceId { get; set; }
    public TypeOfService TypeOfService { get; set; } = null!;
    [MaxLength(200)] public string Name { get; set; } = "";
    public decimal EstimatedPrice { get; set; }
    public bool IsActive { get; set; } = true;
}

// Review-time snapshots: catalog edits never change an approved job's parts.
public sealed class RequestGood
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public Request Request { get; set; } = null!;
    public int SupplierGoodId { get; set; }
    public SupplierGood SupplierGood { get; set; } = null!;
    [MaxLength(200)] public string Name { get; set; } = "";
    public decimal EstimatedPrice { get; set; }
    public int Quantity { get; set; }
}
