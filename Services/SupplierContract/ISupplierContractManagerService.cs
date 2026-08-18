using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Services.SupplierContract
{
    public interface ISupplierContractManagerService
    {
        Models.Entities.SupplierContract CreateContractForSupplier(CreateSupplierContractViewModel supplierContract , string serverPath);
        List<ViewSupplierContractViewModel> GetAllContractForSupplier(int id);
        void EditNoOfPayment(int? id, int noOfPayment);
        ViewSupplierContractViewModel? Get(int id);
        ViewSupplierContractViewModel? Details(int? id);
        IReadOnlyList<ViewProjectViewModel> GetProjectOptions();
        bool EditSupplierContract(ViewSupplierContractViewModel supplierContract, string serverPath);
        bool RemoveSupplierContract(int? id);

        bool CloseContract(int? id);

        List<ViewSupplierContractViewModel> GetSupplierContractToClose(DateTime now, DateTime addMonths);
    }
}
