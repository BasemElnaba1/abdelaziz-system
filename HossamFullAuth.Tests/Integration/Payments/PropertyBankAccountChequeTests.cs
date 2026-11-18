using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class PropertyBankAccountChequeTests
{
    private static readonly DateTime ReceivedDate = new(2026, 8, 25);

    [Fact]
    public async Task NewContractCheque_UsesPropertyAccount()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var fixture = await SeedAsync(database.Context);

        var result = Service(database).Record(Submission(fixture.FirstPayment));
        database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var cheque = await database.Context.Cheques.AsNoTracking().SingleAsync();
        Assert.Equal(fixture.FirstAccountId, cheque.BankAccountsId);
    }

    [Fact]
    public async Task SubmittedBankAccountId_CannotOverridePropertyAccount()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var fixture = await SeedAsync(database.Context);
        var submission = Submission(fixture.FirstPayment);
        submission.Chqeue!.BankAccountsId = fixture.SecondAccountId;

        var result = Service(database).Record(submission);
        database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var cheque = await database.Context.Cheques.AsNoTracking().SingleAsync();
        Assert.Equal(fixture.FirstAccountId, cheque.BankAccountsId);
        Assert.NotEqual(fixture.SecondAccountId, cheque.BankAccountsId);
    }

    [Fact]
    public async Task DifferentProperties_CreateChequesInTheirOwnAccounts()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var fixture = await SeedAsync(database.Context);
        var service = Service(database);

        Assert.True(service.Record(Submission(fixture.FirstPayment)).Succeeded);
        database.Context.ChangeTracker.Clear();
        Assert.True(service.Record(Submission(fixture.SecondPayment)).Succeeded);
        database.Context.ChangeTracker.Clear();

        var accountsByNumber = await database.Context.Cheques.AsNoTracking()
            .ToDictionaryAsync(cheque => cheque.ChequeNo, cheque => cheque.BankAccountsId);
        Assert.Equal(fixture.FirstAccountId, accountsByNumber["PROPERTY-CHQ-1"]);
        Assert.Equal(fixture.SecondAccountId, accountsByNumber["PROPERTY-CHQ-2"]);
    }

    [Fact]
    public async Task PropertyWithoutBankAccount_CannotCreateCheque()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var fixture = await SeedAsync(database.Context, firstPropertyHasAccount: false);

        var result = Service(database).Record(Submission(fixture.FirstPayment));
        database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message == IPropertyBankAccountResolver.MissingAccountMessage);
        Assert.Empty(await database.Context.Cheques.AsNoTracking().ToListAsync());
        Assert.Null((await database.Context.Payments.AsNoTracking()
            .SingleAsync(payment => payment.Id == fixture.FirstPayment.Id)).ChqeueId);
    }

    [Fact]
    public async Task CreatingNewCheque_DoesNotRewriteHistoricalChequeAccountEvidence()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var fixture = await SeedAsync(database.Context);
        var historicalCheque = TestDataBuilder.Audit(new Cheque
        {
            BankName = "Historical Issuing Bank",
            ChequeNo = "HISTORICAL-001",
            ReceivedDate = ReceivedDate.AddYears(-1),
            DateInsideAccount = ReceivedDate.AddYears(-1),
            DateOfCollect = ReceivedDate.AddYears(-1).AddDays(2),
            Amount = 500m,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            Status = ChequeStatus.Withdrawn,
            BankAccountsId = fixture.SecondAccountId
        });
        var historicalPayment = PendingChequePayment(
            fixture.FirstPayment.ContractId, 500m, ReceivedDate.AddYears(-1), "HISTORICAL-001");
        historicalPayment.State = State.ClearPayment;
        historicalPayment.Chqeue = historicalCheque;
        database.Context.Payments.Add(historicalPayment);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        Assert.True(Service(database).Record(Submission(fixture.FirstPayment)).Succeeded);
        database.Context.ChangeTracker.Clear();

        var preserved = await database.Context.Cheques.AsNoTracking()
            .SingleAsync(cheque => cheque.ChequeNo == "HISTORICAL-001");
        Assert.Equal(fixture.SecondAccountId, preserved.BankAccountsId);
        var created = await database.Context.Cheques.AsNoTracking()
            .SingleAsync(cheque => cheque.ChequeNo == "PROPERTY-CHQ-1");
        Assert.Equal(fixture.FirstAccountId, created.BankAccountsId);
    }

    private static PaymentRecordingService Service(SqliteTestDatabase database) => new(
        database.UnitOfWork,
        new FakeFileStorageService(),
        new FixedCurrentUser(),
        NullLogger<PaymentRecordingService>.Instance,
        new PaymentFinancialCollectionEvaluator(database.Context),
        new PropertyBankAccountResolver(database.UnitOfWork));

    private static ViewPaymentViewModel Submission(Payment payment) => new()
    {
        Id = payment.Id,
        Version = payment.Version,
        Amount = payment.Amount,
        TypeOfPayment = TypeOfPayment.Cheque,
        Chqeue = new ViewChequeViewModel
        {
            Amount = payment.Amount,
            ReceivedDate = ReceivedDate,
            BankName = "Tenant Issuing Bank",
            ChequeNo = payment.Notes
        }
    };

    private static async Task<Fixture> SeedAsync(
        AppDbContext context,
        bool firstPropertyHasAccount = true)
    {
        await TestDataBuilder.SeedAuditUserAsync(context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Property Account Owner");
        context.Owners.Add(owner);
        await context.SaveChangesAsync();

        var firstAccount = Account(owner.Id, "Property One Account");
        var secondAccount = Account(owner.Id, "Property Two Account");
        context.BankAccounts.AddRange(firstAccount, secondAccount);
        await context.SaveChangesAsync();

        var first = await AddContractPaymentAsync(
            context, owner.Id, "Property One", firstPropertyHasAccount ? firstAccount.Id : null,
            "PROPERTY-CHQ-1");
        var second = await AddContractPaymentAsync(
            context, owner.Id, "Property Two", secondAccount.Id, "PROPERTY-CHQ-2");
        context.ChangeTracker.Clear();
        return new Fixture(firstAccount.Id, secondAccount.Id, first, second);
    }

    private static async Task<Payment> AddContractPaymentAsync(
        AppDbContext context,
        int ownerId,
        string propertyName,
        int? accountId,
        string chequeNumber)
    {
        var project = TestDataBuilder.Project(propertyName);
        project.OwnerId = ownerId;
        project.BankAccountsId = accountId;
        context.Projects.Add(project);
        await context.SaveChangesAsync();

        var unit = TestDataBuilder.Unit(project.Id, $"{propertyName}-UNIT", UnitState.Occupied);
        var tenant = TestDataBuilder.Tenant(Guid.NewGuid().ToString("N"));
        var deposit = TestDataBuilder.Deposit();
        context.AddRange(unit, tenant, deposit);
        await context.SaveChangesAsync();

        var contract = TestDataBuilder.Contract(
            unit.Id, tenant.Id, deposit.Id, new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        contract.TypeOfPayment = TypeOfPayment.Cheque;
        context.Contracts.Add(contract);
        await context.SaveChangesAsync();

        var payment = PendingChequePayment(contract.Id, 1_000m, new DateTime(2026, 8, 1), chequeNumber);
        context.Payments.Add(payment);
        await context.SaveChangesAsync();
        return payment;
    }

    private static Payment PendingChequePayment(
        int contractId,
        decimal amount,
        DateTime dueDate,
        string chequeNumber)
    {
        var payment = TestDataBuilder.Payment(contractId, amount, dueDate, State.PendingPayment);
        payment.TypeOfPayment = TypeOfPayment.Cheque;
        payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
        payment.Cash = null!;
        payment.CashId = null;
        payment.Transfer = null!;
        payment.TransferId = null;
        payment.Chqeue = null!;
        payment.ChqeueId = null;
        payment.Notes = chequeNumber;
        return payment;
    }

    private static BankAccounts Account(int ownerId, string name) => TestDataBuilder.Audit(new BankAccounts
    {
        AccountName = name,
        AccountValue = 10_000m
    });

    private sealed record Fixture(
        int FirstAccountId,
        int SecondAccountId,
        Payment FirstPayment,
        Payment SecondPayment);
}
