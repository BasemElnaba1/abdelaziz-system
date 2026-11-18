using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Request.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Request.Repository
{
using Project = HossamFullAuth.Models.Entities.Project;
using Request = HossamFullAuth.Models.Entities.Request;
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class RequestRepository : Repository<Models.Entities.Request>, IRequestRepository
    {
        public RequestRepository(DbContext context) : base(context)
        {

        }

        public void EditNoOfPayment(int? id, int noOfPayment)
        {
            var request = entities.FirstOrDefault(n => n.Id == id);
            if (request != null)
            {
                request.NOOfPayment = noOfPayment;
            }
        }

        public IEnumerable<Models.Entities.Request> GetAllByUniqueId(string id)
        {
            return entities.Include(n => n.Expensess).Include(n =>n.Supplier).Include(n => n.Project).Include(n => n.Unit).Where(n => n.UniqueColm == id && n.IsDeleted == false);
        }

        public IEnumerable<Models.Entities.Request> GetAllForSupplier(int id)
        {
            return entities.Include(n => n.Expensess).Include(n => n.Project).Include(n => n.Unit).Where(n => n.SupplierId == id && n.IsDeleted == false);
        }

        public IList<Models.Entities.Request> GetAllRequest()
        {
            return entities.AsNoTracking()
                .Where(request => !request.IsDeleted)
                .Include(request => request.Supplier)
                .Include(request => request.Project)
                .Include(request => request.Unit)
                .Include(request => request.TypeOfService)
                .Include(request => request.Expensess)
                    .ThenInclude(expense => expense.BankAccounts)
                .ToList();
        }

        public bool HasActiveForSupplier(int supplierId) =>
            entities.Any(request => !request.IsDeleted && request.SupplierId == supplierId);

        public bool SoftDeleteRequest(int id)
        {
            var entity = entities.FirstOrDefault(n => n.Id == id && !n.IsDeleted);
            if (entity == null)
            {
                return false;
            }

            entity.IsDeleted = true;
            entity.UpdatedDate = DateTime.Now;
            return true;
        }

        public Models.Entities.Request? GetDetails(int id) => entities
            .Include(request => request.Expensess)
            .Include(request => request.Supplier)
            .Include(request => request.Project)
            .Include(request => request.Unit)
            .FirstOrDefault(request => request.Id == id && !request.IsDeleted);

        public IEnumerable<Models.Entities.Request> RequestReport(CreateRequestReportViewModel model)
        {
            Expression<Func<Models.Entities.Request, bool>> supplierFilter;
            Expression<Func<Models.Entities.Request, bool>> projectFilter;
            Expression<Func<Models.Entities.Request, bool>> unitFilter;
            Expression<Func<Models.Entities.Request, bool>> stateFilter;
            Expression<Func<Models.Entities.Request, bool>> dateFilter = n => model.FromDate <= n.Date && n.Date <= model.ToDate;

            switch (model.SupplierId)
            {
                case 0:
                    supplierFilter = n => true;
                    break;
                default:
                    supplierFilter = n => n.SupplierId == model.SupplierId;
                    break;
            }
            switch (model.ProjectId)
            {
                case 0:
                    projectFilter = n => true;
                    break;
                default:
                    projectFilter = n => n.ProjectId == model.ProjectId;
                    break;
            }
            switch (model.UnitId)
            {
                case 0:
                    unitFilter = n => true;
                    break;
                default:
                    unitFilter = n => n.UnitId == model.UnitId;
                    break;
            }
            switch (model.State)
            {
                case Models.Enums.StateOfRequest.all:
                    stateFilter = n => true;
                    break;
                default:
                    stateFilter = n => n.State == model.State;
                    break;
            }

            var list = entities.Include(n => n.Project)
                .Include(n => n.Unit)
                .Include(n => n.Supplier)
                .Where(supplierFilter)
                .Where(projectFilter)
                .Where(unitFilter)
                .Where(dateFilter)
                .Where(stateFilter);

            return list;

        }
    }
}
