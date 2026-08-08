using HossamFullAuth.ViewModels.Tenant;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Tenant
{
    public interface ITenantManagerService
    {
        bool CreateNew(CreateTenantViewModel tenant,string serverPath);
        List<ViewTenantViewModel> GetAllTenants();
        ViewTenantViewModel Get(int id);
        void Edit(EditTenantViewModel tenant,string serverPath);
        bool Delete(int id);
    }
}
