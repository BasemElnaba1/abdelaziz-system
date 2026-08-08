using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Supplier.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Supplier.Repository
{
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using SupplierServices = HossamFullAuth.Models.Entities.SupplierServices;
    public class SupplierRepository : Repository<Models.Entities.Supplier>, ISupplierRepository
    {
        public SupplierRepository(DbContext context) : base(context)
        {

        }

        public Models.Entities.Supplier GetSupplier(int id)
        {
            return entities.Where(n => n.IsDeleted == false).Include(n => n.SupplierServices).FirstOrDefault(n => n.Id == id);
        }

        //public List<Models.Entities.Supplier> SuppliersForSerivce(int id)
        //{
        //    return entities.Where(n => n.TypeOfServiceId == id).ToList();
        //}
    }
}
