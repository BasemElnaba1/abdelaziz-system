using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Payment.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Payment.Repository
{
using Cash = HossamFullAuth.Models.Entities.Cash;
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using Contract = HossamFullAuth.Models.Entities.Contract;
using Deposit = HossamFullAuth.Models.Entities.Deposit;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Payment = HossamFullAuth.Models.Entities.Payment;
using Project = HossamFullAuth.Models.Entities.Project;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
using Transfer = HossamFullAuth.Models.Entities.Transfer;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class PaymentRepository : Repository<Payment>, IPaymentRepository
    {
        public PaymentRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Payment> GetAllPaymentsInDate(int month, int nowMonth, int ProjectId)
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p => p.IsDeleted == false && p.Contract.Unit.ProjectId == ProjectId &&
                            p.Date <= DateTime.Parse(DateTime.Now.AddMonths(1).ToShortDateString()))
                //&& ((p.State == State.BouncePayment) ||
                //             (p.Date.Month <= nowMonth &&
                //              p.Date.Month >= month)))
                .ToList();
        }

        public IEnumerable<Payment> GetInRange(int id, DateTime from, DateTime to)
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p => p.IsDeleted == false && p.Type == PaymentType.VatPayment &&
                            p.Contract.Unit.Project.OwnerId == id && p.Date <= to &&
                            p.Date >= from)
                .ToList();
        }

        public ICollection<Payment> GetByContractIdRentPaymnet(int contractId)
        {
            return entities.Where(w => !w.IsDeleted && w.ContractId == contractId && w.Type == PaymentType.RentPayment)
                .OrderBy(l => l.Date)
                .ToList();
        }

        public IEnumerable<Payment> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate, int projectId)
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Include(e => e.Cash).Include(e => e.Chqeue)
                .Include(e => e.Transfer)
                .AsEnumerable()
                .Where(p => p.IsDeleted == false && p.Type == PaymentType.RentPayment &&
                             p.Contract.Unit.ProjectId == projectId 
                            ||
                             p.Date >= DateTime.Parse(startDate.ToShortDateString()) &&
                             p.Date <= DateTime.Parse(endDate.ToShortDateString())
                            ||
                            p.TypeOfPayment == TypeOfPayment.Cash &&
                             p.Cash.DateInsideAccount != null
                             &&
                             p.Cash.DateInsideAccount >= DateTime.Parse(startDate.ToShortDateString()) &&
                             p.Cash.DateInsideAccount <= DateTime.Parse(endDate.ToShortDateString())
                            ||
                            p.TypeOfPayment == TypeOfPayment.BankTransfer
                             && p.Transfer.DateOfCollect != null
                             &&
                             p.Transfer.DateOfCollect >= DateTime.Parse(startDate.ToShortDateString()) &&
                             p.Transfer.DateOfCollect <= DateTime.Parse(endDate.ToShortDateString())
                            ||
                            p.TypeOfPayment == TypeOfPayment.Cheque &&
                             p.Chqeue.DateInsideAccount != null
                             &&
                             p.Chqeue.DateInsideAccount >= DateTime.Parse(startDate.ToShortDateString()) &&
                             p.Chqeue.DateInsideAccount <= DateTime.Parse(endDate.ToShortDateString())
                ).OrderBy(l => l.CreateDate)
                .Where(l=>!l.IsDeleted).ToList();
        }

        public bool CheckAllPayments(int id)
        {
            var temp = entities.Where(c => c.ContractId == id && c.IsDeleted == false).ToList();
            bool falg = true;
            for (int i = 0; i < temp.Count; i++)
            {
                if (temp[i].State != State.ClearPayment)
                {
                    falg = false;
                    break;
                }
            }

            return falg;
        }

        public bool CheckPayment(int id)
        {
            var temp = entities.Where(c => c.ContractId == id && c.IsDeleted == false && c.Date <= DateTime.Now)
                .ToList();
            bool falg = true;
            for (int i = 0; i < temp.Count; i++)
            {
                if (temp[i].State != Models.Enums.State.ClearPayment)
                {
                    falg = false;
                    break;
                }
            }

            return falg;
        }

        public IEnumerable<CustomizeViewContractViewModel> FindPayment(Func<Payment, bool> p)
        {
            CustomizeViewContractViewModelCompare equalityComparer = new CustomizeViewContractViewModelCompare();
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p).OrderBy(o => o.CreateDate)
                .ToList()
                .Select(c => c.Contract.CustomizeContractModelToViewModel("")).Distinct(equalityComparer).ToList();
            //.Select(
            //c => new CustomizeViewContractViewModel()
            //{
            //    ContractId = c.ContractId,
            //    ContractState = c.Contract.ContractState,
            //    DepositType = c.Contract.Deposit.DepositType,
            //    EndDate = c.Contract.EndDate,
            //    NoOfPayments = c.Contract.NoOfPayments,
            //    TypeOfPayment = c.Contract.TypeOfPayment,
            //    StartDate = c.Contract.StartDate,
            //    Status = "",
            //    TawtheeqNo = c.Contract.TawtheeqNo,
            //    TenantId = c.Contract.TenantId,
            //    TenantName = c.Contract.Tenant.FirstName + " " + c.Contract.Tenant.LastName,
            //    UnitId = c.Contract.UnitId,
            //    UnitName = c.Contract.Unit.Name
            //}
            //).ToList();
        }

        public IEnumerable<Payment> GetAllPendingAndBouncePaymnets()
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p => p.IsDeleted == false && (p.State == State.BouncePayment ||
                                                     p.State == State.PendingPayment && p.Date <
                                                      DateTime.Parse(DateTime.Now.ToShortDateString())))
                .ToList();
        }

        public Payment GetPaymnetIncludeAll(int id)
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant).Include(e => e.Contract.Tenant.TenantIdentifications)
                .Include(e => e.Contract.Deposit).Include(e => e.Chqeue)
                .Include(e => e.Cash)
                .Include(e => e.Transfer)
                .FirstOrDefault(p => p.IsDeleted == false && p.Id == id);

        }

        public IEnumerable<Payment> GetAllPaymentsIncludeAllDetails()
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p => p.IsDeleted ==
                            false)
                .ToList();
        }

        public IEnumerable<Payment> GetAllPendingToToday()
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .AsEnumerable()
                .Where(p => p.IsDeleted ==
                            false && p.State == State.PendingPayment &&
                            p.Date <= DateTime.Parse(DateTime.Now.ToShortDateString()))
                .ToList();
        }


        public ICollection<Payment> GetByContractId(int id)
        {
            return entities.Where(w => !w.IsDeleted && w.ContractId == id).ToList();
        }

        public IEnumerable<Payment> GetRecentPaymentPayments()
        {
            return entities.Include(d => d.Contract).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public async Task<IReadOnlyList<Payment>> GetReceivedPaymentsForProjectsAsync(
            IReadOnlyCollection<int> projectIds) => await entities
            .AsNoTracking()
            .Include(payment => payment.Contract)
                .ThenInclude(contract => contract.Unit)
                    .ThenInclude(unit => unit.Project)
            .Include(payment => payment.Contract)
                .ThenInclude(contract => contract.Tenant)
            .Where(payment => !payment.IsDeleted
                              && payment.State == State.ClearPayment
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Unit.IsDeleted
                              && !payment.Contract.Unit.Project.IsDeleted
                              && projectIds.Contains(payment.Contract.Unit.ProjectId))
            .ToListAsync();

        //public bool IsExist(string name)
        //{
        //    return entities.Any(a => a. == name && a.IsDeleted == false);
        //}
    }
}
