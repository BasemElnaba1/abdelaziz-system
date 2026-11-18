using System.Data.Common;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class PaymentFinancialCollectionEvaluatorQueryTests
{
    [Fact]
    public async Task EvaluateMany_LoadsInBoundedQueries_AndDoesNotMutateFinancialData()
    {
        var commands = new CommandCounterInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([commands]);
        await TestDataBuilder.SeedAuditUserAsync(database.Context);

        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Evaluator Owner");
        var project = TestDataBuilder.Project("Evaluator Project");
        var tenant = TestDataBuilder.Tenant("evaluator");
        var deposit = TestDataBuilder.Deposit();
        database.Context.AddRange(owner, project, tenant, deposit);
        await database.Context.SaveChangesAsync();

        var unit = TestDataBuilder.Unit(project.Id, "EVAL-1");
        database.Context.Units.Add(unit);
        await database.Context.SaveChangesAsync();

        var contract = TestDataBuilder.Contract(
            unit.Id,
            tenant.Id,
            deposit.Id,
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));
        database.Context.Contracts.Add(contract);

        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Evaluator Account",
            AccountValue = 7_500m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();

        var pendingCash = Payment(contract.Id, 100m, TypeOfPayment.Cash, State.PendingPayment);
        var clearCash = Payment(contract.Id, 200m, TypeOfPayment.Cash, State.ClearPayment);
        clearCash.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = clearCash.Amount,
            ReceivedDate = new DateTime(2026, 2, 5),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        var receivedCheque = Payment(contract.Id, 300m, TypeOfPayment.Cheque, State.PendingPayment);
        receivedCheque.Chqeue = TestDataBuilder.Audit(new Cheque
        {
            Amount = receivedCheque.Amount,
            ReceivedDate = new DateTime(2026, 3, 5),
            BankName = "Test Bank",
            ChequeNo = "QUERY-300",
            Status = ChequeStatus.Received,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            ReturnReason = string.Empty
        });
        var batch = TestDataBuilder.Audit(new ChequeBankBatch
        {
            BatchNumber = "EVAL-BATCH-1",
            SubmissionDate = new DateTime(2026, 4, 5),
            BankAccountsId = account.Id,
            Notes = string.Empty,
            BankReceiptReference = string.Empty,
            BankReceiptAttachment = string.Empty
        });
        var collectedCheque = Payment(contract.Id, 400m, TypeOfPayment.Cheque, State.ClearPayment);
        collectedCheque.Chqeue = TestDataBuilder.Audit(new Cheque
        {
            Amount = collectedCheque.Amount,
            ReceivedDate = new DateTime(2026, 4, 2),
            DateInsideAccount = batch.SubmissionDate,
            DateOfCollect = new DateTime(2026, 4, 12),
            BankName = "Test Bank",
            ChequeNo = "QUERY-400",
            Status = ChequeStatus.Withdrawn,
            BankAccountsId = account.Id,
            BankBatch = batch,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            ReturnReason = string.Empty
        });
        database.Context.Payments.AddRange(pendingCash, clearCash, receivedCheque, collectedCheque);
        await database.Context.SaveChangesAsync();
        database.Context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(new ChequeSettlementJournal
        {
            ChequeId = collectedCheque.ChqeueId!.Value,
            PaymentId = collectedCheque.Id,
            BankAccountId = account.Id,
            Amount = collectedCheque.Amount,
            SettlementType = ChequeSettlementType.Clearance,
            SettlementDate = collectedCheque.Chqeue!.DateOfCollect!.Value
        }));
        await database.Context.SaveChangesAsync();

        var paymentSnapshots = await database.Context.Payments
            .AsNoTracking()
            .Where(payment => payment.Id == pendingCash.Id
                              || payment.Id == clearCash.Id
                              || payment.Id == receivedCheque.Id
                              || payment.Id == collectedCheque.Id)
            .Select(payment => new
            {
                payment.Id,
                payment.State,
                payment.Version,
                payment.UpdatedDate,
                payment.CreatedByUser,
                payment.UpdatedByUser
            })
            .OrderBy(payment => payment.Id)
            .ToListAsync();
        var chequeSnapshot = await database.Context.Cheques.AsNoTracking()
            .Where(cheque => cheque.Id == receivedCheque.ChqeueId)
            .Select(cheque => new { cheque.Status, cheque.Version, cheque.UpdatedDate })
            .SingleAsync();
        var accountSnapshot = await database.Context.BankAccounts.AsNoTracking()
            .Where(bankAccount => bankAccount.Id == account.Id)
            .Select(bankAccount => new { bankAccount.AccountValue, bankAccount.Version, bankAccount.UpdatedDate })
            .SingleAsync();
        var journalSnapshots = await database.Context.ChequeSettlementJournals.AsNoTracking()
            .Select(journal => new
            {
                journal.Id,
                journal.PaymentId,
                journal.ChequeId,
                journal.BankAccountId,
                journal.Amount,
                journal.SettlementDate,
                journal.Version,
                journal.UpdatedDate
            })
            .ToListAsync();

        database.Context.ChangeTracker.Clear();
        commands.Reset();
        var evaluator = new PaymentFinancialCollectionEvaluator(database.Context);

        var results = await evaluator.EvaluateManyAsync(
            [pendingCash.Id, clearCash.Id, receivedCheque.Id, collectedCheque.Id]);

        Assert.Equal(FinancialCollectionStatus.Outstanding, results[pendingCash.Id].Status);
        Assert.Equal(FinancialCollectionStatus.Collected, results[clearCash.Id].Status);
        Assert.Equal(FinancialCollectionStatus.AwaitingChequeClearance, results[receivedCheque.Id].Status);
        Assert.Equal(FinancialCollectionStatus.Collected, results[collectedCheque.Id].Status);
        // Durable reconciliation executions and post-ledger Bank Account
        // transactions are each loaded once for the complete batch, preserving
        // the bounded-query contract.
        Assert.InRange(commands.ReadCommands, 1, 7);
        Assert.Equal(0, commands.WriteCommands);
        Assert.Empty(database.Context.ChangeTracker.Entries());
        var projected = await PaymentCollectionQuery.Build(database.Context).ToListAsync();
        foreach (var row in projected)
        {
            Assert.Equal(results[row.PaymentId].Status, row.Status);
            Assert.Equal(results[row.PaymentId].CollectionDate, row.CollectionDate);
        }
        var collectedIds = await PaymentCollectionQuery.Build(database.Context)
            .Where(row => row.Status == FinancialCollectionStatus.Collected).OrderBy(row => row.PaymentId)
            .Skip(1).Take(1).Select(row => row.PaymentId).ToListAsync();
        Assert.Single(collectedIds);

        var paymentAfter = await database.Context.Payments
            .AsNoTracking()
            .Where(payment => payment.Id == pendingCash.Id
                              || payment.Id == clearCash.Id
                              || payment.Id == receivedCheque.Id
                              || payment.Id == collectedCheque.Id)
            .Select(payment => new
            {
                payment.Id,
                payment.State,
                payment.Version,
                payment.UpdatedDate,
                payment.CreatedByUser,
                payment.UpdatedByUser
            })
            .OrderBy(payment => payment.Id)
            .ToListAsync();
        var chequeAfter = await database.Context.Cheques.AsNoTracking()
            .Where(cheque => cheque.Id == receivedCheque.ChqeueId)
            .Select(cheque => new { cheque.Status, cheque.Version, cheque.UpdatedDate })
            .SingleAsync();
        var accountAfter = await database.Context.BankAccounts.AsNoTracking()
            .Where(bankAccount => bankAccount.Id == account.Id)
            .Select(bankAccount => new { bankAccount.AccountValue, bankAccount.Version, bankAccount.UpdatedDate })
            .SingleAsync();

        Assert.Equal(paymentSnapshots, paymentAfter);
        Assert.Equal(chequeSnapshot, chequeAfter);
        Assert.Equal(accountSnapshot, accountAfter);
        Assert.Equal(
            journalSnapshots,
            await database.Context.ChequeSettlementJournals.AsNoTracking()
                .Select(journal => new
                {
                    journal.Id,
                    journal.PaymentId,
                    journal.ChequeId,
                    journal.BankAccountId,
                    journal.Amount,
                    journal.SettlementDate,
                    journal.Version,
                    journal.UpdatedDate
                })
                .ToListAsync());
    }

    private static PaymentEntity Payment(
        int contractId,
        decimal amount,
        TypeOfPayment method,
        State state) => TestDataBuilder.Audit(new PaymentEntity
    {
        ContractId = contractId,
        Amount = amount,
        Date = new DateTime(2026, 1, 1),
        ObligationPeriodStart = new DateTime(2026, 1, 1),
        ObligationPeriodEnd = new DateTime(2026, 1, 31),
        Type = PaymentType.RentPayment,
        TypeOfPayment = method,
        State = state,
        WorkflowGeneration = PaymentWorkflowGeneration.V2,
        Notes = string.Empty
    });

    private sealed class CommandCounterInterceptor : DbCommandInterceptor
    {
        public int ReadCommands { get; private set; }
        public int WriteCommands { get; private set; }

        public void Reset()
        {
            ReadCommands = 0;
            WriteCommands = 0;
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Record(command);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result)
        {
            WriteCommands++;
            return result;
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            WriteCommands++;
            return ValueTask.FromResult(result);
        }

        private void Record(DbCommand command)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                ReadCommands++;
            else
                WriteCommands++;
        }
    }
}
