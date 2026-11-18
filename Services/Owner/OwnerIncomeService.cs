using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;

namespace HossamFullAuth.Services.Owner;

public sealed class OwnerIncomeService : IOwnerIncomeService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentFinancialCollectionEvaluator _financialCollectionEvaluator;

    public OwnerIncomeService(
        IUnitOfWork unitOfWork,
        IPaymentFinancialCollectionEvaluator financialCollectionEvaluator)
    {
        _unitOfWork = unitOfWork;
        _financialCollectionEvaluator = financialCollectionEvaluator;
    }

    public async Task<OwnerIncomePortfolio> GetOwnerIncomeAsync(
        string applicationUserId,
        int? projectId = null,
        CancellationToken cancellationToken = default)
    {
        var candidates = await _unitOfWork.PaymentRepository
            .GetOwnerIncomePaymentCandidatesAsync(applicationUserId, projectId, cancellationToken);
        var evaluations = await _financialCollectionEvaluator.EvaluateManyAsync(
            candidates.Select(payment => payment.PaymentId).ToArray(),
            cancellationToken);
        var receivedPayments = candidates
            .Where(payment => evaluations.TryGetValue(payment.PaymentId, out var evaluation)
                              && evaluation.Status == FinancialCollectionStatus.Collected)
            .Select(payment => new
            {
                Payment = payment,
                Evaluation = evaluations[payment.PaymentId]
            });

        return new OwnerIncomePortfolio
        {
            Payments = receivedPayments
                .Select(payment =>
                {
                    return new OwnerIncomePayment
                    {
                        PaymentId = payment.Payment.PaymentId,
                        ProjectId = payment.Payment.ProjectId,
                        ProjectName = payment.Payment.ProjectName,
                        UnitName = payment.Payment.UnitName,
                        TenantName = payment.Payment.TenantName,
                        CollectionDate = payment.Evaluation.CollectionDate?.Date,
                        PropertyIncome = payment.Payment.Amount,
                        OwnershipPercentage = payment.Payment.OwnershipPercentage,
                        OwnerIncomeShare = CalculateShare(
                            payment.Payment.Amount,
                            payment.Payment.OwnershipPercentage)
                    };
                })
                .ToList()
        };
    }

    public static decimal CalculateShare(decimal propertyIncome, decimal ownershipPercentage) =>
        propertyIncome * ownershipPercentage / 100m;
}
