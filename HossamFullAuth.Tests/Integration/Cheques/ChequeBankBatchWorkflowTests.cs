using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Integration.Cheques;

public sealed class ChequeBankBatchWorkflowTests
{
    [Fact]
    public async Task InvalidProof_DoesNotSubmitBatchOrProcessBankResult()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        var storage = new TrackingProofStorage { RejectUpload = true };
        var proofService = new ChequeManagerService(database.UnitOfWork, new FixedCurrentUser(),
            new BankAccountSelectionService(database.Context), storage);
        var form = new CreateChequeBankBatchViewModel
        {
            ChequeIds = [cheques[0].Id], ChequeVersions = new() { [cheques[0].Id] = cheques[0].Version },
            BankAccountId = account.Id, SubmissionDate = new DateTime(2026, 8, 20),
            BankReceiptAttachment = ReceiptImage()
        };
        Assert.False(proofService.CreateBankBatch(form).Succeeded);
        Assert.Empty(await database.Context.ChequeBankBatches.ToListAsync());
        Assert.Equal(ChequeStatus.Received, (await database.Context.Cheques.FindAsync(cheques[0].Id))!.Status);
        form.BankReceiptAttachment = null;
        Assert.True(service.CreateBankBatch(form).Succeeded);
        var operation = proofService.GetWorkflow(cheques[0].Id, ChequeWorkflowOperation.Return, new DateTime(2026, 8, 22))!;
        operation.ReturnReason = "Bank return";
        operation.ProofAttachment = ReceiptImage();
        Assert.False(proofService.MarkReturned(operation).Succeeded);
        database.Context.ChangeTracker.Clear();
        Assert.Equal(ChequeStatus.SentToBank, (await database.Context.Cheques.FindAsync(cheques[0].Id))!.Status);
        Assert.Equal(account.AccountValue, (await database.Context.BankAccounts.FindAsync(account.Id))!.AccountValue);
    }

    [Fact]
    public async Task ProofUpload_ConcurrencyFailureDeletesNewFileAndPreservesCheque()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        var batch = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = [cheques[0].Id],
            ChequeVersions = new() { [cheques[0].Id] = cheques[0].Version },
            BankAccountId = account.Id, SubmissionDate = new DateTime(2026, 8, 20)
        });
        Assert.True(batch.Succeeded);
        var storage = new TrackingProofStorage();
        var proofService = new ChequeManagerService(database.UnitOfWork, new FixedCurrentUser(),
            new BankAccountSelectionService(database.Context), storage);
        var operation = proofService.GetWorkflow(cheques[0].Id, ChequeWorkflowOperation.Withdraw, new DateTime(2026, 8, 22))!;
        operation.Version = Guid.NewGuid();
        operation.ProofAttachment = ReceiptImage();
        Assert.False(proofService.MarkWithdrawn(operation).Succeeded);
        Assert.NotNull(storage.LastKey);
        Assert.False(storage.Exists(storage.LastKey!));
        database.Context.ChangeTracker.Clear();
        var cheque = await database.Context.Cheques.SingleAsync(item => item.Id == cheques[0].Id);
        Assert.Equal(ChequeStatus.SentToBank, cheque.Status);
        Assert.Equal(string.Empty, cheque.DateOfCollectAtt);
    }

    private sealed class TrackingProofStorage : HossamFullAuth.Services.FileStorage.IFileStorageService
    {
        private readonly FakeFileStorageService inner = new();
        public string? LastKey { get; private set; }
        public bool RejectUpload { get; set; }
        public string Save(IFormFile file, string category)
        {
            if (RejectUpload) throw new HossamFullAuth.Services.FileStorage.FileValidationException("Invalid proof file.");
            return LastKey = inner.Save(file, category);
        }
        public HossamFullAuth.Services.FileStorage.StoredFile? OpenRead(string key) => inner.OpenRead(key);
        public bool Exists(string key) => inner.Exists(key);
        public void Delete(string key) => inner.Delete(key);
    }

    [Fact]
    public async Task FourReceivedCheques_CreateOneAtomicBatch_AndReconcileIndividually()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, storage) = await SeedAsync(database);

        var created = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = cheques.Select(cheque => cheque.Id).ToArray(),
            ChequeVersions = cheques.ToDictionary(cheque => cheque.Id, cheque => cheque.Version),
            BankAccountId = account.Id,
            SubmissionDate = new DateTime(2026, 8, 20),
            Notes = "Morning clearing submission",
            BankReceiptAttachment = ReceiptImage()
        });

        Assert.True(created.Succeeded);
        Assert.NotNull(created.BatchId);
        database.Context.ChangeTracker.Clear();
        var stored = await database.Context.Cheques.AsNoTracking()
            .Where(cheque => cheques.Select(item => item.Id).Contains(cheque.Id))
            .OrderBy(cheque => cheque.Id).ToListAsync();
        Assert.Equal(4, stored.Count);
        Assert.All(stored, cheque =>
        {
            Assert.Equal(ChequeStatus.SentToBank, cheque.Status);
            Assert.Equal(new DateTime(2026, 8, 20), cheque.DateInsideAccount);
            Assert.Equal(account.Id, cheque.BankAccountsId);
            Assert.Equal(created.BatchId, cheque.ChequeBankBatchId);
        });

        var submitted = service.GetBankBatch(created.BatchId.Value)!;
        Assert.Equal("CHQ-BATCH-2026-00001", submitted.BatchNumber);
        Assert.Equal(4, submitted.ChequeCount);
        Assert.Equal(5_000m, submitted.TotalAmount);
        Assert.Equal(ChequeBankBatchStatus.Submitted, submitted.Status);

        var originalReceiptKey = service.GetBankReceiptAttachmentStorageKey(created.BatchId.Value);
        Assert.NotNull(originalReceiptKey);
        Assert.True(storage.Exists(originalReceiptKey!));
        var receipt = service.GetBankReceipt(created.BatchId.Value)!;
        receipt.BankReceiptReference = "BANK-RCP-401";
        receipt.BankReceiptDate = new DateTime(2026, 8, 20);
        receipt.BankReceiptAttachment = ReceiptImage();
        Assert.True(service.UpdateBankReceipt(receipt).Succeeded);
        database.Context.ChangeTracker.Clear();
        var receiptKey = service.GetBankReceiptAttachmentStorageKey(created.BatchId.Value);
        Assert.NotNull(receiptKey);
        Assert.True(storage.Exists(receiptKey!));
        Assert.True(service.GetBankBatch(created.BatchId.Value)!.HasBankReceiptAttachment);

        Assert.False(storage.Exists(originalReceiptKey!));
        var clearance = Operation(stored[0], account.Id, new DateTime(2026, 8, 22));
        clearance.ProofAttachment = ReceiptImage();
        Assert.True(service.MarkWithdrawn(clearance).Succeeded);
        var clearanceKey = service.GetProofAttachmentStorageKey(stored[0].Id, ChequeWorkflowOperation.Withdraw);
        Assert.NotNull(clearanceKey);
        Assert.True(storage.Exists(clearanceKey!));
        Assert.Equal(clearanceKey, service.Get(stored[0].Id)!.DateOfCollectAtt);
        database.Context.ChangeTracker.Clear();
        Assert.Equal(ChequeBankBatchStatus.PartiallyProcessed,
            service.GetBankBatch(created.BatchId.Value)!.Status);

        for (var index = 1; index < 3; index++)
        {
            database.Context.ChangeTracker.Clear();
            var current = await database.Context.Cheques.AsNoTracking().SingleAsync(c => c.Id == stored[index].Id);
            Assert.True(service.MarkWithdrawn(Operation(current, account.Id, new DateTime(2026, 8, 22))).Succeeded);
        }
        database.Context.ChangeTracker.Clear();
        var returnedCheque = await database.Context.Cheques.AsNoTracking().SingleAsync(c => c.Id == stored[3].Id);
        var returned = Operation(returnedCheque, account.Id, new DateTime(2026, 8, 23));
        returned.ReturnReason = "Signature mismatch";
        returned.ProofAttachment = ReceiptImage();
        Assert.True(service.MarkReturned(returned).Succeeded);
        var returnKey = service.GetProofAttachmentStorageKey(returned.Id, ChequeWorkflowOperation.Return);
        Assert.NotNull(returnKey);
        Assert.True(storage.Exists(returnKey!));
        Assert.Equal(returnKey, service.Get(returned.Id)!.ReturnProofAtt);

        database.Context.ChangeTracker.Clear();
        var completed = service.GetBankBatch(created.BatchId.Value)!;
        Assert.Equal(ChequeBankBatchStatus.Completed, completed.Status);
        Assert.Equal(3, completed.WithdrawnCount);
        Assert.Equal(3_500m, completed.WithdrawnAmount);
        Assert.Equal(1, completed.ReturnedCount);
        Assert.Equal(1_500m, completed.ReturnedAmount);
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.Latin1.GetString(
            service.ExportBankBatchReceiptPdf(completed.Id)!));
    }

    [Fact]
    public async Task ProjectAccountCheques_CreateBatchWithoutPostedBankAccount()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        await database.Context.Cheques
            .Where(cheque => cheques.Select(item => item.Id).Contains(cheque.Id))
            .ExecuteUpdateAsync(update => update.SetProperty(
                cheque => cheque.BankAccountsId, account.Id));
        database.Context.ChangeTracker.Clear();
        cheques = await database.Context.Cheques.AsNoTracking()
            .OrderBy(cheque => cheque.Id).ToListAsync();

        var form = service.GetCreateBankBatch(
            cheques.Select(cheque => cheque.Id).ToArray(), new DateTime(2026, 8, 20));
        Assert.NotNull(form);
        Assert.Equal(account.Id, form.BankAccountId);
        Assert.Equal(account.AccountName, form.BankAccountName);

        var created = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = cheques.Select(cheque => cheque.Id).ToArray(),
            ChequeVersions = cheques.ToDictionary(cheque => cheque.Id, cheque => cheque.Version),
            SubmissionDate = new DateTime(2026, 8, 20)
        });

        Assert.True(created.Succeeded);
        var batch = await database.Context.ChequeBankBatches.AsNoTracking().SingleAsync();
        Assert.Equal(account.Id, batch.BankAccountsId);
    }

    [Fact]
    public async Task BatchContainingIneligibleCheque_FailsWithoutUpdatingAnyCheque()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        var invalid = await database.Context.Cheques.SingleAsync(cheque => cheque.Id == cheques[3].Id);
        invalid.Status = ChequeStatus.SentToBank;
        invalid.DateInsideAccount = new DateTime(2026, 8, 19);
        invalid.BankAccountsId = account.Id;
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var result = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = cheques.Select(cheque => cheque.Id).ToArray(),
            ChequeVersions = cheques.ToDictionary(cheque => cheque.Id, cheque => cheque.Version),
            BankAccountId = account.Id,
            SubmissionDate = new DateTime(2026, 8, 20)
        });

        Assert.Equal(ChequeOperationStatus.InvalidTransition, result.Status);
        database.Context.ChangeTracker.Clear();
        Assert.Empty(await database.Context.ChequeBankBatches.AsNoTracking().ToListAsync());
        var receivedCount = await database.Context.Cheques.CountAsync(cheque =>
            cheques.Select(item => item.Id).Contains(cheque.Id)
            && cheque.Status == ChequeStatus.Received);
        Assert.Equal(3, receivedCount);
    }

    [Fact]
    public async Task MissingVersion_RejectsEntireBatchWithoutPersistingAnything()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        var versions = cheques.Take(3).ToDictionary(cheque => cheque.Id, cheque => cheque.Version);

        var result = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = cheques.Select(cheque => cheque.Id).ToArray(),
            ChequeVersions = versions,
            BankAccountId = account.Id,
            SubmissionDate = new DateTime(2026, 8, 20)
        });

        Assert.Equal(ChequeOperationStatus.ConcurrencyConflict, result.Status);
        Assert.Empty(await database.Context.ChequeBankBatches.AsNoTracking().ToListAsync());
        Assert.Equal(4, await database.Context.Cheques.CountAsync(cheque =>
            cheque.Status == ChequeStatus.Received));
    }

    [Fact]
    public async Task OneStaleVersion_RejectsEntireBatchWithoutTransitioningAnyCheque()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);
        var versions = cheques.ToDictionary(cheque => cheque.Id, cheque => cheque.Version);
        versions[cheques[2].Id] = Guid.NewGuid();

        var result = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = cheques.Select(cheque => cheque.Id).ToArray(),
            ChequeVersions = versions,
            BankAccountId = account.Id,
            SubmissionDate = new DateTime(2026, 8, 20)
        });

        Assert.Equal(ChequeOperationStatus.ConcurrencyConflict, result.Status);
        Assert.Empty(await database.Context.ChequeBankBatches.AsNoTracking().ToListAsync());
        Assert.Equal(4, await database.Context.Cheques.CountAsync(cheque =>
            cheque.Status == ChequeStatus.Received));
    }

    [Fact]
    public async Task DuplicateSelectedId_RejectsRequestBeforeCreatingBatch()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var (service, account, cheques, _) = await SeedAsync(database);

        var result = service.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = [cheques[0].Id, cheques[0].Id],
            ChequeVersions = new Dictionary<int, Guid>
            {
                [cheques[0].Id] = cheques[0].Version
            },
            BankAccountId = account.Id,
            SubmissionDate = new DateTime(2026, 8, 20)
        });

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Empty(await database.Context.ChequeBankBatches.AsNoTracking().ToListAsync());
        Assert.Equal(4, await database.Context.Cheques.CountAsync(cheque =>
            cheque.Status == ChequeStatus.Received));
    }

    private static async Task<(ChequeManagerService Service, BankAccounts Account, List<Cheque> Cheques,
        FakeFileStorageService Storage)>
        SeedAsync(SqliteTestDatabase database)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Batch Owner");
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Bulk Clearing Account",
            AccountValue = 25_000m
        });
        var cheques = new List<Cheque>
        {
            CreateCheque("BULK-001", 500m),
            CreateCheque("BULK-002", 1_000m),
            CreateCheque("BULK-003", 2_000m),
            CreateCheque("BULK-004", 1_500m)
        };
        database.Context.Add(account);
        database.Context.AddRange(cheques);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();
        var storage = new FakeFileStorageService();
        return (new ChequeManagerService(database.UnitOfWork, new FixedCurrentUser(),
            new BankAccountSelectionService(database.Context), storage), account, cheques, storage);
    }

    private static ChequeWorkflowViewModel Operation(Cheque cheque, int accountId, DateTime date) => new()
    {
        Id = cheque.Id,
        Version = cheque.Version,
        OperationDate = date,
        BankAccountId = accountId
    };

    private static Cheque CreateCheque(string number, decimal amount) => TestDataBuilder.Audit(new Cheque
    {
        BankName = "Tenant Bank",
        ChequeNo = number,
        ReceivedDate = new DateTime(2026, 8, 10),
        Amount = amount,
        CopyAtt = string.Empty,
        DateOfCollectAtt = string.Empty,
        BankStateAtt = string.Empty,
        ReturnReason = string.Empty
    });

    private static IFormFile ReceiptImage()
    {
        var bytes = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2, 3 };
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length,
            nameof(ChequeBankBatchReceiptUpdateViewModel.BankReceiptAttachment), "bank-receipt.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
    }
}
