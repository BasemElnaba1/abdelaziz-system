using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Repositories.Supplier.Interfaces
{
using Supplier = HossamFullAuth.Models.Entities.Supplier;
    public interface ISupplierRepository : IRepository<Models.Entities.Supplier>
    {
        //List<Models.Entities.Supplier> SuppliersForSerivce(int id);
        Models.Entities.Supplier GetSupplier(int id);
    }
}
