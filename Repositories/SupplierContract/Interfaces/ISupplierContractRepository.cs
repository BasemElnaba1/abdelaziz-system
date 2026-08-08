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
        void EditNoOfPayment(int? id, int noOfPayment);
        void RemoveSupplierContract(int? id);
        void CloseContract(int id);

        IEnumerable<Models.Entities.SupplierContract> GetSupplierContractToClose(DateTime now, DateTime addMonths);
    }
}
