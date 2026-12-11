using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.TaxPayment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Transfer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class FlexiblePaymentMethodTests
{
    [Fact]
    public async Task CreateContract_WithMixedPerInstallmentPaymentMethods_QueuesChequesOnlyForChequeRows()
    {
        await using var scenario = await FlexibleScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 3, totalAmount: 30_000m);

        // Row 1 = Cash (2), Row 2 = Cheque (0) with bank/number, Row 3 = Bank Transfer (1)
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0", "0", "0"],
            Dates: ["2026-01-01", "2026-05-01", "2026-09-01"],
            Amounts: ["10000", "10000", "10000"],
            Types: ["1", "1", "1"],
            States: [State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString()],
            BankNames: ["", "Emirates NBD", ""],
            ChequeNumbers: ["", "CHQ-MIX-002", ""],
            ExistingPaymentIds: [],
            ExistingPaymentVersions: [],
            PaymentMethods:
            [
                ((int)TypeOfPayment.Cash).ToString(),
                ((int)TypeOfPayment.Cheque).ToString(),
                ((int)TypeOfPayment.BankTransfer).ToString()
            ]);

        var result = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var payments = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Chqeue)
            .OrderBy(p => p.Date)
            .ToListAsync();

        Assert.Equal(3, payments.Count);

        // Row 1: Cash — unrecorded PendingPayment, no Cheque created
        Assert.Equal(TypeOfPayment.Cash, payments[0].TypeOfPayment);
        Assert.Equal(State.PendingPayment, payments[0].State);
        Assert.Null(payments[0].ChqeueId);
        Assert.Null(payments[0].CashId);
        Assert.Null(payments[0].TransferId);
        Assert.True(string.IsNullOrEmpty(payments[0].ScheduledChequeNumber));

        // Row 2: Cheque — Received Cheque queued with bank and number
        Assert.Equal(TypeOfPayment.Cheque, payments[1].TypeOfPayment);
        Assert.Equal(State.PendingPayment, payments[1].State);
        Assert.NotNull(payments[1].ChqeueId);
        Assert.NotNull(payments[1].Chqeue);
        Assert.Equal(ChequeStatus.Received, payments[1].Chqeue!.Status);
        Assert.Equal("Emirates NBD", payments[1].Chqeue.BankName);
        Assert.Equal("CHQ-MIX-002", payments[1].Chqeue.ChequeNo);
        Assert.Equal("Emirates NBD", payments[1].ScheduledChequeBankName);
        Assert.Equal("CHQ-MIX-002", payments[1].ScheduledChequeNumber);

        // Row 3: Bank Transfer — unrecorded PendingPayment, no Cheque created
        Assert.Equal(TypeOfPayment.BankTransfer, payments[2].TypeOfPayment);
        Assert.Equal(State.PendingPayment, payments[2].State);
        Assert.Null(payments[2].ChqeueId);
        Assert.Null(payments[2].CashId);
        Assert.Null(payments[2].TransferId);
        Assert.True(string.IsNullOrEmpty(payments[2].ScheduledChequeNumber));

        // Exactly 1 Cheque entity in the entire database
        Assert.Equal(1, await scenario.Database.Context.Cheques.CountAsync());
    }

    [Fact]
    public async Task RecordPayment_SwitchUnpaidCashToBankTransfer_WithAllowMethodChange_UpdatesMethodAndLogsAuditNote()
    {
        await using var scenario = await FlexibleScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cash, noOfPayments: 1, totalAmount: 12_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"],
            Dates: ["2026-02-01"],
            Amounts: ["12000"],
            Types: ["1"],
            States: [State.PendingPayment.ToString()],
            BankNames: [""],
            ChequeNumbers: [""],
            ExistingPaymentIds: [],
            ExistingPaymentVersions: [],
            PaymentMethods: [((int)TypeOfPayment.Cash).ToString()]);

        Assert.True(scenario.CreateContractService().CreateContract(model, schedule).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var scheduled = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Contract)
                .ThenInclude(c => c.Unit)
            .SingleAsync();
        var originalContractId = scheduled.ContractId;
        var originalUnitId = scheduled.Contract.UnitId;
        var originalProjectId = scheduled.Contract.Unit.ProjectId;

        var submission = new ViewPaymentViewModel
        {
            Id = scheduled.Id,
            Version = scheduled.Version,
            ContractId = scheduled.ContractId,
            Amount = scheduled.Amount,
            Date = scheduled.Date,
            Type = scheduled.Type,
            State = scheduled.State,
            TypeOfPayment = TypeOfPayment.BankTransfer,
            AllowMethodChange = true,
            Notes = "Tenant wired funds directly",
            Transfer = new ViewTransferViewModel
            {
                DateOfCollect = new DateTime(2026, 2, 2),
                Amount = scheduled.Amount
            }
        };

        var recordResult = scenario.CreatePaymentRecordingService().Record(submission);
        Assert.True(recordResult.Succeeded, string.Join("; ", recordResult.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var updated = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Contract)
                .ThenInclude(c => c.Unit)
            .SingleAsync(p => p.Id == scheduled.Id);

        Assert.Equal(TypeOfPayment.BankTransfer, updated.TypeOfPayment);
        Assert.Equal(State.ClearPayment, updated.State);
        Assert.NotNull(updated.TransferId);
        Assert.Null(updated.CashId);
        Assert.Null(updated.ChqeueId);
        Assert.Contains("Payment method changed from Cash to Bank Transfer", updated.Notes);
        Assert.Contains("Tenant wired funds directly", updated.Notes);

        // Contract / Unit / Property relationships untouched
        Assert.Equal(originalContractId, updated.ContractId);
        Assert.Equal(originalUnitId, updated.Contract.UnitId);
        Assert.Equal(originalProjectId, updated.Contract.Unit.ProjectId);

        // Bank account credited once
        var account = await scenario.Database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(a => a.Id == scenario.BankAccountId);
        Assert.Equal(FlexibleScenario.InitialBankBalance + 12_000m, account.AccountValue);

        // Financial collection evaluator agrees
        var evals = await new PaymentFinancialCollectionEvaluator(scenario.Database.Context)
            .EvaluateManyAsync([updated.Id]);
        Assert.Equal(FinancialCollectionStatus.Collected, evals[updated.Id].Status);
    }

    [Fact]
    public async Task RecordPayment_SwitchUnpaidReceivedChequeToCash_ArchivesChequePreservesAuditAndCollects()
    {
        await using var scenario = await FlexibleScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 1, totalAmount: 15_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"],
            Dates: ["2026-03-01"],
            Amounts: ["15000"],
            Types: ["1"],
            States: [State.PendingPayment.ToString()],
            BankNames: ["ADCB"],
            ChequeNumbers: ["CHQ-RET-777"],
            ExistingPaymentIds: [],
            ExistingPaymentVersions: [],
            PaymentMethods: [((int)TypeOfPayment.Cheque).ToString()]);

        Assert.True(scenario.CreateContractService().CreateContract(model, schedule).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var scheduled = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Chqeue)
            .Include(p => p.Contract)
                .ThenInclude(c => c.Unit)
            .SingleAsync();
        Assert.NotNull(scheduled.ChqeueId);
        var originalChequeId = scheduled.ChqeueId!.Value;
        var originalContractId = scheduled.ContractId;
        var originalUnitId = scheduled.Contract.UnitId;
        var originalProjectId = scheduled.Contract.Unit.ProjectId;

        var submission = new ViewPaymentViewModel
        {
            Id = scheduled.Id,
            Version = scheduled.Version,
            ContractId = scheduled.ContractId,
            Amount = scheduled.Amount,
            Date = scheduled.Date,
            Type = scheduled.Type,
            State = scheduled.State,
            TypeOfPayment = TypeOfPayment.Cash,
            AllowMethodChange = true,
            Notes = "Tenant paid cash at office",
            Cash = new ViewCashViewModel
            {
                ReceivedDate = new DateTime(2026, 3, 2),
                Amount = scheduled.Amount
            }
        };

        var recordResult = scenario.CreatePaymentRecordingService().Record(submission);
        Assert.True(recordResult.Succeeded, string.Join("; ", recordResult.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var updated = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Contract)
                .ThenInclude(c => c.Unit)
            .SingleAsync(p => p.Id == scheduled.Id);

        Assert.Equal(TypeOfPayment.Cash, updated.TypeOfPayment);
        Assert.Equal(State.ClearPayment, updated.State);
        Assert.NotNull(updated.CashId);
        Assert.Null(updated.ChqeueId);
        Assert.Null(updated.TransferId);
        Assert.Contains("Payment method changed from Cheque to Cash", updated.Notes);
        Assert.Contains("CHQ-RET-777", updated.Notes);
        Assert.Contains("returned to tenant", updated.Notes);
        Assert.Contains("Tenant paid cash at office", updated.Notes);

        // Original cheque preserved in DB with Cancelled status & audit metadata (never deleted)
        var archivedCheque = await scenario.Database.Context.Cheques
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(c => c.Id == originalChequeId);
        Assert.False(archivedCheque.IsDeleted);
        Assert.Equal(ChequeStatus.Cancelled, archivedCheque.Status);
        Assert.NotNull(archivedCheque.ReturnedDate);
        Assert.Equal(0, await scenario.Database.Context.Cheques.CountAsync(c => !c.IsDeleted && c.Status != ChequeStatus.Cancelled));

        // Contract / Unit / Property relationships untouched
        Assert.Equal(originalContractId, updated.ContractId);
        Assert.Equal(originalUnitId, updated.Contract.UnitId);
        Assert.Equal(originalProjectId, updated.Contract.Unit.ProjectId);

        // Financial collection evaluator reports Collected
        var evals = await new PaymentFinancialCollectionEvaluator(scenario.Database.Context)
            .EvaluateManyAsync([updated.Id]);
        Assert.Equal(FinancialCollectionStatus.Collected, evals[updated.Id].Status);
    }

    private sealed class FlexibleScenario : IAsyncDisposable
    {
        public const decimal InitialBankBalance = 50_000m;

        public required SqliteTestDatabase Database { get; init; }
        public required int UnitId { get; init; }
        public required int TenantId { get; init; }
        public required int BankAccountId { get; init; }

        public static async Task<FlexibleScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            var context = database.Context;
            await TestDataBuilder.SeedAuditUserAsync(context);

            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Flexible Method Account",
                AccountType = PropertyAccountType.Bank,
                AccountValue = InitialBankBalance
            });
            var cashBox = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Flexible Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            context.BankAccounts.AddRange(account, cashBox);
            await context.SaveChangesAsync();

            var project = TestDataBuilder.Project("Flexible Tower");
            project.BankAccountsId = account.Id;
            var tenant = TestDataBuilder.Tenant("flexible-tenant");
            context.AddRange(project, tenant);
            await context.SaveChangesAsync();

            context.PropertyBankAccounts.Add(TestDataBuilder.Audit(new PropertyBankAccount
            {
                ProjectId = project.Id,
                BankAccountId = cashBox.Id,
                AccountName = cashBox.AccountName,
                AccountType = PropertyAccountType.Cash,
                RoutingRole = RoutingRole.CashCollection,
                IsDefault = true,
                IsActive = true
            }));
            await context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, "FLX-101");
            context.Units.Add(unit);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            return new FlexibleScenario
            {
                Database = database,
                UnitId = unit.Id,
                TenantId = tenant.Id,
                BankAccountId = account.Id
            };
        }

        public CreateContractViewModel CreateContractModel(
            TypeOfPayment defaultMethod,
            int noOfPayments,
            decimal totalAmount) => new()
        {
            CreateDate = new DateTime(2026, 1, 1),
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            UnitId = UnitId,
            TenantId = TenantId,
            ContractAmount = totalAmount,
            TawtheeqNo = $"TW-{Guid.NewGuid():N}"[..16],
            NoOfPayments = noOfPayments,
            TypeOfPayment = defaultMethod,
            HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
            Notes = string.Empty,
            SignAtt = string.Empty,
            TawtheeqAtt = string.Empty,
            Deposit = new ViewDepositViewModel
            {
                DepositType = DepositType.ChequeWithOutDate,
                ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000 }
            }
        };

        public ContractManagerService CreateContractService() => new(
            Database.UnitOfWork,
            new StubTaxPaymentManager(),
            new FakeFileStorageService(),
            NullLogger<ContractManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            new ContractScheduleService(Database.UnitOfWork),
            new PaymentFinancialCollectionEvaluator(Database.Context));

        public PaymentRecordingService CreatePaymentRecordingService() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            new FixedCurrentUser(),
            NullLogger<PaymentRecordingService>.Instance,
            new PaymentFinancialCollectionEvaluator(Database.Context),
            new PropertyBankAccountResolver(Database.UnitOfWork));

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
