using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.TenantPortal;
using HossamFullAuth.ViewModels.UI;
using Microsoft.EntityFrameworkCore;
using ContractEntity = HossamFullAuth.Models.Entities.Contract;
using DepositEntity = HossamFullAuth.Models.Entities.Deposit;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Services.Tenant;

public sealed class TenantPortalDashboardService(
    AppDbContext context,
    ICurrentTenantService currentTenantService,
    IPaymentFinancialCollectionEvaluator financialCollectionEvaluator,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : ITenantPortalDashboardService
{
    public async Task<TenantPortalDashboardViewModel?> GetDashboardAsync(
        int? contractId = null,
        CancellationToken cancellationToken = default, string? list = null)
    {
        var tenant = await currentTenantService.GetCurrentTenantAsync(cancellationToken);
        if (tenant == null)
            return null;

        var today = DateTime.Today;
        var contracts = await context.Contracts.AsNoTracking()
            .Where(contract => !contract.IsDeleted && contract.TenantId == tenant.Id)
            .Include(contract => contract.Unit)
                .ThenInclude(unit => unit.Project)
            .Include(contract => contract.Deposit)
                .ThenInclude(deposit => deposit.Cash)
            .Include(contract => contract.Deposit)
                .ThenInclude(deposit => deposit.Cheque)
            .Include(contract => contract.Deposit)
                .ThenInclude(deposit => deposit.ChequeWithOutDate)
            .OrderByDescending(contract => contract.ContractState == ContractState.New
                                                   && contract.StartDate <= today
                                                   && contract.EndDate >= today)
            .ThenByDescending(contract => contract.ContractState == ContractState.New)
            .ThenByDescending(contract => contract.EndDate)
            .ThenByDescending(contract => contract.Id)
            .ToListAsync(cancellationToken);

        ContractEntity? selectedContract;
        if (contractId.HasValue)
        {
            selectedContract = contracts.SingleOrDefault(contract => contract.Id == contractId.Value);
            if (selectedContract == null)
                return null;
        }
        else
        {
            selectedContract = contracts.FirstOrDefault();
        }

        if (selectedContract == null)
        {
            return new TenantPortalDashboardViewModel(
                TenantName(tenant), [], null, TenantPortalPaymentSummaryViewModel.Empty,
                [], [], [], [], null, []);
        }

        var paymentQuery = context.Payments.AsNoTracking().Where(payment => !payment.IsDeleted && payment.ContractId == selectedContract.Id);
        if (list != null && pagination != null)
        {
            if (list == "cheques") paymentQuery = paymentQuery.Where(p => p.Chqeue != null && !p.Chqeue.IsDeleted);
            var q = pagination.Value("q").ToLower();
            if (q != "") paymentQuery = paymentQuery.Where(p => p.Id.ToString().Contains(q) || p.Chqeue != null && p.Chqeue.ChequeNo.ToLower().Contains(q));
            paymentQuery = await pagination.ApplyAsync(paymentQuery.OrderBy(p => p.Date).ThenBy(p => p.Id), cancellationToken);
        }
        var payments = await paymentQuery
            .Include(payment => payment.Cash)
            .Include(payment => payment.Transfer)
            .Include(payment => payment.Chqeue)
            .OrderBy(payment => payment.Date)
            .ThenBy(payment => payment.Id)
            .ToListAsync(cancellationToken);
        var evaluations = await financialCollectionEvaluator.EvaluateManyAsync(
            payments.Select(payment => payment.Id).ToArray(), cancellationToken);

        var paymentItems = payments.Select(payment => BuildPaymentItem(
                payment,
                EvaluationFor(payment, evaluations),
                today))
            .ToList();
        var rentQuery = from p in context.Payments.AsNoTracking()
                        join e in PaymentCollectionQuery.Build(context) on p.Id equals e.PaymentId
                        where !p.IsDeleted && p.ContractId == selectedContract.Id && p.Type == PaymentType.RentPayment
                        select new { p.Id, p.Amount, p.Date, e.Status };
        var collectedAmount = await rentQuery.Where(p => p.Status == FinancialCollectionStatus.Collected).SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0;
        var overdueAmount = await rentQuery.Where(p => p.Date < today && (p.Status == FinancialCollectionStatus.Outstanding || p.Status == FinancialCollectionStatus.Returned))
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0;
        var nextPayment = await rentQuery
            .Where(p => p.Status == FinancialCollectionStatus.Outstanding
                        || p.Status == FinancialCollectionStatus.AwaitingChequeClearance
                        || p.Status == FinancialCollectionStatus.Returned)
            .OrderBy(p => p.Date)
            .ThenBy(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var chequeItems = payments
            .Where(payment => payment.Chqeue != null && !payment.Chqeue.IsDeleted)
            .Select(payment => BuildChequeItem(payment))
            .OrderBy(item => item.DueDate)
            .ThenBy(item => item.ChequeId)
            .ToList();
        var activities = payments
            .Select(payment => BuildActivity(payment, EvaluationFor(payment, evaluations)))
            .Where(activity => activity != null)
            .Cast<TenantPortalActivityViewModel>()
            .OrderByDescending(activity => activity.Date)
            .Take(6)
            .ToList();
        var terminationDate = await context.Terminations.AsNoTracking()
            .Where(termination => !termination.IsDeleted && termination.ContractId == selectedContract.Id)
            .OrderByDescending(termination => termination.Date)
            .Select(termination => (DateTime?)termination.Date)
            .FirstOrDefaultAsync(cancellationToken);
        var contractSummary = BuildContractSummary(selectedContract, terminationDate, today);
        var paymentSummary = new TenantPortalPaymentSummaryViewModel(
            selectedContract.ContractAmount,
            collectedAmount,
            Math.Max(0, selectedContract.ContractAmount - collectedAmount),
            overdueAmount,
            nextPayment?.Date,
            nextPayment?.Amount);
        var returnedCount = await context.Payments.AsNoTracking().CountAsync(p => !p.IsDeleted && p.ContractId == selectedContract.Id
            && p.Chqeue != null && !p.Chqeue.IsDeleted && p.Chqeue.Status == ChequeStatus.Returned, cancellationToken);
        var alerts = BuildAlerts(contractSummary, paymentSummary, returnedCount, today);
        var options = contracts.Select(contract => new TenantPortalContractOptionViewModel(
                contract.Id,
                ContractNumber(contract),
                contract.Unit.Project.Name,
                contract.Unit.Name,
                ContractStatus(contract, today).Label,
                contract.Id == selectedContract.Id))
            .ToList();

        return new TenantPortalDashboardViewModel(
            TenantName(tenant),
            options,
            contractSummary,
            paymentSummary,
            paymentItems.Where(item => item.Status is "Pending" or "Overdue" or "Cheque Received" or "Awaiting Bank Clearance" or "Returned")
                .OrderBy(item => item.DueDate)
                .Take(5)
                .ToList(),
            paymentItems,
            chequeItems,
            activities,
            BuildDeposit(selectedContract.Deposit),
            alerts);
    }

    private static TenantPortalContractSummaryViewModel BuildContractSummary(
        ContractEntity contract,
        DateTime? terminationDate,
        DateTime today)
    {
        var status = ContractStatus(contract, today);
        var daysRemaining = (contract.EndDate.Date - today).Days;
        var remainingTerm = daysRemaining switch
        {
            < 0 => $"Expired {Math.Abs(daysRemaining)} day(s) ago",
            0 => "Ends today",
            < 61 => $"{daysRemaining} day(s) remaining",
            _ => $"{Math.Max(1, (int)Math.Ceiling(daysRemaining / 30.44m))} month(s) remaining"
        };
        return new TenantPortalContractSummaryViewModel(
            contract.Id,
            ContractNumber(contract),
            contract.Unit.Project.Name,
            contract.Unit.Name,
            contract.StartDate,
            contract.EndDate,
            contract.ContractAmount,
            contract.NoOfPayments > 0 ? contract.ContractAmount / contract.NoOfPayments : null,
            contract.NoOfPayments,
            contract.TypeOfPayment.ToString(),
            status.Label,
            status.Classes,
            remainingTerm,
            terminationDate);
    }

    private static TenantPortalPaymentItemViewModel BuildPaymentItem(
        PaymentEntity payment,
        FinancialCollectionEvaluation evaluation,
        DateTime today)
    {
        var badge = FinancialUiPresentation.Payment(
            evaluation.Status, payment.Date, today, payment.Chqeue?.Status);
        var days = (payment.Date.Date - today).Days;
        var dueLabel = evaluation.Status switch
        {
            FinancialCollectionStatus.Collected => "Collected",
            FinancialCollectionStatus.AwaitingChequeClearance => "Awaiting clearance",
            FinancialCollectionStatus.Returned => "Returned",
            FinancialCollectionStatus.FrozenLegal => "Frozen (Legal Action)",
            FinancialCollectionStatus.BadDebt => "Bad Debt",
            FinancialCollectionStatus.Voided => "Voided",
            FinancialCollectionStatus.ReviewRequired => "Requires review",
            _ when days < 0 => $"Overdue by {Math.Abs(days)} day(s)",
            _ when days == 0 => "Due today",
            _ when days <= 14 => $"Due soon · {days} day(s)",
            _ => $"Due in {days} day(s)"
        };
        return new TenantPortalPaymentItemViewModel(
            payment.Id,
            payment.Date,
            payment.Amount,
            PaymentMethod(payment),
            FinancialUiPresentation.PaymentType(payment.Type),
            badge.Label,
            badge.Classes,
            dueLabel,
            days)
        {
            CollectionStatus = evaluation.Status,
            ChequeNumber = payment.TypeOfPayment == TypeOfPayment.Cheque
                ? payment.Chqeue?.ChequeNo ?? payment.ScheduledChequeNumber : null,
            ReturnReason = payment.Chqeue?.ReturnReason
        };
    }

    private static TenantPortalChequeItemViewModel BuildChequeItem(PaymentEntity payment)
    {
        var cheque = payment.Chqeue!;
        var badge = FinancialUiPresentation.Cheque(cheque.Status);
        return new TenantPortalChequeItemViewModel(
            cheque.Id,
            cheque.ChequeNo,
            cheque.BankName,
            cheque.Amount,
            payment.Date,
            badge.Label,
            badge.Classes,
            cheque.ReturnedDate,
            string.IsNullOrWhiteSpace(cheque.ReturnReason) ? null : cheque.ReturnReason);
    }

    private static TenantPortalActivityViewModel? BuildActivity(
        PaymentEntity payment,
        FinancialCollectionEvaluation evaluation)
    {
        if (payment.TypeOfPayment == TypeOfPayment.Cheque && payment.Chqeue != null)
        {
            var cheque = payment.Chqeue;
            var badge = FinancialUiPresentation.Cheque(cheque.Status);
            var date = cheque.Status switch
            {
                ChequeStatus.Returned => cheque.ReturnedDate,
                ChequeStatus.Withdrawn => cheque.DateOfCollect ?? evaluation.CollectionDate,
                ChequeStatus.SentToBank => cheque.DateInsideAccount,
                _ => cheque.ReceivedDate
            };
            var chequeDescription = cheque.Status switch
            {
                ChequeStatus.Returned => "Cheque returned",
                ChequeStatus.Withdrawn => "Cheque withdrawn",
                ChequeStatus.SentToBank => "Cheque sent to bank",
                _ => "Cheque received"
            };
            return date.HasValue
                ? new TenantPortalActivityViewModel(date.Value, chequeDescription, payment.Amount, badge.Label, badge.Classes)
                : null;
        }

        if (evaluation.Status != FinancialCollectionStatus.Collected)
            return null;

        var collectionBadge = FinancialUiPresentation.Collection(evaluation.Status);
        var activityDate = evaluation.CollectionDate ?? payment.Date;
        var description = payment.TypeOfPayment == TypeOfPayment.Cash
            ? "Cash payment received"
            : "Bank transfer received";
        return new TenantPortalActivityViewModel(
            activityDate, description, payment.Amount, collectionBadge.Label, collectionBadge.Classes);
    }

    private static TenantPortalDepositViewModel? BuildDeposit(DepositEntity? deposit)
    {
        if (deposit == null || deposit.IsDeleted)
            return null;

        return deposit.DepositType switch
        {
            DepositType.Cash when deposit.Cash is { IsDeleted: false } cash => new(
                cash.Amount,
                "Cash",
                cash.DateInsideAccount.HasValue ? "Deposited" : "Received",
                cash.DateInsideAccount.HasValue
                    ? "bg-emerald-50 text-emerald-700"
                    : "bg-blue-50 text-blue-700"),
            DepositType.Cheque when deposit.Cheque is { IsDeleted: false } cheque => new(
                cheque.Amount,
                $"Cheque · {cheque.ChequeNo}",
                FinancialUiPresentation.Cheque(cheque.Status).Label,
                FinancialUiPresentation.Cheque(cheque.Status).Classes),
            DepositType.ChequeWithOutDate when deposit.ChequeWithOutDate is { IsDeleted: false } held => new(
                held.Amount,
                "Undated cheque",
                held.DateInsideAccount.HasValue ? "Deposited" : "Held",
                held.DateInsideAccount.HasValue
                    ? "bg-emerald-50 text-emerald-700"
                    : "bg-blue-50 text-blue-700"),
            _ => null
        };
    }

    private static IReadOnlyList<TenantPortalAlertViewModel> BuildAlerts(
        TenantPortalContractSummaryViewModel contract,
        TenantPortalPaymentSummaryViewModel payments,
        int returnedCount,
        DateTime today)
    {
        var alerts = new List<TenantPortalAlertViewModel>();
        var contractDays = (contract.EndDate.Date - today).Days;
        if (contract.Status == "Expired")
            alerts.Add(new("Contract expired", $"The selected contract ended on {contract.EndDate:dd MMM yyyy}.", "border-red-200 bg-red-50 text-red-800"));
        else if (contract.Status == "Expiring Soon")
            alerts.Add(new("Contract expiring soon", $"The selected contract ends in {contractDays} day(s).", "border-amber-200 bg-amber-50 text-amber-800"));

        if (payments.OverdueAmount > 0)
            alerts.Add(new("Payment overdue", $"AED {payments.OverdueAmount:N2} is overdue for this contract.", "border-red-200 bg-red-50 text-red-800"));
        else if (payments.NextPaymentDue.HasValue)
        {
            var dueDays = (payments.NextPaymentDue.Value.Date - today).Days;
            if (dueDays is >= 0 and <= 14)
                alerts.Add(new("Payment due soon", $"AED {payments.NextPaymentAmount:N2} is due on {payments.NextPaymentDue:dd MMM yyyy}.", "border-amber-200 bg-amber-50 text-amber-800"));
        }

        if (returnedCount > 0)
            alerts.Add(new("Cheque returned", $"{returnedCount} cheque(s) require attention.", "border-red-200 bg-red-50 text-red-800"));
        return alerts;
    }

    private static (string Label, string Classes) ContractStatus(ContractEntity contract, DateTime today) =>
        contract.ContractState switch
        {
            ContractState.Terminate => ("Terminated", "bg-red-50 text-red-700"),
            ContractState.Close => ("Closed", "bg-slate-100 text-slate-700"),
            ContractState.Case => ("Case", "bg-slate-200 text-slate-700"),
            ContractState.LegalAction => ("Legal Action", "bg-amber-50 text-amber-800"),
            ContractState.EarlyTerminated => ("Early Terminated", "bg-slate-100 text-slate-700"),
            ContractState.ReNew => ("Renewed", "bg-blue-50 text-blue-700"),
            _ when contract.EndDate.Date < today => ("Expired", "bg-red-50 text-red-700"),
            _ when contract.EndDate.Date <= today.AddDays(60) => ("Expiring Soon", "bg-amber-50 text-amber-800"),
            _ => ("Active", "bg-emerald-50 text-emerald-700")
        };

    private static FinancialCollectionEvaluation EvaluationFor(
        PaymentEntity payment,
        IReadOnlyDictionary<int, FinancialCollectionEvaluation> evaluations) =>
        evaluations.TryGetValue(payment.Id, out var evaluation)
            ? evaluation
            : new FinancialCollectionEvaluation(
                payment.Id,
                FinancialCollectionStatus.ReviewRequired,
                "PAYMENT_EVALUATION_MISSING",
                "Financial state requires review.");

    private static string PaymentMethod(PaymentEntity payment) => payment.TypeOfPayment switch
    {
        TypeOfPayment.Cheque when payment.Chqeue != null => $"Cheque · {payment.Chqeue.ChequeNo}",
        TypeOfPayment.BankTransfer => "Bank transfer",
        _ => "Cash"
    };

    private static string ContractNumber(ContractEntity contract) =>
        string.IsNullOrWhiteSpace(contract.TawtheeqNo) ? $"Contract #{contract.Id}" : contract.TawtheeqNo;

    private static string TenantName(Models.Entities.Tenant tenant) =>
        $"{tenant.FirstName} {tenant.LastName}".Trim();
}
