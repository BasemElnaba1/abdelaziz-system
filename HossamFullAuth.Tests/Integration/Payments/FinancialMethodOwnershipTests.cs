using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class FinancialMethodOwnershipTests
{
    [Fact]
    public async Task OneCashRecord_CannotBelongToTwoPayments()
    {
        await using var scenario = await OwnershipScenario.CreateAsync();
        var cash = TestDataBuilder.Audit(new Cash
        {
            Amount = 1_000m,
            ReceivedDate = new DateTime(2026, 8, 1),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        scenario.Database.Context.Payments.Add(scenario.Payment(TypeOfPayment.Cash, cash: cash));
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        scenario.Database.Context.Payments.Add(scenario.Payment(TypeOfPayment.Cash, cashId: cash.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task OneTransferRecord_CannotBelongToTwoPayments()
    {
        await using var scenario = await OwnershipScenario.CreateAsync();
        var transfer = TestDataBuilder.Audit(new Transfer
        {
            Amount = 1_000m,
            DateOfCollect = new DateTime(2026, 8, 1),
            TransferApprovalAtt = string.Empty,
            BankStateAtt = string.Empty
        });
        scenario.Database.Context.Payments.Add(scenario.Payment(TypeOfPayment.BankTransfer, transfer: transfer));
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        scenario.Database.Context.Payments.Add(scenario.Payment(
            TypeOfPayment.BankTransfer,
            transferId: transfer.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task OneChequeRecord_CannotBelongToTwoPayments()
    {
        await using var scenario = await OwnershipScenario.CreateAsync();
        var chequeId = await scenario.AddOwnerAsync(FinancialOwner.Payment);
        scenario.Database.Context.Payments.Add(scenario.Payment(TypeOfPayment.Cheque, chequeId: chequeId));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        Assert.Contains("at most one active financial owner", error.Message);
    }

    [Theory]
    [InlineData(FinancialOwner.Payment, FinancialOwner.Deposit)]
    [InlineData(FinancialOwner.Payment, FinancialOwner.Refund)]
    [InlineData(FinancialOwner.Deposit, FinancialOwner.Payment)]
    [InlineData(FinancialOwner.Refund, FinancialOwner.Payment)]
    public async Task Cheque_CannotHaveCompetingCrossFinancialOwner(
        FinancialOwner existingOwner,
        FinancialOwner competingOwner)
    {
        await using var scenario = await OwnershipScenario.CreateAsync();
        var chequeId = await scenario.AddOwnerAsync(existingOwner);
        scenario.AddOwner(competingOwner, chequeId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());

        Assert.Contains("at most one active financial owner", error.Message);
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(1, await scenario.ActiveOwnerCountAsync(chequeId));
    }

    [Fact]
    public async Task StandaloneCheque_RemainsValid_AndCanAcquireOneFinancialOwner()
    {
        await using var scenario = await OwnershipScenario.CreateAsync();
        var cheque = scenario.Cheque();
        scenario.Database.Context.Cheques.Add(cheque);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(0, await scenario.ActiveOwnerCountAsync(cheque.Id));

        scenario.Database.Context.Payments.Add(scenario.Payment(TypeOfPayment.Cheque, chequeId: cheque.Id));
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(1, await scenario.ActiveOwnerCountAsync(cheque.Id));
    }

    public enum FinancialOwner
    {
        Payment,
        Deposit,
        Refund
    }

    private sealed class OwnershipScenario : IAsyncDisposable
    {
        private OwnershipScenario(SqliteTestDatabase database, int contractId, int terminationId)
        {
            Database = database;
            ContractId = contractId;
            TerminationId = terminationId;
        }

        public SqliteTestDatabase Database { get; }
        public int ContractId { get; }
        public int TerminationId { get; }

        public static async Task<OwnershipScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ownership Owner");
            var project = TestDataBuilder.Project("Ownership Project");
            var tenant = TestDataBuilder.Tenant("ownership");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(owner, project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            project.OwnerId = owner.Id;
            var unit = TestDataBuilder.Unit(project.Id, "OWN-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id,
                tenant.Id,
                deposit.Id,
                new DateTime(2026, 1, 1),
                new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();
            var termination = TestDataBuilder.Audit(new Termination
            {
                ContractId = contract.Id,
                Date = new DateTime(2026, 8, 1),
                TawtheeqAtt = string.Empty,
                LetterAtt = string.Empty,
                AddcAtt = string.Empty,
                PaymentApprovalAtt = string.Empty,
                TerminationDetails = string.Empty
            });
            database.Context.Terminations.Add(termination);
            await database.Context.SaveChangesAsync();
            database.Context.ChangeTracker.Clear();
            return new OwnershipScenario(database, contract.Id, termination.Id);
        }

        public async Task<int> AddOwnerAsync(FinancialOwner owner)
        {
            var cheque = Cheque();
            AddOwner(owner, cheque: cheque);
            await Database.Context.SaveChangesAsync();
            var chequeId = cheque.Id;
            Database.Context.ChangeTracker.Clear();
            return chequeId;
        }

        public void AddOwner(FinancialOwner owner, int? chequeId = null, Cheque? cheque = null)
        {
            switch (owner)
            {
                case FinancialOwner.Payment:
                    Database.Context.Payments.Add(Payment(
                        TypeOfPayment.Cheque,
                        chequeId: chequeId,
                        cheque: cheque));
                    break;
                case FinancialOwner.Deposit:
                    Database.Context.Deposits.Add(TestDataBuilder.Audit(new Deposit
                    {
                        DepositType = DepositType.Cheque,
                        ChequeId = chequeId,
                        Cheque = cheque!
                    }));
                    break;
                case FinancialOwner.Refund:
                    Database.Context.Refunds.Add(TestDataBuilder.Audit(new Refunds
                    {
                        TerminationId = TerminationId,
                        Date = new DateTime(2026, 8, 1),
                        Amount = 1_000m,
                        Type = PaymentType.RentPayment,
                        ChqeueId = chequeId,
                        Chqeue = cheque!
                    }));
                    break;
            }
        }

        public Payment Payment(
            TypeOfPayment method,
            int? cashId = null,
            Cash? cash = null,
            int? transferId = null,
            Transfer? transfer = null,
            int? chequeId = null,
            Cheque? cheque = null) => TestDataBuilder.Audit(new Payment
        {
            ContractId = ContractId,
            Amount = 1_000m,
            Date = new DateTime(2026, 8, 1),
            ObligationPeriodStart = new DateTime(2026, 8, 1),
            ObligationPeriodEnd = new DateTime(2026, 8, 1),
            Type = PaymentType.RentPayment,
            TypeOfPayment = method,
            State = method == TypeOfPayment.Cheque ? State.PendingPayment : State.ClearPayment,
            WorkflowGeneration = PaymentWorkflowGeneration.V2,
            CashId = cashId,
            Cash = cash!,
            TransferId = transferId,
            Transfer = transfer!,
            ChqeueId = chequeId,
            Chqeue = cheque!,
            Notes = string.Empty
        });

        public Cheque Cheque() => TestDataBuilder.Audit(new Cheque
        {
            BankName = "Ownership Bank",
            ChequeNo = Guid.NewGuid().ToString("N"),
            ReceivedDate = new DateTime(2026, 8, 1),
            Amount = 1_000m,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            ReturnReason = string.Empty,
            Status = ChequeStatus.Received
        });

        public async Task<int> ActiveOwnerCountAsync(int chequeId) =>
            await Database.Context.Payments.CountAsync(payment => !payment.IsDeleted && payment.ChqeueId == chequeId)
            + await Database.Context.Deposits.CountAsync(deposit => !deposit.IsDeleted && deposit.ChequeId == chequeId)
            + await Database.Context.Refunds.CountAsync(refund => !refund.IsDeleted && refund.ChqeueId == chequeId);

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
