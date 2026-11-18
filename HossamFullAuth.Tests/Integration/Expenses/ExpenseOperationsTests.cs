using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Request;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Expenses;

public sealed class ExpenseOperationsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Clear_RequestOrSupplierContractExpense_DebitsExactlyOnce(bool supplierContractSource)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, supplierContractSource);
        var service = CreateService(database);

        var result = service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        });
        var second = service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = database.Context.Expenses.Find(seeded.ExpenseId)!.Version,
            BankAccountId = seeded.AllowedAccountId
        });

        Assert.True(result.Succeeded);
        Assert.Equal(ExpenseOperationStatus.AlreadyPaid, second.Status);
        database.Context.ChangeTracker.Clear();
        var expense = await database.Context.Expenses.SingleAsync(row => row.Id == seeded.ExpenseId);
        var account = await database.Context.BankAccounts.SingleAsync(row => row.Id == seeded.AllowedAccountId);
        Assert.True(expense.IsDone);
        Assert.Equal(seeded.AllowedAccountId, expense.BankAccountsId);
        Assert.Equal(900m, account.AccountValue);
        if (!supplierContractSource)
            Assert.Equal(
                StateOfRequest.PaidNotCompleted,
                (await database.Context.Requests.FindAsync(seeded.RequestId))!.State);
    }

    [Fact]
    public async Task Clear_DeletedExpense_IsRejectedWithoutDebit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        expense!.IsDeleted = true;
        await database.Context.SaveChangesAsync();

        var result = CreateService(database).Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = expense.Version,
            BankAccountId = seeded.AllowedAccountId
        });

        Assert.Equal(ExpenseOperationStatus.NotFound, result.Status);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Clear_UnrelatedBankAccount_IsRejected()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        var result = CreateService(database).Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.UnrelatedAccountId
        });

        Assert.Equal(ExpenseOperationStatus.ValidationFailed, result.Status);
        Assert.False((await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.IsDone);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.UnrelatedAccountId))!.AccountValue);
        Assert.Empty(await database.Context.BankAccountTransactions
            .Where(transaction => transaction.ExpenseId == seeded.ExpenseId)
            .ToListAsync());
    }

    [Fact]
    public async Task Clear_MissingPropertyAccountScope_IsRejectedWithoutDebitOrLedgerEntry()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, configureProjectAccount: false);

        var result = CreateService(database).Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        });

        Assert.Equal(ExpenseOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("scope could not be determined", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False((await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.IsDone);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
        Assert.Empty(await database.Context.BankAccountTransactions
            .Where(transaction => transaction.ExpenseId == seeded.ExpenseId)
            .ToListAsync());
    }

    [Fact]
    public async Task EditRequest_PostedExpenseBlocksProjectReassignment()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, initiallyPaid: true);
        var original = await database.Context.Requests.AsNoTracking()
            .SingleAsync(request => request.Id == seeded.RequestId);
        var otherProject = TestDataBuilder.Project("Other Request Attribution Property");
        database.Context.Projects.Add(otherProject);
        await database.Context.SaveChangesAsync();
        var beforeBalance = (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AllowedAccountId)).AccountValue;
        var beforePostingIds = await database.Context.BankAccountTransactions.AsNoTracking()
            .Where(posting => posting.ExpenseId == seeded.ExpenseId)
            .Select(posting => posting.Id)
            .ToListAsync();
        var manager = new RequestManagerService(
            database.UnitOfWork,
            new ExpenseScheduleService(
                database.UnitOfWork,
                NullLogger<ExpenseScheduleService>.Instance),
            NullLogger<RequestManagerService>.Instance);

        var result = manager.EditRequest(new ViewRequestViewModel
        {
            Id = original.Id,
            ProjectId = otherProject.Id,
            Amount = original.Amount + 50m,
            Date = original.Date.AddDays(1),
            Description = "Changed description",
            ServiceState = "complete"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("financial posting history", result.Error!, StringComparison.OrdinalIgnoreCase);
        database.Context.ChangeTracker.Clear();
        var persisted = await database.Context.Requests.AsNoTracking()
            .SingleAsync(request => request.Id == seeded.RequestId);
        Assert.Equal(original.ProjectId, persisted.ProjectId);
        Assert.Equal(original.Amount, persisted.Amount);
        Assert.Equal(original.Date, persisted.Date);
        Assert.Equal(original.Description, persisted.Description);
        Assert.Equal(beforeBalance, (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AllowedAccountId)).AccountValue);
        Assert.Equal(beforePostingIds, await database.Context.BankAccountTransactions.AsNoTracking()
            .Where(posting => posting.ExpenseId == seeded.ExpenseId)
            .Select(posting => posting.Id)
            .ToListAsync());
    }

    [Fact]
    public async Task Clear_WhenPersistenceFails_RollsBackExpenseAccountAndRequest()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([failure]);
        var seeded = await SeedAsync(database);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() => CreateService(database).Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        }));
        database.Context.ChangeTracker.Clear();

        Assert.False((await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.IsDone);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
        Assert.Equal(StateOfRequest.inprogress, (await database.Context.Requests.FindAsync(seeded.RequestId))!.State);
    }

    [Fact]
    public async Task Unclear_CreditsExactlyOnce_AndClearsAccountReference()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        var service = CreateService(database);
        Assert.True(service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        }).Succeeded);
        var cleared = database.Context.Expenses.Find(seeded.ExpenseId)!;

        var result = service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = cleared.Version
        });
        var second = service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = database.Context.Expenses.Find(seeded.ExpenseId)!.Version
        });

        Assert.True(result.Succeeded);
        Assert.Equal(ExpenseOperationStatus.AlreadyPending, second.Status);
        database.Context.ChangeTracker.Clear();
        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.False(expense!.IsDone);
        Assert.Null(expense.BankAccountsId);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Unclear_WhenPersistenceFails_RollsBackCreditAndExpense()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([failure]);
        var seeded = await SeedAsync(database, initiallyPaid: true);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() => CreateService(database).Unclear(
            new UnclearExpenseOperationViewModel { Id = seeded.ExpenseId, Version = seeded.Version }));
        database.Context.ChangeTracker.Clear();

        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.True(expense!.IsDone);
        Assert.Equal(seeded.AllowedAccountId, expense.BankAccountsId);
        Assert.Equal(900m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Unclear_DeletedExpense_IsRejectedWithoutCredit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, initiallyPaid: true);
        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        expense!.IsDeleted = true;
        await database.Context.SaveChangesAsync();

        var result = CreateService(database).Unclear(
            new UnclearExpenseOperationViewModel { Id = seeded.ExpenseId, Version = expense.Version });

        Assert.Equal(ExpenseOperationStatus.NotFound, result.Status);
        Assert.Equal(900m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Edit_ChangesExpenseDataWithoutChangingPaidStateOrBankBalance()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        var result = CreateService(database).Edit(new EditExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            Amount = 175,
            Date = new DateTime(2026, 8, 20),
            Description = "Corrected invoice"
        });

        Assert.True(result.Succeeded);
        database.Context.ChangeTracker.Clear();
        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.False(expense!.IsDone);
        Assert.Equal(175m, expense.Amount);
        Assert.Null(expense.BankAccountsId);
        Assert.Equal(1_000m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Edit_ClearedExpense_IsRejectedToProtectOriginalBankDebit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, initiallyPaid: true);

        var result = CreateService(database).Edit(new EditExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            Amount = 175,
            Date = DateTime.Today,
            Description = "Would invalidate debit"
        });

        Assert.Equal(ExpenseOperationStatus.AlreadyPaid, result.Status);
        Assert.Equal(100m, (await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.Amount);
        Assert.Equal(900m, (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task Edit_WithStaleVersion_ReturnsConcurrencyConflict()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        var result = CreateService(database).Edit(new EditExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = Guid.NewGuid(),
            Amount = 500,
            Date = DateTime.Today,
            Description = "Stale"
        });

        Assert.Equal(ExpenseOperationStatus.ConcurrencyConflict, result.Status);
        database.Context.ChangeTracker.Clear();
        Assert.Equal(100m, (await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.Amount);
    }

    [Fact]
    public async Task Edit_WhenAttachmentValidationFails_ReturnsReadableFailureAndPreservesExpense()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        var service = new ExpenseOperationsService(
            database.UnitOfWork,
            new RejectingFileStorage(),
            NullLogger<ExpenseOperationsService>.Instance);
        await using var stream = new MemoryStream([1, 2, 3]);

        var result = service.Edit(new EditExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            Amount = 200,
            Date = DateTime.Today,
            ReceiptAttachment = new FormFile(stream, 0, stream.Length, "receipt", "malware.exe")
        });

        Assert.Equal(ExpenseOperationStatus.ValidationFailed, result.Status);
        Assert.Equal("This file type is not allowed.", result.Error);
        database.Context.ChangeTracker.Clear();
        var expense = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.Equal(100m, expense!.Amount);
        Assert.Equal("existing/receipt.pdf", expense.ReceiptAtt);
    }

    [Fact]
    public async Task ReversedExpense_CannotBeEditedOrPaidAgain()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        var service = CreateService(database);
        Assert.True(service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        }).Succeeded);
        Assert.True(service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = database.Context.Expenses.Find(seeded.ExpenseId)!.Version
        }).Succeeded);
        var reversed = database.Context.Expenses.Find(seeded.ExpenseId)!;

        var edit = service.Edit(new EditExpenseOperationViewModel
        {
            Id = reversed.Id,
            Version = reversed.Version,
            Amount = 250m,
            Date = reversed.Date.AddDays(1),
            Description = "Must remain immutable"
        });
        var pay = service.Clear(new ClearExpenseOperationViewModel
        {
            Id = reversed.Id,
            Version = reversed.Version,
            BankAccountId = seeded.AllowedAccountId
        });

        Assert.Equal(ExpenseOperationStatus.ValidationFailed, edit.Status);
        Assert.Contains("posting history", edit.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ExpenseOperationStatus.ValidationFailed, pay.Status);
        Assert.Contains("cannot be paid again", pay.Error!, StringComparison.OrdinalIgnoreCase);
        database.Context.ChangeTracker.Clear();
        var persisted = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.Equal(100m, persisted!.Amount);
        Assert.False(persisted.IsDone);
        Assert.Equal(1_000m,
            (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
    }

    [Fact]
    public async Task LegacyPaidExpense_WithoutPaymentLedger_CannotBeReversed()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, initiallyPaid: true, ledgerBackedPaid: false);

        var result = CreateService(database).Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version
        });

        Assert.Equal(ExpenseOperationStatus.ValidationFailed, result.Status);
        Assert.Equal(
            "This historical expense does not have confirmed bank posting evidence and requires financial review before reversal.",
            result.Error);
        Assert.True((await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.IsDone);
        Assert.Equal(900m,
            (await database.Context.BankAccounts.FindAsync(seeded.AllowedAccountId))!.AccountValue);
        Assert.False(await database.Context.BankAccountTransactions.AnyAsync(transaction =>
            transaction.ExpenseId == seeded.ExpenseId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceArchival_RetainsReversedExpenseWithPostingHistory(bool supplierContractSource)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, supplierContractSource);
        var service = CreateService(database);
        Assert.True(service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = seeded.Version,
            BankAccountId = seeded.AllowedAccountId
        }).Succeeded);
        Assert.True(service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seeded.ExpenseId,
            Version = database.Context.Expenses.Find(seeded.ExpenseId)!.Version
        }).Succeeded);

        if (supplierContractSource)
        {
            var contractId = (await database.Context.Expenses.FindAsync(seeded.ExpenseId))!
                .SupplierContractId;
            database.UnitOfWork.ExpensesRepository.SoftDeleteForContract(
                contractId);
            (await database.Context.SupplierContracts.FindAsync(contractId))!.IsDeleted = true;
        }
        else
        {
            database.UnitOfWork.ExpensesRepository.SoftDeleteForRequest(seeded.RequestId);
            (await database.Context.Requests.FindAsync(seeded.RequestId))!.IsDeleted = true;
        }
        database.UnitOfWork.CommitChanges();

        database.Context.ChangeTracker.Clear();
        var persisted = await database.Context.Expenses.FindAsync(seeded.ExpenseId);
        Assert.False(persisted!.IsDeleted);
        var details = await new ExpenseQueryService(database.Context)
            .GetDetailsAsync(seeded.ExpenseId);
        Assert.NotNull(details);
        Assert.True(details.SourceArchived);
        Assert.True(details.IsPaymentReversed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceArchival_DeletesUntouchedPendingButRetainsPaidExpense(bool initiallyPaid)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedAsync(database, initiallyPaid: initiallyPaid);

        database.UnitOfWork.ExpensesRepository.SoftDeleteForRequest(seeded.RequestId);
        (await database.Context.Requests.FindAsync(seeded.RequestId))!.IsDeleted = true;
        database.UnitOfWork.CommitChanges();

        database.Context.ChangeTracker.Clear();
        Assert.Equal(!initiallyPaid,
            (await database.Context.Expenses.FindAsync(seeded.ExpenseId))!.IsDeleted);
    }

    private static ExpenseOperationsService CreateService(SqliteTestDatabase database) => new(
        database.UnitOfWork,
        new FakeFileStorageService(),
        NullLogger<ExpenseOperationsService>.Instance);

    private static async Task<SeededExpense> SeedAsync(
        SqliteTestDatabase database,
        bool supplierContractSource = false,
        bool initiallyPaid = false,
        bool ledgerBackedPaid = true,
        bool configureProjectAccount = true)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var ownerA = TestDataBuilder.Owner(null!, "Owner A");
        ownerA.ApplicationUserId = null;
        var ownerB = TestDataBuilder.Owner(null!, "Owner B");
        ownerB.ApplicationUserId = null;
        var project = TestDataBuilder.Project("Expense Operations Project");
        var supplier = TestDataBuilder.Supplier();
        var serviceType = TestDataBuilder.ServiceType();
        database.Context.AddRange(ownerA, ownerB, project, supplier, serviceType);
        await database.Context.SaveChangesAsync();
        var allowed = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Property Account",
            AccountValue = initiallyPaid && !ledgerBackedPaid ? 900m : 1_000m
        });
        var unrelated = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Other Account",
            AccountValue = 1_000m
        });
        database.Context.BankAccounts.AddRange(allowed, unrelated);
        await database.Context.SaveChangesAsync();
        if (configureProjectAccount)
        {
            project.BankAccountsId = allowed.Id;
            await database.Context.SaveChangesAsync();
        }

        var request = TestDataBuilder.Request(project.Id, null, supplier.Id, serviceType.Id);
        database.Context.Requests.Add(request);
        await database.Context.SaveChangesAsync();
        SupplierContract? contract = null;
        if (supplierContractSource)
        {
            contract = TestDataBuilder.Audit(new SupplierContract
            {
                SupplierId = supplier.Id,
                ProjectId = project.Id,
                TypeOfServiceId = serviceType.Id,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                Amount = 12_000,
                NOOfPayment = 1,
                CopyAtt = string.Empty
            });
            database.Context.SupplierContracts.Add(contract);
            await database.Context.SaveChangesAsync();
        }

        var expense = TestDataBuilder.Audit(new Models.Entities.Expenses
        {
            RequestId = supplierContractSource ? null : request.Id,
            SupplierContractId = contract?.Id,
            Amount = 100,
            Date = new DateTime(2026, 4, 15),
            IsDone = initiallyPaid && !ledgerBackedPaid,
            BankAccountsId = initiallyPaid && !ledgerBackedPaid ? allowed.Id : null,
            ReceiptAtt = "existing/receipt.pdf",
            ApprovalAtt = string.Empty,
            Description = string.Empty
        });
        database.Context.Expenses.Add(expense);
        await database.Context.SaveChangesAsync();
        if (initiallyPaid && ledgerBackedPaid)
        {
            var balanceBefore = allowed.AccountValue;
            allowed.AccountValue -= expense.Amount;
            expense.IsDone = true;
            expense.RequiresBankAccountTransaction = true;
            expense.BankAccountsId = allowed.Id;
            database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(
                new BankAccountTransaction
                {
                    BankAccountId = allowed.Id,
                    BankAccount = allowed,
                    TransactionType = BankAccountTransactionType.ExpensePayment,
                    Direction = BankAccountTransactionDirection.Debit,
                    Amount = expense.Amount,
                    BalanceBefore = balanceBefore,
                    BalanceAfter = allowed.AccountValue,
                    TransactionDate = expense.Date,
                    Description = $"Expense #{expense.Id} payment",
                    ExpenseId = expense.Id,
                    Expense = expense
                }));
            await database.Context.SaveChangesAsync();
        }
        return new SeededExpense(
            expense.Id,
            expense.Version,
            request.Id,
            allowed.Id,
            unrelated.Id);
    }

    private sealed record SeededExpense(
        int ExpenseId,
        Guid Version,
        int RequestId,
        int AllowedAccountId,
        int UnrelatedAccountId);

    private sealed class RejectingFileStorage : IFileStorageService
    {
        public string Save(IFormFile file, string category) =>
            throw new FileValidationException("This file type is not allowed.");

        public StoredFile? OpenRead(string storageKey) => null;
        public bool Exists(string storageKey) => false;
        public void Delete(string storageKey) { }
    }
}
