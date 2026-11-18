using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using ExpenseEntity = HossamFullAuth.Models.Entities.Expenses;

namespace HossamFullAuth.Tests.Integration.DataIntegrity;

public sealed class FinancialIntegrityTests
{
    [Theory]
    [InlineData(nameof(Payment))]
    [InlineData(nameof(Contract))]
    [InlineData(nameof(ExpenseEntity))]
    public async Task FinancialEntity_StaleUpdate_IsRejected(string entityName)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(scenario.Database.Connection)
            .Options;
        await using var firstContext = new AppDbContext(options, new FixedCurrentUser());
        await using var staleContext = new AppDbContext(options, new FixedCurrentUser());

        switch (entityName)
        {
            case nameof(Payment):
                var firstPayment = await firstContext.Payments.SingleAsync(item => item.Id == scenario.PaymentId);
                var stalePayment = await staleContext.Payments.SingleAsync(item => item.Id == scenario.PaymentId);
                firstPayment.Notes = "first writer";
                await firstContext.SaveChangesAsync();
                stalePayment.Notes = "stale writer";
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleContext.SaveChangesAsync());
                break;
            case nameof(Contract):
                var firstContract = await firstContext.Contracts.SingleAsync(item => item.Id == scenario.ContractId);
                var staleContract = await staleContext.Contracts.SingleAsync(item => item.Id == scenario.ContractId);
                firstContract.Notes = "first writer";
                await firstContext.SaveChangesAsync();
                staleContract.Notes = "stale writer";
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleContext.SaveChangesAsync());
                break;
            case nameof(ExpenseEntity):
                var firstExpense = await firstContext.Expenses.SingleAsync(item => item.Id == scenario.ExpenseId);
                var staleExpense = await staleContext.Expenses.SingleAsync(item => item.Id == scenario.ExpenseId);
                firstExpense.Description = "first writer";
                await firstContext.SaveChangesAsync();
                staleExpense.Description = "stale writer";
                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleContext.SaveChangesAsync());
                break;
        }
    }

    [Fact]
    public async Task Payment_WithCashAndCheque_IsRejectedByDatabase()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var invalid = TestDataBuilder.Payment(scenario.ContractId, 100, new DateTime(2026, 5, 1));
        invalid.Chqeue = TestDataBuilder.Audit(new Cheque
        {
            Amount = 100,
            ReceivedDate = invalid.Date,
            BankName = "Bank",
            ChequeNo = "INVALID",
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty
        });
        scenario.Database.Context.Payments.Add(invalid);

        await Assert.ThrowsAsync<DbUpdateException>(() => scenario.Database.Context.SaveChangesAsync());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash, State.ClearPayment)]
    [InlineData(TypeOfPayment.BankTransfer, State.ClearPayment)]
    [InlineData(TypeOfPayment.Cheque, State.ClearPayment)]
    [InlineData(TypeOfPayment.Cheque, State.PendingPayment)]
    [InlineData(TypeOfPayment.Cheque, State.BouncePayment)]
    public async Task Payment_WithMatchingMethodRecord_SatisfiesRevisedConstraint(
        TypeOfPayment method,
        State state)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var payment = CreatePaymentWithMethod(
            scenario.ContractId, method, state, new DateTime(2026, 6, 1));
        scenario.Database.Context.Payments.Add(payment);

        await scenario.Database.Context.SaveChangesAsync();

        Assert.True(payment.Id > 0);
    }

    [Fact]
    public async Task PendingPayment_WithoutMethodRecord_SatisfiesRevisedConstraint()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var payment = TestDataBuilder.Payment(
            scenario.ContractId, 100, new DateTime(2026, 7, 1), State.PendingPayment);
        payment.Cash = null!;
        payment.CashId = null;
        scenario.Database.Context.Payments.Add(payment);

        await scenario.Database.Context.SaveChangesAsync();

        Assert.True(payment.Id > 0);
    }

    [Fact]
    public async Task ClearPayment_WithoutMethodRecord_IsRejectedByRevisedConstraint()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var payment = TestDataBuilder.Payment(
            scenario.ContractId, 100, new DateTime(2026, 8, 1), State.ClearPayment);
        payment.Cash = null!;
        payment.CashId = null;
        scenario.Database.Context.Payments.Add(payment);

        await Assert.ThrowsAsync<DbUpdateException>(() => scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task Deposit_WithIncompatibleMethods_IsRejectedByDatabase()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var invalid = TestDataBuilder.Deposit();
        invalid.DepositType = DepositType.Cash;
        invalid.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = 500,
            ReceivedDate = new DateTime(2026, 1, 1),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        database.Context.Deposits.Add(invalid);

        await Assert.ThrowsAsync<DbUpdateException>(() => database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task Contract_EndBeforeStart_IsRejectedByDatabase()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var invalid = TestDataBuilder.Contract(
            scenario.UnitId,
            scenario.TenantId,
            scenario.DepositId,
            new DateTime(2026, 12, 31),
            new DateTime(2026, 1, 1));
        scenario.Database.Context.Contracts.Add(invalid);

        await Assert.ThrowsAsync<DbUpdateException>(() => scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task Expense_WithoutBusinessSource_IsRejectedByDatabase()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var invalid = TestDataBuilder.Audit(new ExpenseEntity
        {
            Amount = 50,
            Date = new DateTime(2026, 1, 1),
            ReceiptAtt = string.Empty,
            ApprovalAtt = string.Empty,
            Description = string.Empty
        });
        scenario.Database.Context.Expenses.Add(invalid);

        await Assert.ThrowsAsync<DbUpdateException>(() => scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task ProjectOwner_PercentageAboveOneHundred_IsRejectedByDatabase()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var user = TestDataBuilder.User("integrity-owner", "integrity-owner@example.test");
        var owner = TestDataBuilder.Owner(user.Id);
        var project = TestDataBuilder.Project("Ownership Integrity");
        database.Context.AddRange(user, owner, project);
        await database.Context.SaveChangesAsync();
        database.Context.ProjectOwners.Add(new ProjectOwner
        {
            OwnerId = owner.Id,
            ProjectId = project.Id,
            OwnershipPercentage = 101
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => database.Context.SaveChangesAsync());
    }

    private static Payment CreatePaymentWithMethod(
        int contractId,
        TypeOfPayment method,
        State state,
        DateTime date)
    {
        var payment = TestDataBuilder.Payment(contractId, 100, date, state);
        payment.TypeOfPayment = method;
        payment.Cash = null!;
        payment.CashId = null;
        payment.Transfer = null!;
        payment.TransferId = null;
        payment.Chqeue = null!;
        payment.ChqeueId = null;
        switch (method)
        {
            case TypeOfPayment.Cash:
                payment.Cash = TestDataBuilder.Audit(new Cash
                {
                    Amount = payment.Amount,
                    ReceivedDate = date,
                    BankStateAtt = string.Empty,
                    DepositRecAtt = string.Empty
                });
                break;
            case TypeOfPayment.BankTransfer:
                payment.Transfer = TestDataBuilder.Audit(new Transfer
                {
                    Amount = payment.Amount,
                    DateOfCollect = date,
                    TransferApprovalAtt = string.Empty,
                    BankStateAtt = string.Empty
                });
                break;
            case TypeOfPayment.Cheque:
                payment.Chqeue = TestDataBuilder.Audit(new Cheque
                {
                    Amount = payment.Amount,
                    ReceivedDate = date,
                    BankName = "Constraint Bank",
                    ChequeNo = $"VALID-{state}",
                    CopyAtt = string.Empty,
                    DateOfCollectAtt = string.Empty,
                    BankStateAtt = string.Empty
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(method));
        }
        return payment;
    }

    private sealed class IntegrityScenario : IAsyncDisposable
    {
        private IntegrityScenario(
            SqliteTestDatabase database,
            int unitId,
            int tenantId,
            int depositId,
            int contractId,
            int paymentId,
            int expenseId)
        {
            Database = database;
            UnitId = unitId;
            TenantId = tenantId;
            DepositId = depositId;
            ContractId = contractId;
            PaymentId = paymentId;
            ExpenseId = expenseId;
        }

        public SqliteTestDatabase Database { get; }
        public int UnitId { get; }
        public int TenantId { get; }
        public int DepositId { get; }
        public int ContractId { get; }
        public int PaymentId { get; }
        public int ExpenseId { get; }

        public static async Task<IntegrityScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var project = TestDataBuilder.Project("Integrity Project");
            var tenant = TestDataBuilder.Tenant("integrity");
            var deposit = TestDataBuilder.Deposit();
            var supplier = TestDataBuilder.Supplier();
            var serviceType = TestDataBuilder.ServiceType();
            database.Context.AddRange(project, tenant, deposit, supplier, serviceType);
            await database.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "INT-1");
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, serviceType.Id);
            database.Context.AddRange(contract, request);
            await database.Context.SaveChangesAsync();
            var payment = TestDataBuilder.Payment(contract.Id, 1_000, new DateTime(2026, 2, 1));
            var expense = TestDataBuilder.Expense(request.Id, 100);
            database.Context.AddRange(payment, expense);
            await database.Context.SaveChangesAsync();
            database.Context.ChangeTracker.Clear();
            return new IntegrityScenario(
                database, unit.Id, tenant.Id, deposit.Id, contract.Id, payment.Id, expense.Id);
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
