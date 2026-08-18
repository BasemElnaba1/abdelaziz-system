using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Payment.Interfaces
{
using Contract = HossamFullAuth.Models.Entities.Contract;
using Payment = HossamFullAuth.Models.Entities.Payment;
    public interface IPaymentRepository : IRepository<Payment>
    {
        IEnumerable<Payment> GetRecentPaymentPayments();
        ICollection<Payment> GetByContractId(int id);
        bool CheckPayment(int id);
        bool CheckAllPayments(int id);
        IEnumerable<CustomizeViewContractViewModel> FindPayment(Func<Payment, bool> p);

        //bool IsExist(string name);
        IEnumerable<Payment> GetAllPendingAndBouncePaymnets();
        Payment GetPaymnetIncludeAll(int id);
        IEnumerable<Payment> GetAllPaymentsIncludeAllDetails();
        IEnumerable<Payment> GetAllPendingToToday();
        IEnumerable<Payment> GetAllPaymentsInDate(int month, int nowMonth,int ProjectId);

        IEnumerable<Payment> GetInRange(int id, DateTime from, DateTime to);
        ICollection<Payment> GetByContractIdRentPaymnet(int contractId);
        IEnumerable<Payment> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate, int projectId);
        Task<IReadOnlyList<Payment>> GetReceivedPaymentsForProjectsAsync(IReadOnlyCollection<int> projectIds);
    }
}
