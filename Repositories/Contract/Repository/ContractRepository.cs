using Microsoft.EntityFrameworkCore;
using System;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Contract.Interfaces;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Contract.Repository
{
using Cash = HossamFullAuth.Models.Entities.Cash;
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using ChequeWithOutDate = HossamFullAuth.Models.Entities.ChequeWithOutDate;
using Contract = HossamFullAuth.Models.Entities.Contract;
using Deposit = HossamFullAuth.Models.Entities.Deposit;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Project = HossamFullAuth.Models.Entities.Project;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
using Termination = HossamFullAuth.Models.Entities.Termination;
using Transfer = HossamFullAuth.Models.Entities.Transfer;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class ContractRepository : Repository<Contract>, IContractRepository
    {
        public ContractRepository(DbContext context) : base(context)
        {
        }

        public async Task<IReadOnlyList<Contract>> GetForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null)
        {
            return await entities.AsNoTracking()
                .Include(contract => contract.Unit)
                .Where(contract => unitIds == null || unitIds.Contains(contract.UnitId))
                .Where(contract => !contract.IsDeleted
                                   && !contract.Unit.IsDeleted
                                   && contract.Unit.ProjectId == projectId
                                   && contract.StartDate <= toDate
                                   && contract.EndDate >= fromDate)
                .OrderBy(contract => contract.UnitId)
                .ThenBy(contract => contract.StartDate)
                .ThenBy(contract => contract.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ViewModels.Report.UnitFinancialContractQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(contract => !contract.IsDeleted
                               && contract.UnitId == unitId
                               && !contract.Tenant.IsDeleted)
            .OrderBy(contract => contract.StartDate)
            .ThenBy(contract => contract.Id)
            .Select(contract => new ViewModels.Report.UnitFinancialContractQueryRow(
                contract.Id,
                contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                contract.StartDate,
                contract.EndDate,
                contract.ContractAmount,
                contract.ContractState,
                true))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardContractExpiryRow>> GetDashboardExpiryAsync(
            DateTime asOfDate,
            CancellationToken cancellationToken = default)
        {
            var exclusiveEnd = asOfDate.Date.AddDays(31);
            return await entities.AsNoTracking()
                .Where(contract => !contract.IsDeleted
                                   && contract.ContractState == ContractState.New
                                   && contract.EndDate < exclusiveEnd)
                .OrderBy(contract => contract.EndDate)
                .ThenBy(contract => contract.Id)
                .Select(contract => new ViewModels.Dashboard.DashboardContractExpiryRow(
                    contract.Id,
                    contract.Unit.Project.Name,
                    contract.Unit.Name,
                    contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                    contract.EndDate))
                .ToListAsync(cancellationToken);
        }

        public Task<int> CountActiveAsync(
            DateTime asOfDate,
            CancellationToken cancellationToken = default) => entities.AsNoTracking()
            .CountAsync(contract => !contract.IsDeleted
                                    && contract.ContractState == ContractState.New
                                    && contract.EndDate >= asOfDate,
                cancellationToken);

        public IEnumerable<Contract> GetAllRenewedContract(DateTime date, int projectId)
        {
            return entities.AsNoTracking().Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
                .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
                .Include(c => c.Tenant.TenantIdentifications)
                .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Where(w =>
                    !w.IsDeleted && w.ContractState == ContractState.New && w.Unit.ProjectId == projectId &&
                    w.StartDate.Month == date.Month &&
                    w.StartDate.Year == date.Year);
        }

        public IEnumerable<Contract> GetAllContractsWillCloseByProjectId(DateTime now, DateTime dateTime, int projectId)
        {
            var from = now.Date;
            var to = dateTime.Date;
            var today = DateTime.Today;
            return entities.AsNoTracking().Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
                .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
                .Include(c => c.Tenant.TenantIdentifications)
                .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Where(w =>
                    !w.IsDeleted && w.ContractState == ContractState.New && w.Unit.ProjectId == projectId &&
                    w.EndDate >= from && w.EndDate <= to ||
                    !w.IsDeleted && today > w.EndDate && w.Unit.ProjectId == projectId);
        }

        public IEnumerable<Contract> GetLastTwoContract(int itemUnitId)
        {
            return entities.AsNoTracking().Where(l => l.UnitId == itemUnitId && !l.IsDeleted).OrderByDescending(l => l.EndDate)
                .Take(2);
        }

        public IEnumerable<Contract> GetAllContract()
        {



            return entities.AsNoTracking().Include(c => c.Tenant).Include(c => c.Unit).Include(u => u.Unit.Project)
                .Include(c => c.Unit.Project.Owner).Include(c => c.Deposit).Where(w => !w.IsDeleted)
                .OrderBy(c => c.ContractState)
                .ToList();

        }


        public int GetByDeposit(int id)
        {
            var temp = entities.FirstOrDefault(w => !w.IsDeleted && w.DepositId == id);
            return temp != null ? temp.Id : 0;
        }

        public Contract GetContractIncludePayments(int closeContractId)
        {
            return entities.FirstOrDefault(w =>
                !w.IsDeleted && w.Id == closeContractId);
        }

        public Contract GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(
            int id)
        {
            var temp = entities.Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
                .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
                .Include(c => c.Tenant.TenantIdentifications)
                .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Include(d => d.Payments).ThenInclude(l => l.Cash)
                .Include(d => d.Payments).ThenInclude(l => l.Chqeue)
                .Include(d => d.Payments).ThenInclude(l => l.Transfer)
                .Include(d => d.Payments).ThenInclude(l => l.TargetAccount).FirstOrDefault(w =>
                    !w.IsDeleted && w.Id == id);
            if (temp == null)
            {
                return null;
            }
            temp.Payments = temp.Payments.Where(p => p.IsDeleted == false).ToList();
            return temp;

        }

        public IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillClose(DateTime now, DateTime addMonths)
        {
            var dateNow = DateTime.Parse(now.ToShortDateString());
            var dateAddMonth = DateTime.Parse(addMonths.ToShortDateString());
            var dateNowfromSys = DateTime.Parse(DateTime.Now.ToShortDateString());
            var data = from cont in entities.AsQueryable()
                        join depo in _context.Set<Deposit>().AsQueryable() on cont.DepositId equals depo.Id
                        //join cheque in _context.Set<Cheque>().AsQueryable() on depo.ChequeId equals cheque.Id
                        join unit in _context.Set<Unit>().AsQueryable() on cont.UnitId equals unit.Id
                        join tenant in _context.Set<Tenant>().AsQueryable() on cont.TenantId equals tenant.Id
                        join project in _context.Set<Project>().AsQueryable() on unit.ProjectId equals project.Id
                        join owner in _context.Set<Owner>().AsQueryable() on project.OwnerId equals owner.Id
                        where !cont.IsDeleted && cont.ContractState == ContractState.New &&
                    cont.EndDate >= dateNow &&cont.EndDate <= dateAddMonth 
                    || !cont.IsDeleted && dateNowfromSys > cont.EndDate
                        select new CustomizeViewContractViewModel
                        {
                            CreateDate = cont.CreateContractDate,
                            StartDate = cont.StartDate,
                            ContractId = cont.Id,
                            ContractState = cont.ContractState,
                            DepositType = depo.DepositType,
                            EndDate = cont.EndDate,
                            TenantId = cont.TenantId,
                            TypeOfPayment = cont.TypeOfPayment,
                            TenantName = tenant.FirstName + " " + tenant.LastName,
                            NoOfPayments = cont.NoOfPayments,
                            TawtheeqNo = cont.TawtheeqNo,
                            UnitId = cont.UnitId,
                            Status = "",
                            UnitName = unit.Name,
                            UnitState = unit.State.ToString(),
                            OwnerName = owner.Name,
                            ProjectName = project.Name,
                            ProjectId = project.Id,
                            OwnerId = owner.Id,
                            ContractAmount = cont.ContractAmount,
                            InvoiceNo = cont.InvoiceNo
                        };

            return data;
            //return entities.Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
            //    .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
            //    .Include(c => c.Tenant.TenantIdentifications)
            //    .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
            //    .AsEnumerable().Where(w =>
            //        !w.IsDeleted && w.ContractState == ContractState.New &&
            //        w.EndDate >= DateTime.Parse(now.ToShortDateString()) &&
            //        w.EndDate <= DateTime.Parse(addMonths.ToShortDateString()) ||
            //        (!w.IsDeleted && DateTime.Parse(DateTime.Now.ToShortDateString()) > w.EndDate));

        }

        public IEnumerable<Contract> GetAllContractsWillClose(DateTime now, DateTime addMonths, int ProjectId)
        {
            var from = now.Date;
            var to = addMonths.Date;
            var today = DateTime.Today;
            return entities.AsNoTracking().Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
                .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
                .Include(c => c.Tenant.TenantIdentifications)
                .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Where(w =>
                    !w.IsDeleted && w.ContractState == ContractState.New && w.Unit.ProjectId == ProjectId &&
                    w.EndDate >= from && w.EndDate <= to ||
                    !w.IsDeleted && today > w.EndDate);
        }

        public Contract GetLast()
        {
            return entities.Where(w => !w.IsDeleted).OrderByDescending(c => c.CreateDate).FirstOrDefault();
        }

        public IEnumerable<Contract> GetAllExpContract()
        {
            var today = DateTime.Today;
            return entities.AsNoTracking().Include(c => c.Deposit).Include(c => c.Deposit.Cash).Include(c => c.Deposit.Cheque)
                .Include(c => c.Deposit.ChequeWithOutDate).Include(c => c.Tenant)
                .Include(c => c.Tenant.TenantIdentifications)
                .Include(c => c.Unit).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Where(w =>
                    !w.IsDeleted && w.ContractState == ContractState.New &&
                    w.EndDate < today);
        }

        public IEnumerable<Contract> GetRecentContract()
        {
            return entities.AsNoTracking().Include(d => d.Payments).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<CustomizeViewContractViewModel> SearchByTawtheeqNo(string tawtheeqNo, string status)
        {
            return entities.AsNoTracking().Where(w =>
                    !w.IsDeleted && w.TawtheeqNo == tawtheeqNo &&
                    w.ContractState != Models.Enums.ContractState.Terminate &&
                    w.ContractState != Models.Enums.ContractState.ReNew)
                .Include(c => c.Tenant).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Include(c => c.Unit)
                .Include(c => c.Deposit)
                .ToList()
                .Select(c => c.CustomizeContractModelToViewModel(status));
        }

        public IEnumerable<CustomizeViewContractViewModel> SearchByTenant(int tenant, string status)
        {
            return entities.AsNoTracking()
                .Include(c => c.Tenant).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Include(c => c.Unit)
                .Include(c => c.Deposit).Where(w =>
                    !w.IsDeleted && w.TenantId == tenant && w.ContractState != Models.Enums.ContractState.Terminate && w.ContractState != Models.Enums.ContractState.ReNew)
                .ToList()
                .Select(c => c.CustomizeContractModelToViewModel(status));

        }

        public IEnumerable<CustomizeViewContractViewModel> SearchByTenantAndUnit(int tenant, int unit, string status)
        {
            return entities.AsNoTracking()
                .Include(c => c.Tenant).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Include(c => c.Unit)
                .Include(c => c.Deposit).Where(w =>
                    !w.IsDeleted && w.TenantId == tenant && w.UnitId == unit &&
                    w.ContractState != Models.Enums.ContractState.Terminate && w.ContractState != Models.Enums.ContractState.ReNew)
                .ToList()
                .Select(c => c.CustomizeContractModelToViewModel(status));
        }

        public IEnumerable<CustomizeViewContractViewModel> SearchByUnit(int unit, string status)
        {

            return entities.AsNoTracking()
                .Include(c => c.Tenant).Include(c => c.Unit.Project).Include(c => c.Unit.Project.Owner)
                .Include(c => c.Unit)
                .Include(c => c.Deposit).Where(w =>
                    !w.IsDeleted && w.UnitId == unit && w.ContractState != Models.Enums.ContractState.Terminate && w.ContractState != Models.Enums.ContractState.ReNew)
                .ToList()
                .Select(c => c.CustomizeContractModelToViewModel(status));
        }

        public void Terminate(Termination termination)
        {
            _context.Set<Termination>().Add(termination);
        }
    }
}
