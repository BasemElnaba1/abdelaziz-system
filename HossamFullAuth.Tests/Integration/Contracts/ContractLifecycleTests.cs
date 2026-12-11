using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.Services.Unit;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed partial class ContractLifecycleTests
{
    [Fact]
    public async Task EscalateToLegal_RemovesUnpaidFromPendingPayments_HoldsCheques_RespectsOccupancy_AndShowsInLegalCasesReport()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [10_000m, 10_000m, 10_000m],
            methods: [TypeOfPayment.Cheque, TypeOfPayment.Cheque, TypeOfPayment.Cash],
            recordChequesUpfront: [true, true, false]);

        // Settle installment 1 normally via Cheque Received -> SentToBank -> Withdrawn OR Cash on inst 3? Let's record inst 3 Cash upfront.
        // Instead let's keep 1 Cheque Received, 1 Cash Pending, 1 Cash Paid via Record so we assert Collected stays Collected!
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var recorder = scope.ServiceProvider.GetRequiredService<IPaymentRecordingService>();
            var p3 = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .LastAsync();
            var payRes = recorder.Record(new ViewPaymentViewModel
            {
                Id = p3.Id,
                Version = p3.Version,
                ContractId = p3.ContractId,
                Amount = p3.Amount,
                Date = p3.Date,
                Type = p3.Type,
                State = p3.State,
                TypeOfPayment = TypeOfPayment.Cash,
                Cash = new ViewCashViewModel { Amount = p3.Amount, ReceivedDate = DateTime.Today }
            });
            Assert.True(payRes.Succeeded, string.Join("; ", payRes.Errors.Select(e => e.Message)));
        }

        // Act: Escalate to Legal Action with UnitStillOccupied = true (releaseUnit = false)
        int legalCaseId;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var preview = await lifecycle.GetEscalateToLegalPreviewAsync(seeded.ContractId);
            Assert.NotNull(preview);
            Assert.Equal(2, preview.UnpaidInstallmentCount);
            Assert.Equal(20_000m, preview.TotalAmountToFreeze);
            Assert.Equal(2, preview.ChequesToHoldCount);

            var escalateResult = await lifecycle.EscalateToLegalAsync(new EscalateToLegalInput
            {
                ContractId = seeded.ContractId,
                CaseNumber = "RDC-2026-101",
                OpenedDate = DateTime.Today,
                Notes = "Tenant defaulted on installments 1 and 2",
                UnitStillOccupied = true
            });
            Assert.True(escalateResult.Succeeded, escalateResult.Message);
            legalCaseId = escalateResult.LegalCaseId!.Value;
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            Assert.Equal(ContractState.LegalAction, contract.ContractState);

            var unit = await db.Units.AsNoTracking().SingleAsync(u => u.Id == seeded.UnitId);
            Assert.Equal(UnitState.Occupied, unit.State);

            // UnitOccupancySyncService must NOT release an Occupied unit held under an open Legal Case
            var sync = scope.ServiceProvider.GetRequiredService<IUnitOccupancySyncService>();
            var released = await sync.ReleaseExpiredUnitsAsync();
            Assert.Equal(0, released);

            var frozenPayments = await db.Payments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.ContractId == seeded.ContractId && p.State == State.FrozenLegal)
                .ToListAsync();
            Assert.Equal(2, frozenPayments.Count);
            Assert.All(frozenPayments, p => Assert.Equal(legalCaseId, p.LegalCaseId));

            var heldCheques = await db.Cheques.AsNoTracking()
                .Where(c => !c.IsDeleted && c.Status == ChequeStatus.HeldForLegal)
                .ToListAsync();
            Assert.Equal(2, heldCheques.Count);

            // Verify Pending Payments workspace strictly excludes FrozenLegal installments and populates Legal banner stats
            var workspace = scope.ServiceProvider.GetRequiredService<PaymentWorkspaceQuery>();
            var indexModel = await workspace.GetAsync("all", includeSummary: true, CancellationToken.None, paginate: false);
            Assert.DoesNotContain(indexModel.Payments, p => p.State == State.FrozenLegal);
            Assert.Equal(1, indexModel.Summary.LegalActionContractsCount);
            Assert.Equal(20_000m, indexModel.Summary.LegalFrozenTotalAmount);
            Assert.Equal(0m, indexModel.Summary.Outstanding);

            // Verify Legal Cases Report lists the case accurately
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var report = await lifecycle.GetLegalCasesReportAsync();
            Assert.Equal(20_000m, report.InDisputeOpenTotal);
            Assert.Equal(1, report.OpenCasesCount);
            var row = Assert.Single(report.Cases);
            Assert.Equal("RDC-2026-101", row.CaseNumber);
            Assert.Equal(20_000m, row.CurrentFrozenRemaining);

            // Verify normal PaymentRecordingService blocks FrozenLegal installments
            var recorder = scope.ServiceProvider.GetRequiredService<IPaymentRecordingService>();
            var blockedResult = recorder.Record(new ViewPaymentViewModel
            {
                Id = frozenPayments[0].Id,
                Version = frozenPayments[0].Version,
                ContractId = seeded.ContractId,
                Amount = frozenPayments[0].Amount,
                Date = frozenPayments[0].Date,
                Type = frozenPayments[0].Type,
                State = State.PendingPayment,
                TypeOfPayment = TypeOfPayment.Cash,
                Cash = new ViewCashViewModel { Amount = frozenPayments[0].Amount, ReceivedDate = DateTime.Today }
            });
            Assert.False(blockedResult.Succeeded);
        }

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task EscalateToLegal_PartiallyPaidInstallment_PreservesPaidPortionInRevenue_AndFreezesOnlyRemainder()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [10_000m, 10_000m],
            methods: [TypeOfPayment.Cash, TypeOfPayment.BankTransfer],
            recordChequesUpfront: [false, false]);

        int firstPaymentId;
        int firstInstallmentId;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firstPayment = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .FirstAsync();
            firstPaymentId = firstPayment.Id;

            var inst = await db.ScheduledInstallments.AsNoTracking()
                .SingleAsync(i => !i.IsDeleted && i.LegacyPaymentId == firstPayment.Id);
            firstInstallmentId = inst.Id;

            var collections = scope.ServiceProvider.GetRequiredService<ICollectionsService>();
            var partialRes = await collections.RecordTransactionAsync(new RecordInstallmentTransactionInput
            {
                ScheduledInstallmentId = firstInstallmentId,
                Method = TypeOfPayment.Cash,
                Amount = 4_000m,
                TransactionDate = new DateTime(2026, 2, 10),
                ReceiptNumber = "RCP-PARTIAL-01"
            });
            Assert.True(partialRes.Succeeded, partialRes.Error);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var preview = await lifecycle.GetEscalateToLegalPreviewAsync(seeded.ContractId);
            Assert.NotNull(preview);
            Assert.Equal(1, preview.PartiallyPaidInstallmentCount);
            Assert.Equal(16_000m, preview.TotalAmountToFreeze); // 6,000 remainder + 10,000 unpaid inst 2

            var escalateResult = await lifecycle.EscalateToLegalAsync(new EscalateToLegalInput
            {
                ContractId = seeded.ContractId,
                CaseNumber = "CASE-PARTIAL-1",
                OpenedDate = DateTime.Today,
                UnitStillOccupied = false // Explicitly release unit
            });
            Assert.True(escalateResult.Succeeded, escalateResult.Message);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var unit = await db.Units.AsNoTracking().SingleAsync(u => u.Id == seeded.UnitId);
            Assert.Equal(UnitState.Vacant, unit.State);

            var paidParent = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == firstPaymentId);
            Assert.Equal(State.ClearPayment, paidParent.State);
            Assert.Equal(4_000m, paidParent.Amount);

            var frozenRows = await db.Payments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.ContractId == seeded.ContractId && p.State == State.FrozenLegal)
                .OrderBy(p => p.Date)
                .ThenBy(p => p.Id)
                .ToListAsync();
            Assert.Equal(2, frozenRows.Count);
            Assert.Equal(6_000m, frozenRows[0].Amount);
            Assert.Equal(firstPaymentId, frozenRows[0].ParentPaymentId);
            Assert.Equal(10_000m, frozenRows[1].Amount);

            // Actual revenue evaluator confirms AED 4,000 Collected, and Pending Payments has 0 Outstanding
            var evaluator = scope.ServiceProvider.GetRequiredService<IPaymentFinancialCollectionEvaluator>();
            var evals = await evaluator.EvaluateManyAsync([paidParent.Id, frozenRows[0].Id, frozenRows[1].Id]);
            Assert.Equal(FinancialCollectionStatus.Collected, evals[paidParent.Id].Status);
            Assert.Equal(new DateTime(2026, 2, 10), evals[paidParent.Id].CollectionDate);
            Assert.Equal(FinancialCollectionStatus.FrozenLegal, evals[frozenRows[0].Id].Status);

            var workspace = scope.ServiceProvider.GetRequiredService<PaymentWorkspaceQuery>();
            var index = await workspace.GetAsync("all", includeSummary: true, CancellationToken.None, paginate: false);
            Assert.DoesNotContain(index.Payments, p => p.State == State.FrozenLegal);
            Assert.Equal(0m, index.Summary.Outstanding);
            Assert.Equal(16_000m, index.Summary.LegalFrozenTotalAmount);
        }

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task SettleLegalCase_PostsRevenueOnActualPaymentDate_CreditsAccount_AndClosesRemainderAsBadDebt()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [10_000m, 10_000m],
            methods: [TypeOfPayment.Cheque, TypeOfPayment.BankTransfer],
            recordChequesUpfront: [true, false]);

        int legalCaseId;
        List<int> frozenIds;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var esc = await lifecycle.EscalateToLegalAsync(new EscalateToLegalInput
            {
                ContractId = seeded.ContractId,
                CaseNumber = "CASE-SETTLE-99",
                OpenedDate = new DateTime(2026, 3, 1),
                UnitStillOccupied = true
            });
            Assert.True(esc.Succeeded, esc.Message);
            legalCaseId = esc.LegalCaseId!.Value;

            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            frozenIds = await db.Payments.AsNoTracking()
                .Where(p => p.LegalCaseId == legalCaseId && p.State == State.FrozenLegal)
                .OrderBy(p => p.Date)
                .Select(p => p.Id)
                .ToListAsync();
        }

        var settlementDate = new DateTime(2026, 5, 15);
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();

            // Settle 1st installment (which previously held a Cheque) via Cash into CashBox AND close 2nd as Bad Debt
            var settleRes = await lifecycle.SettleLegalCaseAsync(new SettleLegalCaseInput
            {
                LegalCaseId = legalCaseId,
                SelectedPaymentIds = [frozenIds[0]],
                PaymentDate = settlementDate,
                PaymentMethod = TypeOfPayment.Cash,
                TargetAccountId = seeded.CashBoxId,
                JudgmentSummary = "Court awarded 10,000 immediate cash settlement; remainder waived.",
                CloseRemainderAsBadDebt = true
            });
            Assert.True(settleRes.Succeeded, settleRes.Message);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var legalCase = await db.LegalCases.AsNoTracking().SingleAsync(lc => lc.Id == legalCaseId);
            Assert.Equal(LegalCaseStatus.PartiallySettled, legalCase.Status);
            Assert.Equal(10_000m, legalCase.RecoveredAmount);
            Assert.Equal(10_000m, legalCase.BadDebtAmount);
            Assert.NotNull(legalCase.ClosedAt);

            var settledPayment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == frozenIds[0]);
            Assert.Equal(State.ClearPayment, settledPayment.State);
            Assert.Equal(TypeOfPayment.Cash, settledPayment.TypeOfPayment);
            Assert.Equal(seeded.CashBoxId, settledPayment.TargetAccountId);

            // Prior HeldForLegal cheque must be Cancelled non-destructively (not deleted)
            var cancelledCheque = await db.Cheques.AsNoTracking()
                .SingleAsync(c => !c.IsDeleted && c.ChequeNo == "LC-CHQ-1");
            Assert.Equal(ChequeStatus.Cancelled, cancelledCheque.Status);

            var badDebtPayment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == frozenIds[1]);
            Assert.Equal(State.BadDebt, badDebtPayment.State);

            var cashBox = await db.BankAccounts.AsNoTracking().SingleAsync(a => a.Id == seeded.CashBoxId);
            Assert.Equal(10_000m, cashBox.AccountValue);

            var evaluator = scope.ServiceProvider.GetRequiredService<IPaymentFinancialCollectionEvaluator>();
            var evals = await evaluator.EvaluateManyAsync([frozenIds[0], frozenIds[1]]);
            Assert.Equal(FinancialCollectionStatus.Collected, evals[frozenIds[0]].Status);
            Assert.Equal(settlementDate, evals[frozenIds[0]].CollectionDate);
            Assert.Equal(FinancialCollectionStatus.BadDebt, evals[frozenIds[1]].Status);
        }

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task MarkLegalCaseBadDebt_ArchivesPermanently_AndNeverReappearsInPendingOrTenantPortal()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [7_500m, 7_500m],
            methods: [TypeOfPayment.BankTransfer, TypeOfPayment.Cash],
            recordChequesUpfront: [false, false]);

        int legalCaseId;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var esc = await lifecycle.EscalateToLegalAsync(new EscalateToLegalInput
            {
                ContractId = seeded.ContractId,
                CaseNumber = "CASE-BD-01",
                OpenedDate = DateTime.Today.AddDays(-10)
            });
            Assert.True(esc.Succeeded, esc.Message);
            legalCaseId = esc.LegalCaseId!.Value;

            var bdRes = await lifecycle.MarkLegalCaseBadDebtAsync(new MarkLegalCaseBadDebtInput
            {
                LegalCaseId = legalCaseId,
                JudgmentDate = DateTime.Today,
                JudgmentSummary = "Tenant absconded"
            });
            Assert.True(bdRes.Succeeded, bdRes.Message);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var lc = await db.LegalCases.AsNoTracking().SingleAsync(x => x.Id == legalCaseId);
            Assert.Equal(LegalCaseStatus.Uncollectible, lc.Status);
            Assert.Equal(15_000m, lc.BadDebtAmount);

            var payments = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .ToListAsync();
            Assert.All(payments, p => Assert.Equal(State.BadDebt, p.State));

            // Strict whitelist check across PaymentWorkspaceQuery
            var workspace = scope.ServiceProvider.GetRequiredService<PaymentWorkspaceQuery>();
            var all = await workspace.GetAsync("all", includeSummary: true, CancellationToken.None, paginate: false);
            Assert.Empty(all.Payments);
            Assert.Equal(0m, all.Summary.Outstanding);
            Assert.Equal(0, all.Summary.LegalActionContractsCount);

            // Legal Cases Report BadDebt KPI reflects 15,000
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var report = await lifecycle.GetLegalCasesReportAsync(statusFilter: "baddebt");
            Assert.Equal(15_000m, report.UncollectibleBadDebtTotal);
            Assert.Single(report.Cases);
        }
    }

    [Fact]
    public async Task EarlyTermination_VoidsOnlyFutureObligations_PreservesPastPaidAndArrears_NonDestructively()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [5_000m, 5_000m, 5_000m, 5_000m],
            methods: [TypeOfPayment.Cash, TypeOfPayment.BankTransfer, TypeOfPayment.Cheque, TypeOfPayment.Cash],
            recordChequesUpfront: [false, false, true, false],
            startDate: new DateTime(2026, 1, 1),
            endDate: new DateTime(2026, 12, 31));

        // Dates from helper are 2026-01-01, 2026-04-01, 2026-07-01, 2026-10-01.
        // Pay installment 1 (2026-01-01). Leave installment 2 (2026-04-01) unpaid arrears.
        // Terminate effective 2026-05-15 -> inst 3 & 4 (> 2026-05-15) must be Voided + future cheque Cancelled; inst 1 & 2 untouched.
        List<int> paymentIds;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var payments = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
            paymentIds = payments.Select(p => p.Id).ToList();

            var recorder = scope.ServiceProvider.GetRequiredService<IPaymentRecordingService>();
            var pay1 = recorder.Record(new ViewPaymentViewModel
            {
                Id = payments[0].Id,
                Version = payments[0].Version,
                ContractId = seeded.ContractId,
                Amount = payments[0].Amount,
                Date = payments[0].Date,
                Type = payments[0].Type,
                State = payments[0].State,
                TypeOfPayment = TypeOfPayment.Cash,
                Cash = new ViewCashViewModel { Amount = payments[0].Amount, ReceivedDate = new DateTime(2026, 1, 2) }
            });
            Assert.True(pay1.Succeeded, string.Join("; ", pay1.Errors.Select(e => e.Message)));
        }

        var cutoff = new DateTime(2026, 5, 15);
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();

            var preview = await lifecycle.PreviewEarlyTerminationAsync(seeded.ContractId, cutoff);
            Assert.NotNull(preview);
            Assert.Equal(2, preview.PreservedCount);
            Assert.Equal(1, preview.PreservedPaidCount);
            Assert.Equal(1, preview.PreservedUnpaidArrearsCount);
            Assert.Equal(5_000m, preview.PreservedUnpaidArrearsAmount);
            Assert.Equal(2, preview.VoidedInstallmentCount);
            Assert.Equal(10_000m, preview.VoidedInstallmentAmount);
            Assert.Equal(1, preview.CancelledChequesCount);

            var termRes = await lifecycle.TerminateEarlyAsync(new EarlyTerminationInput
            {
                ContractId = seeded.ContractId,
                ActualTerminationDate = cutoff,
                Reason = "Tenant relocated"
            });
            Assert.True(termRes.Succeeded, termRes.Message);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            Assert.Equal(ContractState.EarlyTerminated, contract.ContractState);
            Assert.Equal(cutoff, contract.ActualTerminationDate);
            Assert.Equal("Tenant relocated", contract.TerminationReason);

            var rows = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId)
                .OrderBy(p => p.Date)
                .ToListAsync();
            Assert.Equal(4, rows.Count);
            Assert.All(rows, r => Assert.False(r.IsDeleted)); // Non-destructive

            Assert.Equal(State.ClearPayment, rows[0].State);   // Past paid intact
            Assert.Equal(State.PendingPayment, rows[1].State); // Past arrears still collectible
            Assert.Equal(State.Voided, rows[2].State);         // Future voided
            Assert.Equal(State.Voided, rows[3].State);         // Future voided
            Assert.Contains("Early Termination", rows[2].VoidReason);

            var cancelledFutureCheque = await db.Cheques.AsNoTracking()
                .SingleAsync(c => !c.IsDeleted && c.ChequeNo == "LC-CHQ-3");
            Assert.Equal(ChequeStatus.Cancelled, cancelledFutureCheque.Status);

            // Pending Payments shows ONLY the 1 unpaid arrears (AED 5,000), NEVER the 2 voided future rows
            var workspace = scope.ServiceProvider.GetRequiredService<PaymentWorkspaceQuery>();
            var index = await workspace.GetAsync("all", includeSummary: true, CancellationToken.None, paginate: false);
            Assert.Equal(5_000m, index.Summary.Outstanding);
            Assert.Equal(2, index.Payments.Count); // 1 Collected + 1 Outstanding
            Assert.DoesNotContain(index.Payments, p => p.State == State.Voided);
        }

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task EarlyTermination_UnitAvailability_PastDateReleasesImmediately_FutureDateSchedulesUntilCutoff()
    {
        using var factory = new CustomWebApplicationFactory();
        var today = DateTime.Today;
        var futureTermination = today.AddDays(30);

        var immediateContract = await SeedContractWithScheduleAsync(
            factory,
            amounts: [5_000m, 5_000m],
            methods: [TypeOfPayment.Cash, TypeOfPayment.Cash],
            recordChequesUpfront: [false, false],
            startDate: today.AddMonths(-3),
            endDate: today.AddMonths(9),
            unitSuffix: "IMM-1");

        var futureContract = await SeedContractWithScheduleAsync(
            factory,
            amounts: [5_000m, 5_000m],
            methods: [TypeOfPayment.Cash, TypeOfPayment.Cash],
            recordChequesUpfront: [false, false],
            startDate: today.AddMonths(-3),
            endDate: today.AddMonths(9),
            unitSuffix: "FUT-2");

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();

            var r1 = await lifecycle.TerminateEarlyAsync(new EarlyTerminationInput
            {
                ContractId = immediateContract.ContractId,
                ActualTerminationDate = today,
                Reason = "Same day exit"
            });
            Assert.True(r1.Succeeded, r1.Message);

            var r2 = await lifecycle.TerminateEarlyAsync(new EarlyTerminationInput
            {
                ContractId = futureContract.ContractId,
                ActualTerminationDate = futureTermination,
                Reason = "30-day notice given"
            });
            Assert.True(r2.Succeeded, r2.Message);
        }

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var unitImm = await db.Units.AsNoTracking().SingleAsync(u => u.Id == immediateContract.UnitId);
            Assert.Equal(UnitState.Vacant, unitImm.State);

            var unitFut = await db.Units.AsNoTracking().SingleAsync(u => u.Id == futureContract.UnitId);
            Assert.Equal(UnitState.Occupied, unitFut.State);

            // Occupancy sync running TODAY must keep future-terminated unit Occupied (no premature double-booking!)
            var sync = scope.ServiceProvider.GetRequiredService<IUnitOccupancySyncService>();
            var released = await sync.ReleaseExpiredUnitsAsync();
            Assert.Equal(0, released);

            unitFut = await db.Units.AsNoTracking().SingleAsync(u => u.Id == futureContract.UnitId);
            Assert.Equal(UnitState.Occupied, unitFut.State);

            // UnitManagerService.Get surfaces ScheduledAvailableDate
            var unitSvc = scope.ServiceProvider.GetRequiredService<IUnitManagerService>();
            var unitVm = unitSvc.Get(futureContract.UnitId);
            Assert.NotNull(unitVm);
            Assert.Equal(futureTermination, unitVm.ScheduledAvailableDate);

            // Once today advances past ActualTerminationDate, UnitOccupancySyncService releases it to Vacant
            var currentUser = scope.ServiceProvider.GetRequiredService<ICurrentUser>();
            var postTerminationSync = new UnitOccupancySyncService(
                db,
                currentUser,
                new FixedTimeProvider(new DateTimeOffset(DateTime.SpecifyKind(futureTermination.AddDays(1), DateTimeKind.Utc))));
            var releasedAfterCutoff = await postTerminationSync.ReleaseExpiredUnitsAsync();
            Assert.Equal(1, releasedAfterCutoff);

            var unitAfterCutoff = await db.Units.AsNoTracking().SingleAsync(u => u.Id == futureContract.UnitId);
            Assert.Equal(UnitState.Vacant, unitAfterCutoff.State);
        }
    }

    [Fact]
    public async Task LifecycleEndpoints_RenderCleanlyForLegalActionAndEarlyTerminatedContracts()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedContractWithScheduleAsync(
            factory,
            amounts: [8_000m, 8_000m],
            methods: [TypeOfPayment.Cheque, TypeOfPayment.Cash],
            recordChequesUpfront: [true, false]);

        int legalCaseId;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var lifecycle = scope.ServiceProvider.GetRequiredService<IContractLifecycleService>();
            var esc = await lifecycle.EscalateToLegalAsync(new EscalateToLegalInput
            {
                ContractId = seeded.ContractId,
                CaseNumber = "LC-UI-500",
                OpenedDate = DateTime.Today
            });
            Assert.True(esc.Succeeded, esc.Message);
            legalCaseId = esc.LegalCaseId!.Value;
        }

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var contractHtml = await client.GetStringAsync($"/Contract/Get/{seeded.ContractId}");
        Assert.Contains("Legal Action", contractHtml);
        Assert.Contains("LC-UI-500", contractHtml);
        Assert.Contains("Frozen (LC-UI-500)", contractHtml);

        var paymentHtml = await client.GetStringAsync("/Payment");
        Assert.Contains("View Legal Cases Report", paymentHtml);
        Assert.Contains("16,000.00", paymentHtml);

        var reportHtml = await client.GetStringAsync($"/LegalCase?openCaseId={legalCaseId}");
        Assert.Contains("Legal Cases Report", reportHtml);
        Assert.Contains("LC-UI-500", reportHtml);

        var detailsResponse = await client.GetAsync($"/LegalCase/Details/{legalCaseId}");
        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        var detailsJson = await detailsResponse.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(detailsJson);
        Assert.Equal("LC-UI-500", doc.RootElement.GetProperty("caseNumber").GetString());
        Assert.Equal(16_000m, doc.RootElement.GetProperty("currentFrozenRemaining").GetDecimal());
    }

    private sealed record SeededLifecycleContract(int ContractId, int UnitId, int ProjectId, int PrimaryBankId, int CashBoxId);

    private static async Task<SeededLifecycleContract> SeedContractWithScheduleAsync(
        CustomWebApplicationFactory factory,
        decimal[] amounts,
        TypeOfPayment[] methods,
        bool[] recordChequesUpfront,
        DateTime? startDate = null,
        DateTime? endDate = null,
        string unitSuffix = "101")
    {
        var start = (startDate ?? new DateTime(2026, 1, 1)).Date;
        var end = (endDate ?? new DateTime(2026, 12, 31)).Date;
        if (end <= start) end = start.AddYears(1).AddDays(-1);

        using var scope = factory.Services.CreateScope();
        SetSeedUserContext(scope);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await TestDataBuilder.SeedAuditUserAsync(db);

        var primaryBank = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = $"ADCB Primary ({unitSuffix})",
            AccountType = PropertyAccountType.Bank,
            BankName = "ADCB",
            AccountValue = 0m
        });
        var cashBox = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = $"Cash Box ({unitSuffix})",
            AccountType = PropertyAccountType.Cash,
            AccountValue = 0m
        });
        db.BankAccounts.AddRange(primaryBank, cashBox);
        await db.SaveChangesAsync();

        var project = TestDataBuilder.Project($"Project {unitSuffix}");
        project.BankAccountsId = primaryBank.Id;
        var tenant = TestDataBuilder.Tenant($"lc-{unitSuffix}-{Guid.NewGuid():N}".Substring(0, 14));
        db.AddRange(project, tenant);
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

        var unit = TestDataBuilder.Unit(project.Id, $"U-{unitSuffix}");
        db.Units.Add(unit);
        await db.SaveChangesAsync();

        var ids = new List<string>();
        var dates = new List<string>();
        var amountStrs = new List<string>();
        var types = new List<string>();
        var states = new List<string>();
        var bankNames = new List<string>();
        var chequeNumbers = new List<string>();
        var methodStrs = new List<string>();
        var transferRefs = new List<string>();

        for (var i = 0; i < amounts.Length; i++)
        {
            ids.Add("0");
            dates.Add(start.AddMonths(i * 3).ToString("yyyy-MM-dd"));
            amountStrs.Add(amounts[i].ToString(System.Globalization.CultureInfo.InvariantCulture));
            types.Add("1");
            states.Add(State.PendingPayment.ToString());
            bankNames.Add(methods[i] == TypeOfPayment.Cheque ? "ADCB" : string.Empty);
            chequeNumbers.Add(methods[i] == TypeOfPayment.Cheque ? $"LC-CHQ-{i + 1}" : string.Empty);
            methodStrs.Add(((int)methods[i]).ToString());
            transferRefs.Add(methods[i] == TypeOfPayment.BankTransfer ? $"TRN-{i + 1}" : string.Empty);
        }

        var contractSvc = scope.ServiceProvider.GetRequiredService<IContractManagerService>();
        var createRes = contractSvc.CreateContract(new CreateContractViewModel
        {
            CreateDate = start,
            StartDate = start,
            EndDate = end,
            UnitId = unit.Id,
            TenantId = tenant.Id,
            ContractAmount = amounts.Sum(),
            TawtheeqNo = $"TW-{unitSuffix}",
            NoOfPayments = amounts.Length,
            TypeOfPayment = methods[0],
            HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
            Notes = string.Empty,
            SignAtt = string.Empty,
            TawtheeqAtt = string.Empty,
            Deposit = new ViewDepositViewModel
            {
                DepositType = DepositType.ChequeWithOutDate,
                ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000m }
            }
        }, new ContractPaymentScheduleSubmission(
            ids, dates, amountStrs, types, states, bankNames, chequeNumbers,
            [], [], methodStrs, transferRefs));

        Assert.True(createRes.Succeeded, string.Join("; ", createRes.Errors.Select(e => e.Message)));
        var contractId = createRes.ContractId!.Value;
        return new SeededLifecycleContract(contractId, unit.Id, project.Id, primaryBank.Id, cashBox.Id);
    }

    private static void SetSeedUserContext(IServiceScope scope)
    {
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, TestDataBuilder.AuditUserId),
                    new Claim(ClaimTypes.Role, ApplicationRoles.Admin)
                ],
                "Test"))
        };
    }

    private static async Task AssertLedgerHealthyAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var integrity = scope.ServiceProvider.GetRequiredService<IBankAccountLedgerIntegrityService>();
        var reports = await integrity.EvaluateAllAsync();
        Assert.NotEmpty(reports);
        Assert.All(reports, r => Assert.True(r.IsHealthy, $"{r.AccountName}: " + string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
