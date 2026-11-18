using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Unit;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Pagination;

public sealed class CatalogIndexQuery(AppDbContext db, ListPagination paging)
{
    public async Task<TenantIndexViewModel> TenantsAsync(CancellationToken ct)
    {
        var today = DateTime.Today;
        var all = db.Tenants.AsNoTracking().Where(t => !t.IsDeleted);
        var query = all;
        var q = paging.Value("q").ToLower();
        if (q != "") query = query.Where(t => (t.FirstName + " " + t.LastName + " " + t.Email + " " + t.PhoneNo).ToLower().Contains(q)
            || t.TenantIdentifications.Any(i => i.Number.ToLower().Contains(q)));
        if (Enum.TryParse<Models.Enums.Type>(paging.Value("type"), out var type)) query = query.Where(t => t.Type == type);
        var status = paging.Value("status");
        if (status is "active" or "inactive") query = query.Where(t => t.Contracts.Any(c => !c.IsDeleted && c.ContractState == ContractState.New && c.EndDate >= today) == (status == "active"));
        var page = await paging.ApplyAsync(query.OrderBy(t => t.FirstName).ThenBy(t => t.LastName).ThenBy(t => t.Id), ct);
        var entities = await page.Include(t => t.TenantIdentifications).ToListAsync(ct);
        var ids = entities.Select(t => t.Id).ToArray();
        var counts = await db.Contracts.Where(c => ids.Contains(c.TenantId) && !c.IsDeleted && c.ContractState == ContractState.New && c.EndDate >= today)
            .GroupBy(c => c.TenantId).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var rows = entities.Select(t => { var m = t.TenantModelToViewModel(); m.ContractCount = counts.GetValueOrDefault(t.Id); return m; }).ToList();
        var total = await all.CountAsync(ct);
        var individuals = await all.CountAsync(t => t.Type == Models.Enums.Type.Person, ct);
        return new(rows, new(total, await all.CountAsync(t => t.Contracts.Any(c => !c.IsDeleted && c.ContractState == ContractState.New && c.EndDate >= today), ct), individuals, total - individuals));
    }

    public async Task<ContractIndexViewModel> ContractsAsync(CancellationToken ct, bool paginate = true)
    {
        var today = DateTime.Today; var end = today.AddDays(30);
        var all = db.Contracts.AsNoTracking().Where(c => !c.IsDeleted);
        var query = all;
        var q = paging.Value("q").ToLower();
        if (q != "") query = query.Where(c => (c.InvoiceNo + " " + c.TawtheeqNo + " " + c.Tenant.FirstName + " " + c.Tenant.LastName + " " + c.Unit.Name + " " + c.Unit.Project.Name).ToLower().Contains(q));
        if (Enum.TryParse<ContractState>(paging.Value("status"), out var status)) query = query.Where(c => c.ContractState == status);
        if (paging.Number("project") is int project) query = query.Where(c => c.Unit.ProjectId == project);
        var tenant = paging.Value("tenant").ToLowerInvariant();
        if (tenant != "") query = query.Where(c => (c.Tenant.FirstName + " " + c.Tenant.LastName).ToLower().Contains(tenant) || c.TenantId.ToString() == tenant);
        var unit = paging.Value("unit").ToLowerInvariant();
        if (unit != "") query = query.Where(c => c.Unit.Name.ToLower().Contains(unit));
        if (paging.Date("endFrom") is DateTime endFrom) query = query.Where(c => c.EndDate >= endFrom);
        if (paging.Date("endTo") is DateTime endTo) query = query.Where(c => c.EndDate.Date <= endTo);
        if (paging.Amount("min") is decimal min) query = query.Where(c => c.ContractAmount >= min);
        if (paging.Amount("max") is decimal max) query = query.Where(c => c.ContractAmount <= max);
        if (paging.Value("expiry") == "expired") query = query.Where(c => c.ContractState == ContractState.New && c.EndDate < today);
        if (paging.Value("expiry") == "soon") query = query.Where(c => c.ContractState == ContractState.New && c.EndDate >= today && c.EndDate.Date <= end);
        var ordered = paging.Value("sort") == "oldest" ? query.OrderBy(c => c.StartDate).ThenBy(c => c.Id) : query.OrderBy(c => c.ContractState).ThenByDescending(c => c.Id);
        var page = paginate ? await paging.ApplyAsync(ordered, ct) : ordered;
        var entities = await page.Include(c => c.Tenant).Include(c => c.Unit.Project.Owner).Include(c => c.Deposit).ToListAsync(ct);
        var rows = entities.Select(c => { var m = c.CustomizeContractModelToViewModel(""); m.RemainingDays = Math.Max((m.EndDate - today).Days, 0); m.IsExpiringSoon = m.ContractState == ContractState.New && m.EndDate >= today && m.EndDate <= end; return m; }).ToList();
        var projects = await all.Select(c => new { c.Unit.ProjectId, c.Unit.Project.Name }).Distinct().OrderBy(p => p.Name)
            .Select(p => new ContractProjectOptionViewModel(p.ProjectId, p.Name)).ToListAsync(ct);
        return new(rows, projects, new(await all.CountAsync(c => c.ContractState == ContractState.New, ct),
            await all.CountAsync(c => c.ContractState == ContractState.New && c.EndDate >= today && c.EndDate <= end, ct),
            await all.CountAsync(c => c.ContractState == ContractState.ReNew, ct),
            await all.Where(c => c.ContractState == ContractState.New).SumAsync(c => (decimal?)c.ContractAmount, ct) ?? 0));
    }

    public async Task<ProjectIndexViewModel> ProjectsAsync(CancellationToken ct)
    {
        var all = db.Projects.AsNoTracking().Where(p => !p.IsDeleted);
        var query = all; var q = paging.Value("q").ToLower();
        if (q != "") query = query.Where(p => (p.Name + " " + p.PrpNo + " " + p.Address + " " + (p.Owner == null ? "" : p.Owner.Name)).ToLower().Contains(q));
        if (Enum.TryParse<TypeOfProject>(paging.Value("type"), out var type)) query = query.Where(p => p.TypeOfProject == type);
        if (Enum.TryParse<Emirate>(paging.Value("location"), out var location)) query = query.Where(p => p.Emirates == location);
        if (paging.Value("availability") == "available") query = query.Where(p => p.NoofUnits > p.UnitsCount);
        if (paging.Value("availability") == "configured") query = query.Where(p => p.NoofUnits <= p.UnitsCount);
        var page = await paging.ApplyAsync(query.OrderBy(p => p.Name).ThenBy(p => p.Id), ct);
        var entities = await page.Include(p => p.Owner).ToListAsync(ct);
        var rows = entities.Select(p => { var m = p.ProjectModelToViewModel(); m.Owner = p.Owner?.OwnerModelToViewModel(); m.RemainingUnits = Math.Max(m.NoofUnits - m.UnitsCount, 0); return m; }).ToList();
        return new(rows, await all.Select(p => p.Emirates).Distinct().ToListAsync(ct));
    }

    public async Task<OwnerIndexViewModel> OwnersAsync(CancellationToken ct)
    {
        var all = db.Owners.AsNoTracking().Where(o => !o.IsDeleted);
        var query = all; var q = paging.Value("q").ToLower();
        if (q != "") query = query.Where(o => (o.Name + " " + (o.ApplicationUser == null ? "" : o.ApplicationUser.Email) + " " + o.PhoneNo).ToLower().Contains(q));
        var portfolio = paging.Value("portfolio");
        if (portfolio is "with" or "without") query = query.Where(o => o.ProjectOwners.Any(p => !p.Project.IsDeleted) == (portfolio == "with"));
        if (Enum.TryParse<Emirate>(paging.Value("location"), out var location)) query = query.Where(o => o.ProjectOwners.Any(p => !p.Project.IsDeleted && p.Project.Emirates == location));
        var page = await paging.ApplyAsync(query.OrderBy(o => o.Name).ThenBy(o => o.Id), ct);
        var entities = await page.Include(o => o.ApplicationUser).Include(o => o.ProjectOwners).ThenInclude(p => p.Project).AsSplitQuery().ToListAsync(ct);
        var projects = db.Projects.Where(p => !p.IsDeleted && p.ProjectOwners.Any(o => !o.Owner.IsDeleted));
        var locations = (await projects.Select(p => p.Emirates).Distinct().ToListAsync(ct)).Select(e => e.ToString()).OrderBy(e => e).ToList();
        return new(entities.Select(global::HossamFullAuth.Services.Owner.OwnerManagerService.MapOwnerWithPortfolio).ToList(), locations,
            new(await all.CountAsync(ct), await projects.CountAsync(ct), await projects.SumAsync(p => (int?)p.NoofUnits, ct) ?? 0, await projects.SumAsync(p => (int?)p.UnitsCount, ct) ?? 0));
    }

    public async Task<UnitIndexViewModel?> UnitsAsync(int? propertyId, CancellationToken ct)
    {
        var property = propertyId.HasValue ? await db.Projects.AsNoTracking().Include(p => p.Owner).SingleOrDefaultAsync(p => p.Id == propertyId && !p.IsDeleted, ct) : null;
        if (propertyId.HasValue && property == null) return null;
        var all = db.Units.AsNoTracking().Where(u => !u.IsDeleted && (!propertyId.HasValue || u.ProjectId == propertyId));
        var query = all; var q = paging.Value("q").ToLower();
        if (q != "") query = query.Where(u => (u.Name + " " + u.PremiseNo + " " + u.Project.Name).ToLower().Contains(q));
        if (paging.Number("property") is int selected) query = query.Where(u => u.ProjectId == selected);
        if (Enum.TryParse<UnitState>(paging.Value("status"), out var status)) query = query.Where(u => u.State == status);
        if (Enum.TryParse<TypeOfUnit>(paging.Value("type"), out var type)) query = query.Where(u => u.TypeOfUnit == type);
        var floor = paging.Value("floor").ToLower(); if (floor != "") query = query.Where(u => u.FloorNo.ToLower() == floor);
        var page = await paging.ApplyAsync(query.OrderBy(u => u.Name).ThenBy(u => u.Id), ct);
        var entities = await page.Include(u => u.Project).ToListAsync(ct);
        var rows = entities.Select(u => { var m = u.UnitModelToViewModel(); m.Project = u.Project.ProjectModelToViewModel(); return m; }).ToList();
        var floors = await all.Select(u => u.FloorNo).Distinct().OrderBy(f => f).ToListAsync(ct);
        var properties = await all.Select(u => new { u.Project.Id, u.Project.Name }).Distinct().OrderBy(p => p.Name).Select(p => new ViewProjectViewModel { Id = p.Id, Name = p.Name }).ToListAsync(ct);
        var pm = property?.ProjectModelToViewModel(); if (pm != null) pm.Owner = property!.Owner?.OwnerModelToViewModel();
        return new(pm, rows, pm == null ? 1 : Math.Max(pm.NoofUnits - pm.UnitsCount, 0), floors, properties,
            new(await all.CountAsync(ct), await all.CountAsync(u => u.State == UnitState.Occupied, ct), await all.CountAsync(u => u.State == UnitState.Vacant, ct), floors.Count));
    }
}
