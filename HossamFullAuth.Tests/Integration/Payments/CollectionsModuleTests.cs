using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class CollectionsModuleTests
{
    [Fact]
    public async Task PropertyAccounts_AreCreatedManually_WithIndependentCashAndBankDefaults()
    {
        await using var scenario = await CollectionsScenario.CreateAsync(seedPropertyAccounts: false);

        // No accounts auto-generated when a property is created
        var initial = await scenario.Database.Context.PropertyBankAccounts
            .Where(a => a.ProjectId == scenario.ProjectId)
            .ToListAsync();
        Assert.Empty(initial);

        var service = new PropertyBankAccountService(scenario.Database.UnitOfWork);

        var cash = await service.AddAccountAsync(
            scenario.ProjectId, bankName: string.Empty, accountName: string.Empty,
            accountNumberOrIban: string.Empty, branch: string.Empty,
            isDefault: true, openingBalance: 1_500m, accountType: PropertyAccountType.Cash);
        var bank1 = await service.AddAccountAsync(
            scenario.ProjectId, "Emirates NBD", "Tower Operating", "AE110260001012345678901",
            "Dubai Main", isDefault: true, openingBalance: 10_000m, accountType: PropertyAccountType.Bank);
        var bank2 = await service.AddAccountAsync(
            scenario.ProjectId, "ADCB", "Tower Escrow", "AE220030001098765432102",
            "Abu Dhabi", isDefault: false, openingBalance: 25_000m, accountType: PropertyAccountType.Bank);

        Assert.True(cash.Succeeded, cash.Error);
        Assert.True(bank1.Succeeded, bank1.Error);
        Assert.True(bank2.Succeeded, bank2.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var accounts = await service.GetAccountsForProjectAsync(scenario.ProjectId);
        Assert.Equal(3, accounts.Count);
        var cashRow = Assert.Single(accounts, a => a.AccountType == PropertyAccountType.Cash);
        Assert.Equal("Collections Tower (Cash)", cashRow.AccountName);
        Assert.True(cashRow.IsDefault);

        // Switching default Bank account keeps Cash account default intact
        var switchDefault = await service.SetDefaultAsync(scenario.ProjectId, bank2.Id!.Value);
        Assert.True(switchDefault.Succeeded, switchDefault.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var resolver = new PropertyBankAccountResolver(scenario.Database.UnitOfWork);
        var defaultBank = resolver.GetDefaultPropertyAccountForProject(scenario.ProjectId);
        var defaultCash = resolver.GetDefaultCashAccountForProject(scenario.ProjectId);
        Assert.NotNull(defaultBank);
        Assert.NotNull(defaultCash);
        Assert.Equal(bank2.Id!.Value, defaultBank!.Id);
        Assert.Equal(cash.Id!.Value, defaultCash!.Id);

        var ledgerResults = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAllAsync();
        Assert.All(ledgerResults, r => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, r.Status));
    }

    [Fact]
    public async Task CashCollection_WithoutCashAccount_PromptsUser_AndAutoRoutesOnceCreated()
    {
        await using var scenario = await CollectionsScenario.CreateAsync(seedPropertyAccounts: true, seedCashAccount: false);
        var model = scenario.CreateContractModel(TypeOfPayment.Cash, noOfPayments: 1, totalAmount: 5_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"], Dates: ["2026-04-01"], Amounts: ["5000"], Types: ["1"],
            States: [State.PendingPayment.ToString()], BankNames: [""], ChequeNumbers: [""],
            ExistingPaymentIds: [], ExistingPaymentVersions: [], PaymentMethods: ["2"]);

        var created = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(created.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var installment = await scenario.Database.Context.ScheduledInstallments.AsNoTracking()
            .SingleAsync(i => i.ContractId == created.ContractId!.Value);

        var collections = new CollectionsService(scenario.Database.UnitOfWork);
        var failed = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            Method = TypeOfPayment.Cash,
            Amount = 5_000m,
            TransactionDate = new DateTime(2026, 4, 1)
        });
        Assert.False(failed.Succeeded);
        Assert.Contains("No active Cash account", failed.Error);

        // Manually add the property Cash account, then record Cash without specifying an account ID
        var acctSvc = new PropertyBankAccountService(scenario.Database.UnitOfWork);
        var cashAcct = await acctSvc.AddAccountAsync(
            scenario.ProjectId, "", "Collections Tower (Cash)", "", "", true, 0m, PropertyAccountType.Cash);
        Assert.True(cashAcct.Succeeded, cashAcct.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var routed = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            Method = TypeOfPayment.Cash,
            Amount = 5_000m,
            TransactionDate = new DateTime(2026, 4, 2)
        });
        Assert.True(routed.Succeeded, routed.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var tx = await scenario.Database.Context.PaymentTransactions.AsNoTracking()
            .SingleAsync(t => t.Id == routed.TransactionId!.Value);
        Assert.Equal(cashAcct.Id!.Value, tx.PropertyBankAccountId);
    }

    [Theory]
    [InlineData("AllCheques")]
    [InlineData("Hybrid")]
    [InlineData("Flexible")]
    public async Task ContractCreation_GeneratesScheduledInstallments_ForAllScenarios(string mode)
    {
        await using var scenario = await CollectionsScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 2, totalAmount: 20_000m);

        string[] methods = mode switch
        {
            "AllCheques" => ["0", "0"],
            "Hybrid" => ["2", "0"],
            _ => ["2", "1"]
        };
        string[] banks = mode switch
        {
            "AllCheques" => ["ENBD", "ADCB"],
            "Hybrid" => ["", "FAB"],
            _ => ["", ""]
        };
        string[] numbers = mode switch
        {
            "AllCheques" => ["CHQ-101", "CHQ-102"],
            "Hybrid" => ["", "CHQ-202"],
            _ => ["", ""]
        };

        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0", "0"],
            Dates: ["2026-01-01", "2026-07-01"],
            Amounts: ["10000", "10000"],
            Types: ["1", "1"],
            States: [State.PendingPayment.ToString(), State.PendingPayment.ToString()],
            BankNames: banks,
            ChequeNumbers: numbers,
            ExistingPaymentIds: [],
            ExistingPaymentVersions: [],
            PaymentMethods: methods);

        var created = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var installments = await scenario.Database.Context.ScheduledInstallments
            .AsNoTracking()
            .Include(i => i.Transactions)
            .Where(i => i.ContractId == created.ContractId!.Value)
            .OrderBy(i => i.InstallmentNumber)
            .ToListAsync();

        Assert.Equal(2, installments.Count);
        Assert.All(installments, i => Assert.Equal(ScheduledInstallmentStatus.Due, i.Status));
        Assert.All(installments, i => Assert.Equal(10_000m, i.Amount));

        if (mode == "AllCheques")
        {
            Assert.All(installments, i =>
            {
                var tx = Assert.Single(i.Transactions);
                Assert.Equal(scenario.PropertyBankAccountId, tx.PropertyBankAccountId);
            });
        }
        else if (mode == "Hybrid")
        {
            Assert.Empty(installments[0].Transactions);
            var chqTx = Assert.Single(installments[1].Transactions);
            Assert.Equal(TypeOfPayment.Cheque, chqTx.Method);
            Assert.Equal(scenario.PropertyBankAccountId, chqTx.PropertyBankAccountId);
        }
        else
        {
            Assert.All(installments, i => Assert.Empty(i.Transactions));
        }
    }

    [Fact]
    public async Task PartialPayments_AutoRouteCashAndBank_AndPopulateFinancialAccountsReport()
    {
        await using var scenario = await CollectionsScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cash, noOfPayments: 1, totalAmount: 10_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"], Dates: ["2026-02-01"], Amounts: ["10000"], Types: ["1"],
            States: [State.PendingPayment.ToString()], BankNames: [""], ChequeNumbers: [""],
            ExistingPaymentIds: [], ExistingPaymentVersions: [], PaymentMethods: ["2"]);

        var created = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(created.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var installment = await scenario.Database.Context.ScheduledInstallments.AsNoTracking()
            .SingleAsync(i => i.ContractId == created.ContractId!.Value);

        var collections = new CollectionsService(scenario.Database.UnitOfWork);

        // 1. Partial Cash: 6,000 (auto-routed to Property Cash Account)
        var cashPart = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            Method = TypeOfPayment.Cash,
            Amount = 6_000m,
            TransactionDate = new DateTime(2026, 2, 1)
        });
        Assert.True(cashPart.Succeeded, cashPart.Error);
        Assert.False(string.IsNullOrWhiteSpace(cashPart.ReceiptNumber));
        scenario.Database.Context.ChangeTracker.Clear();

        var mid = await scenario.Database.Context.ScheduledInstallments.AsNoTracking()
            .SingleAsync(i => i.Id == installment.Id);
        Assert.Equal(6_000m, mid.PaidAmount);
        Assert.Equal(4_000m, mid.RemainingBalance);
        Assert.Equal(ScheduledInstallmentStatus.PartiallyPaid, mid.Status);

        // Overpayment rejected
        var overpay = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            Method = TypeOfPayment.Cash,
            Amount = 4_001m,
            TransactionDate = new DateTime(2026, 2, 2)
        });
        Assert.False(overpay.Succeeded);

        // 2. Remaining Bank Transfer: 4,000 (auto-routed to Default Property Bank Account when PropertyBankAccountId is null)
        var transferPart = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            Method = TypeOfPayment.BankTransfer,
            Amount = 4_000m,
            TransactionDate = new DateTime(2026, 2, 3),
            ReferenceNumber = "TRN-PART-002"
        });
        Assert.True(transferPart.Succeeded, transferPart.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var done = await scenario.Database.Context.ScheduledInstallments.AsNoTracking()
            .Include(i => i.Transactions)
            .SingleAsync(i => i.Id == installment.Id);
        Assert.Equal(10_000m, done.PaidAmount);
        Assert.Equal(0m, done.RemainingBalance);
        Assert.Equal(ScheduledInstallmentStatus.Paid, done.Status);
        Assert.Equal(2, done.Transactions.Count);

        // Verify Cash Account & Bank Account balances independently
        var cashLedger = await scenario.Database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(a => a.Id == scenario.LedgerCashAccountId);
        Assert.Equal(6_000m, cashLedger.AccountValue);

        var bankLedger = await scenario.Database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(a => a.Id == scenario.LedgerBankAccountId);
        Assert.Equal(CollectionsScenario.InitialBankBalance + 4_000m, bankLedger.AccountValue);

        // Verify Financial Accounts Report breakdown (Cash vs Bank + drill-down transactions)
        var report = await new PropertyBankAccountService(scenario.Database.UnitOfWork)
            .GetAccountsReportAsync(projectId: scenario.ProjectId);
        Assert.Equal(2, report.Accounts.Count);
        Assert.Equal(6_000m, report.TotalCashBalance);
        Assert.Equal(CollectionsScenario.InitialBankBalance + 4_000m, report.TotalBankBalance);
        Assert.Equal(10_000m, report.TotalCollected);

        var cashReportRow = Assert.Single(report.Accounts, a => a.AccountType == PropertyAccountType.Cash);
        Assert.Equal(6_000m, cashReportRow.TotalCollected);
        Assert.Single(cashReportRow.Transactions);

        var bankReportRow = Assert.Single(report.Accounts, a => a.AccountType == PropertyAccountType.Bank);
        Assert.Equal(4_000m, bankReportRow.TotalCollected);
        Assert.Single(bankReportRow.Transactions);

        var ledgerResults = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAllAsync();
        Assert.All(ledgerResults, r => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, r.Status));
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task ReplaceChequeTransaction_AutoRoutesToCashOrBank_PreservesAuditTrailAndIssuesReceipt(
        TypeOfPayment replacementMethod)
    {
        await using var scenario = await CollectionsScenario.CreateAsync();
        var model = scenario.CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 1, totalAmount: 12_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"], Dates: ["2026-03-01"], Amounts: ["12000"], Types: ["1"],
            States: [State.PendingPayment.ToString()], BankNames: ["ADCB"], ChequeNumbers: ["CHQ-SWAP-900"],
            ExistingPaymentIds: [], ExistingPaymentVersions: [], PaymentMethods: ["0"]);

        var created = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(created.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var installment = await scenario.Database.Context.ScheduledInstallments
            .AsNoTracking()
            .Include(i => i.Transactions)
            .SingleAsync(i => i.ContractId == created.ContractId!.Value);
        var originalTx = Assert.Single(installment.Transactions);
        Assert.Equal(PaymentTransactionStatus.Pending, originalTx.Status);
        Assert.NotNull(originalTx.ChequeId);

        var collections = new CollectionsService(scenario.Database.UnitOfWork);
        var swap = await collections.ReplaceChequeTransactionAsync(new ReplaceChequeTransactionInput
        {
            ScheduledInstallmentId = installment.Id,
            OriginalTransactionId = originalTx.Id,
            NewMethod = replacementMethod,
            Amount = 12_000m,
            PaymentDate = new DateTime(2026, 3, 2),
            ReturnDate = new DateTime(2026, 3, 2),
            ReturnReason = "Tenant paid to retrieve cheque",
            PropertyBankAccountId = replacementMethod == TypeOfPayment.BankTransfer ? scenario.PropertyBankAccountId : null,
            ReferenceNumber = replacementMethod == TypeOfPayment.BankTransfer ? "TRN-SWAP-900" : string.Empty
        });

        Assert.True(swap.Succeeded, swap.Error);
        Assert.False(string.IsNullOrWhiteSpace(swap.ReceiptNumber));
        scenario.Database.Context.ChangeTracker.Clear();

        // Original cheque record preserved (never deleted) and marked Cancelled
        var oldTxReloaded = await scenario.Database.Context.PaymentTransactions.AsNoTracking()
            .SingleAsync(t => t.Id == originalTx.Id);
        Assert.False(oldTxReloaded.IsDeleted);
        Assert.Equal(PaymentTransactionStatus.Cancelled, oldTxReloaded.Status);
        Assert.Equal(new DateTime(2026, 3, 2), oldTxReloaded.ReturnedDate);
        Assert.Equal(swap.TransactionId, oldTxReloaded.ReplacedByTransactionId);

        var chequeReloaded = await scenario.Database.Context.Cheques.AsNoTracking()
            .SingleAsync(c => c.Id == originalTx.ChequeId!.Value);
        Assert.False(chequeReloaded.IsDeleted);
        Assert.Equal(ChequeStatus.Cancelled, chequeReloaded.Status);
        Assert.Equal(new DateTime(2026, 3, 2), chequeReloaded.ReturnedDate);

        // New transaction routed to correct Cash vs Bank account
        var newTxReloaded = await scenario.Database.Context.PaymentTransactions.AsNoTracking()
            .SingleAsync(t => t.Id == swap.TransactionId!.Value);
        var expectedPropAcctId = replacementMethod == TypeOfPayment.Cash
            ? scenario.PropertyCashAccountId
            : scenario.PropertyBankAccountId;
        Assert.Equal(expectedPropAcctId, newTxReloaded.PropertyBankAccountId);

        // Installment Paid & all ledgers healthy
        var updatedInstallment = await scenario.Database.Context.ScheduledInstallments.AsNoTracking()
            .SingleAsync(i => i.Id == installment.Id);
        Assert.Equal(ScheduledInstallmentStatus.Paid, updatedInstallment.Status);
        Assert.Equal(12_000m, updatedInstallment.PaidAmount);

        var ledgerResults = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAllAsync();
        Assert.All(ledgerResults, r => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, r.Status));
    }

    private sealed class CollectionsScenario : IAsyncDisposable
    {
        public const decimal InitialBankBalance = 50_000m;

        public required SqliteTestDatabase Database { get; init; }
        public required int ProjectId { get; init; }
        public required int UnitId { get; init; }
        public required int TenantId { get; init; }
        public int PropertyBankAccountId { get; init; }
        public int LedgerBankAccountId { get; init; }
        public int PropertyCashAccountId { get; init; }
        public int LedgerCashAccountId { get; init; }

        public static async Task<CollectionsScenario> CreateAsync(
            bool seedPropertyAccounts = true,
            bool seedCashAccount = true)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            var context = database.Context;
            await TestDataBuilder.SeedAuditUserAsync(context);

            var project = TestDataBuilder.Project("Collections Tower");
            var tenant = TestDataBuilder.Tenant("collections-tenant");
            context.AddRange(project, tenant);
            await context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, "COL-101");
            context.Units.Add(unit);
            await context.SaveChangesAsync();

            int propBankId = 0, ledgerBankId = 0, propCashId = 0, ledgerCashId = 0;
            if (seedPropertyAccounts)
            {
                var bankSvc = new PropertyBankAccountService(database.UnitOfWork);
                var bankRes = await bankSvc.AddAccountAsync(
                    project.Id, "Emirates NBD", "Collections Main", "AE110260001012345678901",
                    "Main", isDefault: true, openingBalance: InitialBankBalance, accountType: PropertyAccountType.Bank);
                Assert.True(bankRes.Succeeded, bankRes.Error);
                propBankId = bankRes.Id!.Value;
                ledgerBankId = await context.PropertyBankAccounts
                    .Where(a => a.Id == propBankId)
                    .Select(a => a.BankAccountId)
                    .SingleAsync();

                if (seedCashAccount)
                {
                    var cashRes = await bankSvc.AddAccountAsync(
                        project.Id, string.Empty, "Collections Tower (Cash)", string.Empty,
                        string.Empty, isDefault: true, openingBalance: 0m, accountType: PropertyAccountType.Cash);
                    Assert.True(cashRes.Succeeded, cashRes.Error);
                    propCashId = cashRes.Id!.Value;
                    ledgerCashId = await context.PropertyBankAccounts
                        .Where(a => a.Id == propCashId)
                        .Select(a => a.BankAccountId)
                        .SingleAsync();
                }
            }

            context.ChangeTracker.Clear();

            return new CollectionsScenario
            {
                Database = database,
                ProjectId = project.Id,
                UnitId = unit.Id,
                TenantId = tenant.Id,
                PropertyBankAccountId = propBankId,
                LedgerBankAccountId = ledgerBankId,
                PropertyCashAccountId = propCashId,
                LedgerCashAccountId = ledgerCashId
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

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
