using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cheque.Interfaces
{
using Cheque = HossamFullAuth.Models.Entities.Cheque;
    public interface IChequeRepository : IRepository<Cheque>
    {
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardChequeSummary>> GetDashboardSummaryAsync(DateTime today, CancellationToken cancellationToken = default);
        IEnumerable<Cheque> GetRecentCheques();
        Cheque Get(int? chequeId);
        IReadOnlyList<Cheque> GetAllWithBankAccount();
        IReadOnlyList<Cheque> GetTrackedForBankBatch(IReadOnlyCollection<int> chequeIds);
        IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow> GetRelatedRecords(int chequeId);
        IReadOnlyDictionary<int, IReadOnlyList<ViewModels.Cheque.ChequeRelatedRecordRow>> GetRelatedRecordsForCheques(IReadOnlyCollection<int> chequeIds);
        ChequeFinancialLinks GetFinancialLinks(int chequeId);
        //bool InRelations(int id);
        //bool IsExist(string name);
    }

    public sealed record ChequeFinancialLinks(
        IReadOnlyList<Models.Entities.Payment> Payments,
        int DepositCount,
        int RefundCount);
}
