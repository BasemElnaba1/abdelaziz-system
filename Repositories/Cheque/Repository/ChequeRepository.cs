using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Cheque.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cheque.Repository
{
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using ContractEntity = HossamFullAuth.Models.Entities.Contract;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;
    public class ChequeRepository : Repository<Cheque>, IChequeRepository
    {
        public ChequeRepository(DbContext context) : base(context)
        {
        }

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardChequeSummary>> GetDashboardSummaryAsync(
            DateTime today, CancellationToken cancellationToken = default)
        {
            var rows = await entities.AsNoTracking().Where(cheque => !cheque.IsDeleted)
                .Select(cheque => new
                {
                    cheque.Status, cheque.Amount, cheque.ReceivedDate, cheque.ChequeBankBatchId,
                    DueDate = _context.Set<PaymentEntity>().Where(payment => !payment.IsDeleted
                        && !payment.Contract.IsDeleted && payment.ChqeueId == cheque.Id)
                        .Select(payment => (DateTime?)payment.Date).Min()
                }).ToListAsync(cancellationToken);
            var cleared = rows.Where(row => row.Status == Models.Enums.ChequeStatus.Withdrawn).ToList();
            var returned = rows.Where(row => row.Status == Models.Enums.ChequeStatus.Returned).ToList();
            var ready = rows.Where(row => row.Status == Models.Enums.ChequeStatus.Received
                && !row.ChequeBankBatchId.HasValue && row.ReceivedDate.Date <= today.Date
                && (!row.DueDate.HasValue || row.DueDate.Value.Date <= today.Date.AddDays(30))).ToList();
            return [
                new("Cleared Cheques", "Withdrawn", cleared.Count, cleared.Sum(row => row.Amount)),
                new("Returned Cheques", "Returned", returned.Count, returned.Sum(row => row.Amount)),
                new("Ready to Submit to Bank", "ReadyForBank", ready.Count, ready.Sum(row => row.Amount))
            ];
        }

        public Cheque Get(int? chequeId)
        {
            return entities.Include(cheque => cheque.BankAccounts)
                .Include(cheque => cheque.BankBatch)
                .Include(cheque => cheque.OriginalCheque)
                .Include(cheque => cheque.ReplacementCheques.Where(r => !r.IsDeleted))
                .Include(cheque => cheque.Settlements.Where(s => !s.IsDeleted))
                    .ThenInclude(settlement => settlement.TargetBankAccount)
                .Include(cheque => cheque.Settlements.Where(s => !s.IsDeleted))
                    .ThenInclude(settlement => settlement.ReplacementCheque)
                .AsSplitQuery()
                .SingleOrDefault(cheque => cheque.Id == chequeId);
        }

        public IReadOnlyList<Cheque> GetAllWithBankAccount() => entities.AsNoTracking()
            .Include(cheque => cheque.BankAccounts)
            .Include(cheque => cheque.BankBatch)
            .Include(cheque => cheque.OriginalCheque)
            .Include(cheque => cheque.ReplacementCheques.Where(r => !r.IsDeleted))
            .Include(cheque => cheque.Settlements.Where(s => !s.IsDeleted))
                .ThenInclude(settlement => settlement.TargetBankAccount)
            .Include(cheque => cheque.Settlements.Where(s => !s.IsDeleted))
                .ThenInclude(settlement => settlement.ReplacementCheque)
            .Where(cheque => !cheque.IsDeleted)
            .AsSplitQuery()
            .ToList();

        public IReadOnlyList<Cheque> GetTrackedForBankBatch(IReadOnlyCollection<int> chequeIds) => entities
            .Where(cheque => chequeIds.Contains(cheque.Id) && !cheque.IsDeleted)
            .ToList();

        public IReadOnlyDictionary<int, IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow>> GetRelatedRecordsForCheques(IReadOnlyCollection<int> chequeIds)
        {
            if (chequeIds.Count == 0) return new Dictionary<int, IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow>>();

            var distinctIds = chequeIds.Distinct().ToArray();
            var lineage = entities.AsNoTracking()
                .Where(c => !c.IsDeleted && (distinctIds.Contains(c.Id) || c.OriginalChequeId.HasValue))
                .Select(c => new { c.Id, c.OriginalChequeId })
                .ToDictionary(c => c.Id, c => c.OriginalChequeId);

            var rootByChequeId = new Dictionary<int, int>();
            var lookupChequeIds = new HashSet<int>(distinctIds);
            foreach (var chequeId in distinctIds)
            {
                var current = chequeId;
                var visited = new HashSet<int>();
                while (lineage.TryGetValue(current, out var parentId) && parentId.HasValue && visited.Add(current))
                {
                    current = parentId.Value;
                }
                if (current != chequeId)
                {
                    rootByChequeId[chequeId] = current;
                    lookupChequeIds.Add(current);
                }
            }

            var lookupArray = lookupChequeIds.ToArray();
            var replacementDueDates = rootByChequeId.Count == 0
                ? new Dictionary<int, DateTime>()
                : _context.Set<Models.Entities.ChequeSettlement>().AsNoTracking()
                    .Where(s => !s.IsDeleted && s.ReplacementChequeId.HasValue && distinctIds.Contains(s.ReplacementChequeId.Value))
                    .Select(s => new { ReplacementChequeId = s.ReplacementChequeId!.Value, s.PaymentDate })
                    .ToDictionary(s => s.ReplacementChequeId, s => s.PaymentDate);

            var payments = _context.Set<PaymentEntity>().AsNoTracking()
                .Where(payment => !payment.IsDeleted && !payment.Contract.IsDeleted
                    && payment.ChqeueId.HasValue && lookupArray.Contains(payment.ChqeueId.Value))
                .Select(payment => new
                {
                    ChequeId = payment.ChqeueId!.Value,
                    Record = new ViewModels.Cheque.ChequeRelatedRecordRow(payment.Id, payment.ContractId,
                        payment.Contract.InvoiceNo, payment.Contract.TenantId,
                        payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                        payment.Contract.Unit.Project.Name, payment.Contract.Unit.Name, payment.Date)
                }).ToList();
            var deposits = _context.Set<ContractEntity>().AsNoTracking()
                .Where(contract => !contract.IsDeleted && contract.Deposit.ChequeId.HasValue
                    && lookupArray.Contains(contract.Deposit.ChequeId.Value))
                .Select(contract => new
                {
                    ChequeId = contract.Deposit.ChequeId!.Value,
                    Record = new ViewModels.Cheque.ChequeRelatedRecordRow(null, contract.Id, contract.InvoiceNo,
                        contract.TenantId, contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                        contract.Unit.Project.Name, contract.Unit.Name, null)
                }).ToList();

            var directByCheque = payments.Concat(deposits.Where(deposit => !payments.Any(payment =>
                    payment.ChequeId == deposit.ChequeId && payment.Record.ContractId == deposit.Record.ContractId)))
                .GroupBy(item => item.ChequeId)
                .ToDictionary(group => group.Key,
                    group => (IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow>)group.Select(item => item.Record).ToList());

            var result = new Dictionary<int, IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow>>();
            foreach (var chequeId in distinctIds)
            {
                if (directByCheque.TryGetValue(chequeId, out var directRecords))
                {
                    result[chequeId] = directRecords;
                    continue;
                }

                if (rootByChequeId.TryGetValue(chequeId, out var rootId)
                    && directByCheque.TryGetValue(rootId, out var inheritedRecords))
                {
                    var dueDate = replacementDueDates.TryGetValue(chequeId, out var replacementDate)
                        ? (DateTime?)replacementDate
                        : null;
                    result[chequeId] = inheritedRecords
                        .Select(record => record with { DueDate = dueDate ?? record.DueDate })
                        .ToList();
                }
            }

            return result;
        }

        public IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow> GetRelatedRecords(int chequeId)
        {
            return GetRelatedRecordsForCheques([chequeId]).GetValueOrDefault(chequeId) ?? [];
        }

        public ChequeFinancialLinks GetFinancialLinks(int chequeId)
        {
            var payments = _context.Set<PaymentEntity>()
                .Where(payment => !payment.IsDeleted && payment.ChqeueId == chequeId)
                .ToList();
            var depositCount = _context.Set<Models.Entities.Deposit>()
                .Count(deposit => !deposit.IsDeleted && deposit.ChequeId == chequeId);
            var refundCount = _context.Set<Models.Entities.Refunds>()
                .Count(refund => !refund.IsDeleted && refund.ChqeueId == chequeId);
            return new ChequeFinancialLinks(payments, depositCount, refundCount);
        }

        public IEnumerable<Cheque> GetRecentCheques()
        {
            return entities.AsNoTracking()
                .Include(cheque => cheque.BankAccounts)
                .Where(cheque => !cheque.IsDeleted)
                .OrderByDescending(cheque => cheque.CreateDate)
                .ToList();
        }

        //public bool InRelations(int id)
        //{
        //    return entities.Where(p => p.Id == id && p.IsDeleted == false).FirstOrDefault().Projects.Where(pro=>pro.IsDeleted==false).ToList().Count > 0;
        //}
        //public bool IsExist(string name)
        //{
        //    return entities.Any(a => a.Name == name && a.IsDeleted == false);
        //}
    }
}
