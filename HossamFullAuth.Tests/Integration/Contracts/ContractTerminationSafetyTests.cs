using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Termination;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed class ContractTerminationSafetyTests
{
    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    [InlineData(TypeOfPayment.Cheque)]
    public async Task Termination_CreatesOnlyPendingV2AdjustmentWithoutReusingFinancialMethod(
        TypeOfPayment method)
    {
        await using var scenario = await TerminationScenario.CreateAsync(method);
        var before = await scenario.ExistingPayment();
        var originalVersion = before.Version;
        var originalCashId = before.CashId;
        var originalTransferId = before.TransferId;
        var originalChequeId = before.ChqeueId;

        var result = scenario.Service().TerminateContract(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var payments = await scenario.Database.Context.Payments
            .Include(payment => payment.Cash)
            .Include(payment => payment.Transfer)
            .Include(payment => payment.Chqeue)
            .OrderBy(payment => payment.Id)
            .ToListAsync();
        Assert.Equal(2, payments.Count);

        var unchanged = payments.Single(payment => payment.Id == scenario.ExistingPaymentId);
        Assert.False(unchanged.IsDeleted);
        Assert.Equal(State.ClearPayment, unchanged.State);
        Assert.Equal(TerminationScenario.ExistingPaymentAmount, unchanged.Amount);
        Assert.Equal(originalVersion, unchanged.Version);
        Assert.Equal(originalCashId, unchanged.CashId);
        Assert.Equal(originalTransferId, unchanged.TransferId);
        Assert.Equal(originalChequeId, unchanged.ChqeueId);

        var adjustment = payments.Single(payment => payment.Id != scenario.ExistingPaymentId);
        Assert.Equal(State.PendingPayment, adjustment.State);
        Assert.Equal(PaymentWorkflowGeneration.V2, adjustment.WorkflowGeneration);
        Assert.Equal(PaymentType.RentPayment, adjustment.Type);
        Assert.Equal(method, adjustment.TypeOfPayment);
        Assert.True(adjustment.Amount > 0);
        Assert.Null(adjustment.CashId);
        Assert.Null(adjustment.TransferId);
        Assert.Null(adjustment.ChqeueId);
        Assert.Null(adjustment.Cash);
        Assert.Null(adjustment.Transfer);
        Assert.Null(adjustment.Chqeue);

        Assert.Equal(1, await scenario.MethodCount(method));
        Assert.Empty(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(TerminationScenario.InitialAccountValue, await scenario.AccountValue());
        Assert.All(await scenario.Database.Context.Refunds.ToListAsync(), refund =>
        {
            Assert.Null(refund.CashId);
            Assert.Null(refund.TransferId);
            Assert.Null(refund.ChqeueId);
        });

        AssertNoSharedMethod(payments, payment => payment.CashId);
        AssertNoSharedMethod(payments, payment => payment.TransferId);
        AssertNoSharedMethod(payments, payment => payment.ChqeueId);
    }

    [Fact]
    public async Task Termination_WhenPersistenceFails_RollsBackContractPaymentAndAccountChanges()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var scenario = await TerminationScenario.CreateAsync(
            TypeOfPayment.Cash,
            failure);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() =>
            scenario.Service().TerminateContract(scenario.Submission()));
        scenario.Database.Context.ChangeTracker.Clear();

        var contract = await scenario.Database.Context.Contracts.SingleAsync();
        var payment = await scenario.ExistingPayment();
        Assert.Equal(ContractState.New, contract.ContractState);
        Assert.Equal(TerminationScenario.ContractAmount, contract.ContractAmount);
        Assert.Equal(TerminationScenario.ContractEnd, contract.EndDate);
        Assert.Equal(State.ClearPayment, payment.State);
        Assert.False(payment.IsDeleted);
        Assert.Single(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Terminations.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Refunds.ToListAsync());
        Assert.Empty(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(UnitState.Occupied,
            await scenario.Database.Context.Units.Select(unit => unit.State).SingleAsync());
        Assert.Equal(TerminationScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task Termination_ExistingCollectedPaymentBeforeTermination_RemainsUnchanged(
        TypeOfPayment method)
    {
        await using var scenario = await TerminationScenario.CreateAsync(
            method,
            paymentBeforeTermination: true);
        var before = await scenario.ExistingPayment();

        var result = scenario.Service().TerminateContract(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var after = await scenario.ExistingPayment();
        Assert.False(after.IsDeleted);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(before.State, after.State);
        Assert.Equal(before.Amount, after.Amount);
        Assert.Equal(before.Date, after.Date);
        Assert.Equal(before.CashId, after.CashId);
        Assert.Equal(before.TransferId, after.TransferId);
        Assert.Single(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Empty(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(TerminationScenario.InitialAccountValue, await scenario.AccountValue());
    }

    private static void AssertNoSharedMethod(
        IEnumerable<Payment> payments,
        Func<Payment, int?> selector)
    {
        Assert.DoesNotContain(
            payments.Select(selector).Where(id => id.HasValue).GroupBy(id => id),
            group => group.Count() > 1);
    }

    private sealed class TerminationScenario : IAsyncDisposable
    {
        public const decimal InitialAccountValue = 7_500;
        public const decimal ContractAmount = 12_000;
        public const decimal ExistingPaymentAmount = 12_000;
        public static readonly DateTime ContractStart = new(2026, 1, 1);
        public static readonly DateTime ContractEnd = new(2026, 12, 31);
        public static readonly DateTime TerminationDate = new(2026, 2, 1);
        private static readonly DateTime ExistingPaymentDate = new(2026, 12, 1);

        private TerminationScenario(
            SqliteTestDatabase database,
            int contractId,
            int existingPaymentId,
            int bankAccountId)
        {
            Database = database;
            ContractId = contractId;
            ExistingPaymentId = existingPaymentId;
            BankAccountId = bankAccountId;
        }

        public SqliteTestDatabase Database { get; }
        public int ContractId { get; }
        public int ExistingPaymentId { get; }
        private int BankAccountId { get; }

        public static async Task<TerminationScenario> CreateAsync(
            TypeOfPayment method,
            IInterceptor? interceptor = null,
            bool paymentBeforeTermination = false)
        {
            var setup = await SqliteTestDatabase.CreateAsync(
                interceptor == null ? null : [interceptor]);
            await TestDataBuilder.SeedAuditUserAsync(setup.Context);

            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Termination Owner");
            setup.Context.Owners.Add(owner);
            await setup.Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Termination Account",
                AccountValue = InitialAccountValue,
            });
            setup.Context.BankAccounts.Add(account);
            await setup.Context.SaveChangesAsync();
            var project = TestDataBuilder.Project("Termination Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = account.Id;
            setup.Context.Projects.Add(project);
            await setup.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "TERM-1", UnitState.Occupied);
            var tenant = TestDataBuilder.Tenant("termination");
            var deposit = TestDataBuilder.Deposit();
            setup.Context.AddRange(unit, tenant, deposit);
            await setup.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id,
                tenant.Id,
                deposit.Id,
                ContractStart,
                ContractEnd,
                ContractAmount);
            contract.TypeOfPayment = method;
            setup.Context.Contracts.Add(contract);
            await setup.Context.SaveChangesAsync();

            var payment = TestDataBuilder.Payment(
                contract.Id,
                ExistingPaymentAmount,
                paymentBeforeTermination ? ContractStart.AddDays(14) : ExistingPaymentDate,
                State.ClearPayment);
            payment.TypeOfPayment = method;
            payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
            payment.Cash = null!;
            payment.CashId = null;
            AttachMethod(payment, method);
            setup.Context.Payments.Add(payment);
            await setup.Context.SaveChangesAsync();
            setup.Context.ChangeTracker.Clear();

            return new TerminationScenario(setup, contract.Id, payment.Id, account.Id);
        }

        public CreateTerminationViewModel Submission() => new()
        {
            ContractId = ContractId,
            Date = TerminationDate,
            TerminationDetails = "Safety Fix A test"
        };

        public ContractManagerService Service() => new(
            Database.UnitOfWork,
            new StubTaxPaymentManager(),
            new FakeFileStorageService(),
            NullLogger<ContractManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            new ContractScheduleService(Database.UnitOfWork));

        public Task<Payment> ExistingPayment() => Database.Context.Payments
            .SingleAsync(payment => payment.Id == ExistingPaymentId);

        public Task<decimal> AccountValue() => Database.Context.BankAccounts
            .Where(account => account.Id == BankAccountId)
            .Select(account => account.AccountValue)
            .SingleAsync();

        public Task<int> MethodCount(TypeOfPayment method) => method switch
        {
            TypeOfPayment.Cash => Database.Context.Cash.CountAsync(),
            TypeOfPayment.BankTransfer => Database.Context.Transfers.CountAsync(),
            TypeOfPayment.Cheque => Database.Context.Cheques.CountAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        private static void AttachMethod(Payment payment, TypeOfPayment method)
        {
            switch (method)
            {
                case TypeOfPayment.Cash:
                    payment.Cash = TestDataBuilder.Audit(new Cash
                    {
                        Amount = ExistingPaymentAmount,
                        ReceivedDate = ExistingPaymentDate,
                        DateInsideAccount = ExistingPaymentDate,
                        BankStateAtt = string.Empty,
                        DepositRecAtt = string.Empty
                    });
                    break;
                case TypeOfPayment.BankTransfer:
                    payment.Transfer = TestDataBuilder.Audit(new Transfer
                    {
                        Amount = ExistingPaymentAmount,
                        DateOfCollect = ExistingPaymentDate,
                        BankStateAtt = string.Empty,
                        TransferApprovalAtt = string.Empty
                    });
                    break;
                case TypeOfPayment.Cheque:
                    payment.Chqeue = TestDataBuilder.Audit(new Cheque
                    {
                        Amount = ExistingPaymentAmount,
                        ReceivedDate = ExistingPaymentDate,
                        Status = ChequeStatus.Received,
                        BankName = "Termination Test Bank",
                        ChequeNo = "TERM-CHEQUE-1",
                        BankStateAtt = string.Empty,
                        CopyAtt = string.Empty,
                        DateOfCollectAtt = string.Empty,
                        ReturnReason = string.Empty
                    });
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(method));
            }
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
