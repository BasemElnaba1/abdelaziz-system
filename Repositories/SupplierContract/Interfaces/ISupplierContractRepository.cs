using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Repositories.SupplierContract.Interfaces
{
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
using SupplierContract = HossamFullAuth.Models.Entities.SupplierContract;
    public interface ISupplierContractRepository : IRepository<Models.Entities.SupplierContract>
    {
        IEnumerable<Models.Entities.SupplierContract> GetAllForSupplier(int id);
        void RemoveService(Models.Entities.SupplierContractService service);
        SupplierContract? GetWithServices(int id);
        void EditNoOfPayment(int? id, int noOfPayment);
        bool SoftDeleteSupplierContract(int id);
        bool CloseContract(int id);

        IEnumerable<Models.Entities.SupplierContract> GetSupplierContractToClose(DateTime now, DateTime addMonths);
        bool HasActiveForSupplier(int supplierId);
    }
}
