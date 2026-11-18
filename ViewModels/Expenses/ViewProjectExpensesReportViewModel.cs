using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public sealed record ProjectExpenseAmountRow(
        decimal Amount,
        int? UnitId,
        int? RequestSupplierId,
        bool IsContract,
        bool IsProjectRequest);

    public class ViewProjectExpensesReportViewModel
    {
        public int UnitId { get; set; }
        public string UnitNumber { get; set; }
        public decimal GeneralExpenses { get; set; }
        public decimal UnitExpenses { get; set; }
        public decimal TotalExpenses { get; set; }

        public decimal RefundMoneyExp { get; set; }
        public decimal NonRefundMoeyExp { get; set; }

    }
}
