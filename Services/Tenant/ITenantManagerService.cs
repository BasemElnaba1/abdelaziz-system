using HossamFullAuth.ViewModels.Tenant;
using System.Collections.Generic;

namespace HossamFullAuth.Services.Tenant
{
    public interface ITenantManagerService
    {
        TenantOperationResult CreateNew(CreateTenantViewModel tenant,string serverPath);
        List<ViewTenantViewModel> GetAllTenants();
        TenantIndexViewModel BuildIndexViewModel();
        ViewTenantViewModel? Get(int id);
        TenantOperationResult Edit(EditTenantViewModel tenant,string serverPath);
        bool Delete(int id);
    }
}
