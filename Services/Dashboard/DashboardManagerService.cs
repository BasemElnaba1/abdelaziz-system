using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Project;
using HossamFullAuth.Services.Unit;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Dashboard;

public sealed class DashboardManagerService : IDashboardManagerService
{
    private readonly IProjectManagerService _projectManagerService;
    private readonly IUnitManagerService _unitManagerService;
    private readonly IContractManagerService _contractManagerService;
    private readonly IPaymentManagerService _paymentManagerService;

    public DashboardManagerService(
        IProjectManagerService projectManagerService,
        IUnitManagerService unitManagerService,
        IContractManagerService contractManagerService,
        IPaymentManagerService paymentManagerService)
    {
        _projectManagerService = projectManagerService;
        _unitManagerService = unitManagerService;
        _contractManagerService = contractManagerService;
        _paymentManagerService = paymentManagerService;
    }

    public DashboardPageViewModel GetDashboard(string displayName, DateTime asOfDate)
    {
        var today = asOfDate.Date;
        var projects = _projectManagerService.GetAllProjects();
        var units = _unitManagerService.GetAllUnits();
        var contracts = _contractManagerService.GetAllContracts().ToList();
        var payments = _paymentManagerService.GetAllPaymentsIncludeAllDetails()
            .OfType<CustomizeViewPaymentViewModel>()
            .ToList();

        var occupied = units.Count(unit => unit.State == UnitState.Occupied);
        var vacant = units.Count(unit => unit.State == UnitState.Vacant);
        var activeContracts = contracts.Count(contract =>
            contract.ContractState == ContractState.New && contract.EndDate >= today);
        var collectedThisMonth = payments
            .Where(payment => payment.State == State.ClearPayment &&
                              payment.Date.Year == today.Year &&
                              payment.Date.Month == today.Month)
            .Sum(payment => payment.Amount);
        var occupancyRate = units.Count == 0 ? 0 : occupied * 100m / units.Count;

        var revenueAmounts = Enumerable.Range(0, 7)
            .Select(offset => new DateTime(today.Year, today.Month, 1).AddMonths(offset - 6))
            .Select(month => new
            {
                Month = month,
                Amount = payments.Where(payment =>
                        payment.State == State.ClearPayment &&
                        payment.Date.Year == month.Year &&
                        payment.Date.Month == month.Month)
                    .Sum(payment => payment.Amount)
            })
            .ToList();
        var maximumRevenue = revenueAmounts.Count == 0 ? 0 : revenueAmounts.Max(point => point.Amount);
        var revenue = revenueAmounts.Select(point => new DashboardRevenuePointModel(
                point.Month.ToString("MMM"),
                maximumRevenue <= 0 ? 0 : (int)Math.Round(point.Amount / maximumRevenue * 100),
                $"AED {point.Amount:N2}",
                point.Amount))
            .ToList();

        var recentActivity = payments
            .OrderByDescending(payment => payment.Date)
            .ThenByDescending(payment => payment.PaymnetId)
            .Take(5)
            .Select(payment => new DashboardActivityModel(
                $"{payment.ProjectName} / Unit {payment.UnitName}",
                payment.TenantName,
                payment.Type == PaymentType.VatPayment ? "VAT Payment" : "Rent Payment",
                payment.Date.ToString("dd MMM yyyy"),
                $"AED {payment.Amount:N2}",
                PaymentStatusLabel(payment, today),
                PaymentStatusVariant(payment, today),
                "Payment",
                payment.State == State.ClearPayment ? "GetPayment" : "Pay",
                payment.PaymnetId))
            .ToList();

        return new DashboardPageViewModel(
            displayName,
            DashboardNavigation.Create("Dashboard"),
            [
                new DashboardStatCardModel("Total Properties", projects.Count.ToString("N0"), "building", "bg-blue-100 text-blue-700", Controller: "Project", Action: "Index"),
                new DashboardStatCardModel("Occupied Units", occupied.ToString("N0"), "users", "bg-emerald-100 text-emerald-700", $"{occupancyRate:N1}%", Controller: "Unit", Action: "Index"),
                new DashboardStatCardModel("Active Contracts", activeContracts.ToString("N0"), "document", "bg-violet-100 text-violet-700", Controller: "Contract", Action: "Index"),
                new DashboardStatCardModel("Monthly Revenue", $"AED {collectedThisMonth:N2}", "wallet", "bg-amber-100 text-amber-700", Controller: "Payment", Action: "Index")
            ],
            new DashboardOccupancyModel(units.Count, occupied, vacant, 0),
            revenue,
            recentActivity);
    }

    private static string PaymentStatusLabel(CustomizeViewPaymentViewModel payment, DateTime today) =>
        payment.State switch
        {
            State.ClearPayment => "Paid",
            State.BouncePayment => "Bounced",
            State.CasePayment => "Case",
            _ when payment.Date.Date < today => "Overdue",
            _ => "Pending"
        };

    private static string PaymentStatusVariant(CustomizeViewPaymentViewModel payment, DateTime today) =>
        payment.State switch
        {
            State.ClearPayment => "green",
            State.BouncePayment or State.CasePayment => "red",
            _ when payment.Date.Date < today => "red",
            _ => "amber"
        };
}
