using HossamFullAuth.ViewModels.TypeOfService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Services.TypeOfService
{
    interface ITypeOfServiceManagerService
    {
        bool CreateNew(CreateTypeOfServiceViewModel TypeOfService);
        List<ViewTypeOfServiceViewModel> GetAllTypeOfService();
        void Edit(EditTypeOfServiceViewModel typeOfService);
        void Delete(int id);

        EditTypeOfServiceViewModel GetById(int id);
    }
}
