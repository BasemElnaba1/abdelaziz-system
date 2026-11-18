using HossamFullAuth.ViewModels.TypeOfService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Services.TypeOfService
{
    public interface ITypeOfServiceManagerService
    {
        bool CreateNew(CreateTypeOfServiceViewModel TypeOfService);
        List<ViewTypeOfServiceViewModel> GetAllTypeOfService();
        bool Edit(EditTypeOfServiceViewModel typeOfService);
        void Delete(int id);
        bool DeleteWithSupplierLinks(int id);

        EditTypeOfServiceViewModel? GetById(int id);
    }
}
