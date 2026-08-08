using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.SupplierContract.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.SupplierContract.Repository
{
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
using Project = HossamFullAuth.Models.Entities.Project;
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using SupplierContract = HossamFullAuth.Models.Entities.SupplierContract;
    public class SupplierContractRepository : Repository<Models.Entities.SupplierContract>, ISupplierContractRepository
    {
        public SupplierContractRepository(DbContext context) : base(context)
        {
        }

        public void EditNoOfPayment(int? id, int noOfPayment)
        {
            entities.FirstOrDefault(n => n.Id == id).NOOfPayment = noOfPayment;
        }

        public IEnumerable<Models.Entities.SupplierContract> GetAllForSupplier(int id)
        {
            return entities.Include(n =>n.Supplier).Include(n => n.Project).Include(n => n.Expensess).Where(n => n.SupplierId == id && n.IsDeleted == false);
        }

        public void RemoveSupplierContract(int? id)
        {
            var entity = entities.FirstOrDefault(n => n.Id == id);

            entity.IsDeleted = !entity.IsDeleted;
            entity.UpdatedDate = DateTime.Now;

            _context.SaveChanges();


        }
        public IEnumerable<Models.Entities.SupplierContract> GetSupplierContractToClose(DateTime now, DateTime addMonths)
        {
            return entities.Include(n => n.Supplier).Where(n => n.IsDeleted == false).Where(n => n.IsClosed == false)
                .Where(n => n.EndDate <= addMonths).OrderByDescending(n => n.EndDate);
        }

        public void CloseContract(int id)
        {
            var entity = entities.FirstOrDefault(n => n.Id == id);
            entity.IsClosed = true;
            _context.SaveChanges();

        }

    }
}
