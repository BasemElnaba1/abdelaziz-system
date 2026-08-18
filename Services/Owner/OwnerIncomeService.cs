using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Services.Owner;

public sealed class OwnerIncomeService : IOwnerIncomeService
{
    private readonly IUnitOfWork _unitOfWork;

    public OwnerIncomeService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<OwnerIncomePortfolio> GetOwnerIncomeAsync(
        string applicationUserId,
        int? projectId = null)
    {
        var ownerships = (await _unitOfWork.OwnerRepository.GetPortalProjectOwnershipsAsync(
                applicationUserId,
                projectId))
            .ToDictionary(
                ownership => ownership.ProjectId,
                ownership => ownership.OwnershipPercentage);

        if (ownerships.Count == 0)
        {
            return new OwnerIncomePortfolio();
        }

        var ownedProjectIds = ownerships.Keys.ToList();
        var receivedPayments = await _unitOfWork.PaymentRepository
            .GetReceivedPaymentsForProjectsAsync(ownedProjectIds);

        return new OwnerIncomePortfolio
        {
            Payments = receivedPayments
                .Select(payment =>
                {
                    var projectId = payment.Contract.Unit.ProjectId;
                    var ownershipPercentage = ownerships[projectId];
                    return new OwnerIncomePayment
                    {
                        PaymentId = payment.Id,
                        ProjectId = projectId,
                        ProjectName = payment.Contract.Unit.Project.Name,
                        UnitName = payment.Contract.Unit.Name,
                        TenantName = payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                        Date = payment.Date,
                        PropertyIncome = payment.Amount,
                        OwnershipPercentage = ownershipPercentage,
                        OwnerIncomeShare = CalculateShare(payment.Amount, ownershipPercentage)
                    };
                })
                .ToList()
        };
    }

    public static decimal CalculateShare(decimal propertyIncome, decimal ownershipPercentage) =>
        propertyIncome * ownershipPercentage / 100m;
}
