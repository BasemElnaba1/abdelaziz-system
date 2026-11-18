using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
namespace HossamFullAuth.Services.Request;
public static class SupplierRequestEligibility
{
    public static IQueryable<HossamFullAuth.Models.Entities.Supplier> Approved(AppDbContext db) => db.Suppliers.Where(s => !s.IsDeleted && s.ApplicationUserId != null
        && db.Users.Any(u => u.Id == s.ApplicationUserId && u.IsSupplierAccount)
        && db.UserRoles.Any(ur => ur.UserId == s.ApplicationUserId && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == ApplicationRoles.Supplier))
        && !db.UserRoles.Any(ur => ur.UserId == s.ApplicationUserId && db.Roles.Any(r => r.Id == ur.RoleId && r.Name != ApplicationRoles.Supplier)));
    public static IQueryable<HossamFullAuth.Models.Entities.SupplierContract> ContractsForRequest(AppDbContext db, int serviceId, int? projectId, int? unitId, DateTime today, bool requireExplicitService = false) =>
        db.SupplierContracts.Where(c => !c.IsDeleted && !c.IsClosed && !c.Project.IsDeleted && c.ProjectId == projectId
            && (c.UnitId == null || (c.UnitId == unitId && !c.Unit!.IsDeleted))
            && c.StartDate.Date <= today.Date && c.EndDate.Date >= today.Date
            && (c.Services.Any() ? c.Services.Any(x => x.TypeOfServiceId == serviceId)
                : (!requireExplicitService && c.TypeOfServiceId == null) || c.TypeOfServiceId == serviceId));
    public static IQueryable<HossamFullAuth.Models.Entities.Supplier> ForRequest(AppDbContext db, int serviceId, int? projectId, int? unitId, DateTime today, bool requireExplicitService = false)
    {
        var contracts = ContractsForRequest(db, serviceId, projectId, unitId, today, requireExplicitService);
        return Approved(db).Where(s => s.SupplierServices.Any(m => !m.IsDeleted && m.TypeOfServiceId == serviceId)
            && contracts.Any(c => c.SupplierId == s.Id));
    }
}
