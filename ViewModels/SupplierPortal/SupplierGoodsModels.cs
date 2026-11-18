using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HossamFullAuth.ViewModels.SupplierPortal;

public sealed class SupplierGoodInput
{
    public int Id { get; set; }
    [Required, StringLength(200)] public string Name { get; set; } = "";
    public int TypeOfServiceId { get; set; }
    public bool IsActive { get; set; } = true;
}
public sealed class RequiredGoodInput
{
    public bool Selected { get; set; }
    public int GoodId { get; set; }
    public int Quantity { get; set; } = 1;
}
public sealed record SupplierGoodsModel(IReadOnlyList<SupplierGood> Goods, IReadOnlyList<SelectListItem> Services, SupplierGoodInput Input);
