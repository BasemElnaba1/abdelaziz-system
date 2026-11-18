using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.SupplierPortal;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Supplier;

public sealed partial class SupplierPortalService
{
    public async Task<SupplierGoodsModel?> GoodsAsync(int? id = null)
    {
        var supplier = await CurrentAsync();
        if (supplier == null) return null;
        var goods = await db.SupplierGoods.AsNoTracking().Where(g => g.SupplierId == supplier.Id)
            .Include(g => g.TypeOfService).OrderBy(g => g.Name).ToListAsync();
        var selected = id.HasValue ? goods.SingleOrDefault(g => g.Id == id) : null;
        if (id.HasValue && selected == null) return null;
        var selectedServiceId = selected?.TypeOfServiceId;
        var services = await db.TypeOfServices.AsNoTracking().Where(s => !s.IsDeleted || s.Id == selectedServiceId)
            .OrderBy(s => s.Name).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
        return new(goods, services, selected == null ? new() : new() {
            Id = selected.Id, Name = selected.Name, TypeOfServiceId = selected.TypeOfServiceId,
            IsActive = selected.IsActive });
    }

    public async Task<(int Id, string? Error)> SaveGoodAsync(SupplierGoodInput input, int? requestId = null)
    {
        var supplier = await CurrentAsync();
        if (supplier == null) return (0, "Supplier access is unavailable.");
        if (requestId.HasValue)
        {
            var job = await Jobs(supplier.Id).AsNoTracking().SingleOrDefaultAsync(r => r.Id == requestId);
            if (job == null || job.QuotationAmount != null || input.Id != 0) return (0, "This request is unavailable for review.");
            input.TypeOfServiceId = job.TypeOfServiceId;
            input.IsActive = true;
        }
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 200)
            return (0, "Enter a name with up to 200 characters.");
        var good = input.Id == 0 ? new SupplierGood { SupplierId = supplier.Id }
            : await db.SupplierGoods.SingleOrDefaultAsync(g => g.Id == input.Id && g.SupplierId == supplier.Id);
        if (good == null) return (0, "Good not found.");
        if (!await db.TypeOfServices.AnyAsync(s => s.Id == input.TypeOfServiceId && !s.IsDeleted)
            && !(good.Id != 0 && good.TypeOfServiceId == input.TypeOfServiceId && !input.IsActive))
            return (0, "Select an active service type.");
        good.Name = input.Name.Trim(); good.TypeOfServiceId = input.TypeOfServiceId;
        good.IsActive = input.IsActive;
        if (good.Id == 0) db.SupplierGoods.Add(good);
        await db.SaveChangesAsync();
        return (good.Id, null);
    }
}
