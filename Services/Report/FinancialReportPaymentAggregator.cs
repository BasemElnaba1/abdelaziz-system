using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Report;

namespace HossamFullAuth.Services.Report;

/// <summary>
/// Shared, read-only report boundary. Renderers consume these evaluated facts
/// and never infer financial collection from Payment.State.
/// </summary>
internal sealed class FinancialReportPaymentAggregator(
    IPaymentFinancialCollectionEvaluator evaluator)
{
    public async Task<IReadOnlyDictionary<int, FinancialReportPaymentResult>> EvaluateManyAsync(
        IEnumerable<(int PaymentId, decimal Amount, DateTime DueDate)> candidates,
        CancellationToken cancellationToken = default)
    {
        var rows = candidates
            .GroupBy(candidate => candidate.PaymentId)
            .Select(group => group.First())
            .ToArray();
        var evaluations = await evaluator.EvaluateManyAsync(
            rows.Select(row => row.PaymentId).ToArray(),
            cancellationToken);

        return rows.ToDictionary(
            row => row.PaymentId,
            row => evaluations.TryGetValue(row.PaymentId, out var evaluation)
                ? new FinancialReportPaymentResult(
                    row.PaymentId,
                    row.Amount,
                    row.DueDate.Date,
                    evaluation.Status,
                    evaluation.CollectionDate?.Date,
                    evaluation.HasWarning)
                : new FinancialReportPaymentResult(
                    row.PaymentId,
                    row.Amount,
                    row.DueDate.Date,
                    FinancialCollectionStatus.ReviewRequired,
                    null,
                    true));
    }
}
