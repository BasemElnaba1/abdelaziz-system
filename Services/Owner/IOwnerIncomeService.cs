namespace HossamFullAuth.Services.Owner;

public interface IOwnerIncomeService
{
    Task<OwnerIncomePortfolio> GetOwnerIncomeAsync(
        string applicationUserId,
        int? projectId = null,
        CancellationToken cancellationToken = default);
}

public sealed class OwnerIncomePortfolio
{
    public IReadOnlyList<OwnerIncomePayment> Payments { get; init; } = [];

    public decimal TotalPropertyIncome => Payments.Sum(payment => payment.PropertyIncome);

    public decimal TotalOwnerIncomeShare => Payments.Sum(payment => payment.OwnerIncomeShare);

    public int UnknownCollectionDateCount =>
        Payments.Count(payment => !payment.CollectionDate.HasValue);

    public decimal UnknownCollectionDatePropertyIncome => Payments
        .Where(payment => !payment.CollectionDate.HasValue)
        .Sum(payment => payment.PropertyIncome);

    public decimal UnknownCollectionDateOwnerIncomeShare => Payments
        .Where(payment => !payment.CollectionDate.HasValue)
        .Sum(payment => payment.OwnerIncomeShare);
}

public sealed class OwnerIncomePayment
{
    public int PaymentId { get; init; }
    public int ProjectId { get; init; }
    public string ProjectName { get; init; } = string.Empty;
    public string UnitName { get; init; } = string.Empty;
    public string TenantName { get; init; } = string.Empty;
    public DateTime? CollectionDate { get; init; }
    public decimal PropertyIncome { get; init; }
    public decimal OwnershipPercentage { get; init; }
    public decimal OwnerIncomeShare { get; init; }
}
