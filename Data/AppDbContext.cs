using System.Linq;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Email;

namespace HossamFullAuth.Data
{
    public class AppDbContext : IdentityDbContext<Users>
    {
        private readonly ICurrentUser? _currentUser;

        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            ICurrentUser? currentUser = null) : base(options)
        {
            _currentUser = currentUser;
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyAuditValues();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            ApplyAuditValues();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void ApplyAuditValues()
        {
            if (ChangeTracker.Entries<RequestGood>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Reviewed goods are immutable.");
            foreach (var entry in ChangeTracker.Entries<RequestGood>().Where(e => e.State == EntityState.Added))
            {
                var request = entry.Entity.Request ?? Requests.Local.FirstOrDefault(r => r.Id == entry.Entity.RequestId);
                if (request == null || Entry(request).Property(r => r.QuotationAmount).OriginalValue != null)
                    throw new InvalidOperationException("Goods can only be recorded with the initial supplier review.");
            }
            if (ChangeTracker.Entries<RequestEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Request timeline is append-only.");
            foreach (var entry in ChangeTracker.Entries<Request>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
            {
                var r = entry.Entity;
                if (r.CoverageType == null) continue;
                void Record(string action, string? text = null, bool internalOnly = false) => RequestEvents.Add(new RequestEvent {
                    Request = r, UserId = _currentUser?.UserId ?? r.UpdatedByUser ?? r.CreatedByUser ?? "system",
                    OccurredAt = DateTime.UtcNow, Action = action, Text = text, Internal = internalOnly, SupplierId = r.SupplierId,
                    PreviousStatus = entry.State == EntityState.Added ? null : entry.Property(x => x.State).OriginalValue, NewStatus = r.State });
                bool Changed(string name) => entry.State == EntityState.Modified && entry.Property(name).IsModified
                    && !Equals(entry.Property(name).OriginalValue, entry.Property(name).CurrentValue);
                if (entry.State == EntityState.Added) { Record("Request created"); if (r.SupplierId != null) Record("Supplier auto-assigned"); }
                if (Changed(nameof(Request.SupplierId))) Record("Supplier reassigned", $"Supplier {entry.Property(x => x.SupplierId).OriginalValue} → {r.SupplierId}");
                if (Changed(nameof(Request.Priority))) Record("Priority changed", $"{entry.Property(x => x.Priority).OriginalValue} → {r.Priority}");
                if (Changed(nameof(Request.SupplierViewedAt)) && r.SupplierViewedAt != null) Record("Supplier viewed");
                if (Changed(nameof(Request.InternalNotes))) Record("Internal note added", r.InternalNotes, true);
                if (Changed(nameof(Request.State))) Record(r.State switch {
                    StateOfRequest.Inspection => "Inspection started", StateOfRequest.AwaitingApproval => "Cost submitted",
                    StateOfRequest.inprogress => "Work started", StateOfRequest.completed or StateOfRequest.CompletedNotPaid => "Completed",
                    StateOfRequest.Rejected => "Rejected", _ => "Status changed" });
                if (Changed(nameof(Request.CostApprovedAt)) && r.CostApprovedAt != null) Record("Cost approved");
            }

            if (ChangeTracker.Entries<SupplierJobEntry>().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Supplier job history cannot be changed or deleted.");
            if (ChangeTracker.Entries<RequestVerificationDecision>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Verification decisions are append-only.");
            foreach (var request in ChangeTracker.Entries<Request>().Where(e => e.State == EntityState.Modified))
            {
                if (request.Property(r => r.CoverageType).OriginalValue != null
                    && (request.Property(r => r.ProjectId).CurrentValue != request.Property(r => r.ProjectId).OriginalValue
                        || request.Property(r => r.UnitId).CurrentValue != request.Property(r => r.UnitId).OriginalValue))
                    throw new InvalidOperationException("The request property and unit are historical context and cannot be changed.");
                if (request.Property(r => r.SupplierReviewedAt).OriginalValue != null || request.Property(r => r.QuotationAmount).OriginalValue != null)
                {
                    foreach (var name in new[] { nameof(Request.QuotationAmount), nameof(Request.QuotationDescription), nameof(Request.CoverageType), nameof(Request.SupplierReviewedAt), nameof(Request.SupplierId) })
                        if (!Equals(request.Property(name).OriginalValue, request.Property(name).CurrentValue))
                            throw new InvalidOperationException("Supplier review and estimated cost are fixed after submission.");
                }
                foreach (var name in new[] { nameof(Request.WorkStartedAt), nameof(Request.CompletedAt) })
                    if (request.Property(name).OriginalValue != null && !Equals(request.Property(name).OriginalValue, request.Property(name).CurrentValue))
                        throw new InvalidOperationException("Work timestamps cannot be changed.");
                if (request.Property(r => r.CompletedAt).OriginalValue != null
                    && (request.Entity.State != StateOfRequest.completed || request.Property(r => r.CompletedDate).IsModified))
                    throw new InvalidOperationException("Completed work cannot be reopened or completed twice.");
                var tenancy = request.Property(r => r.ContractId);
                if (tenancy.OriginalValue.HasValue && tenancy.IsModified && tenancy.CurrentValue != tenancy.OriginalValue)
                    throw new InvalidOperationException("The original tenancy cannot be changed.");
                var tenant = request.Property(r => r.TenantId);
                var contract = request.Property(r => r.AssignedSupplierContractId);
                if (tenant.OriginalValue.HasValue && tenant.IsModified && tenant.CurrentValue != tenant.OriginalValue
                    || request.Property(r => r.CoverageType).OriginalValue == null && contract.OriginalValue.HasValue && contract.IsModified && contract.CurrentValue != contract.OriginalValue)
                    throw new InvalidOperationException("Request tenant and assignment contract history cannot be changed.");
            }
            ValidateBankAccountLedgerChanges();
            ValidateChequeFinancialOwnership();

            if (ChangeTracker.Entries<BankAccountTransaction>().Any(entry =>
                    entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Bank Account transactions are append-only and cannot be changed or deleted.");
            }

            if (ChangeTracker.Entries<BankAccountLedgerBaseline>().Any(entry =>
                    entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Bank Account ledger baselines are immutable and cannot be changed or deleted.");
            }

            ProtectLedgerRequirement<Cash>();
            ProtectLedgerRequirement<Transfer>();
            ProtectLedgerRequirement<ChequeSettlementJournal>();
            ProtectLedgerRequirement<ChequeSettlement>();
            ProtectLedgerRequirement<Expenses>();
            ProtectLedgerRequirement<Salaries>();
            ProtectLedgerRequirement<Installment>();

            foreach (var entry in ChangeTracker.Entries<Payment>()
                         .Where(entry => entry.State == EntityState.Modified))
            {
                var generation = entry.Property(payment => payment.WorkflowGeneration);
                if (!Equals(generation.OriginalValue, generation.CurrentValue))
                {
                    throw new InvalidOperationException(
                        "Payment workflow generation is immutable after the Payment is created.");
                }

                // Repository.Edit marks every property modified. Excluding this
                // property also prevents detached form/mapping values from being persisted.
                generation.IsModified = false;
            }

            if (ChangeTracker.Entries<ChequeSettlementJournal>().Any(entry =>
                    entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Cheque settlement journal entries are append-only and cannot be changed or deleted.");
            }

            if (ChangeTracker.Entries<ChequeSettlement>().Any(entry =>
                    entry.State == EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Cheque settlement records cannot be deleted.");
            }

            if (ChangeTracker.Entries<FinancialReconciliationEvidence>().Any(entry =>
                    entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Financial reconciliation evidence is append-only and cannot be changed or deleted.");
            }

            if (ChangeTracker.Entries<FinancialReconciliationExecution>().Any(entry =>
                    entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException(
                    "Financial reconciliation executions are append-only and cannot be changed or deleted.");
            }

            foreach (var entry in ChangeTracker.Entries<FinancialReconciliationCase>())
            {
                if (entry.State == EntityState.Deleted)
                    throw new InvalidOperationException("Financial reconciliation cases cannot be deleted.");
                if (entry.State != EntityState.Modified)
                    continue;

                var immutableProperties = new[]
                {
                    nameof(FinancialReconciliationCase.PaymentId),
                    nameof(FinancialReconciliationCase.ChequeId),
                    nameof(FinancialReconciliationCase.SnapshotPaymentAmount),
                    nameof(FinancialReconciliationCase.SnapshotPaymentState),
                    nameof(FinancialReconciliationCase.SnapshotWorkflowGeneration),
                    nameof(FinancialReconciliationCase.SnapshotChequeId),
                    nameof(FinancialReconciliationCase.SnapshotChequeAmount),
                    nameof(FinancialReconciliationCase.SnapshotChequeStatus),
                    nameof(FinancialReconciliationCase.SnapshotChequeBankAccountId),
                    nameof(FinancialReconciliationCase.SnapshotChequeBankBatchId),
                    nameof(FinancialReconciliationCase.SnapshotChequeSentToBankDate),
                    nameof(FinancialReconciliationCase.SnapshotChequeCollectedDate),
                    nameof(FinancialReconciliationCase.SnapshotChequeReturnedDate),
                    nameof(FinancialReconciliationCase.SnapshotChequeReturnReason),
                    nameof(FinancialReconciliationCase.SnapshotEvaluatorStatus),
                    nameof(FinancialReconciliationCase.SnapshotEvaluatorReasonCode),
                    nameof(FinancialReconciliationCase.SnapshotEvaluatorReason),
                    nameof(FinancialReconciliationCase.SnapshotSettlementJournalCount),
                    nameof(FinancialReconciliationCase.SnapshotSettlementJournalFingerprint),
                    nameof(FinancialReconciliationCase.SnapshotExecutionFactsCaptured),
                    nameof(BaseModel.IsDeleted)
                };
                if (immutableProperties.Any(property => entry.Property(property).IsModified))
                    throw new InvalidOperationException("Reconciliation case source snapshots are immutable.");

                var originalStatus = entry.Property(item => item.Status).OriginalValue;
                var currentStatus = entry.Entity.Status;
                if (originalStatus is FinancialReconciliationCaseStatus.Rejected
                    or FinancialReconciliationCaseStatus.Executed
                    or FinancialReconciliationCaseStatus.Cancelled)
                {
                    throw new InvalidOperationException("Completed reconciliation cases are immutable.");
                }

                if (originalStatus == FinancialReconciliationCaseStatus.Approved)
                {
                    if (currentStatus != FinancialReconciliationCaseStatus.Executed)
                        throw new InvalidOperationException(
                            "An approved reconciliation case can only transition to Executed.");

                    var executionProperties = new HashSet<string>(StringComparer.Ordinal)
                    {
                        nameof(FinancialReconciliationCase.Status),
                        nameof(FinancialReconciliationCase.Version),
                        nameof(BaseModel.UpdatedDate),
                        nameof(BaseModel.UpdatedByUser)
                    };
                    if (entry.Properties.Any(property => property.IsModified
                                                        && !executionProperties.Contains(property.Metadata.Name)))
                    {
                        throw new InvalidOperationException(
                            "Approved reconciliation decision evidence is immutable during execution.");
                    }
                }

                if (originalStatus == FinancialReconciliationCaseStatus.Draft
                    && currentStatus is not (FinancialReconciliationCaseStatus.Draft
                        or FinancialReconciliationCaseStatus.PendingApproval
                        or FinancialReconciliationCaseStatus.Cancelled))
                {
                    throw new InvalidOperationException("The reconciliation case transition is invalid.");
                }

                if (originalStatus == FinancialReconciliationCaseStatus.PendingApproval)
                {
                    if (currentStatus is not (FinancialReconciliationCaseStatus.Approved
                        or FinancialReconciliationCaseStatus.Rejected))
                    {
                        throw new InvalidOperationException("A pending reconciliation case can only be approved or rejected.");
                    }

                    var approvalProperties = new HashSet<string>(StringComparer.Ordinal)
                    {
                        nameof(FinancialReconciliationCase.Status),
                        nameof(FinancialReconciliationCase.ApprovedDate),
                        nameof(FinancialReconciliationCase.ApprovedByUser),
                        nameof(FinancialReconciliationCase.RejectedDate),
                        nameof(FinancialReconciliationCase.RejectedByUser),
                        nameof(FinancialReconciliationCase.RejectionReason),
                        nameof(FinancialReconciliationCase.Version),
                        nameof(BaseModel.UpdatedDate),
                        nameof(BaseModel.UpdatedByUser)
                    };
                    if (entry.Properties.Any(property => property.IsModified
                                                        && !approvalProperties.Contains(property.Metadata.Name)))
                    {
                        throw new InvalidOperationException(
                            "A pending reconciliation case's decision evidence cannot be edited.");
                    }
                }
            }

            var userId = _currentUser?.UserId;
            var now = DateTime.Now;
            foreach (var entry in ChangeTracker.Entries<BaseModel>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (!string.IsNullOrWhiteSpace(userId))
                    {
                        entry.Entity.CreatedByUser ??= userId;
                        entry.Entity.UpdatedByUser ??= userId;
                    }

                    if (string.IsNullOrWhiteSpace(entry.Entity.CreatedByUser)
                        || string.IsNullOrWhiteSpace(entry.Entity.UpdatedByUser))
                    {
                        throw new InvalidOperationException(
                            $"Creating {entry.Metadata.ClrType.Name} requires an authenticated audit user " +
                            "or an explicitly assigned existing system user ID.");
                    }
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.UpdatedDate = now;
                    if (!string.IsNullOrWhiteSpace(userId))
                        entry.Entity.UpdatedByUser = userId;
                }
            }

            foreach (var entry in ChangeTracker.Entries<IConcurrencyTracked>()
                         .Where(entry => entry.State == EntityState.Modified))
            {
                entry.Entity.Version = Guid.NewGuid();
            }

            void ProtectLedgerRequirement<TEntity>() where TEntity : class
            {
                foreach (var entry in ChangeTracker.Entries<TEntity>()
                             .Where(entry => entry.State == EntityState.Modified))
                {
                    var property = entry.Property("RequiresBankAccountTransaction");
                    if (property.OriginalValue is true && property.CurrentValue is false)
                        throw new InvalidOperationException(
                            "Bank Account ledger provenance cannot be removed after posting.");
                }
            }
        }

        private void ValidateBankAccountLedgerChanges()
        {
            ChangeTracker.DetectChanges();
            var accounts = ChangeTracker.Entries<BankAccounts>()
                .Where(entry => entry.State == EntityState.Added
                                || entry.State == EntityState.Modified
                                && entry.Property(account => account.AccountValue).OriginalValue
                                != entry.Property(account => account.AccountValue).CurrentValue)
                .ToList();
            foreach (var accountEntry in accounts.Where(entry => entry.State == EntityState.Added))
            {
                var account = accountEntry.Entity;
                if (account.AccountValue < 0)
                    throw new InvalidOperationException("A Bank Account opening balance cannot be negative.");
                var hasBaseline = ChangeTracker.Entries<BankAccountLedgerBaseline>()
                    .Any(entry => entry.State == EntityState.Added
                                  && ReferenceEquals(entry.Entity.BankAccount, account));
                if (!hasBaseline)
                {
                    BankAccountLedgerBaselines.Add(new BankAccountLedgerBaseline
                    {
                        BankAccount = account,
                        OpeningBalance = 0m,
                        ActivatedDate = DateTime.UtcNow,
                        CreatedByUser = account.CreatedByUser,
                        UpdatedByUser = account.UpdatedByUser
                    });
                }

                var hasOpening = ChangeTracker.Entries<BankAccountTransaction>()
                    .Any(entry => entry.State == EntityState.Added
                                  && ReferenceEquals(entry.Entity.BankAccount, account));
                if (account.AccountValue > 0 && !hasOpening)
                {
                    BankAccountTransactions.Add(new BankAccountTransaction
                    {
                        BankAccount = account,
                        TransactionType = BankAccountTransactionType.OpeningBalance,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = account.AccountValue,
                        BalanceBefore = 0m,
                        BalanceAfter = account.AccountValue,
                        TransactionDate = account.CreateDate,
                        Description = "Bank Account opening balance",
                        CreatedByUser = account.CreatedByUser,
                        UpdatedByUser = account.UpdatedByUser
                    });
                }
            }
            var transactions = ChangeTracker.Entries<BankAccountTransaction>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity)
                .ToList();
            var baselines = ChangeTracker.Entries<BankAccountLedgerBaseline>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity)
                .ToList();

            foreach (var accountEntry in accounts)
            {
                var account = accountEntry.Entity;
                var accountTransactions = transactions
                    .Where(item => ReferenceEquals(item.BankAccount, account)
                                   || account.Id > 0 && item.BankAccountId == account.Id)
                    .ToList();

                if (accountEntry.State == EntityState.Added)
                {
                    var matchingBaselines = baselines.Count(item =>
                        ReferenceEquals(item.BankAccount, account)
                        || account.Id > 0 && item.BankAccountId == account.Id);
                    if (matchingBaselines != 1)
                        throw new InvalidOperationException(
                            "A new Bank Account requires exactly one ledger activation baseline.");

                    if (account.AccountValue == 0 && accountTransactions.Count != 0
                        || account.AccountValue > 0
                        && (accountTransactions.Count != 1
                            || accountTransactions[0].TransactionType != BankAccountTransactionType.OpeningBalance))
                    {
                        throw new InvalidOperationException(
                            "A new Bank Account opening balance requires exactly one matching ledger transaction.");
                    }

                    ValidateChain(0m, account.AccountValue, accountTransactions);
                    continue;
                }

                if (accountTransactions.Count == 0)
                    throw new InvalidOperationException(
                        "Bank Account balance changes require an append-only Bank Account transaction.");

                ValidateChain(
                    accountEntry.Property(item => item.AccountValue).OriginalValue,
                    account.AccountValue,
                    accountTransactions);
            }

            foreach (var transaction in transactions)
            {
                if (!accounts.Any(entry => ReferenceEquals(transaction.BankAccount, entry.Entity)
                                           || entry.Entity.Id > 0
                                           && transaction.BankAccountId == entry.Entity.Id))
                {
                    throw new InvalidOperationException(
                        "A Bank Account transaction must be committed with its matching balance change.");
                }
            }

            static void ValidateChain(
                decimal startingBalance,
                decimal finalBalance,
                IReadOnlyList<BankAccountTransaction> entries)
            {
                var balance = startingBalance;
                foreach (var transaction in entries)
                {
                    if (transaction.Amount <= 0
                        || transaction.BalanceBefore != balance)
                    {
                        throw new InvalidOperationException(
                            "Bank Account transaction arithmetic does not match the tracked balance change.");
                    }

                    var expected = transaction.Direction == BankAccountTransactionDirection.Credit
                        ? balance + transaction.Amount
                        : transaction.Direction == BankAccountTransactionDirection.Debit
                            ? balance - transaction.Amount
                            : decimal.MinValue;
                    if (transaction.BalanceAfter != expected)
                        throw new InvalidOperationException(
                            "Bank Account transaction arithmetic does not match its direction and amount.");
                    balance = expected;
                }

                if (balance != finalBalance)
                    throw new InvalidOperationException(
                        "Bank Account transactions do not reconstruct the new tracked balance.");
            }
        }

        private void ValidateChequeFinancialOwnership()
        {
            ChangeTracker.DetectChanges();
            var paymentEntries = ChangeTracker.Entries<Payment>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();
            var depositEntries = ChangeTracker.Entries<Deposit>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();
            var refundEntries = ChangeTracker.Entries<Refunds>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

            var affectedChequeIds = new HashSet<int>();
            AddAffected(paymentEntries.Select(entry => entry.Property(payment => payment.ChqeueId)));
            AddAffected(depositEntries.Select(entry => entry.Property(deposit => deposit.ChequeId)));
            AddAffected(refundEntries.Select(entry => entry.Property(refund => refund.ChqeueId)));
            if (affectedChequeIds.Count == 0)
                return;

            var persistedIds = affectedChequeIds.Where(id => id > 0).ToArray();
            var owners = affectedChequeIds.ToDictionary(id => id, _ => new HashSet<string>());
            if (persistedIds.Length > 0)
            {
                foreach (var owner in Payments.AsNoTracking()
                             .Where(payment => !payment.IsDeleted
                                               && payment.ChqeueId.HasValue
                                               && persistedIds.Contains(payment.ChqeueId.Value))
                             .Select(payment => new { payment.Id, ChequeId = payment.ChqeueId!.Value }))
                    owners[owner.ChequeId].Add($"Payment:{owner.Id}");
                foreach (var owner in Deposits.AsNoTracking()
                             .Where(deposit => !deposit.IsDeleted
                                               && deposit.ChequeId.HasValue
                                               && persistedIds.Contains(deposit.ChequeId.Value))
                             .Select(deposit => new { deposit.Id, ChequeId = deposit.ChequeId!.Value }))
                    owners[owner.ChequeId].Add($"Deposit:{owner.Id}");
                foreach (var owner in Refunds.AsNoTracking()
                             .Where(refund => !refund.IsDeleted
                                              && refund.ChqeueId.HasValue
                                              && persistedIds.Contains(refund.ChqeueId.Value))
                             .Select(refund => new { refund.Id, ChequeId = refund.ChqeueId!.Value }))
                    owners[owner.ChequeId].Add($"Refund:{owner.Id}");
            }

            ApplyEntries(
                paymentEntries,
                entry => entry.Property(payment => payment.ChqeueId),
                entry => entry.Property(payment => payment.IsDeleted),
                entry => OwnerKey("Payment", entry.Entity));
            ApplyEntries(
                depositEntries,
                entry => entry.Property(deposit => deposit.ChequeId),
                entry => entry.Property(deposit => deposit.IsDeleted),
                entry => OwnerKey("Deposit", entry.Entity));
            ApplyEntries(
                refundEntries,
                entry => entry.Property(refund => refund.ChqeueId),
                entry => entry.Property(refund => refund.IsDeleted),
                entry => OwnerKey("Refund", entry.Entity));

            if (owners.Any(pair => pair.Value.Count > 1))
            {
                throw new InvalidOperationException(
                    "A cheque may have at most one active financial owner across Payment, Deposit, and Refund.");
            }

            return;

            void AddAffected<TEntity>(
                IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry<TEntity, int?>> properties)
                where TEntity : class
            {
                foreach (var property in properties)
                {
                    if (property.OriginalValue is { } original && original != 0)
                        affectedChequeIds.Add(original);
                    if (property.CurrentValue is { } current && current != 0)
                        affectedChequeIds.Add(current);
                }
            }

            void ApplyEntries<TEntity>(
                IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>> entries,
                Func<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>,
                    Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry<TEntity, int?>> chequeProperty,
                Func<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>,
                    Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry<TEntity, bool>> deletedProperty,
                Func<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity>, string> ownerKey)
                where TEntity : BaseModel
            {
                foreach (var entry in entries)
                {
                    var key = ownerKey(entry);
                    var cheque = chequeProperty(entry);
                    if (entry.State != EntityState.Added
                        && cheque.OriginalValue is { } originalChequeId
                        && originalChequeId != 0
                        && owners.TryGetValue(originalChequeId, out var originalOwners))
                    {
                        originalOwners.Remove(key);
                    }

                    var isActive = entry.State != EntityState.Deleted
                                   && !deletedProperty(entry).CurrentValue;
                    if (isActive
                        && cheque.CurrentValue is { } currentChequeId
                        && currentChequeId != 0)
                    {
                        owners[currentChequeId].Add(key);
                    }
                }
            }

            static string OwnerKey(string ownerType, BaseModel owner) =>
                owner.Id > 0
                    ? $"{ownerType}:{owner.Id}"
                    : $"{ownerType}:new:{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(owner)}";
        }

        public DbSet<AccountTransfer> AccountTransfers { get; set; }
        public DbSet<BankAccounts> BankAccounts { get; set; }
        public DbSet<BankAccountLedgerBaseline> BankAccountLedgerBaselines { get; set; }
        public DbSet<BankAccountTransaction> BankAccountTransactions { get; set; }
        public DbSet<Bounce> Bounces { get; set; }
        public DbSet<CaseContract> CaseContracts { get; set; }
        public DbSet<Cash> Cash { get; set; }
        public DbSet<Cheque> Cheques { get; set; }
        public DbSet<ChequeBankBatch> ChequeBankBatches { get; set; }
        public DbSet<ChequeSettlement> ChequeSettlements { get; set; }
        public DbSet<ChequeSettlementJournal> ChequeSettlementJournals { get; set; }
        public DbSet<ChequeWithOutDate> ChequeWithOutDates { get; set; }
        public DbSet<CloseContract> CloseContracts { get; set; }
        public DbSet<Models.Entities.Configuration> Configurations { get; set; }
        public DbSet<Contract> Contracts { get; set; }
        public DbSet<Deposit> Deposits { get; set; }
        public DbSet<EmailContractHistory> EmailContractHistories { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Expenses> Expenses { get; set; }
        public DbSet<FinancialReconciliationCase> FinancialReconciliationCases { get; set; }
        public DbSet<FinancialReconciliationEvidence> FinancialReconciliationEvidence { get; set; }
        public DbSet<FinancialReconciliationExecution> FinancialReconciliationExecutions { get; set; }
        public DbSet<Installment> Installments { get; set; }
        public DbSet<Investment> Investments { get; set; }
        public DbSet<LegalCase> LegalCases { get; set; }
        public DbSet<MultiUnit> MultiUnits { get; set; }
        public DbSet<Owner> Owners { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<PaymentTransaction> PaymentTransactions { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<ProjectOwner> ProjectOwners { get; set; }
        public DbSet<PropertyBankAccount> PropertyBankAccounts { get; set; }
        public DbSet<Refunds> Refunds { get; set; }
        public DbSet<RequestVerificationDecision> RequestVerificationDecisions { get; set; }
        public DbSet<SupplierJobEntry> SupplierJobEntries { get; set; }
        public DbSet<MaintenanceNotification> MaintenanceNotifications { get; set; }
        public DbSet<RequestEvent> RequestEvents { get; set; }
        public DbSet<Request> Requests { get; set; }
        public DbSet<Salaries> Salaries { get; set; }
        public DbSet<ScheduledInstallment> ScheduledInstallments { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<SupplierContract> SupplierContracts { get; set; }
        public DbSet<SupplierServices> SupplierServices { get; set; }
        public DbSet<Tax> Taxes { get; set; }
        public DbSet<TaxPayment> TaxPayments { get; set; }
        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<TenantEmailLog> TenantEmailLogs { get; set; }
        public DbSet<TenantIdentification> TenantIdentifications { get; set; }
        public DbSet<Termination> Terminations { get; set; }
        public DbSet<Transfer> Transfers { get; set; }
        public DbSet<SupplierGood> SupplierGoods { get; set; }
        public DbSet<RequestGood> RequestGoods { get; set; }
        public DbSet<TypeOfService> TypeOfServices { get; set; }
        public DbSet<Unit> Units { get; set; }
        public DbSet<UnitHistory> UnitHistories { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Owner>()
                .HasOne(owner => owner.ApplicationUser)
                .WithOne()
                .HasForeignKey<Owner>(owner => owner.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Owner>()
                .HasIndex(owner => owner.ApplicationUserId)
                .IsUnique();

            builder.Entity<Supplier>().HasOne(x => x.ApplicationUser).WithOne()
                .HasForeignKey<Supplier>(x => x.ApplicationUserId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SupplierGood>().HasOne(g => g.Supplier).WithMany().HasForeignKey(g => g.SupplierId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SupplierGood>().HasOne(g => g.TypeOfService).WithMany().HasForeignKey(g => g.TypeOfServiceId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SupplierGood>().HasIndex(g => new { g.SupplierId, g.TypeOfServiceId, g.IsActive });
            builder.Entity<SupplierGood>().Property(g => g.EstimatedPrice).HasPrecision(18, 2);
            builder.Entity<RequestGood>().HasOne(g => g.Request).WithMany(r => r.RequiredGoods).HasForeignKey(g => g.RequestId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestGood>().HasOne(g => g.SupplierGood).WithMany().HasForeignKey(g => g.SupplierGoodId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestGood>().HasIndex(g => new { g.RequestId, g.SupplierGoodId }).IsUnique();
            builder.Entity<RequestGood>().Property(g => g.EstimatedPrice).HasPrecision(18, 2);
            builder.Entity<Supplier>().HasIndex(x => x.ApplicationUserId).IsUnique();
            builder.Entity<MaintenanceNotification>().HasOne(n => n.Request).WithMany().HasForeignKey(n => n.RequestId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<MaintenanceNotification>().HasIndex(n => new { n.RequestId, n.Recipient }).IsUnique();
            builder.Entity<MaintenanceNotification>().HasIndex(n => new { n.State, n.NextAttemptAt });
            builder.Entity<MaintenanceNotification>().Property(n => n.Recipient).HasMaxLength(320);
            builder.Entity<RequestEvent>().HasOne(e => e.Request).WithMany().HasForeignKey(e => e.RequestId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestEvent>().HasIndex(e => new { e.RequestId, e.OccurredAt });
            builder.Entity<Request>().HasOne(r => r.Contract).WithMany().HasForeignKey(r => r.ContractId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Request>().Property(r => r.Version).IsConcurrencyToken();
            builder.Entity<Request>().HasOne(r => r.Tenant).WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Request>().HasOne(r => r.AssignedSupplierContract).WithMany().HasForeignKey(r => r.AssignedSupplierContractId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Request>().HasOne<Users>().WithMany().HasForeignKey(r => r.VerifiedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestVerificationDecision>().HasOne(d => d.Request).WithMany().HasForeignKey(d => d.RequestId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestVerificationDecision>().HasOne(d => d.Submission).WithMany().HasForeignKey(d => d.SubmissionId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestVerificationDecision>().HasOne(d => d.Employee).WithMany().HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<RequestVerificationDecision>().HasIndex(d => d.SubmissionId).IsUnique();
            builder.Entity<SupplierJobEntry>().HasOne(x => x.Request).WithMany()
                .HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SupplierJobEntry>().Property(x => x.Cost).HasPrecision(18, 2);
            builder.Entity<Tenant>()
                .HasOne(tenant => tenant.ApplicationUser)
                .WithOne()
                .HasForeignKey<Tenant>(tenant => tenant.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Tenant>()
                .HasIndex(tenant => tenant.ApplicationUserId)
                .IsUnique();

            builder.Entity<TenantEmailLog>()
                .HasOne(log => log.Tenant)
                .WithMany()
                .HasForeignKey(log => log.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TenantEmailLog>()
                .HasOne(log => log.Contract)
                .WithMany()
                .HasForeignKey(log => log.ContractId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TenantEmailLog>()
                .HasIndex(log => new { log.ContractId, log.Type })
                .IsUnique()
                .HasFilter($"Type IN ('{TenantEmailService.ContractExpiry30DayType}', '{TenantEmailService.ContractExpiry15DayType}')");

            builder.Entity<Request>()
                .HasOne(request => request.Supplier)
                .WithMany()
                .HasForeignKey(request => request.SupplierId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);

            builder.Entity<ProjectOwner>()
                .HasKey(ownership => new { ownership.ProjectId, ownership.OwnerId });

            builder.Entity<ProjectOwner>()
                .Property(ownership => ownership.OwnershipPercentage)
                .HasPrecision(18, 2);

            builder.Entity<TaxPayment>()
                .Property(payment => payment.TaxAttachment)
                .IsRequired(false);

            builder.Entity<ProjectOwner>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_ProjectOwner_OwnershipPercentage",
                    "OwnershipPercentage > 0 AND OwnershipPercentage <= 100"));

            builder.Entity<ProjectOwner>()
                .HasOne(ownership => ownership.Project)
                .WithMany(project => project.ProjectOwners)
                .HasForeignKey(ownership => ownership.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            ConfigureFinancialIntegrity(builder);

            builder.Entity<ProjectOwner>()
                .HasOne(ownership => ownership.Owner)
                .WithMany(owner => owner.ProjectOwners)
                .HasForeignKey(ownership => ownership.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<SupplierContractService>().HasKey(link => new { link.SupplierContractId, link.TypeOfServiceId });
            builder.Entity<SupplierContractService>().HasOne(link => link.SupplierContract)
                .WithMany(contract => contract.Services).HasForeignKey(link => link.SupplierContractId);
            builder.Entity<SupplierContractService>().HasOne(link => link.TypeOfService)
                .WithMany().HasForeignKey(link => link.TypeOfServiceId).OnDelete(DeleteBehavior.Restrict);

            builder.Entity<SupplierContract>()
                .HasOne(contract => contract.TypeOfService)
                .WithMany()
                .HasForeignKey(contract => contract.TypeOfServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<SupplierContract>()
                .HasOne(contract => contract.Unit)
                .WithMany()
                .HasForeignKey(contract => contract.UnitId)
                .OnDelete(DeleteBehavior.Restrict);

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;
                if (clrType != null && typeof(BaseModel).IsAssignableFrom(clrType))
                {
                    foreach (var foreignKey in entityType.GetForeignKeys())
                    {
                        if (foreignKey.PrincipalEntityType.ClrType == typeof(Users))
                        {
                            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
                        }
                    }
                }
            }

            foreach (var foreignKey in builder.Model.GetEntityTypes()
                .Where(t => t.ClrType?.Namespace == "HossamFullAuth.Models.Entities")
                .SelectMany(t => t.GetForeignKeys()))
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties()
                    .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
                {
                    property.SetColumnType("decimal(18,2)");
                }
            }
        }

        private static void ConfigureFinancialIntegrity(ModelBuilder builder)
        {
            builder.Entity<Contract>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<Contract>()
                .Property(entity => entity.TerminationReason)
                .HasDefaultValue(string.Empty);
            builder.Entity<Contract>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_Contract_DateRange", "EndDate > StartDate"));

            builder.Entity<LegalCase>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<LegalCase>()
                .Property(entity => entity.CaseNumber)
                .HasDefaultValue(string.Empty);
            builder.Entity<LegalCase>()
                .Property(entity => entity.JudgmentSummary)
                .HasDefaultValue(string.Empty);
            builder.Entity<LegalCase>()
                .Property(entity => entity.Notes)
                .HasDefaultValue(string.Empty);
            builder.Entity<LegalCase>()
                .Property(entity => entity.CreatedByUserId)
                .HasDefaultValue(string.Empty);
            builder.Entity<LegalCase>()
                .HasOne(entity => entity.Contract)
                .WithMany(contract => contract.LegalCases)
                .HasForeignKey(entity => entity.ContractId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<LegalCase>()
                .HasIndex(entity => entity.ContractId);
            builder.Entity<LegalCase>()
                .HasIndex(entity => entity.Status);
            builder.Entity<LegalCase>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_LegalCase_Status", "Status IN (0, 1, 2, 3)");
                    table.HasCheckConstraint("CK_LegalCase_Amounts",
                        "FrozenTotalSnapshot >= 0 AND RecoveredAmount >= 0 AND BadDebtAmount >= 0");
                });

            builder.Entity<Payment>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<Payment>()
                .Property(entity => entity.VoidReason)
                .HasDefaultValue(string.Empty);
            builder.Entity<Payment>()
                .HasOne(entity => entity.LegalCase)
                .WithMany(legalCase => legalCase.Payments)
                .HasForeignKey(entity => entity.LegalCaseId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Payment>()
                .HasOne(entity => entity.ParentPayment)
                .WithMany()
                .HasForeignKey(entity => entity.ParentPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Payment>()
                .HasIndex(entity => entity.LegalCaseId);
            builder.Entity<Payment>()
                .HasIndex(entity => entity.ParentPaymentId);
            builder.Entity<Payment>()
                .HasIndex(entity => entity.CashId)
                .IsUnique();
            builder.Entity<Payment>()
                .HasIndex(entity => entity.TransferId)
                .IsUnique();
            builder.Entity<Payment>()
                .HasIndex(entity => entity.ChqeueId)
                .IsUnique();
            builder.Entity<Payment>()
                .HasOne(entity => entity.TargetAccount)
                .WithMany()
                .HasForeignKey(entity => entity.TargetAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Payment>()
                .HasIndex(entity => entity.TargetAccountId);
            builder.Entity<Payment>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Payment_Method",
                        "(TypeOfPayment = 0 AND TransferId IS NULL AND CashId IS NULL AND " +
                        "(State IN (1, 4, 5, 6) OR ChqeueId IS NOT NULL)) OR " +
                        "(TypeOfPayment = 1 AND ChqeueId IS NULL AND CashId IS NULL AND " +
                        "(State IN (1, 4, 5, 6) OR TransferId IS NOT NULL)) OR " +
                        "(TypeOfPayment = 2 AND ChqeueId IS NULL AND TransferId IS NULL AND " +
                        "(State IN (1, 4, 5, 6) OR CashId IS NOT NULL))");
                    table.HasCheckConstraint("CK_Payment_ObligationPeriod",
                        "ObligationPeriodStart IS NULL AND ObligationPeriodEnd IS NULL OR " +
                        "ObligationPeriodStart IS NOT NULL AND ObligationPeriodEnd IS NOT NULL " +
                        "AND ObligationPeriodEnd >= ObligationPeriodStart");
                    table.HasCheckConstraint("CK_Payment_Amount", "Amount >= 0");
                });

            builder.Entity<Deposit>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<Deposit>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Deposit_Method",
                        "(DepositType = 0 AND CashId IS NOT NULL AND ChequeId IS NULL AND ChequeWithOutDateId IS NULL) OR " +
                        "(DepositType = 1 AND CashId IS NULL AND ChequeId IS NOT NULL AND ChequeWithOutDateId IS NULL) OR " +
                        "(DepositType = 2 AND CashId IS NULL AND ChequeId IS NULL AND ChequeWithOutDateId IS NOT NULL)");
                    table.HasCheckConstraint("CK_Deposit_Reforms", "Reforms >= 0");
                });

            builder.Entity<Expenses>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<Expenses>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Expenses_Source",
                        "(RequestId IS NOT NULL AND SupplierContractId IS NULL) OR " +
                        "(RequestId IS NULL AND SupplierContractId IS NOT NULL)");
                    table.HasCheckConstraint("CK_Expenses_Amount", "Amount >= 0");
                });

            builder.Entity<BankAccounts>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<BankAccounts>()
                .Property(entity => entity.AccountType)
                .HasDefaultValue(PropertyAccountType.Bank);
            builder.Entity<BankAccounts>()
                .Property(entity => entity.BankName)
                .HasDefaultValue(string.Empty);
            builder.Entity<BankAccounts>()
                .Property(entity => entity.AccountNumberOrIban)
                .HasDefaultValue(string.Empty);
            builder.Entity<BankAccounts>()
                .Property(entity => entity.Branch)
                .HasDefaultValue(string.Empty);
            builder.Entity<BankAccounts>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_BankAccount_AccountType", "AccountType IN (0, 1)");
                });
            builder.Entity<BankAccountLedgerBaseline>()
                .HasIndex(entity => entity.BankAccountId)
                .IsUnique();
            builder.Entity<BankAccountLedgerBaseline>()
                .HasOne(entity => entity.BankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<BankAccountLedgerBaseline>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_BankAccountLedgerBaseline_Balance", "OpeningBalance >= 0"));

            var ledger = builder.Entity<BankAccountTransaction>();
            ledger.HasOne(entity => entity.BankAccount).WithMany()
                .HasForeignKey(entity => entity.BankAccountId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Payment).WithMany()
                .HasForeignKey(entity => entity.PaymentId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Cash).WithMany()
                .HasForeignKey(entity => entity.CashId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Transfer).WithMany()
                .HasForeignKey(entity => entity.TransferId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Cheque).WithMany()
                .HasForeignKey(entity => entity.ChequeId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.ChequeSettlementJournal).WithMany()
                .HasForeignKey(entity => entity.ChequeSettlementJournalId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.ChequeSettlement).WithMany()
                .HasForeignKey(entity => entity.ChequeSettlementId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.FinancialReconciliationExecution).WithMany()
                .HasForeignKey(entity => entity.FinancialReconciliationExecutionId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Expense).WithMany()
                .HasForeignKey(entity => entity.ExpenseId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Salary).WithMany()
                .HasForeignKey(entity => entity.SalaryId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.Installment).WithMany()
                .HasForeignKey(entity => entity.InstallmentId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.PaymentTransaction).WithMany()
                .HasForeignKey(entity => entity.PaymentTransactionId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasOne(entity => entity.AccountTransfer).WithMany()
                .HasForeignKey(entity => entity.AccountTransferId).OnDelete(DeleteBehavior.Restrict);
            ledger.HasIndex(entity => new { entity.BankAccountId, entity.Id });
            ledger.HasIndex(entity => entity.TransactionDate);
            ledger.HasIndex(entity => entity.CashId).IsUnique().HasFilter("CashId IS NOT NULL");
            ledger.HasIndex(entity => entity.TransferId).IsUnique().HasFilter("TransferId IS NOT NULL");
            ledger.HasIndex(entity => entity.ChequeSettlementJournalId).IsUnique()
                .HasFilter("ChequeSettlementJournalId IS NOT NULL");
            ledger.HasIndex(entity => entity.ChequeSettlementId).IsUnique()
                .HasFilter("ChequeSettlementId IS NOT NULL");
            ledger.HasIndex(entity => entity.PaymentTransactionId).IsUnique()
                .HasFilter("PaymentTransactionId IS NOT NULL");
            ledger.HasIndex(entity => new { entity.AccountTransferId, entity.TransactionType }).IsUnique()
                .HasFilter("AccountTransferId IS NOT NULL");
            ledger.HasIndex(entity => entity.FinancialReconciliationExecutionId).IsUnique()
                .HasFilter("FinancialReconciliationExecutionId IS NOT NULL");
            ledger.HasIndex(entity => new { entity.ExpenseId, entity.TransactionType }).IsUnique()
                .HasFilter("ExpenseId IS NOT NULL");
            ledger.HasIndex(entity => new { entity.SalaryId, entity.TransactionType }).IsUnique()
                .HasFilter("SalaryId IS NOT NULL");
            ledger.HasIndex(entity => new { entity.InstallmentId, entity.TransactionType }).IsUnique()
                .HasFilter("InstallmentId IS NOT NULL");
            ledger.HasIndex(entity => new { entity.BankAccountId, entity.TransactionType }).IsUnique()
                .HasFilter("TransactionType = 1");
            ledger.ToTable(table =>
            {
                table.HasCheckConstraint("CK_BankAccountTransaction_Amount", "Amount > 0");
                table.HasCheckConstraint("CK_BankAccountTransaction_Direction", "Direction IN (1, 2)");
                table.HasCheckConstraint("CK_BankAccountTransaction_Type",
                    "TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 20, 21, 30, 40, 41, 42, 50, 51, 52, 53)");
                table.HasCheckConstraint("CK_BankAccountTransaction_Arithmetic",
                    "(Direction = 1 AND BalanceAfter = BalanceBefore + Amount) OR " +
                    "(Direction = 2 AND BalanceAfter = BalanceBefore - Amount)");
                table.HasCheckConstraint("CK_BankAccountTransaction_Source",
                    "(TransactionType = 1 AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 10 AND PaymentId IS NOT NULL AND CashId IS NOT NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 11 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NOT NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 12 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 13 AND PaymentId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NOT NULL AND ChequeSettlementJournalId IS NOT NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NOT NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType IN (14, 15, 16) AND ChequeSettlementId IS NOT NULL AND ChequeId IS NOT NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 17 AND PaymentTransactionId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType IN (20, 21) AND ExpenseId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType = 30 AND SalaryId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType IN (40, 41, 42) AND InstallmentId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND PaymentTransactionId IS NULL AND AccountTransferId IS NULL) OR " +
                    "(TransactionType IN (50, 51, 52, 53) AND AccountTransferId IS NOT NULL AND PaymentId IS NULL AND CashId IS NULL AND TransferId IS NULL AND ChequeId IS NULL AND ChequeSettlementJournalId IS NULL AND ChequeSettlementId IS NULL AND FinancialReconciliationExecutionId IS NULL AND ExpenseId IS NULL AND SalaryId IS NULL AND InstallmentId IS NULL AND PaymentTransactionId IS NULL)");
                table.HasCheckConstraint("CK_BankAccountTransaction_DirectionByType",
                    "(TransactionType IN (1, 10, 11, 12, 13, 14, 15, 16, 17, 21, 42, 51, 52) AND Direction = 1) OR " +
                    "(TransactionType IN (20, 30, 40, 41, 50, 53) AND Direction = 2)");
                table.HasCheckConstraint("CK_BankAccountTransaction_NotDeleted", "IsDeleted = 0");
            });
            builder.Entity<Cheque>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<Cheque>()
                .HasOne(entity => entity.BankAccounts)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountsId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeBankBatch>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<ChequeBankBatch>()
                .HasIndex(entity => entity.BatchNumber)
                .IsUnique();
            builder.Entity<ChequeBankBatch>()
                .HasOne(entity => entity.BankAccounts)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountsId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlementJournal>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<ChequeSettlementJournal>()
                .HasIndex(entity => entity.ChequeId)
                .IsUnique();
            builder.Entity<ChequeSettlementJournal>()
                .HasOne(entity => entity.Cheque)
                .WithMany()
                .HasForeignKey(entity => entity.ChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlementJournal>()
                .HasOne(entity => entity.Payment)
                .WithMany()
                .HasForeignKey(entity => entity.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlementJournal>()
                .HasOne(entity => entity.BankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlementJournal>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_ChequeSettlementJournal_Amount", "Amount > 0");
                    table.HasCheckConstraint(
                        "CK_ChequeSettlementJournal_Type", "SettlementType = 0");
                });
            builder.Entity<FinancialReconciliationCase>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<FinancialReconciliationCase>()
                .HasOne(entity => entity.Payment)
                .WithMany()
                .HasForeignKey(entity => entity.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationCase>()
                .HasOne(entity => entity.Cheque)
                .WithMany()
                .HasForeignKey(entity => entity.ChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationCase>()
                .HasOne(entity => entity.ProposedBankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.ProposedBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationCase>()
                .HasIndex(entity => entity.PaymentId)
                .IsUnique()
                .HasFilter("Status IN (0, 1, 2) AND IsDeleted = 0");
            builder.Entity<FinancialReconciliationCase>()
                .HasIndex(entity => new { entity.Status, entity.CreateDate });
            builder.Entity<FinancialReconciliationCase>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_FinancialReconciliationCase_Status", "Status BETWEEN 0 AND 5");
                    table.HasCheckConstraint("CK_FinancialReconciliationCase_Decision", "ProposedDecision BETWEEN 0 AND 7");
                    table.HasCheckConstraint("CK_FinancialReconciliationCase_IssueType", "IssueType BETWEEN 0 AND 11");
                    table.HasCheckConstraint("CK_FinancialReconciliationCase_PostingKnowledge", "PostingKnowledge BETWEEN 0 AND 3");
                    table.HasCheckConstraint("CK_FinancialReconciliationCase_SnapshotStatus", "SnapshotEvaluatorStatus = 4");
                    table.HasCheckConstraint(
                        "CK_FinancialReconciliationCase_ReviewLifecycle",
                        "(Status = 0 AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR " +
                        "(Status = 1 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR " +
                        "(Status = 2 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL) OR " +
                        "(Status = 3 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND RejectedDate IS NOT NULL AND RejectedByUser IS NOT NULL AND RejectionReason <> '' AND ApprovedDate IS NULL AND CancelledDate IS NULL) OR " +
                        "(Status = 4 AND CancelledDate IS NOT NULL AND CancelledByUser IS NOT NULL AND SubmittedDate IS NULL AND ApprovedDate IS NULL AND RejectedDate IS NULL) OR " +
                        "(Status = 5 AND SubmittedDate IS NOT NULL AND SubmittedByUser IS NOT NULL AND ApprovedDate IS NOT NULL AND ApprovedByUser IS NOT NULL AND RejectedDate IS NULL AND CancelledDate IS NULL)");
                });
            builder.Entity<FinancialReconciliationEvidence>()
                .HasOne(entity => entity.ReconciliationCase)
                .WithMany(entity => entity.Evidence)
                .HasForeignKey(entity => entity.ReconciliationCaseId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationEvidence>()
                .HasIndex(entity => new { entity.ReconciliationCaseId, entity.CreateDate });
            builder.Entity<FinancialReconciliationEvidence>()
                .ToTable(table => table.HasCheckConstraint(
                    "CK_FinancialReconciliationEvidence_Type", "EvidenceType BETWEEN 0 AND 6"));
            builder.Entity<FinancialReconciliationExecution>()
                .HasOne(entity => entity.ReconciliationCase)
                .WithOne(entity => entity.Execution)
                .HasForeignKey<FinancialReconciliationExecution>(entity => entity.FinancialReconciliationCaseId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationExecution>()
                .HasIndex(entity => entity.FinancialReconciliationCaseId)
                .IsUnique();
            builder.Entity<FinancialReconciliationExecution>()
                .HasOne(entity => entity.Payment)
                .WithMany()
                .HasForeignKey(entity => entity.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationExecution>()
                .HasOne(entity => entity.Cheque)
                .WithMany()
                .HasForeignKey(entity => entity.ChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationExecution>()
                .HasOne(entity => entity.BankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationExecution>()
                .HasOne(entity => entity.SettlementJournal)
                .WithMany()
                .HasForeignKey(entity => entity.SettlementJournalId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<FinancialReconciliationExecution>()
                .HasIndex(entity => entity.SettlementJournalId)
                .IsUnique()
                .HasFilter("SettlementJournalId IS NOT NULL");
            builder.Entity<FinancialReconciliationExecution>()
                .HasIndex(entity => new { entity.PaymentId, entity.ExecutedDate });
            builder.Entity<FinancialReconciliationExecution>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_FinancialReconciliationExecution_Outcome", "FinancialOutcome BETWEEN 0 AND 3");
                    table.HasCheckConstraint(
                        "CK_FinancialReconciliationExecution_DecisionOutcome",
                        "(Decision = 1 AND FinancialOutcome = 0) OR " +
                        "(Decision = 2 AND FinancialOutcome = 1) OR " +
                        "(Decision = 3 AND FinancialOutcome = 2) OR " +
                        "(Decision = 4 AND FinancialOutcome = 3)");
                    table.HasCheckConstraint(
                        "CK_FinancialReconciliationExecution_Amount", "Amount >= 0");
                    table.HasCheckConstraint(
                        "CK_FinancialReconciliationExecution_EvidenceShape",
                        "(FinancialOutcome = 0 AND ConfirmedSettlementDate IS NOT NULL AND BankAccountId IS NOT NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL) OR " +
                        "(FinancialOutcome = 1 AND ConfirmedSettlementDate IS NOT NULL AND BankAccountId IS NOT NULL AND SettlementJournalId IS NOT NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NOT NULL AND BankBalanceAfter IS NOT NULL) OR " +
                        "(FinancialOutcome = 2 AND ConfirmedSettlementDate IS NULL AND BankAccountId IS NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NOT NULL AND ConfirmedReturnReason <> '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL) OR " +
                        "(FinancialOutcome = 3 AND ConfirmedSettlementDate IS NULL AND BankAccountId IS NULL AND SettlementJournalId IS NULL AND ConfirmedReturnDate IS NULL AND ConfirmedReturnReason = '' AND BankBalanceBefore IS NULL AND BankBalanceAfter IS NULL)");
                });
            builder.Entity<Cheque>()
                .HasOne(entity => entity.BankBatch)
                .WithMany(batch => batch.Cheques)
                .HasForeignKey(entity => entity.ChequeBankBatchId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Cheque>()
                .HasOne(entity => entity.OriginalCheque)
                .WithMany(entity => entity.ReplacementCheques)
                .HasForeignKey(entity => entity.OriginalChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Cheque>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_Cheque_Workflow",
                        "(Status = 0 AND ReturnedDate IS NULL) OR " +
                        "(Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND (ReturnedDate IS NULL OR (DepositAttemptCount >= 2 AND ReturnReason <> ''))) OR " +
                        "(Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR " +
                        "(Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR " +
                        "(Status = 4 AND DateInsideAccount IS NOT NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR " +
                        "(Status = 5 AND ReturnedDate IS NOT NULL AND ReturnReason <> '') OR " +
                        "(Status = 6)");
                    table.HasCheckConstraint("CK_Cheque_BounceFee", "BounceFee >= 0");
                    table.HasCheckConstraint("CK_Cheque_DepositAttemptCount", "DepositAttemptCount >= 0");
                });
            builder.Entity<Cheque>()
                .HasIndex(entity => entity.OriginalChequeId);

            builder.Entity<ChequeSettlement>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<ChequeSettlement>()
                .HasOne(entity => entity.Cheque)
                .WithMany(entity => entity.Settlements)
                .HasForeignKey(entity => entity.ChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlement>()
                .HasOne(entity => entity.Payment)
                .WithMany()
                .HasForeignKey(entity => entity.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlement>()
                .HasOne(entity => entity.TargetBankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.TargetBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlement>()
                .HasOne(entity => entity.ReplacementCheque)
                .WithMany()
                .HasForeignKey(entity => entity.ReplacementChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ChequeSettlement>()
                .HasIndex(entity => entity.ReplacementChequeId)
                .IsUnique()
                .HasFilter("ReplacementChequeId IS NOT NULL");
            builder.Entity<ChequeSettlement>()
                .HasIndex(entity => new { entity.ChequeId, entity.PaymentDate });
            builder.Entity<ChequeSettlement>()
                .HasIndex(entity => entity.PaymentId);
            builder.Entity<ChequeSettlement>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_ChequeSettlement_Amount", "Amount > 0");
                    table.HasCheckConstraint("CK_ChequeSettlement_Method", "Method IN (1, 2, 3, 4)");
                    table.HasCheckConstraint("CK_ChequeSettlement_Status", "Status IN (0, 1, 2)");
                });

            builder.Entity<PropertyBankAccount>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<PropertyBankAccount>()
                .Property(entity => entity.RoutingRole)
                .HasDefaultValue(RoutingRole.PrimaryBank);
            builder.Entity<PropertyBankAccount>()
                .HasOne(entity => entity.Project)
                .WithMany(project => project.PropertyBankAccounts)
                .HasForeignKey(entity => entity.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PropertyBankAccount>()
                .HasOne(entity => entity.BankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.BankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PropertyBankAccount>()
                .HasIndex(entity => new { entity.ProjectId, entity.IsActive });
            builder.Entity<PropertyBankAccount>()
                .HasIndex(entity => new { entity.ProjectId, entity.AccountType, entity.IsActive });
            builder.Entity<PropertyBankAccount>()
                .HasIndex(entity => new { entity.ProjectId, entity.RoutingRole })
                .IsUnique()
                .HasFilter("IsDeleted = 0 AND IsActive = 1 AND RoutingRole = 1");
            builder.Entity<PropertyBankAccount>()
                .HasIndex(entity => entity.BankAccountId)
                .IsUnique()
                .HasFilter("IsDeleted = 0 AND IsActive = 1 AND RoutingRole = 1");
            builder.Entity<PropertyBankAccount>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_PropertyBankAccount_AccountType", "AccountType IN (0, 1)");
                    table.HasCheckConstraint("CK_PropertyBankAccount_RoutingRole", "RoutingRole IN (0, 1, 2)");
                    table.HasCheckConstraint("CK_PropertyBankAccount_RoleMatchesType",
                        "(RoutingRole = 1 AND AccountType = 1) OR (RoutingRole IN (0, 2) AND AccountType = 0)");
                });

            builder.Entity<AccountTransfer>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<AccountTransfer>()
                .HasOne(entity => entity.Project)
                .WithMany()
                .HasForeignKey(entity => entity.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<AccountTransfer>()
                .HasOne(entity => entity.FromAccount)
                .WithMany()
                .HasForeignKey(entity => entity.FromAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<AccountTransfer>()
                .HasOne(entity => entity.ToAccount)
                .WithMany()
                .HasForeignKey(entity => entity.ToAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<AccountTransfer>()
                .HasIndex(entity => entity.ProjectId);
            builder.Entity<AccountTransfer>()
                .HasIndex(entity => entity.FromAccountId);
            builder.Entity<AccountTransfer>()
                .HasIndex(entity => entity.ToAccountId);
            builder.Entity<AccountTransfer>()
                .HasIndex(entity => new { entity.TransferDate, entity.Status });
            builder.Entity<AccountTransfer>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_AccountTransfer_Amount", "Amount > 0");
                    table.HasCheckConstraint("CK_AccountTransfer_DifferentAccounts", "FromAccountId <> ToAccountId");
                    table.HasCheckConstraint("CK_AccountTransfer_Status", "Status IN (0, 1)");
                    table.HasCheckConstraint("CK_AccountTransfer_Reversal",
                        "(Status = 0 AND ReversedAt IS NULL) OR (Status = 1 AND ReversedAt IS NOT NULL AND ReversalReason <> '')");
                });

            builder.Entity<ScheduledInstallment>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<ScheduledInstallment>()
                .Property(entity => entity.VoidReason)
                .HasDefaultValue(string.Empty);
            builder.Entity<ScheduledInstallment>()
                .HasOne(entity => entity.Contract)
                .WithMany()
                .HasForeignKey(entity => entity.ContractId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ScheduledInstallment>()
                .HasOne(entity => entity.LegacyPayment)
                .WithMany()
                .HasForeignKey(entity => entity.LegacyPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ScheduledInstallment>()
                .HasOne(entity => entity.LegalCase)
                .WithMany(legalCase => legalCase.ScheduledInstallments)
                .HasForeignKey(entity => entity.LegalCaseId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ScheduledInstallment>()
                .HasIndex(entity => entity.LegalCaseId);
            builder.Entity<ScheduledInstallment>()
                .HasIndex(entity => new { entity.ContractId, entity.InstallmentNumber });
            builder.Entity<ScheduledInstallment>()
                .HasIndex(entity => entity.LegacyPaymentId)
                .IsUnique()
                .HasFilter("LegacyPaymentId IS NOT NULL");
            builder.Entity<ScheduledInstallment>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_ScheduledInstallment_Amount", "Amount >= 0");
                    table.HasCheckConstraint("CK_ScheduledInstallment_PaidAmount", "PaidAmount >= 0");
                    table.HasCheckConstraint("CK_ScheduledInstallment_Status", "Status IN (0, 1, 2, 3, 4, 5)");
                });

            builder.Entity<PaymentTransaction>()
                .Property(entity => entity.Version)
                .IsConcurrencyToken();
            builder.Entity<PaymentTransaction>()
                .HasOne(entity => entity.ScheduledInstallment)
                .WithMany(installment => installment.Transactions)
                .HasForeignKey(entity => entity.ScheduledInstallmentId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PaymentTransaction>()
                .HasOne(entity => entity.PropertyBankAccount)
                .WithMany()
                .HasForeignKey(entity => entity.PropertyBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PaymentTransaction>()
                .HasOne(entity => entity.Cheque)
                .WithMany()
                .HasForeignKey(entity => entity.ChequeId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PaymentTransaction>()
                .HasOne(entity => entity.ReplacedByTransaction)
                .WithMany()
                .HasForeignKey(entity => entity.ReplacedByTransactionId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<PaymentTransaction>()
                .HasIndex(entity => entity.ScheduledInstallmentId);
            builder.Entity<PaymentTransaction>()
                .HasIndex(entity => entity.PropertyBankAccountId);
            builder.Entity<PaymentTransaction>()
                .HasIndex(entity => entity.ChequeId);
            builder.Entity<PaymentTransaction>()
                .ToTable(table =>
                {
                    table.HasCheckConstraint("CK_PaymentTransaction_Amount", "Amount > 0");
                    table.HasCheckConstraint("CK_PaymentTransaction_Method", "Method IN (0, 1, 2)");
                    table.HasCheckConstraint("CK_PaymentTransaction_Status", "Status IN (0, 1, 2, 3, 4)");
                });

            builder.Entity<Contract>().HasIndex(entity => new { entity.UnitId, entity.StartDate, entity.EndDate });
            builder.Entity<Payment>().HasIndex(entity => entity.ContractId);
            builder.Entity<Expenses>().HasIndex(entity => new { entity.RequestId, entity.Date });
            builder.Entity<Expenses>().HasIndex(entity => new { entity.SupplierContractId, entity.Date });
            builder.Entity<Cheque>().HasIndex(entity => new { entity.Status, entity.ReceivedDate });
            builder.Entity<Cheque>().HasIndex(entity => entity.ChequeBankBatchId);
            builder.Entity<ProjectOwner>().HasIndex(entity => entity.OwnerId);
        }
    }
}
