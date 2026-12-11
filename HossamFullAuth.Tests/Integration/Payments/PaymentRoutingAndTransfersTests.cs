using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Dashboard;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Project;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Transfer;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class PaymentRoutingAndTransfersTests
{
    [Fact]
    public async Task Routing_And_CashBoxIsolation_EnforcesRoleTypeAndAnchorsHistoricalPayments()
    {
        await using var scenario = await RoutingScenario.CreateAsync(seedCashBox: false);
        var routing = new PaymentRoutingService(scenario.Database.UnitOfWork);

        // 1. Without a Cash Box, Cash routing is blocked with actionable message; Bank/Cheque route to PrimaryBank
        var missingCash = routing.ResolveDestination(scenario.ProjectId, TypeOfPayment.Cash);
        Assert.False(missingCash.Succeeded);
        Assert.Contains("Cash Box", missingCash.Error);

        var bankRoute = routing.ResolveDestination(scenario.ProjectId, TypeOfPayment.BankTransfer);
        Assert.True(bankRoute.Succeeded, bankRoute.Error);
        Assert.Equal(scenario.PrimaryBankId, bankRoute.Account!.Id);

        // 2. Add a Cash Box to Property 1
        var propAcctService = new PropertyBankAccountService(scenario.Database.UnitOfWork);
        var cashRes = await propAcctService.AddAccountAsync(
            scenario.ProjectId, "", "Tower A Cash Box", "", "", isDefault: true, openingBalance: 0m,
            accountType: PropertyAccountType.Cash);
        Assert.True(cashRes.Succeeded, cashRes.Error);
        var cashBoxBankAccountId = await scenario.Database.Context.PropertyBankAccounts
            .Where(a => a.Id == cashRes.Id!.Value)
            .Select(a => a.BankAccountId)
            .SingleAsync();

        // 3. Enforce 1-to-1 Cash Box isolation: Property 2 cannot assign Property 1's Cash Box
        var project2 = TestDataBuilder.Project("Tower B");
        project2.BankAccountsId = scenario.PrimaryBankId;
        scenario.Database.Context.Projects.Add(project2);
        await scenario.Database.Context.SaveChangesAsync();

        var projectSvc = new ProjectManagerService(
            scenario.Database.UnitOfWork,
            new FixedCurrentUser(),
            new BankAccountSelectionService(scenario.Database.Context),
            new FakeFileStorageService());

        var editProj2 = projectSvc.GetForEdit(project2.Id)!;
        editProj2.CashCollectionAccountId = cashBoxBankAccountId;
        var isolationRes = projectSvc.Edit(editProj2);
        Assert.False(isolationRes.Succeeded);
        Assert.Contains(isolationRes.Errors, e => e.Message.Contains("already assigned to another property"));

        // 4. Role vs AccountType validation: PrimaryBank cannot be a Cash Box
        editProj2.CashCollectionAccountId = null;
        editProj2.BankAccountId = cashBoxBankAccountId;
        var mismatchRes = projectSvc.Edit(editProj2);
        Assert.False(mismatchRes.Succeeded);
        Assert.Contains(mismatchRes.Errors, e => e.Field == nameof(editProj2.BankAccountId));

        // 5. Record a Cash payment & a Bank Transfer payment — verify routing preview matches saved TargetAccountId
        var preview = await routing.GetRoutingPreviewAsync(scenario.ProjectId);
        Assert.NotNull(preview);
        Assert.True(preview!.HasCashBox);
        Assert.Equal(cashBoxBankAccountId, preview.CashBoxAccountId);
        Assert.Equal(scenario.PrimaryBankId, preview.PrimaryBankAccountId);

        var contractRes = scenario.CreateMixedContract();
        Assert.True(contractRes.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var payments = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Where(p => p.ContractId == contractRes.ContractId!.Value)
            .OrderBy(p => p.Date)
            .ToListAsync();

        var cashPayment = payments.Single(p => p.TypeOfPayment == TypeOfPayment.Cash);
        var transferPayment = payments.Single(p => p.TypeOfPayment == TypeOfPayment.BankTransfer);
        Assert.Equal("TRN-SCHED-01", transferPayment.ScheduledTransferReference);

        var recorder = scenario.CreatePaymentRecordingService();
        Assert.True(recorder.Record(new ViewPaymentViewModel
        {
            Id = cashPayment.Id,
            Version = cashPayment.Version,
            ContractId = cashPayment.ContractId,
            Amount = cashPayment.Amount,
            Date = cashPayment.Date,
            Type = cashPayment.Type,
            State = cashPayment.State,
            TypeOfPayment = TypeOfPayment.Cash,
            Cash = new ViewCashViewModel { Amount = cashPayment.Amount, ReceivedDate = new DateTime(2026, 2, 1) }
        }).Succeeded);

        Assert.True(recorder.Record(new ViewPaymentViewModel
        {
            Id = transferPayment.Id,
            Version = transferPayment.Version,
            ContractId = transferPayment.ContractId,
            Amount = transferPayment.Amount,
            Date = transferPayment.Date,
            Type = transferPayment.Type,
            State = transferPayment.State,
            TypeOfPayment = TypeOfPayment.BankTransfer,
            Transfer = new ViewTransferViewModel { Amount = transferPayment.Amount, DateOfCollect = new DateTime(2026, 3, 1) }
        }).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var savedCash = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == cashPayment.Id);
        var savedTransfer = await scenario.Database.Context.Payments.AsNoTracking().Include(p => p.Transfer).SingleAsync(p => p.Id == transferPayment.Id);
        Assert.Equal(cashBoxBankAccountId, savedCash.TargetAccountId);
        Assert.Equal(scenario.PrimaryBankId, savedTransfer.TargetAccountId);
        Assert.Equal("TRN-SCHED-01", savedTransfer.Transfer!.ReferenceNumber);

        // 6. Changing Property's Primary Bank later does NOT alter historical TargetAccountId or break ledger integrity
        var altBankRes = await propAcctService.AddAccountAsync(
            scenario.ProjectId, "ADCB", "New Primary Bank", "AE99000111222", "Main", isDefault: true,
            openingBalance: 1_000m, accountType: PropertyAccountType.Bank);
        Assert.True(altBankRes.Succeeded, altBankRes.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var reloadedTransfer = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == transferPayment.Id);
        Assert.Equal(scenario.PrimaryBankId, reloadedTransfer.TargetAccountId);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, r => Assert.True(r.IsHealthy, string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    [Fact]
    public async Task MutabilityGuard_AllowsPendingReceivedReturned_BlocksSentToBankAndHardLocksPaid()
    {
        await using var scenario = await RoutingScenario.CreateAsync(seedCashBox: true);

        // Create a 3-cheque contract:
        // Chq 1 -> stays Received (switchable directly to Cash)
        // Chq 2 -> SentToBank (MUST block direct switching!) -> then Returned (becomes switchable to BankTransfer!)
        // Chq 3 -> switches while Received to Cash -> then Paid/Collected (MUST hard-lock!)
        var model = scenario.CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 3, totalAmount: 30_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0", "0", "0"],
            Dates: ["2026-01-01", "2026-05-01", "2026-09-01"],
            Amounts: ["10000", "10000", "10000"],
            Types: ["1", "1", "1"],
            States: [State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString()],
            BankNames: ["ENBD", "ADCB", "FAB"],
            ChequeNumbers: ["CHQ-M1", "CHQ-M2", "CHQ-M3"],
            ExistingPaymentIds: [],
            ExistingPaymentVersions: [],
            PaymentMethods: ["0", "0", "0"]);

        var created = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(created.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var payments = await scenario.Database.Context.Payments
            .AsNoTracking()
            .Include(p => p.Chqeue)
            .Where(p => p.ContractId == created.ContractId!.Value)
            .OrderBy(p => p.Date)
            .ToListAsync();

        var p1 = payments[0];
        var p2 = payments[1];
        var recorder = scenario.CreatePaymentRecordingService();

        // A. Switch in-hand Received cheque (p1) -> Cash: succeeds, cheque marked Cancelled & NOT deleted
        var switchP1 = recorder.Record(new ViewPaymentViewModel
        {
            Id = p1.Id,
            Version = p1.Version,
            ContractId = p1.ContractId,
            Amount = p1.Amount,
            Date = p1.Date,
            Type = p1.Type,
            State = p1.State,
            TypeOfPayment = TypeOfPayment.Cash,
            AllowMethodChange = true,
            Cash = new ViewCashViewModel { Amount = p1.Amount, ReceivedDate = new DateTime(2026, 1, 2) }
        });
        Assert.True(switchP1.Succeeded, string.Join("; ", switchP1.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var chq1 = await scenario.Database.Context.Cheques.AsNoTracking().SingleAsync(c => c.Id == p1.ChqeueId!.Value);
        Assert.False(chq1.IsDeleted);
        Assert.Equal(ChequeStatus.Cancelled, chq1.Status);
        Assert.NotNull(chq1.ReturnedDate);
        Assert.False(string.IsNullOrWhiteSpace(chq1.ReturnReason));

        // B. Hard-lock check: Attempting to switch p1 again after it is Paid/Collected MUST fail
        var p1Paid = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == p1.Id);
        var attemptOnPaid = recorder.Record(new ViewPaymentViewModel
        {
            Id = p1Paid.Id,
            Version = p1Paid.Version,
            ContractId = p1Paid.ContractId,
            Amount = p1Paid.Amount,
            Date = p1Paid.Date,
            Type = p1Paid.Type,
            State = p1Paid.State,
            TypeOfPayment = TypeOfPayment.BankTransfer,
            AllowMethodChange = true,
            Transfer = new ViewTransferViewModel { Amount = p1Paid.Amount, DateOfCollect = new DateTime(2026, 1, 3) }
        });
        Assert.False(attemptOnPaid.Succeeded);
        Assert.Contains(attemptOnPaid.Errors, e => e.Message.Contains("locked", StringComparison.OrdinalIgnoreCase));

        // C. SentToBank check: Send p2's cheque to bank -> direct switch MUST be blocked
        var chequeManager = new ChequeManagerService(
            scenario.Database.UnitOfWork,
            new FixedCurrentUser(),
            new BankAccountSelectionService(scenario.Database.Context));
        var submissionDate = DateTime.Today > new DateTime(2026, 5, 1)
            ? DateTime.Today
            : new DateTime(2026, 5, 1);
        var returnDate = submissionDate.AddDays(2);
        var draftBatch = chequeManager.GetCreateBankBatch([p2.ChqeueId!.Value], submissionDate);
        Assert.NotNull(draftBatch);
        var batchResult = chequeManager.CreateBankBatch(draftBatch!);
        Assert.True(batchResult.Succeeded, batchResult.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var p2Sent = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == p2.Id);
        var attemptOnSent = recorder.Record(new ViewPaymentViewModel
        {
            Id = p2Sent.Id,
            Version = p2Sent.Version,
            ContractId = p2Sent.ContractId,
            Amount = p2Sent.Amount,
            Date = p2Sent.Date,
            Type = p2Sent.Type,
            State = p2Sent.State,
            TypeOfPayment = TypeOfPayment.Cash,
            AllowMethodChange = true,
            Cash = new ViewCashViewModel { Amount = p2Sent.Amount, ReceivedDate = submissionDate.AddDays(1) }
        });
        Assert.False(attemptOnSent.Succeeded);
        Assert.Contains(attemptOnSent.Errors, e => e.Message.Contains("sent to the bank", StringComparison.OrdinalIgnoreCase));

        // D. Mark p2's cheque Returned -> NOW switching p2 to Bank Transfer succeeds and marks old cheque Cancelled!
        var retForm = chequeManager.GetWorkflow(p2.ChqeueId!.Value, HossamFullAuth.ViewModels.Cheque.ChequeWorkflowOperation.Return, returnDate)!;
        retForm.ReturnReason = "Insufficient Funds";
        Assert.True(chequeManager.MarkReturned(retForm).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var p2Returned = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == p2.Id);
        var switchReturned = recorder.Record(new ViewPaymentViewModel
        {
            Id = p2Returned.Id,
            Version = p2Returned.Version,
            ContractId = p2Returned.ContractId,
            Amount = p2Returned.Amount,
            Date = p2Returned.Date,
            Type = p2Returned.Type,
            State = p2Returned.State,
            TypeOfPayment = TypeOfPayment.BankTransfer,
            AllowMethodChange = true,
            Transfer = new ViewTransferViewModel
            {
                Amount = p2Returned.Amount,
                DateOfCollect = returnDate.AddDays(1),
                ReferenceNumber = "TRN-BOUNCE-SWAP"
            }
        });
        Assert.True(switchReturned.Succeeded, string.Join("; ", switchReturned.Errors.Select(e => e.Message)));
        scenario.Database.Context.ChangeTracker.Clear();

        var chq2 = await scenario.Database.Context.Cheques.AsNoTracking().SingleAsync(c => c.Id == p2.ChqeueId!.Value);
        Assert.False(chq2.IsDeleted);
        Assert.Equal(ChequeStatus.Cancelled, chq2.Status);
        Assert.Equal(returnDate, chq2.ReturnedDate);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, r => Assert.True(r.IsHealthy, string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    [Fact]
    public async Task CashToBankTransfers_PartialFullReversal_BalancesRevenueAndReversalGuard()
    {
        await using var scenario = await RoutingScenario.CreateAsync(seedCashBox: true);

        // Add an extra owner bank account
        var extraBank = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Owner Reserve Bank",
            AccountType = PropertyAccountType.Bank,
            AccountValue = 0m
        });
        scenario.Database.Context.BankAccounts.Add(extraBank);
        await scenario.Database.Context.SaveChangesAsync();

        // Collect 20,000 Cash into Cash Box
        var model = scenario.CreateContractModel(TypeOfPayment.Cash, noOfPayments: 1, totalAmount: 20_000m);
        var schedule = new ContractPaymentScheduleSubmission(
            Ids: ["0"], Dates: ["2026-06-01"], Amounts: ["20000"], Types: ["1"],
            States: [State.PendingPayment.ToString()], BankNames: [""], ChequeNumbers: [""],
            ExistingPaymentIds: [], ExistingPaymentVersions: [], PaymentMethods: ["2"]);
        var contractRes = scenario.CreateContractService().CreateContract(model, schedule);
        Assert.True(contractRes.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var payment = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.ContractId == contractRes.ContractId!.Value);
        Assert.True(scenario.CreatePaymentRecordingService().Record(new ViewPaymentViewModel
        {
            Id = payment.Id,
            Version = payment.Version,
            ContractId = payment.ContractId,
            Amount = payment.Amount,
            Date = payment.Date,
            Type = payment.Type,
            State = payment.State,
            TypeOfPayment = TypeOfPayment.Cash,
            Cash = new ViewCashViewModel { Amount = payment.Amount, ReceivedDate = new DateTime(2026, 6, 1) }
        }).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var transferService = new AccountTransferService(
            scenario.Database.UnitOfWork,
            scenario.Database.Context,
            new FixedCurrentUser(),
            new FakeFileStorageService());

        Assert.Equal(20_000m, await transferService.GetAccountBalanceAsync(scenario.CashBoxId));

        // 1. Partial transfer: 8,000 Cash Box -> Owner Reserve Bank
        var part = await transferService.CreateTransferAsync(new CreateAccountTransferInput
        {
            ProjectId = scenario.ProjectId,
            FromAccountId = scenario.CashBoxId,
            ToAccountId = extraBank.Id,
            Amount = 8_000m,
            TransferDate = new DateTime(2026, 6, 5),
            ReferenceNumber = "DEP-001",
            Notes = "Partial owner sweep"
        });
        Assert.True(part.Succeeded, part.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(12_000m, await transferService.GetAccountBalanceAsync(scenario.CashBoxId));
        Assert.Equal(8_000m, await transferService.GetAccountBalanceAsync(extraBank.Id));

        // 2. Full remaining balance sweep: 12,000 Cash Box -> Primary Bank
        var full = await transferService.CreateTransferAsync(new CreateAccountTransferInput
        {
            ProjectId = scenario.ProjectId,
            FromAccountId = scenario.CashBoxId,
            ToAccountId = scenario.PrimaryBankId,
            Amount = 12_000m,
            TransferDate = new DateTime(2026, 6, 10),
            ReferenceNumber = "DEP-002"
        });
        Assert.True(full.Succeeded, full.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(0m, await transferService.GetAccountBalanceAsync(scenario.CashBoxId));
        Assert.Equal(RoutingScenario.InitialBankBalance + 12_000m, await transferService.GetAccountBalanceAsync(scenario.PrimaryBankId));

        // 3. Over-transfer rejected
        var over = await transferService.CreateTransferAsync(new CreateAccountTransferInput
        {
            FromAccountId = scenario.CashBoxId,
            ToAccountId = scenario.PrimaryBankId,
            Amount = 1m,
            TransferDate = new DateTime(2026, 6, 11)
        });
        Assert.False(over.Succeeded);

        // 4. Tenant Payment row untouched & Dashboard revenue stays 20,000 (not inflated by transfers!)
        var paymentAfter = await scenario.Database.Context.Payments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
        Assert.Equal(scenario.CashBoxId, paymentAfter.TargetAccountId);
        Assert.Equal(State.ClearPayment, paymentAfter.State);

        var dashboard = await new DashboardManagerService(
            scenario.Database.UnitOfWork,
            new PaymentFinancialCollectionEvaluator(scenario.Database.Context))
            .GetDashboardAsync("Admin", new DateTime(2026, 6, 15));
        var monthlyRevenueCard = dashboard.Stats.Single(s => s.Title == "Monthly Revenue");
        Assert.Equal("AED 20,000.00", monthlyRevenueCard.Value);

        // 5. Reversal balance guard: simulate Owner Reserve Bank spending down below 8,000 -> Reversal MUST fail
        var trackedExtra = await scenario.Database.Context.BankAccounts.SingleAsync(a => a.Id == extraBank.Id);
        // Adjust extraBank balance directly via an allowed salary ledger entry to test reversal balance check
        var emp = TestDataBuilder.Audit(new Employee
        {
            Name = "Test Staff",
            PhoneNumber = "0500000000",
            Salary = 5_000m,
            Type = EmployeeType.General
        });
        scenario.Database.Context.Employees.Add(emp);
        await scenario.Database.Context.SaveChangesAsync();
        var sal = TestDataBuilder.Audit(new Salaries
        {
            EmployeeId = emp.Id,
            Ammount = 5_000m,
            State = "Paid",
            Date = new DateTime(2026, 6, 12),
            BankAccountsId = trackedExtra.Id,
            RequiresBankAccountTransaction = true
        });
        scenario.Database.Context.Salaries.Add(sal);
        await scenario.Database.Context.SaveChangesAsync();
        trackedExtra.AccountValue = 3_000m;
        scenario.Database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(new BankAccountTransaction
        {
            BankAccountId = trackedExtra.Id,
            TransactionType = BankAccountTransactionType.SalaryPayment,
            Direction = BankAccountTransactionDirection.Debit,
            Amount = 5_000m,
            BalanceBefore = 8_000m,
            BalanceAfter = 3_000m,
            TransactionDate = new DateTime(2026, 6, 12),
            Description = "Salary debit",
            SalaryId = sal.Id
        }));
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var blockedReversal = await transferService.ReverseTransferAsync(part.TransferId!.Value, "Entered wrong bank");
        Assert.False(blockedReversal.Succeeded);
        Assert.Contains("available balance", blockedReversal.Error, StringComparison.OrdinalIgnoreCase);

        // 6. Reversing the 12,000 transfer from Primary Bank (has 62,000 >= 12,000) succeeds & restores balances!
        var reversal = await transferService.ReverseTransferAsync(full.TransferId!.Value, "Deposit slip bounced");
        Assert.True(reversal.Succeeded, reversal.Error);
        scenario.Database.Context.ChangeTracker.Clear();

        var reversedRow = await scenario.Database.Context.AccountTransfers.AsNoTracking().SingleAsync(t => t.Id == full.TransferId!.Value);
        Assert.Equal(AccountTransferStatus.Reversed, reversedRow.Status);
        Assert.Equal("Deposit slip bounced", reversedRow.ReversalReason);
        Assert.NotNull(reversedRow.ReversedAt);
        Assert.False(reversedRow.IsDeleted);

        Assert.Equal(12_000m, await transferService.GetAccountBalanceAsync(scenario.CashBoxId));
        Assert.Equal(RoutingScenario.InitialBankBalance, await transferService.GetAccountBalanceAsync(scenario.PrimaryBankId));

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, r => Assert.True(r.IsHealthy, string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    [Fact]
    public async Task Migration_AddPaymentRoutingMutabilityAndAccountTransfers_MigratesLegacyRecordsCleanly()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var preContext = new AppDbContext(options, new FixedCurrentUser()))
        {
            var migrator = preContext.GetService<IMigrator>();
            await migrator.MigrateAsync("20261208071229_AddPropertyAccountType");

            await TestDataBuilder.SeedAuditUserAsync(preContext);
            var uid = TestDataBuilder.AuditUserId;
            var now = "2026-01-01 00:00:00";

            // Seed pre-migration BankAccount rows (no AccountType column existed yet)
            await preContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO BankAccount (AccountName, AccountValue, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser, Version)
                VALUES
                    ('Legacy Primary Bank', 10000.00, {0}, 0, {1}, {1}, {2}),
                    ('Legacy Extra Bank', 5000.00, {0}, 0, {1}, {1}, {3}),
                    ('Legacy Cash Box', 2000.00, {0}, 0, {1}, {1}, {4});
                """,
                now, uid, Guid.NewGuid().ToString().ToUpperInvariant(),
                Guid.NewGuid().ToString().ToUpperInvariant(),
                Guid.NewGuid().ToString().ToUpperInvariant());

            // Fetch IDs via raw command
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, AccountName FROM BankAccount ORDER BY Id;";
            var accountIds = new Dictionary<string, int>();
            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    accountIds[reader.GetString(1)] = reader.GetInt32(0);
            }

            var primaryId = accountIds["Legacy Primary Bank"];
            var extraId = accountIds["Legacy Extra Bank"];
            var cashId = accountIds["Legacy Cash Box"];

            // Seed legacy Project
            await preContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO Project (Name, Address, Emirates, PrpNo, LandNo, PlotNo, ElectricityAndWaterAcoount, TypeOfProject, NoofUnits, UnitsCount, BankAccountsId, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
                VALUES ('Legacy Tower', 'Sheikh Zayed Rd', 0, 'PRP-1', 'L-1', 'P-1', 'EW-1', 0, 10, 0, {0}, {1}, 0, {2}, {2});
                """,
                primaryId, now, uid);

            cmd.CommandText = "SELECT Id FROM Project WHERE Name = 'Legacy Tower';";
            var projectId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

            // Seed pre-migration PropertyBankAccount rows: 1 Default Bank, 1 Extra Bank, 1 Cash
            await preContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO PropertyBankAccount (ProjectId, BankAccountId, BankName, AccountName, AccountNumberOrIban, Branch, AccountType, IsDefault, IsActive, Version, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
                VALUES
                    ({0}, {1}, 'ADCB', 'Legacy Primary Bank', 'AE01', 'Main', 0, 1, 1, {4}, {5}, 0, {6}, {6}),
                    ({0}, {2}, 'ENBD', 'Legacy Extra Bank', 'AE02', 'Main', 0, 0, 1, {7}, {5}, 0, {6}, {6}),
                    ({0}, {3}, '', 'Legacy Cash Box', '', '', 1, 0, 1, {8}, {5}, 0, {6}, {6});
                """,
                projectId, primaryId, extraId, cashId,
                Guid.NewGuid().ToString().ToUpperInvariant(), now, uid,
                Guid.NewGuid().ToString().ToUpperInvariant(),
                Guid.NewGuid().ToString().ToUpperInvariant());
        }

        // Apply latest migration (AddPaymentRoutingMutabilityAndAccountTransfers)
        await using (var postContext = new AppDbContext(options, new FixedCurrentUser()))
        {
            await postContext.Database.MigrateAsync();

            var accounts = await postContext.BankAccounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            Assert.Equal(PropertyAccountType.Bank, accounts.Single(a => a.AccountName == "Legacy Primary Bank").AccountType);
            Assert.Equal(PropertyAccountType.Bank, accounts.Single(a => a.AccountName == "Legacy Extra Bank").AccountType);
            Assert.Equal(PropertyAccountType.Cash, accounts.Single(a => a.AccountName == "Legacy Cash Box").AccountType);

            var links = await postContext.PropertyBankAccounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            Assert.Equal(RoutingRole.PrimaryBank, links.Single(l => l.AccountName == "Legacy Primary Bank").RoutingRole);
            Assert.Equal(RoutingRole.Extra, links.Single(l => l.AccountName == "Legacy Extra Bank").RoutingRole);
            Assert.Equal(RoutingRole.CashCollection, links.Single(l => l.AccountName == "Legacy Cash Box").RoutingRole);
        }
    }

    [Fact]
    public async Task UiScreens_RenderDynamicScheduleDestinationPreviewLockAndCashTransfers()
    {
        using var factory = new CustomWebApplicationFactory();
        int contractId = 0, pendingPaymentId = 0;

        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var primaryBank = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "ADCB Primary Bank",
                AccountType = PropertyAccountType.Bank,
                BankName = "ADCB",
                AccountValue = 10_000m
            });
            var cashBox = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Marina Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 3_500m
            });
            db.BankAccounts.AddRange(primaryBank, cashBox);
            await db.SaveChangesAsync();

            var project = TestDataBuilder.Project("Marina Residence");
            project.BankAccountsId = primaryBank.Id;
            var tenant = TestDataBuilder.Tenant("ui-tenant");
            var dep = TestDataBuilder.Deposit();
            db.AddRange(project, tenant, dep);
            await db.SaveChangesAsync();

            db.PropertyBankAccounts.AddRange(
                TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = project.Id,
                    BankAccountId = primaryBank.Id,
                    AccountName = primaryBank.AccountName,
                    AccountType = PropertyAccountType.Bank,
                    RoutingRole = RoutingRole.PrimaryBank,
                    IsDefault = true,
                    IsActive = true
                }),
                TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = project.Id,
                    BankAccountId = cashBox.Id,
                    AccountName = cashBox.AccountName,
                    AccountType = PropertyAccountType.Cash,
                    RoutingRole = RoutingRole.CashCollection,
                    IsDefault = true,
                    IsActive = true
                }));

            var unit = TestDataBuilder.Unit(project.Id, "MR-101");
            db.Units.Add(unit);
            await db.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, dep.Id, DateTime.Today, DateTime.Today.AddYears(1));
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            contractId = contract.Id;

            var pending = TestDataBuilder.Payment(contract.Id, 5_000m, DateTime.Today.AddDays(10), State.PendingPayment);
            pending.Cash = null!;
            pending.TypeOfPayment = TypeOfPayment.BankTransfer;

            var receivedChequePayment = TestDataBuilder.Payment(contract.Id, 5_000m, DateTime.Today.AddDays(20), State.PendingPayment);
            receivedChequePayment.Cash = null!;
            receivedChequePayment.TypeOfPayment = TypeOfPayment.Cheque;
            receivedChequePayment.Chqeue = TestDataBuilder.Audit(new Cheque
            {
                Amount = 5_000m,
                ReceivedDate = DateTime.Today,
                BankName = "ADCB",
                ChequeNo = "CHQ-UI-01",
                Status = ChequeStatus.Received,
                BankAccountsId = primaryBank.Id,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });

            var paid = TestDataBuilder.Payment(contract.Id, 5_000m, DateTime.Today, State.ClearPayment);
            paid.TypeOfPayment = TypeOfPayment.Cash;
            paid.TargetAccountId = cashBox.Id;
            paid.Cash = TestDataBuilder.Audit(new Cash
            {
                Amount = 5_000m,
                ReceivedDate = DateTime.Today,
                BankStateAtt = string.Empty,
                DepositRecAtt = string.Empty
            });
            db.Payments.AddRange(pending, receivedChequePayment, paid);
            await db.SaveChangesAsync();
            pendingPaymentId = pending.Id;
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var projectCreateHtml = await client.GetStringAsync("/Project/Create");
        Assert.Contains("Primary Bank Account", projectCreateHtml);
        Assert.Contains("Cash Collection Account", projectCreateHtml);
        Assert.Contains("Auto-Create", projectCreateHtml);

        var contractCreateHtml = await client.GetStringAsync("/Contract/Create");
        Assert.Contains("Default Payment Method", contractCreateHtml);
        Assert.Contains("Payment details", contractCreateHtml);
        Assert.Contains("Property Cash Box", contractCreateHtml);

        var payHtml = await client.GetStringAsync($"/Payment/Pay/{pendingPaymentId}");
        Assert.Contains("ADCB Primary Bank", payHtml);
        Assert.Contains("Marina Cash Box", payHtml);
        Assert.Contains("data-destination-pill", payHtml);
        Assert.Contains("Destination:", payHtml);

        var contractPaymentsHtml = await client.GetStringAsync($"/Payment/GetContract/{contractId}");
        Assert.Contains("Switch Method", contractPaymentsHtml);
        Assert.Contains("Settled", contractPaymentsHtml);
        Assert.Contains("Locked", contractPaymentsHtml);

        var transfersHtml = await client.GetStringAsync("/AccountTransfer");
        Assert.Contains("Cash Boxes &amp; Internal Transfers", transfersHtml);
        Assert.Contains("Marina Cash Box", transfersHtml);
        Assert.Contains("Transfer Cash to Bank", transfersHtml);
        Assert.Contains("Transfer Full Balance", transfersHtml);
    }

    private sealed class RoutingScenario : IAsyncDisposable
    {
        public const decimal InitialBankBalance = 50_000m;

        public required SqliteTestDatabase Database { get; init; }
        public required int ProjectId { get; init; }
        public required int UnitId { get; init; }
        public required int TenantId { get; init; }
        public required int PrimaryBankId { get; init; }
        public int CashBoxId { get; init; }

        public static async Task<RoutingScenario> CreateAsync(bool seedCashBox = true)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            var context = database.Context;
            await TestDataBuilder.SeedAuditUserAsync(context);

            var project = TestDataBuilder.Project("Tower A");
            var tenant = TestDataBuilder.Tenant("routing-tenant");
            context.AddRange(project, tenant);
            await context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, "TA-101");
            context.Units.Add(unit);
            await context.SaveChangesAsync();

            var propAcctService = new PropertyBankAccountService(database.UnitOfWork);
            var primaryRes = await propAcctService.AddAccountAsync(
                project.Id, "Emirates NBD", "Tower A Primary", "AE110260001012345678901",
                "Main", isDefault: true, openingBalance: InitialBankBalance, accountType: PropertyAccountType.Bank);
            Assert.True(primaryRes.Succeeded, primaryRes.Error);
            var primaryBankId = await context.PropertyBankAccounts
                .Where(a => a.Id == primaryRes.Id!.Value)
                .Select(a => a.BankAccountId)
                .SingleAsync();

            int cashBoxId = 0;
            if (seedCashBox)
            {
                var cashRes = await propAcctService.AddAccountAsync(
                    project.Id, "", "Tower A Cash Box", "", "", isDefault: true, openingBalance: 0m,
                    accountType: PropertyAccountType.Cash);
                Assert.True(cashRes.Succeeded, cashRes.Error);
                cashBoxId = await context.PropertyBankAccounts
                    .Where(a => a.Id == cashRes.Id!.Value)
                    .Select(a => a.BankAccountId)
                    .SingleAsync();
            }

            context.ChangeTracker.Clear();

            return new RoutingScenario
            {
                Database = database,
                ProjectId = project.Id,
                UnitId = unit.Id,
                TenantId = tenant.Id,
                PrimaryBankId = primaryBankId,
                CashBoxId = cashBoxId
            };
        }

        public CreateContractViewModel CreateContractModel(TypeOfPayment defaultMethod, int noOfPayments, decimal totalAmount) => new()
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

        public ContractOperationResult CreateMixedContract()
        {
            var model = CreateContractModel(TypeOfPayment.Cheque, noOfPayments: 3, totalAmount: 30_000m);
            var schedule = new ContractPaymentScheduleSubmission(
                Ids: ["0", "0", "0"],
                Dates: ["2026-01-01", "2026-02-01", "2026-03-01"],
                Amounts: ["10000", "10000", "10000"],
                Types: ["1", "1", "1"],
                States: [State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString()],
                BankNames: ["ENBD", "", ""],
                ChequeNumbers: ["CHQ-MIX-01", "", ""],
                ExistingPaymentIds: [],
                ExistingPaymentVersions: [],
                PaymentMethods: ["0", "2", "1"],
                TransferReferences: ["", "", "TRN-SCHED-01"]);

            return CreateContractService().CreateContract(model, schedule);
        }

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
            new PropertyBankAccountResolver(Database.UnitOfWork),
            new PaymentRoutingService(Database.UnitOfWork));

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
