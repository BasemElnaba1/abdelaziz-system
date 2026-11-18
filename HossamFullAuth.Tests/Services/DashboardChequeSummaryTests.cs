using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Services;

public sealed class DashboardChequeSummaryTests
{
    [Fact]
    public async Task Summary_SeparatesStatusesAndExcludesDeletedAndFutureReceivedCheques()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var today = new DateTime(2026, 9, 5);
        Cheque Make(ChequeStatus status, decimal amount, bool deleted = false, int receivedOffset = 0) =>
            TestDataBuilder.Audit(new Cheque
            {
                Status = status, Amount = amount, IsDeleted = deleted,
                DateInsideAccount = status == ChequeStatus.Received ? null : today,
                DateOfCollect = status == ChequeStatus.Withdrawn ? today : null,
                ReturnedDate = status == ChequeStatus.Returned ? today : null,
                ReturnReason = status == ChequeStatus.Returned ? "Returned by bank" : "",
                ReceivedDate = today.AddDays(receivedOffset), BankName = "Test Bank", ChequeNo = "123",
                CopyAtt = "", DateOfCollectAtt = "", BankStateAtt = ""
            });
        database.Context.AddRange(
            Make(ChequeStatus.Withdrawn, 100), Make(ChequeStatus.Returned, 200),
            Make(ChequeStatus.Received, 300), Make(ChequeStatus.SentToBank, 400),
            Make(ChequeStatus.Received, 500, receivedOffset: 1),
            Make(ChequeStatus.Withdrawn, 600, deleted: true));
        await database.Context.SaveChangesAsync();
        var summaries = await database.UnitOfWork.ChequeRepository.GetDashboardSummaryAsync(today);
        Assert.Equal(3, summaries.Count);
        Assert.All(summaries, summary => Assert.Equal(1, summary.Count));
        Assert.Equal(100m, summaries.Single(summary => summary.Filter == "Withdrawn").Amount);
        Assert.Equal(200m, summaries.Single(summary => summary.Filter == "Returned").Amount);
        Assert.Equal(300m, summaries.Single(summary => summary.Filter == "ReadyForBank").Amount);
    }
}
