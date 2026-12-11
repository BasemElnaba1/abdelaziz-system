using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Transfer;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed partial class ContractActionsEndToEndTests
{
    [Fact]
    public async Task Contract_View_MixedMethods_RendersScheduleDetailsDestinationsAndLocksWithoutNullErrors()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedMixedContractAsync(factory, settleCashRow: true, settleTransferRow: false, initialNotes: string.Empty);

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);
        var html = await client.GetStringAsync($"/Contract/Get/{seeded.ContractId}");

        Assert.Contains("No notes yet.", html);
        Assert.Contains("Cash", html);
        Assert.Contains("Bank Transfer", html);
        Assert.Contains("Cheque", html);
        Assert.Contains("Marina Cash Box", html);
        Assert.Contains("Settled", html);
        Assert.Contains("Locked", html);
        Assert.Contains("Ref: TRN-INIT-02", html);
        Assert.Contains("ADCB", html);
        Assert.Contains("#CHQ-INIT-03", html);
    }

    [Fact]
    public async Task Contract_Edit_BrandNewFourChequeContract_RendersAllRowsUnlocked_AndSwitchesIndividualMethodsCleanly()
    {
        using var factory = new CustomWebApplicationFactory();
        int contractId = 0;
        List<int> originalChequeIds = [];

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<HossamFullAuth.Data.AppDbContext>();
            await TestDataBuilder.SeedAuditUserAsync(db);

            var primaryBank = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "FAB Primary Bank",
                AccountType = PropertyAccountType.Bank,
                BankName = "FAB",
                AccountValue = 10_000m
            });
            var cashBox = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Creek Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            db.BankAccounts.AddRange(primaryBank, cashBox);
            await db.SaveChangesAsync();

            var project = TestDataBuilder.Project("Creek Views");
            project.BankAccountsId = primaryBank.Id;
            var tenant = TestDataBuilder.Tenant("four-cheque-tenant");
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

            var unit = TestDataBuilder.Unit(project.Id, "CV-401");
            db.Units.Add(unit);
            await db.SaveChangesAsync();

            var contractSvc = scope.ServiceProvider.GetRequiredService<IContractManagerService>();
            var model = new CreateContractViewModel
            {
                CreateDate = new DateTime(2026, 1, 1),
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                UnitId = unit.Id,
                TenantId = tenant.Id,
                ContractAmount = 10_000m,
                TawtheeqNo = "TW-4CHQ-001",
                NoOfPayments = 4,
                TypeOfPayment = TypeOfPayment.Cheque,
                HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
                Notes = string.Empty,
                SignAtt = string.Empty,
                TawtheeqAtt = string.Empty,
                Deposit = new ViewDepositViewModel
                {
                    DepositType = DepositType.ChequeWithOutDate,
                    ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000m }
                }
            };
            var schedule = new ContractPaymentScheduleSubmission(
                Ids: ["0", "0", "0", "0"],
                Dates: ["2026-01-01", "2026-04-01", "2026-07-01", "2026-10-01"],
                Amounts: ["2500", "2500", "2500", "2500"],
                Types: ["1", "1", "1", "1"],
                States: [State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString()],
                BankNames: ["ADCB", "ADCB", "ADCB", "ADCB"],
                ChequeNumbers: ["CHQ-101", "CHQ-102", "CHQ-103", "CHQ-104"],
                ExistingPaymentIds: [],
                ExistingPaymentVersions: [],
                PaymentMethods: ["0", "0", "0", "0"],
                TransferReferences: ["", "", "", ""]);

            var createRes = contractSvc.CreateContract(model, schedule);
            Assert.True(createRes.Succeeded, string.Join("; ", createRes.Errors.Select(e => e.Message)));
            contractId = createRes.ContractId!.Value;

            originalChequeIds = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == contractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .Select(p => p.ChqeueId!.Value)
                .ToListAsync();
            Assert.Equal(4, originalChequeIds.Count);
        }

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        // 1. GET /Contract/Edit/{id} MUST render ALL 4 unpaid Cheque rows UNLOCKED
        var editHtml = await client.GetStringAsync($"/Contract/Edit/{contractId}");
        var scheduleStart = editHtml.IndexOf("id=\"paymentSchedule\"", StringComparison.Ordinal);
        var scriptStart = editHtml.IndexOf("<script", scheduleStart, StringComparison.Ordinal);
        var scheduleHtml = editHtml[scheduleStart..scriptStart];
        Assert.DoesNotContain("data-row-locked=\"true\"", scheduleHtml);
        Assert.Equal(4, Regex.Matches(scheduleHtml, @"data-row-locked=""false""").Count);
        Assert.DoesNotContain("data-locked=\"true\"", scheduleHtml);

        var token = ExtractAntiforgeryToken(editHtml);
        Contract contractSnapshot = null!;
        List<Payment> paymentsBefore = null!;
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contractId);
            paymentsBefore = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == contractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
        });

        // 2. POST /Contract/Edit/{id}: keep Row 1 Cheque (update bank/no), switch Row 2 -> Cash, Row 3 -> BankTransfer, keep Row 4 Cheque
        var fields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Id", contractSnapshot.Id.ToString()),
            new("Version", contractSnapshot.Version.ToString()),
            new("CreateDate", contractSnapshot.CreateContractDate.ToString("yyyy-MM-dd")),
            new("ContractState", contractSnapshot.ContractState.ToString()),
            new("DepositId", contractSnapshot.DepositId.ToString()),
            new("SignAtt", contractSnapshot.SignAtt ?? string.Empty),
            new("TawtheeqAtt", contractSnapshot.TawtheeqAtt ?? string.Empty),
            new("InvoiceNo", contractSnapshot.InvoiceNo ?? string.Empty),
            new("TenantId", contractSnapshot.TenantId.ToString()),
            new("UnitId", contractSnapshot.UnitId.ToString()),
            new("TawtheeqNo", contractSnapshot.TawtheeqNo),
            new("StartDate", contractSnapshot.StartDate.ToString("yyyy-MM-dd")),
            new("EndDate", contractSnapshot.EndDate.ToString("yyyy-MM-dd")),
            new("ContractAmount", "10000"),
            new("NoOfPayments", "4"),
            new("TypeOfPayment", ((int)TypeOfPayment.Cheque).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };
        foreach (var existing in paymentsBefore)
        {
            fields.Add(new("existingPayment.Id", existing.Id.ToString()));
            fields.Add(new("existingPayment.Version", existing.Version.ToString()));
        }

        AddScheduleRow(fields, paymentsBefore[0].Id, paymentsBefore[0].Date, 2_500m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.Cheque, "ENBD", "CHQ-101-UPD", "");
        AddScheduleRow(fields, paymentsBefore[1].Id, paymentsBefore[1].Date, 2_500m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.Cash, "", "", "");
        AddScheduleRow(fields, paymentsBefore[2].Id, paymentsBefore[2].Date, 2_500m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.BankTransfer, "", "", "TRN-INST-3");
        AddScheduleRow(fields, paymentsBefore[3].Id, paymentsBefore[3].Date, 2_500m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.Cheque, "ADCB", "CHQ-104", "");

        using var postResp = await client.PostAsync($"/Contract/Edit/{contractId}", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, postResp.StatusCode);
        Assert.Equal($"/Contract/Get/{contractId}", postResp.Headers.Location?.OriginalString);

        await factory.WithDbContextAsync(async db =>
        {
            var afterPayments = await db.Payments.AsNoTracking()
                .Include(p => p.Chqeue)
                .Where(p => p.ContractId == contractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
            Assert.Equal(4, afterPayments.Count);

            // Row 1: Cheque updated in place
            Assert.Equal(TypeOfPayment.Cheque, afterPayments[0].TypeOfPayment);
            Assert.Equal(originalChequeIds[0], afterPayments[0].ChqeueId);
            Assert.Equal("ENBD", afterPayments[0].Chqeue!.BankName);
            Assert.Equal("CHQ-101-UPD", afterPayments[0].Chqeue.ChequeNo);
            Assert.Equal(ChequeStatus.Received, afterPayments[0].Chqeue.Status);

            // Row 2: Switched to Cash; original Cheque preserved as Cancelled (never deleted)
            Assert.Equal(TypeOfPayment.Cash, afterPayments[1].TypeOfPayment);
            Assert.Null(afterPayments[1].ChqeueId);
            Assert.Equal(State.PendingPayment, afterPayments[1].State);
            Assert.Contains("Payment method changed from Cheque to Cash", afterPayments[1].Notes);
            var cancelledChq2 = await db.Cheques.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == originalChequeIds[1]);
            Assert.False(cancelledChq2.IsDeleted);
            Assert.Equal(ChequeStatus.Cancelled, cancelledChq2.Status);
            Assert.NotNull(cancelledChq2.ReturnedDate);
            Assert.False(string.IsNullOrWhiteSpace(cancelledChq2.ReturnReason));

            // Row 3: Switched to BankTransfer with reference; original Cheque preserved as Cancelled
            Assert.Equal(TypeOfPayment.BankTransfer, afterPayments[2].TypeOfPayment);
            Assert.Equal("TRN-INST-3", afterPayments[2].ScheduledTransferReference);
            Assert.Null(afterPayments[2].ChqeueId);
            var cancelledChq3 = await db.Cheques.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == originalChequeIds[2]);
            Assert.False(cancelledChq3.IsDeleted);
            Assert.Equal(ChequeStatus.Cancelled, cancelledChq3.Status);
            Assert.NotNull(cancelledChq3.ReturnedDate);
            Assert.False(string.IsNullOrWhiteSpace(cancelledChq3.ReturnReason));

            // Row 4: Untouched Cheque
            Assert.Equal(TypeOfPayment.Cheque, afterPayments[3].TypeOfPayment);
            Assert.Equal(originalChequeIds[3], afterPayments[3].ChqeueId);
            Assert.Equal(ChequeStatus.Received, afterPayments[3].Chqeue!.Status);
        });

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task Contract_Edit_SettledUnpaidChequeAndSentToBank_ShowsExactLockBadgesAndAllowsEditingUnpaidRow()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedMixedContractAsync(factory, settleCashRow: true, settleTransferRow: false, initialNotes: string.Empty);

        // Make Row 2 an in-hand Received cheque (unpaid, editable) and Row 3 a SentToBank cheque (locked!)
        int row2ChequeId = 0;
        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<HossamFullAuth.Data.AppDbContext>();
            var payments = await db.Payments.Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted).OrderBy(p => p.Date).ToListAsync();

            // Convert Row 2 (pending BankTransfer) -> in-hand Received Cheque
            var p2 = payments[1];
            p2.TypeOfPayment = TypeOfPayment.Cheque;
            p2.ScheduledChequeBankName = "ADCB";
            p2.ScheduledChequeNumber = "CHQ-INHAND-02";
            p2.ScheduledTransferReference = string.Empty;
            var chq2 = TestDataBuilder.Audit(new Cheque
            {
                Amount = p2.Amount,
                ReceivedDate = DateTime.Today,
                BankName = "ADCB",
                ChequeNo = "CHQ-INHAND-02",
                Status = ChequeStatus.Received,
                BankAccountsId = seeded.PrimaryBankId,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
            db.Cheques.Add(chq2);
            await db.SaveChangesAsync();
            p2.ChqeueId = chq2.Id;
            await db.SaveChangesAsync();
            row2ChequeId = chq2.Id;

            // Submit Row 3's Cheque to bank -> SentToBank (must be strictly locked!)
            var p3 = payments[2];
            var chequeMgr = scope.ServiceProvider.GetRequiredService<IChequeManagerService>();
            var submissionDate = DateTime.Today > new DateTime(2026, 9, 1) ? DateTime.Today : new DateTime(2026, 9, 1);
            var draft = chequeMgr.GetCreateBankBatch([p3.ChqeueId!.Value], submissionDate);
            Assert.NotNull(draft);
            var batchRes = chequeMgr.CreateBankBatch(draft!);
            Assert.True(batchRes.Succeeded, batchRes.Error);
        }

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        // 1. GET /Contract/Edit/{id}: Row 1 = Settled — Locked, Row 2 = UNLOCKED, Row 3 = Sent to Bank — Locked
        var editHtml = await client.GetStringAsync($"/Contract/Edit/{seeded.ContractId}");
        var decodedHtml = WebUtility.HtmlDecode(editHtml);
        Assert.Contains("Settled — Locked", decodedHtml);
        Assert.Contains("Sent to Bank — Locked", decodedHtml);
        Assert.Equal(2, Regex.Matches(editHtml, @"data-row-locked=""true""").Count);
        Assert.Single(Regex.Matches(editHtml, @"data-row-locked=""false"""));

        var token = ExtractAntiforgeryToken(editHtml);
        Contract contractSnapshot = null!;
        List<Payment> paymentsBefore = null!;
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            paymentsBefore = await db.Payments.AsNoTracking()
                .Include(p => p.Chqeue)
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
        });

        // 2. POST /Contract/Edit/{id} switching unpaid Row 2 (Received Cheque -> Bank Transfer) while keeping locked Rows 1 & 3 unchanged
        var fields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Id", contractSnapshot.Id.ToString()),
            new("Version", contractSnapshot.Version.ToString()),
            new("CreateDate", contractSnapshot.CreateContractDate.ToString("yyyy-MM-dd")),
            new("ContractState", contractSnapshot.ContractState.ToString()),
            new("DepositId", contractSnapshot.DepositId.ToString()),
            new("SignAtt", contractSnapshot.SignAtt ?? string.Empty),
            new("TawtheeqAtt", contractSnapshot.TawtheeqAtt ?? string.Empty),
            new("InvoiceNo", contractSnapshot.InvoiceNo ?? string.Empty),
            new("TenantId", contractSnapshot.TenantId.ToString()),
            new("UnitId", contractSnapshot.UnitId.ToString()),
            new("TawtheeqNo", contractSnapshot.TawtheeqNo),
            new("StartDate", contractSnapshot.StartDate.ToString("yyyy-MM-dd")),
            new("EndDate", contractSnapshot.EndDate.ToString("yyyy-MM-dd")),
            new("ContractAmount", "30000"),
            new("NoOfPayments", "3"),
            new("TypeOfPayment", ((int)TypeOfPayment.Cheque).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };
        foreach (var existing in paymentsBefore)
        {
            fields.Add(new("existingPayment.Id", existing.Id.ToString()));
            fields.Add(new("existingPayment.Version", existing.Version.ToString()));
        }

        AddScheduleRow(fields, paymentsBefore[0].Id, paymentsBefore[0].Date, 10_000m, PaymentType.RentPayment, paymentsBefore[0].State, TypeOfPayment.Cash, "", "", "");
        AddScheduleRow(fields, paymentsBefore[1].Id, paymentsBefore[1].Date, 10_000m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.BankTransfer, "", "", "TRN-SWAP-02");
        AddScheduleRow(fields, paymentsBefore[2].Id, paymentsBefore[2].Date, 10_000m, PaymentType.RentPayment, paymentsBefore[2].State, TypeOfPayment.Cheque, "ADCB", "CHQ-INIT-03", "");

        using var postResp = await client.PostAsync($"/Contract/Edit/{seeded.ContractId}", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, postResp.StatusCode);

        await factory.WithDbContextAsync(async db =>
        {
            var after = await db.Payments.AsNoTracking().Include(p => p.Chqeue).Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted).OrderBy(p => p.Date).ToListAsync();
            Assert.Equal(paymentsBefore[0].Version, after[0].Version);
            Assert.Equal(TypeOfPayment.BankTransfer, after[1].TypeOfPayment);
            Assert.Equal("TRN-SWAP-02", after[1].ScheduledTransferReference);
            Assert.Null(after[1].ChqeueId);
            Assert.Equal(paymentsBefore[2].Version, after[2].Version);
            Assert.Equal(ChequeStatus.SentToBank, after[2].Chqeue!.Status);

            var oldChq2 = await db.Cheques.IgnoreQueryFilters().AsNoTracking().SingleAsync(c => c.Id == row2ChequeId);
            Assert.False(oldChq2.IsDeleted);
            Assert.Equal(ChequeStatus.Cancelled, oldChq2.Status);
        });

        // 3. Attempting to tamper with SentToBank Row 3 via POST MUST be rejected cleanly
        var editHtml2 = await client.GetStringAsync($"/Contract/Edit/{seeded.ContractId}");
        var token2 = ExtractAntiforgeryToken(editHtml2);
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            paymentsBefore = await db.Payments.AsNoTracking().Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted).OrderBy(p => p.Date).ToListAsync();
        });
        var blockedFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token2),
            new("Id", contractSnapshot.Id.ToString()),
            new("Version", contractSnapshot.Version.ToString()),
            new("CreateDate", contractSnapshot.CreateContractDate.ToString("yyyy-MM-dd")),
            new("ContractState", contractSnapshot.ContractState.ToString()),
            new("DepositId", contractSnapshot.DepositId.ToString()),
            new("SignAtt", contractSnapshot.SignAtt ?? string.Empty),
            new("TawtheeqAtt", contractSnapshot.TawtheeqAtt ?? string.Empty),
            new("InvoiceNo", contractSnapshot.InvoiceNo ?? string.Empty),
            new("TenantId", contractSnapshot.TenantId.ToString()),
            new("UnitId", contractSnapshot.UnitId.ToString()),
            new("TawtheeqNo", contractSnapshot.TawtheeqNo),
            new("StartDate", contractSnapshot.StartDate.ToString("yyyy-MM-dd")),
            new("EndDate", contractSnapshot.EndDate.ToString("yyyy-MM-dd")),
            new("ContractAmount", "30000"),
            new("NoOfPayments", "3"),
            new("TypeOfPayment", ((int)TypeOfPayment.Cheque).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };
        foreach (var existing in paymentsBefore)
        {
            blockedFields.Add(new("existingPayment.Id", existing.Id.ToString()));
            blockedFields.Add(new("existingPayment.Version", existing.Version.ToString()));
        }
        AddScheduleRow(blockedFields, paymentsBefore[0].Id, paymentsBefore[0].Date, 10_000m, PaymentType.RentPayment, paymentsBefore[0].State, TypeOfPayment.Cash, "", "", "");
        AddScheduleRow(blockedFields, paymentsBefore[1].Id, paymentsBefore[1].Date, 10_000m, PaymentType.RentPayment, paymentsBefore[1].State, TypeOfPayment.BankTransfer, "", "", "TRN-SWAP-02");
        // Try switching SentToBank Row 3 to Cash -> must be blocked!
        AddScheduleRow(blockedFields, paymentsBefore[2].Id, paymentsBefore[2].Date, 10_000m, PaymentType.RentPayment, paymentsBefore[2].State, TypeOfPayment.Cash, "", "", "");

        using var blockedResp = await client.PostAsync($"/Contract/Edit/{seeded.ContractId}", new FormUrlEncodedContent(blockedFields));
        Assert.Equal(HttpStatusCode.OK, blockedResp.StatusCode);
        var blockedBody = await blockedResp.Content.ReadAsStringAsync();
        Assert.Contains("Sent to Bank", blockedBody, StringComparison.OrdinalIgnoreCase);

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task Contract_Edit_EmptyNotesAndMixedMethods_SucceedsPreservesLockedAndUpdatesMutableRows()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedMixedContractAsync(factory, settleCashRow: true, settleTransferRow: false, initialNotes: "Previous note");

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        // 1. GET /Contract/Edit/{id} renders locked Cash row and editable pending rows
        var editHtml = await client.GetStringAsync($"/Contract/Edit/{seeded.ContractId}");
        Assert.Contains("data-row-locked=\"true\"", editHtml);
        Assert.Contains("Settled — Locked", WebUtility.HtmlDecode(editHtml));
        Assert.Contains("Marina Cash Box", editHtml);
        Assert.Contains("TRN-INIT-02", editHtml);

        var token = ExtractAntiforgeryToken(editHtml);
        Contract contractSnapshot = null!;
        List<Payment> paymentsBefore = null!;
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            paymentsBefore = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
        });

        var p1CashLocked = paymentsBefore[0];
        var p2TransferMutable = paymentsBefore[1];
        var p3ChequeOrTransferMutable = paymentsBefore[2];

        // Clear p3's cheque so p3 is an unrecorded mutable pending BankTransfer row we can switch to Cash
        await factory.WithDbContextAsync(async db =>
        {
            var p3Tracked = await db.Payments.SingleAsync(p => p.Id == p3ChequeOrTransferMutable.Id);
            if (p3Tracked.ChqeueId.HasValue)
            {
                var chqId = p3Tracked.ChqeueId.Value;
                p3Tracked.ChqeueId = null;
                p3Tracked.TypeOfPayment = TypeOfPayment.BankTransfer;
                p3Tracked.ScheduledChequeBankName = string.Empty;
                p3Tracked.ScheduledChequeNumber = string.Empty;
                p3Tracked.ScheduledTransferReference = string.Empty;
                var chq = await db.Cheques.SingleAsync(c => c.Id == chqId);
                chq.IsDeleted = true;
                await db.SaveChangesAsync();
            }
            p3ChequeOrTransferMutable = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == p3ChequeOrTransferMutable.Id);
        });

        // Re-GET edit page to refresh versions & token
        editHtml = await client.GetStringAsync($"/Contract/Edit/{seeded.ContractId}");
        token = ExtractAntiforgeryToken(editHtml);
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            paymentsBefore = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
        });
        p1CashLocked = paymentsBefore[0];
        p2TransferMutable = paymentsBefore[1];
        p3ChequeOrTransferMutable = paymentsBefore[2];

        // 2. POST /Contract/Edit/{id} with empty Notes = "" (bound as null), updating mutable p2 & switching mutable p3 -> Cash
        var formFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Id", contractSnapshot.Id.ToString()),
            new("Version", contractSnapshot.Version.ToString()),
            new("CreateDate", contractSnapshot.CreateContractDate.ToString("yyyy-MM-dd")),
            new("ContractState", contractSnapshot.ContractState.ToString()),
            new("DepositId", contractSnapshot.DepositId.ToString()),
            new("SignAtt", contractSnapshot.SignAtt ?? string.Empty),
            new("TawtheeqAtt", contractSnapshot.TawtheeqAtt ?? string.Empty),
            new("InvoiceNo", contractSnapshot.InvoiceNo ?? string.Empty),
            new("TenantId", contractSnapshot.TenantId.ToString()),
            new("UnitId", contractSnapshot.UnitId.ToString()),
            new("TawtheeqNo", "TW-EDITED-2026"),
            new("StartDate", contractSnapshot.StartDate.ToString("yyyy-MM-dd")),
            new("EndDate", contractSnapshot.EndDate.ToString("yyyy-MM-dd")),
            new("ContractAmount", "30000"),
            new("NoOfPayments", "3"),
            new("TypeOfPayment", ((int)TypeOfPayment.BankTransfer).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };

        foreach (var existing in paymentsBefore)
        {
            formFields.Add(new("existingPayment.Id", existing.Id.ToString()));
            formFields.Add(new("existingPayment.Version", existing.Version.ToString()));
        }

        // Row 1 (Locked Cash — unchanged)
        AddScheduleRow(formFields, p1CashLocked.Id, p1CashLocked.Date, p1CashLocked.Amount, p1CashLocked.Type, p1CashLocked.State, TypeOfPayment.Cash, "", "", "");
        // Row 2 (Mutable BankTransfer — update amount & transfer reference)
        AddScheduleRow(formFields, p2TransferMutable.Id, p2TransferMutable.Date, 11_000m, p2TransferMutable.Type, p2TransferMutable.State, TypeOfPayment.BankTransfer, "", "", "NEW-REF-2026");
        // Row 3 (Mutable BankTransfer -> switched to Cash, amount adjusted to keep total 30,000, blank ref)
        AddScheduleRow(formFields, p3ChequeOrTransferMutable.Id, p3ChequeOrTransferMutable.Date, 9_000m, p3ChequeOrTransferMutable.Type, p3ChequeOrTransferMutable.State, TypeOfPayment.Cash, "", "", "");

        using var editResponse = await client.PostAsync($"/Contract/Edit/{seeded.ContractId}", new FormUrlEncodedContent(formFields));
        Assert.Equal(HttpStatusCode.Redirect, editResponse.StatusCode);
        Assert.Equal($"/Contract/Get/{seeded.ContractId}", editResponse.Headers.Location?.OriginalString);

        await factory.WithDbContextAsync(async db =>
        {
            var updatedContract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            Assert.Equal(string.Empty, updatedContract.Notes);
            Assert.Equal("TW-EDITED-2026", updatedContract.TawtheeqNo);

            var updatedPayments = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
            Assert.Equal(3, updatedPayments.Count);

            // Row 1 locked Cash payment completely untouched
            Assert.Equal(p1CashLocked.Version, updatedPayments[0].Version);
            Assert.Equal(10_000m, updatedPayments[0].Amount);
            Assert.Equal(TypeOfPayment.Cash, updatedPayments[0].TypeOfPayment);
            Assert.Equal(State.ClearPayment, updatedPayments[0].State);
            Assert.Equal(seeded.CashBoxId, updatedPayments[0].TargetAccountId);

            // Row 2 updated transfer reference and amount
            Assert.Equal(11_000m, updatedPayments[1].Amount);
            Assert.Equal(TypeOfPayment.BankTransfer, updatedPayments[1].TypeOfPayment);
            Assert.Equal("NEW-REF-2026", updatedPayments[1].ScheduledTransferReference);

            // Row 3 switched to Cash with empty refs
            Assert.Equal(9_000m, updatedPayments[2].Amount);
            Assert.Equal(TypeOfPayment.Cash, updatedPayments[2].TypeOfPayment);
            Assert.Equal(string.Empty, updatedPayments[2].ScheduledTransferReference);
        });

        // 3. Attempting to modify locked Row 1's amount via POST /Contract/Edit/{id} MUST be rejected without mutation
        var editHtml2 = await client.GetStringAsync($"/Contract/Edit/{seeded.ContractId}");
        var token2 = ExtractAntiforgeryToken(editHtml2);
        await factory.WithDbContextAsync(async db =>
        {
            contractSnapshot = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            paymentsBefore = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();
        });

        var invalidFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token2),
            new("Id", contractSnapshot.Id.ToString()),
            new("Version", contractSnapshot.Version.ToString()),
            new("CreateDate", contractSnapshot.CreateContractDate.ToString("yyyy-MM-dd")),
            new("ContractState", contractSnapshot.ContractState.ToString()),
            new("DepositId", contractSnapshot.DepositId.ToString()),
            new("SignAtt", contractSnapshot.SignAtt ?? string.Empty),
            new("TawtheeqAtt", contractSnapshot.TawtheeqAtt ?? string.Empty),
            new("InvoiceNo", contractSnapshot.InvoiceNo ?? string.Empty),
            new("TenantId", contractSnapshot.TenantId.ToString()),
            new("UnitId", contractSnapshot.UnitId.ToString()),
            new("TawtheeqNo", "TW-SHOULD-NOT-SAVE"),
            new("StartDate", contractSnapshot.StartDate.ToString("yyyy-MM-dd")),
            new("EndDate", contractSnapshot.EndDate.ToString("yyyy-MM-dd")),
            new("ContractAmount", "30000"),
            new("NoOfPayments", "3"),
            new("TypeOfPayment", ((int)TypeOfPayment.BankTransfer).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };
        foreach (var existing in paymentsBefore)
        {
            invalidFields.Add(new("existingPayment.Id", existing.Id.ToString()));
            invalidFields.Add(new("existingPayment.Version", existing.Version.ToString()));
        }
        // Try tampering with locked Row 1 (change 10,000 -> 10,500)
        AddScheduleRow(invalidFields, paymentsBefore[0].Id, paymentsBefore[0].Date, 10_500m, paymentsBefore[0].Type, paymentsBefore[0].State, TypeOfPayment.Cash, "", "", "");
        AddScheduleRow(invalidFields, paymentsBefore[1].Id, paymentsBefore[1].Date, 10_500m, paymentsBefore[1].Type, paymentsBefore[1].State, TypeOfPayment.BankTransfer, "", "", "NEW-REF-2026");
        AddScheduleRow(invalidFields, paymentsBefore[2].Id, paymentsBefore[2].Date, 9_000m, paymentsBefore[2].Type, paymentsBefore[2].State, TypeOfPayment.Cash, "", "", "");

        using var rejectedResp = await client.PostAsync($"/Contract/Edit/{seeded.ContractId}", new FormUrlEncodedContent(invalidFields));
        Assert.Equal(HttpStatusCode.OK, rejectedResp.StatusCode);
        var rejectedBody = await rejectedResp.Content.ReadAsStringAsync();
        Assert.Contains("collected payments", rejectedBody, StringComparison.OrdinalIgnoreCase);

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task Contract_Renew_BlankNotesAndMixedMethods_CreatesRenewedContractQueuesChequesAndInstallments()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedSingleCollectedCashContractAsync(factory);

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        // 1. GET /Contract/NewContract/{id} loads cleanly without stale old schedule rows
        var renewHtml = await client.GetStringAsync($"/Contract/NewContract/{seeded.ContractId}");
        Assert.Contains("Renew Contract", renewHtml);
        Assert.Contains("Default Payment Method", renewHtml);

        var token = ExtractAntiforgeryToken(renewHtml);
        Contract oldContract = null!;
        await factory.WithDbContextAsync(async db =>
        {
            oldContract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
        });

        // 2. POST /Contract/NewContract with blank Notes, blank optional refs, and mixed Cheque + BankTransfer + Cash rows
        var newStart = oldContract.EndDate;
        var newEnd = oldContract.EndDate.AddYears(1).AddDays(-1);
        var formFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Id", oldContract.Id.ToString()),
            new("Version", oldContract.Version.ToString()),
            new("CreateDate", DateTime.Today.ToString("yyyy-MM-dd")),
            new("ContractState", ContractState.New.ToString()),
            new("DepositId", oldContract.DepositId.ToString()),
            new("TenantId", oldContract.TenantId.ToString()),
            new("UnitId", oldContract.UnitId.ToString()),
            new("TawtheeqNo", "TW-RENEW-2027"),
            new("StartDate", newStart.ToString("yyyy-MM-dd")),
            new("EndDate", newEnd.ToString("yyyy-MM-dd")),
            new("ContractAmount", "24000"),
            new("NoOfPayments", "3"),
            new("TypeOfPayment", ((int)TypeOfPayment.Cheque).ToString()),
            new("HossamFullAuthTaxes", ((int)HossamFullAuthTaxes.NoTaxes).ToString()),
            new("Notes", string.Empty)
        };
        AddScheduleRow(formFields, 0, newStart, 8_000m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.Cheque, "ENBD", "CHQ-RNW-01", "");
        AddScheduleRow(formFields, 0, newStart.AddMonths(4), 8_000m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.BankTransfer, "", "", "");
        AddScheduleRow(formFields, 0, newStart.AddMonths(8), 8_000m, PaymentType.RentPayment, State.PendingPayment, TypeOfPayment.Cash, "", "", "");

        using var renewResponse = await client.PostAsync("/Contract/NewContract", new FormUrlEncodedContent(formFields));
        Assert.Equal(HttpStatusCode.Redirect, renewResponse.StatusCode);
        Assert.StartsWith("/Contract/Get/", renewResponse.Headers.Location?.OriginalString);

        var renewedId = int.Parse(renewResponse.Headers.Location!.OriginalString.Split('/').Last());
        Assert.NotEqual(seeded.ContractId, renewedId);

        await factory.WithDbContextAsync(async db =>
        {
            var oldAfter = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            var renewed = await db.Contracts.AsNoTracking()
                .Include(c => c.Payments)
                    .ThenInclude(p => p.Chqeue)
                .SingleAsync(c => c.Id == renewedId);

            Assert.Equal(ContractState.ReNew, oldAfter.ContractState);
            Assert.Equal(ContractState.New, renewed.ContractState);
            Assert.Equal(string.Empty, renewed.Notes);
            Assert.Equal(3, renewed.Payments.Count);

            var ordered = renewed.Payments.OrderBy(p => p.Date).ToList();
            // Cheque row was queued into Primary Bank
            Assert.Equal(TypeOfPayment.Cheque, ordered[0].TypeOfPayment);
            Assert.NotNull(ordered[0].ChqeueId);
            Assert.Equal(ChequeStatus.Received, ordered[0].Chqeue!.Status);
            Assert.Equal(seeded.PrimaryBankId, ordered[0].Chqeue.BankAccountsId);
            Assert.Equal("CHQ-RNW-01", ordered[0].Chqeue.ChequeNo);

            // BankTransfer row with blank reference stored cleanly as ""
            Assert.Equal(TypeOfPayment.BankTransfer, ordered[1].TypeOfPayment);
            Assert.Equal(string.Empty, ordered[1].ScheduledTransferReference);
            Assert.Null(ordered[1].ChqeueId);

            // Cash row pending
            Assert.Equal(TypeOfPayment.Cash, ordered[2].TypeOfPayment);
            Assert.Null(ordered[2].ChqeueId);

            // ScheduledInstallments generated for renewed contract
            var installments = await db.ScheduledInstallments.AsNoTracking()
                .Where(i => i.ContractId == renewedId && !i.IsDeleted)
                .ToListAsync();
            Assert.Equal(3, installments.Count);
        });

        await AssertLedgerHealthyAsync(factory);
    }

    [Fact]
    public async Task Contract_Terminate_BlankReasonWithSettledCashBoxAndBankPayments_SucceedsAndKeepsLedgerHealthy()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedMixedContractAsync(factory, settleCashRow: true, settleTransferRow: true, initialNotes: string.Empty);

        // Make row 3 an unrecorded future pending transfer so termination soft-deletes it cleanly
        await factory.WithDbContextAsync(async db =>
        {
            var p3 = await db.Payments.Where(p => p.ContractId == seeded.ContractId).OrderBy(p => p.Date).LastAsync();
            if (p3.ChqeueId.HasValue)
            {
                var chqId = p3.ChqeueId.Value;
                p3.ChqeueId = null;
                p3.TypeOfPayment = TypeOfPayment.BankTransfer;
                var chq = await db.Cheques.SingleAsync(c => c.Id == chqId);
                chq.IsDeleted = true;
                await db.SaveChangesAsync();
            }
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        // 1. GET /Contract/Terminate/{id} renders cleanly
        var termHtml = await client.GetStringAsync($"/Contract/Terminate/{seeded.ContractId}");
        Assert.Contains("Terminate Contract", termHtml);
        var token = ExtractAntiforgeryToken(termHtml);

        Contract contract = null!;
        await factory.WithDbContextAsync(async db =>
        {
            contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
        });

        // 2. Terminating on exact StartDate returns validation error (never SQLite CK_Contract_DateRange crash)
        var sameDayFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Id", "0"),
            new("ContractId", seeded.ContractId.ToString()),
            new("Date", contract.StartDate.ToString("yyyy-MM-dd")),
            new("TerminationDetails", string.Empty)
        };
        using var sameDayResp = await client.PostAsync("/Contract/Terminate", new FormUrlEncodedContent(sameDayFields));
        Assert.Equal(HttpStatusCode.OK, sameDayResp.StatusCode);
        Assert.Contains("after the contract start date", await sameDayResp.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        // 3. POST /Contract/Terminate mid-contract with blank TerminationDetails succeeds cleanly
        var termHtml2 = await client.GetStringAsync($"/Contract/Terminate/{seeded.ContractId}");
        var token2 = ExtractAntiforgeryToken(termHtml2);
        var midDate = contract.StartDate.AddMonths(6);
        var validFields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token2),
            new("Id", "0"),
            new("ContractId", seeded.ContractId.ToString()),
            new("Date", midDate.ToString("yyyy-MM-dd")),
            new("TerminationDetails", string.Empty)
        };
        using var termResp = await client.PostAsync("/Contract/Terminate", new FormUrlEncodedContent(validFields));
        Assert.Equal(HttpStatusCode.Redirect, termResp.StatusCode);
        Assert.Equal($"/Contract/Get/{seeded.ContractId}", termResp.Headers.Location?.OriginalString);

        await factory.WithDbContextAsync(async db =>
        {
            var terminatedContract = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == seeded.ContractId);
            Assert.Equal(ContractState.Terminate, terminatedContract.ContractState);
            Assert.Equal(midDate.Date, terminatedContract.EndDate.Date);

            var unit = await db.Units.AsNoTracking().SingleAsync(u => u.Id == terminatedContract.UnitId);
            Assert.Equal(UnitState.Vacant, unit.State);

            var termination = await db.Terminations.AsNoTracking().SingleAsync(t => t.ContractId == seeded.ContractId);
            Assert.Equal(string.Empty, termination.TerminationDetails);

            // Settled Cash Box & Primary Bank payments preserved with their anchored TargetAccountId
            var settledPayments = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && !p.IsDeleted && p.State == State.ClearPayment)
                .OrderBy(p => p.Date)
                .ToListAsync();
            Assert.Equal(2, settledPayments.Count);
            Assert.Equal(seeded.CashBoxId, settledPayments[0].TargetAccountId);
            Assert.Equal(seeded.PrimaryBankId, settledPayments[1].TargetAccountId);

            // Future unrecorded pending row was soft-deleted
            var softDeletedFuture = await db.Payments.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.ContractId == seeded.ContractId && p.IsDeleted)
                .ToListAsync();
            Assert.Single(softDeletedFuture);
        });

        // View page still renders cleanly for terminated contract
        var viewTerminatedHtml = await client.GetStringAsync($"/Contract/Get/{seeded.ContractId}");
        Assert.Contains("Marina Cash Box", viewTerminatedHtml);

        await AssertLedgerHealthyAsync(factory);
    }

    private sealed record SeededContractInfo(int ContractId, int PrimaryBankId, int CashBoxId);

    private static async Task<SeededContractInfo> SeedMixedContractAsync(
        CustomWebApplicationFactory factory,
        bool settleCashRow,
        bool settleTransferRow,
        string initialNotes)
    {
        int contractId = 0, primaryBankId = 0, cashBoxId = 0;

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<HossamFullAuth.Data.AppDbContext>();
            await TestDataBuilder.SeedAuditUserAsync(db);

            var primaryBank = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "ADCB Primary Bank",
                AccountType = PropertyAccountType.Bank,
                BankName = "ADCB",
                AccountValue = 50_000m
            });
            var cashBox = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Marina Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            db.BankAccounts.AddRange(primaryBank, cashBox);
            await db.SaveChangesAsync();
            primaryBankId = primaryBank.Id;
            cashBoxId = cashBox.Id;

            var project = TestDataBuilder.Project("Marina Residence");
            project.BankAccountsId = primaryBank.Id;
            var tenant = TestDataBuilder.Tenant("contract-e2e");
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

            var unit = TestDataBuilder.Unit(project.Id, "MR-201");
            db.Units.Add(unit);
            await db.SaveChangesAsync();

            var contractSvc = scope.ServiceProvider.GetRequiredService<IContractManagerService>();
            var start = new DateTime(2026, 1, 1);
            var end = new DateTime(2026, 12, 31);
            var createModel = new CreateContractViewModel
            {
                CreateDate = start,
                StartDate = start,
                EndDate = end,
                UnitId = unit.Id,
                TenantId = tenant.Id,
                ContractAmount = 30_000m,
                TawtheeqNo = "TW-MIXED-001",
                NoOfPayments = 3,
                TypeOfPayment = TypeOfPayment.Cheque,
                HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
                Notes = initialNotes,
                SignAtt = string.Empty,
                TawtheeqAtt = string.Empty,
                Deposit = new ViewDepositViewModel
                {
                    DepositType = DepositType.ChequeWithOutDate,
                    ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000m }
                }
            };
            var schedule = new ContractPaymentScheduleSubmission(
                Ids: ["0", "0", "0"],
                Dates: ["2026-01-01", "2026-05-01", "2026-09-01"],
                Amounts: ["10000", "10000", "10000"],
                Types: ["1", "1", "1"],
                States: [State.PendingPayment.ToString(), State.PendingPayment.ToString(), State.PendingPayment.ToString()],
                BankNames: ["", "", "ADCB"],
                ChequeNumbers: ["", "", "CHQ-INIT-03"],
                ExistingPaymentIds: [],
                ExistingPaymentVersions: [],
                PaymentMethods: ["2", "1", "0"],
                TransferReferences: ["", "TRN-INIT-02", ""]);

            var createRes = contractSvc.CreateContract(createModel, schedule);
            Assert.True(createRes.Succeeded, string.Join("; ", createRes.Errors.Select(e => e.Message)));
            contractId = createRes.ContractId!.Value;
        }

        if (settleCashRow || settleTransferRow)
        {
            using var scope = factory.Services.CreateScope();
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<HossamFullAuth.Data.AppDbContext>();
            var recorder = scope.ServiceProvider.GetRequiredService<IPaymentRecordingService>();
            var rows = await db.Payments.AsNoTracking()
                .Where(p => p.ContractId == contractId && !p.IsDeleted)
                .OrderBy(p => p.Date)
                .ToListAsync();

            if (settleCashRow)
            {
                var p1 = rows[0];
                var cashRes = recorder.Record(new ViewPaymentViewModel
                {
                    Id = p1.Id,
                    Version = p1.Version,
                    ContractId = p1.ContractId,
                    Amount = p1.Amount,
                    Date = p1.Date,
                    Type = p1.Type,
                    State = p1.State,
                    TypeOfPayment = TypeOfPayment.Cash,
                    Cash = new ViewCashViewModel { Amount = p1.Amount, ReceivedDate = new DateTime(2026, 1, 5) }
                });
                Assert.True(cashRes.Succeeded, string.Join("; ", cashRes.Errors.Select(e => e.Message)));
            }

            if (settleTransferRow)
            {
                var p2 = rows[1];
                var trnRes = recorder.Record(new ViewPaymentViewModel
                {
                    Id = p2.Id,
                    Version = p2.Version,
                    ContractId = p2.ContractId,
                    Amount = p2.Amount,
                    Date = p2.Date,
                    Type = p2.Type,
                    State = p2.State,
                    TypeOfPayment = TypeOfPayment.BankTransfer,
                    Transfer = new ViewTransferViewModel
                    {
                        Amount = p2.Amount,
                        DateOfCollect = new DateTime(2026, 5, 2),
                        ReferenceNumber = "TRN-INIT-02"
                    }
                });
                Assert.True(trnRes.Succeeded, string.Join("; ", trnRes.Errors.Select(e => e.Message)));
            }
        }

        return new SeededContractInfo(contractId, primaryBankId, cashBoxId);
    }

    private static async Task<SeededContractInfo> SeedSingleCollectedCashContractAsync(CustomWebApplicationFactory factory)
    {
        int contractId = 0, primaryBankId = 0, cashBoxId = 0;

        using (var scope = factory.Services.CreateScope())
        {
            SetSeedUserContext(scope);
            var db = scope.ServiceProvider.GetRequiredService<HossamFullAuth.Data.AppDbContext>();
            await TestDataBuilder.SeedAuditUserAsync(db);

            var primaryBank = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "ENBD Primary Bank",
                AccountType = PropertyAccountType.Bank,
                BankName = "ENBD",
                AccountValue = 20_000m
            });
            var cashBox = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Palm Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            db.BankAccounts.AddRange(primaryBank, cashBox);
            await db.SaveChangesAsync();
            primaryBankId = primaryBank.Id;
            cashBoxId = cashBox.Id;

            var project = TestDataBuilder.Project("Palm Tower");
            project.BankAccountsId = primaryBank.Id;
            var tenant = TestDataBuilder.Tenant("renew-e2e");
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

            var unit = TestDataBuilder.Unit(project.Id, "PT-301");
            db.Units.Add(unit);
            await db.SaveChangesAsync();

            var contractSvc = scope.ServiceProvider.GetRequiredService<IContractManagerService>();
            var createModel = new CreateContractViewModel
            {
                CreateDate = new DateTime(2026, 1, 1),
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                UnitId = unit.Id,
                TenantId = tenant.Id,
                ContractAmount = 12_000m,
                TawtheeqNo = "TW-RENEW-ORIG",
                NoOfPayments = 1,
                TypeOfPayment = TypeOfPayment.Cash,
                HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
                Notes = string.Empty,
                SignAtt = string.Empty,
                TawtheeqAtt = string.Empty,
                Deposit = new ViewDepositViewModel
                {
                    DepositType = DepositType.ChequeWithOutDate,
                    ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000m }
                }
            };
            var schedule = new ContractPaymentScheduleSubmission(
                Ids: ["0"],
                Dates: ["2026-01-01"],
                Amounts: ["12000"],
                Types: ["1"],
                States: [State.PendingPayment.ToString()],
                BankNames: [""],
                ChequeNumbers: [""],
                ExistingPaymentIds: [],
                ExistingPaymentVersions: [],
                PaymentMethods: ["2"],
                TransferReferences: [""]);

            var createRes = contractSvc.CreateContract(createModel, schedule);
            Assert.True(createRes.Succeeded, string.Join("; ", createRes.Errors.Select(e => e.Message)));
            contractId = createRes.ContractId!.Value;

            var p1 = await db.Payments.AsNoTracking().SingleAsync(p => p.ContractId == contractId);
            var recorder = scope.ServiceProvider.GetRequiredService<IPaymentRecordingService>();
            var payRes = recorder.Record(new ViewPaymentViewModel
            {
                Id = p1.Id,
                Version = p1.Version,
                ContractId = p1.ContractId,
                Amount = p1.Amount,
                Date = p1.Date,
                Type = p1.Type,
                State = p1.State,
                TypeOfPayment = TypeOfPayment.Cash,
                Cash = new ViewCashViewModel { Amount = p1.Amount, ReceivedDate = new DateTime(2026, 1, 2) }
            });
            Assert.True(payRes.Succeeded, string.Join("; ", payRes.Errors.Select(e => e.Message)));
        }

        return new SeededContractInfo(contractId, primaryBankId, cashBoxId);
    }

    private static void AddScheduleRow(
        List<KeyValuePair<string, string>> fields,
        int id,
        DateTime date,
        decimal amount,
        PaymentType type,
        State state,
        TypeOfPayment method,
        string bankName,
        string chequeNo,
        string transferRef)
    {
        fields.Add(new("item.Id", id.ToString()));
        fields.Add(new("item.Date", date.ToString("yyyy-MM-dd")));
        fields.Add(new("item.Amount", amount.ToString(CultureInfo.InvariantCulture)));
        fields.Add(new("item.Type", ((int)type).ToString()));
        fields.Add(new("item.State", state.ToString()));
        fields.Add(new("item.TypeOfPayment", ((int)method).ToString()));
        fields.Add(new("item.Chqeue.BankName", bankName));
        fields.Add(new("item.Chqeue.ChequeNo", chequeNo));
        fields.Add(new("item.Transfer.ReferenceNumber", transferRef));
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

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = AntiforgeryTokenRegex().Match(html);
        Assert.True(match.Success, "Antiforgery token not found in rendered HTML.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task AssertLedgerHealthyAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var integrity = scope.ServiceProvider.GetRequiredService<IBankAccountLedgerIntegrityService>();
        var reports = await integrity.EvaluateAllAsync();
        Assert.NotEmpty(reports);
        Assert.All(reports, r => Assert.True(r.IsHealthy, string.Join("; ", r.Issues.Select(i => i.Message))));
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex AntiforgeryTokenRegex();
}
