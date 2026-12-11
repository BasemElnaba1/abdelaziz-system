using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Contract;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Contract;

public sealed class ContractLifecycleService(
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IContractLifecycleService
{
    private DateTime Today => timeProvider.GetLocalNow().Date;
    private DateTime Now => timeProvider.GetLocalNow().LocalDateTime;
    private string AuditUserId => string.IsNullOrWhiteSpace(currentUser.UserId) ? "system" : currentUser.UserId!;

    public async Task<EscalateToLegalPreviewViewModel?> GetEscalateToLegalPreviewAsync(
        int contractId,
        CancellationToken cancellationToken = default)
    {
        var db = unitOfWork.Context;
        var contract = await db.Set<Models.Entities.Contract>()
            .AsNoTracking()
            .Include(c => c.Tenant)
            .Include(c => c.Unit).ThenInclude(u => u.Project)
            .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Chqeue)
            .FirstOrDefaultAsync(c => !c.IsDeleted && c.Id == contractId, cancellationToken);

        if (contract == null)
            return null;

        var multiUnits = await db.Set<Models.Entities.MultiUnit>()
            .AsNoTracking()
            .Include(m => m.Unit)
            .Where(m => !m.IsDeleted && m.ContractId == contractId && m.Unit != null && !m.Unit.IsDeleted)
            .Select(m => m.Unit.Name)
            .ToListAsync(cancellationToken);

        var unitNames = new[] { contract.Unit?.Name ?? string.Empty }
            .Concat(multiUnits)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct();
        var unitSummary = $"{contract.Unit?.Project?.Name ?? "Property"} / Unit {string.Join(", ", unitNames)}";

        var unpaidPayments = contract.Payments
            .Where(p => !p.IsDeleted && p.State is State.PendingPayment or State.BouncePayment)
            .OrderBy(p => p.Date)
            .ThenBy(p => p.Id)
            .ToList();

        var paymentIds = unpaidPayments.Select(p => p.Id).ToArray();
        var installmentsByPaymentId = paymentIds.Length == 0
            ? new Dictionary<int, ScheduledInstallment>()
            : await db.Set<ScheduledInstallment>()
                .AsNoTracking()
                .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && paymentIds.Contains(i.LegacyPaymentId.Value))
                .ToDictionaryAsync(i => i.LegacyPaymentId!.Value, cancellationToken);

        var chequeIds = unpaidPayments.Where(p => p.ChqeueId.HasValue).Select(p => p.ChqeueId!.Value).Distinct().ToArray();
        var clearedByChequeId = chequeIds.Length == 0
            ? new Dictionary<int, decimal>()
            : await db.Set<ChequeSettlement>()
                .AsNoTracking()
                .Where(s => !s.IsDeleted
                            && chequeIds.Contains(s.ChequeId)
                            && s.Status == ChequeSettlementStatus.Cleared
                            && s.Method != ChequeSettlementMethod.Redeposit)
                .GroupBy(s => s.ChequeId)
                .Select(g => new { ChequeId = g.Key, Paid = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.ChequeId, x => x.Paid, cancellationToken);

        var items = new List<EscalateToLegalPreviewItemViewModel>();
        var partiallyPaidCount = 0;
        var chequesToHold = 0;
        var heldChequeIds = new HashSet<int>();

        foreach (var p in unpaidPayments)
        {
            installmentsByPaymentId.TryGetValue(p.Id, out var inst);
            var instPaid = inst?.PaidAmount ?? 0m;
            var chqPaid = p.ChqeueId.HasValue && clearedByChequeId.TryGetValue(p.ChqeueId.Value, out var cp) ? cp : 0m;
            var paid = Math.Min(p.Amount, Math.Max(instPaid, chqPaid));
            var toFreeze = Math.Max(0m, p.Amount - paid);
            if (toFreeze <= 0m) continue;
            if (paid > 0m) partiallyPaidCount++;

            if (p.Chqeue != null && !p.Chqeue.IsDeleted
                && p.Chqeue.Status is ChequeStatus.Received or ChequeStatus.SentToBank or ChequeStatus.Returned
                && heldChequeIds.Add(p.Chqeue.Id))
            {
                chequesToHold++;
            }

            items.Add(new EscalateToLegalPreviewItemViewModel(
                p.Id,
                p.Date,
                p.Amount,
                paid,
                toFreeze,
                p.TypeOfPayment,
                p.Chqeue?.ChequeNo ?? (string.IsNullOrWhiteSpace(p.ScheduledChequeNumber) ? null : p.ScheduledChequeNumber),
                p.Chqeue?.Status));
        }

        // Also count uncollected ScheduledInstallment PaymentTransaction cheques not already counted
        var extraTxCheques = await db.Set<PaymentTransaction>()
            .AsNoTracking()
            .Where(t => !t.IsDeleted
                        && !t.ScheduledInstallment.IsDeleted
                        && t.ScheduledInstallment.ContractId == contractId
                        && t.ChequeId.HasValue
                        && t.Cheque != null
                        && !t.Cheque.IsDeleted
                        && (t.Cheque.Status == ChequeStatus.Received
                            || t.Cheque.Status == ChequeStatus.SentToBank
                            || t.Cheque.Status == ChequeStatus.Returned))
            .Select(t => t.ChequeId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var chqId in extraTxCheques)
        {
            if (heldChequeIds.Add(chqId)) chequesToHold++;
        }

        var reference = !string.IsNullOrWhiteSpace(contract.InvoiceNo)
            ? contract.InvoiceNo.Trim()
            : !string.IsNullOrWhiteSpace(contract.TawtheeqNo)
                ? contract.TawtheeqNo.Trim()
                : $"Contract #{contract.Id}";

        return new EscalateToLegalPreviewViewModel(
            contract.Id,
            reference,
            $"{contract.Tenant?.FirstName} {contract.Tenant?.LastName}".Trim(),
            unitSummary,
            items.Count,
            partiallyPaidCount,
            items.Sum(i => i.AmountToFreeze),
            chequesToHold,
            items);
    }

    public async Task<ContractLifecycleResult> EscalateToLegalAsync(
        EscalateToLegalInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.ContractId <= 0)
            return ContractLifecycleResult.Failure("Invalid contract.");

        var openedDate = input.OpenedDate == default ? Today : input.OpenedDate.Date;
        var caseNumber = input.CaseNumber?.Trim() ?? string.Empty;
        var notes = input.Notes?.Trim() ?? string.Empty;
        var userId = AuditUserId;
        var now = Now;

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var db = unitOfWork.Context;
            var contract = await db.Set<Models.Entities.Contract>()
                .Include(c => c.Unit)
                .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Chqeue)
                .FirstOrDefaultAsync(c => !c.IsDeleted && c.Id == input.ContractId, cancellationToken);

            if (contract == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Contract not found.");
            }

            if (contract.ContractState != ContractState.New)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure(
                    $"Only an Active contract can be escalated to Legal Action (current status: {contract.ContractState}).");
            }

            var hasOpenCase = await db.Set<LegalCase>()
                .AnyAsync(lc => !lc.IsDeleted && lc.ContractId == contract.Id && lc.Status == LegalCaseStatus.Open,
                    cancellationToken);
            if (hasOpenCase)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("This contract already has an open Legal Case.");
            }

            var releaseUnit = !input.UnitStillOccupied;
            var legalCase = new LegalCase
            {
                ContractId = contract.Id,
                CaseNumber = caseNumber,
                OpenedDate = openedDate,
                Status = LegalCaseStatus.Open,
                FrozenTotalSnapshot = 0m,
                RecoveredAmount = 0m,
                BadDebtAmount = 0m,
                JudgmentSummary = string.Empty,
                Notes = notes,
                UnitReleasedAtEscalation = releaseUnit,
                CreatedByUserId = userId,
                CreatedByUser = userId,
                UpdatedByUser = userId,
                UpdatedDate = now
            };
            db.Set<LegalCase>().Add(legalCase);
            await db.SaveChangesAsync(cancellationToken);

            contract.ContractState = ContractState.LegalAction;
            contract.UpdatedDate = now;
            contract.UpdatedByUser = userId;

            var unpaidPayments = contract.Payments
                .Where(p => !p.IsDeleted && p.State is State.PendingPayment or State.BouncePayment)
                .OrderBy(p => p.Date)
                .ThenBy(p => p.Id)
                .ToList();

            var paymentIds = unpaidPayments.Select(p => p.Id).ToArray();
            var installmentsByPaymentId = paymentIds.Length == 0
                ? new Dictionary<int, ScheduledInstallment>()
                : await db.Set<ScheduledInstallment>()
                    .Include(i => i.Transactions.Where(t => !t.IsDeleted))
                        .ThenInclude(t => t.PropertyBankAccount)
                    .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && paymentIds.Contains(i.LegacyPaymentId.Value))
                    .ToDictionaryAsync(i => i.LegacyPaymentId!.Value, cancellationToken);

            var chequeIds = unpaidPayments.Where(p => p.ChqeueId.HasValue).Select(p => p.ChqeueId!.Value).Distinct().ToArray();
            var settlementsByChequeId = chequeIds.Length == 0
                ? new Dictionary<int, List<ChequeSettlement>>()
                : (await db.Set<ChequeSettlement>()
                        .Where(s => !s.IsDeleted
                                    && chequeIds.Contains(s.ChequeId)
                                    && s.Status == ChequeSettlementStatus.Cleared
                                    && s.Method != ChequeSettlementMethod.Redeposit)
                        .ToListAsync(cancellationToken))
                    .GroupBy(s => s.ChequeId)
                    .ToDictionary(g => g.Key, g => g.ToList());

            decimal frozenTotal = 0m;
            var maxInstNumber = await db.Set<ScheduledInstallment>()
                .Where(i => !i.IsDeleted && i.ContractId == contract.Id)
                .Select(i => (int?)i.InstallmentNumber)
                .MaxAsync(cancellationToken) ?? 0;

            foreach (var payment in unpaidPayments)
            {
                installmentsByPaymentId.TryGetValue(payment.Id, out var linkedInstallment);
                var instPaid = linkedInstallment?.PaidAmount ?? 0m;
                var chequeSettlements = payment.ChqeueId.HasValue && settlementsByChequeId.TryGetValue(payment.ChqeueId.Value, out var cs)
                    ? cs
                    : [];
                var chqPaid = chequeSettlements.Sum(s => s.Amount);
                var paidPortion = Math.Min(payment.Amount, Math.Max(instPaid, chqPaid));

                if (paidPortion > 0m && paidPortion < payment.Amount)
                {
                    var remaining = payment.Amount - paidPortion;

                    // Preserve any uncollected cheque as HeldForLegal before detaching from the paid parent row.
                    if (payment.Chqeue != null && !payment.Chqeue.IsDeleted
                        && payment.Chqeue.Status is ChequeStatus.Received or ChequeStatus.SentToBank or ChequeStatus.Returned)
                    {
                        payment.Chqeue.Status = ChequeStatus.HeldForLegal;
                        payment.Chqeue.UpdatedDate = now;
                        payment.Chqeue.UpdatedByUser = userId;
                    }

                    // Determine collection evidence metadata from either PaymentTransaction or ChequeSettlement.
                    TypeOfPayment paidMethod;
                    DateTime paidDate;
                    int? paidAccountId;
                    string paidRef;

                    var latestTx = linkedInstallment?.Transactions
                        .Where(t => !t.IsDeleted && t.Status == PaymentTransactionStatus.Cleared)
                        .OrderByDescending(t => t.TransactionDate)
                        .ThenByDescending(t => t.Id)
                        .FirstOrDefault();

                    if (latestTx != null && instPaid >= chqPaid)
                    {
                        paidMethod = latestTx.Method == TypeOfPayment.BankTransfer ? TypeOfPayment.BankTransfer : TypeOfPayment.Cash;
                        paidDate = latestTx.TransactionDate.Date;
                        paidAccountId = latestTx.PropertyBankAccount?.BankAccountId;
                        paidRef = latestTx.ReferenceNumber;
                    }
                    else
                    {
                        var latestCs = chequeSettlements
                            .OrderByDescending(s => s.ClearedDate ?? s.PaymentDate)
                            .ThenByDescending(s => s.Id)
                            .FirstOrDefault();
                        paidMethod = latestCs?.Method == ChequeSettlementMethod.BankTransfer ? TypeOfPayment.BankTransfer : TypeOfPayment.Cash;
                        paidDate = (latestCs?.ClearedDate ?? latestCs?.PaymentDate ?? openedDate).Date;
                        paidAccountId = latestCs?.TargetBankAccountId;
                        paidRef = latestCs?.TransferReference ?? string.Empty;
                    }

                    // Create mirror Cash/Transfer FIRST before switching payment.State to ClearPayment
                    // so intermediate SaveChangesAsync never violates CK_Payment_Method.
                    if (paidMethod == TypeOfPayment.Cash)
                    {
                        var mirrorCash = new Cash
                        {
                            Amount = paidPortion,
                            ReceivedDate = paidDate,
                            DateInsideAccount = null,
                            BankStateAtt = string.Empty,
                            DepositRecAtt = string.Empty,
                            RequiresBankAccountTransaction = false,
                            CreatedByUser = userId,
                            UpdatedByUser = userId,
                            UpdatedDate = now
                        };
                        db.Set<Cash>().Add(mirrorCash);
                        await db.SaveChangesAsync(cancellationToken);
                        payment.TypeOfPayment = TypeOfPayment.Cash;
                        payment.CashId = mirrorCash.Id;
                        payment.Cash = mirrorCash;
                        payment.TransferId = null;
                        payment.ChqeueId = null;
                        payment.Chqeue = null!;
                    }
                    else
                    {
                        var mirrorTransfer = new Transfer
                        {
                            Amount = paidPortion,
                            DateOfCollect = paidDate,
                            ReferenceNumber = paidRef,
                            BankStateAtt = string.Empty,
                            TransferApprovalAtt = string.Empty,
                            RequiresBankAccountTransaction = false,
                            CreatedByUser = userId,
                            UpdatedByUser = userId,
                            UpdatedDate = now
                        };
                        db.Set<Transfer>().Add(mirrorTransfer);
                        await db.SaveChangesAsync(cancellationToken);
                        payment.TypeOfPayment = TypeOfPayment.BankTransfer;
                        payment.TransferId = mirrorTransfer.Id;
                        payment.Transfer = mirrorTransfer;
                        payment.CashId = null;
                        payment.ChqeueId = null;
                        payment.Chqeue = null!;
                    }

                    // Keep paid portion on the original Payment with RequiresBankAccountTransaction = false
                    // (the ledger posting already lives on PaymentTransaction / ChequeSettlement).
                    payment.Amount = paidPortion;
                    payment.State = State.ClearPayment;
                    payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                    payment.TargetAccountId = paidAccountId ?? payment.TargetAccountId;
                    payment.UpdatedDate = now;
                    payment.UpdatedByUser = userId;
                    payment.Notes = AppendNote(payment.Notes, $"[Partial payment AED {paidPortion:N2} preserved before Legal Action escalation; remainder AED {remaining:N2} frozen.]");

                    if (linkedInstallment != null)
                    {
                        linkedInstallment.Amount = paidPortion;
                        linkedInstallment.PaidAmount = paidPortion;
                        linkedInstallment.Status = ScheduledInstallmentStatus.Paid;
                        linkedInstallment.UpdatedDate = now;
                        linkedInstallment.UpdatedByUser = userId;
                    }

                    // Create child Payment + ScheduledInstallment for frozen unpaid remainder.
                    var frozenChildPayment = new Models.Entities.Payment
                    {
                        ContractId = contract.Id,
                        ParentPaymentId = payment.Id,
                        LegalCaseId = legalCase.Id,
                        Date = payment.Date,
                        ObligationPeriodStart = payment.ObligationPeriodStart,
                        ObligationPeriodEnd = payment.ObligationPeriodEnd,
                        Amount = remaining,
                        State = State.FrozenLegal,
                        Type = payment.Type,
                        TypeOfPayment = payment.TypeOfPayment,
                        WorkflowGeneration = PaymentWorkflowGeneration.V2,
                        ScheduledChequeBankName = payment.ScheduledChequeBankName,
                        ScheduledChequeNumber = payment.ScheduledChequeNumber,
                        ScheduledTransferReference = payment.ScheduledTransferReference,
                        Notes = "Frozen unpaid remainder from partial installment.",
                        VoidReason = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<Models.Entities.Payment>().Add(frozenChildPayment);
                    await db.SaveChangesAsync(cancellationToken);

                    if (linkedInstallment != null)
                    {
                        maxInstNumber++;
                        db.Set<ScheduledInstallment>().Add(new ScheduledInstallment
                        {
                            ContractId = contract.Id,
                            LegacyPaymentId = frozenChildPayment.Id,
                            LegalCaseId = legalCase.Id,
                            InstallmentNumber = maxInstNumber,
                            DueDate = linkedInstallment.DueDate,
                            Amount = remaining,
                            PaidAmount = 0m,
                            Status = ScheduledInstallmentStatus.FrozenLegal,
                            Notes = "Frozen unpaid remainder from partial installment.",
                            VoidReason = string.Empty,
                            CreatedByUser = userId,
                            UpdatedByUser = userId,
                            UpdatedDate = now
                        });
                    }

                    frozenTotal += remaining;
                }
                else if (paidPortion >= payment.Amount)
                {
                    // Edge guard: full amount already settled via partial instruments but state not yet synced
                    continue;
                }
                else
                {
                    payment.State = State.FrozenLegal;
                    payment.LegalCaseId = legalCase.Id;
                    payment.UpdatedDate = now;
                    payment.UpdatedByUser = userId;

                    if (payment.Chqeue != null && !payment.Chqeue.IsDeleted
                        && payment.Chqeue.Status is ChequeStatus.Received or ChequeStatus.SentToBank or ChequeStatus.Returned)
                    {
                        payment.Chqeue.Status = ChequeStatus.HeldForLegal;
                        payment.Chqeue.UpdatedDate = now;
                        payment.Chqeue.UpdatedByUser = userId;
                    }

                    if (linkedInstallment != null)
                    {
                        linkedInstallment.Status = ScheduledInstallmentStatus.FrozenLegal;
                        linkedInstallment.LegalCaseId = legalCase.Id;
                        linkedInstallment.UpdatedDate = now;
                        linkedInstallment.UpdatedByUser = userId;
                    }

                    frozenTotal += payment.Amount;
                }
            }

            // Also hold any uncollected cheques on ScheduledInstallment PaymentTransactions not yet HeldForLegal
            var extraTxCheques = await db.Set<PaymentTransaction>()
                .Include(t => t.Cheque)
                .Where(t => !t.IsDeleted
                            && !t.ScheduledInstallment.IsDeleted
                            && t.ScheduledInstallment.ContractId == contract.Id
                            && t.Cheque != null
                            && !t.Cheque.IsDeleted
                            && (t.Cheque.Status == ChequeStatus.Received
                                || t.Cheque.Status == ChequeStatus.SentToBank
                                || t.Cheque.Status == ChequeStatus.Returned))
                .Select(t => t.Cheque!)
                .ToListAsync(cancellationToken);

            foreach (var chq in extraTxCheques)
            {
                chq.Status = ChequeStatus.HeldForLegal;
                chq.UpdatedDate = now;
                chq.UpdatedByUser = userId;
            }

            legalCase.FrozenTotalSnapshot = frozenTotal;
            legalCase.UpdatedDate = now;
            legalCase.UpdatedByUser = userId;

            if (releaseUnit)
            {
                await ReleaseContractUnitsAsync(contract, now, Today, userId, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var label = string.IsNullOrWhiteSpace(caseNumber) ? $"Case #{legalCase.Id}" : caseNumber;
            return ContractLifecycleResult.Success(
                $"Contract escalated to Legal Action ({label}). AED {frozenTotal:N2} moved out of Pending Payments into the Legal Cases Report.",
                contract.Id,
                legalCase.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ContractLifecycleResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<ContractLifecycleResult> SettleLegalCaseAsync(
        SettleLegalCaseInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.LegalCaseId <= 0)
            return ContractLifecycleResult.Failure("Invalid legal case.");
        if (input.PaymentDate == default)
            return ContractLifecycleResult.Failure("Payment collection date is required.");
        if (input.TargetAccountId <= 0)
            return ContractLifecycleResult.Failure("Select a destination Cash or Bank account.");

        var userId = AuditUserId;
        var now = Now;
        var paymentDate = input.PaymentDate.Date;
        var refNo = input.ReferenceNumber?.Trim() ?? string.Empty;
        var judgmentSummary = input.JudgmentSummary?.Trim() ?? string.Empty;

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var db = unitOfWork.Context;
            var legalCase = await db.Set<LegalCase>()
                .Include(lc => lc.Contract).ThenInclude(c => c.Unit)
                .FirstOrDefaultAsync(lc => !lc.IsDeleted && lc.Id == input.LegalCaseId, cancellationToken);

            if (legalCase == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Legal case not found.");
            }

            if (legalCase.Status != LegalCaseStatus.Open)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Only an Open legal case can record a settlement.");
            }

            var targetAccount = await db.Set<BankAccounts>()
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.Id == input.TargetAccountId, cancellationToken);
            if (targetAccount == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Selected destination account was not found.");
            }

            if (input.PaymentMethod is TypeOfPayment.BankTransfer or TypeOfPayment.Cheque
                && targetAccount.AccountType != PropertyAccountType.Bank)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Bank Transfers and Cheques must be posted to a Bank-type account.");
            }

            var frozenPayments = await db.Set<Models.Entities.Payment>()
                .Include(p => p.Chqeue)
                .Where(p => !p.IsDeleted && p.LegalCaseId == legalCase.Id && p.State == State.FrozenLegal)
                .OrderBy(p => p.Date)
                .ThenBy(p => p.Id)
                .ToListAsync(cancellationToken);

            if (frozenPayments.Count == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("There are no remaining frozen installments to settle on this legal case.");
            }

            var selectedIds = (input.SelectedPaymentIds ?? [])
                .Where(id => id > 0)
                .Distinct()
                .ToHashSet();

            var candidatePayments = selectedIds.Count > 0
                ? frozenPayments.Where(p => selectedIds.Contains(p.Id)).ToList()
                : frozenPayments;

            if (candidatePayments.Count == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Select at least one frozen installment or enter a lump-sum amount.");
            }

            var candidateTotal = candidatePayments.Sum(p => p.Amount);
            decimal targetSettleTotal;
            if (input.LumpSumAmount.HasValue)
            {
                if (input.LumpSumAmount.Value <= 0m)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractLifecycleResult.Failure("Settlement amount must be greater than zero.");
                }
                if (input.LumpSumAmount.Value > candidateTotal)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractLifecycleResult.Failure(
                        $"Settlement amount AED {input.LumpSumAmount.Value:N2} exceeds the selected frozen balance AED {candidateTotal:N2}.");
                }
                targetSettleTotal = input.LumpSumAmount.Value;
            }
            else
            {
                if (selectedIds.Count == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ContractLifecycleResult.Failure("Select at least one frozen installment or enter a lump-sum settlement amount.");
                }
                targetSettleTotal = candidateTotal;
            }

            var frozenPaymentIds = frozenPayments.Select(p => p.Id).ToArray();
            var installmentsByPaymentId = await db.Set<ScheduledInstallment>()
                .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && frozenPaymentIds.Contains(i.LegacyPaymentId.Value))
                .ToDictionaryAsync(i => i.LegacyPaymentId!.Value, cancellationToken);

            var maxInstNumber = await db.Set<ScheduledInstallment>()
                .Where(i => !i.IsDeleted && i.ContractId == legalCase.ContractId)
                .Select(i => (int?)i.InstallmentNumber)
                .MaxAsync(cancellationToken) ?? 0;

            decimal remainingToAllocate = targetSettleTotal;
            decimal totalSettledNow = 0m;

            foreach (var payment in candidatePayments)
            {
                if (remainingToAllocate <= 0m) break;

                var settleAmount = Math.Min(payment.Amount, remainingToAllocate);
                remainingToAllocate -= settleAmount;
                totalSettledNow += settleAmount;

                installmentsByPaymentId.TryGetValue(payment.Id, out var linkedInstallment);

                // If partially settling a frozen payment row via lump sum, split the remainder into a child FrozenLegal row.
                if (settleAmount < payment.Amount)
                {
                    var leftover = payment.Amount - settleAmount;

                    // Keep any HeldForLegal cheque safely archived if we're splitting
                    if (payment.Chqeue != null && !payment.Chqeue.IsDeleted)
                    {
                        CancelHeldChequeNonDestructively(
                            payment.Chqeue,
                            paymentDate,
                            $"Cheque replaced by partial legal settlement ({FinancialUiPresentationName(input.PaymentMethod)})",
                            userId,
                            now);
                        payment.ChqeueId = null;
                        payment.Chqeue = null!;
                    }

                    payment.Amount = settleAmount;

                    var childFrozen = new Models.Entities.Payment
                    {
                        ContractId = legalCase.ContractId,
                        ParentPaymentId = payment.Id,
                        LegalCaseId = legalCase.Id,
                        Date = payment.Date,
                        ObligationPeriodStart = payment.ObligationPeriodStart,
                        ObligationPeriodEnd = payment.ObligationPeriodEnd,
                        Amount = leftover,
                        State = State.FrozenLegal,
                        Type = payment.Type,
                        TypeOfPayment = payment.TypeOfPayment,
                        WorkflowGeneration = PaymentWorkflowGeneration.V2,
                        ScheduledChequeBankName = payment.ScheduledChequeBankName,
                        ScheduledChequeNumber = payment.ScheduledChequeNumber,
                        ScheduledTransferReference = payment.ScheduledTransferReference,
                        Notes = "Remaining unpaid frozen balance after partial legal case settlement.",
                        VoidReason = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<Models.Entities.Payment>().Add(childFrozen);
                    await db.SaveChangesAsync(cancellationToken);

                    if (linkedInstallment != null)
                    {
                        maxInstNumber++;
                        db.Set<ScheduledInstallment>().Add(new ScheduledInstallment
                        {
                            ContractId = legalCase.ContractId,
                            LegacyPaymentId = childFrozen.Id,
                            LegalCaseId = legalCase.Id,
                            InstallmentNumber = maxInstNumber,
                            DueDate = linkedInstallment.DueDate,
                            Amount = leftover,
                            PaidAmount = 0m,
                            Status = ScheduledInstallmentStatus.FrozenLegal,
                            Notes = "Remaining unpaid frozen balance after partial legal case settlement.",
                            VoidReason = string.Empty,
                            CreatedByUser = userId,
                            UpdatedByUser = userId,
                            UpdatedDate = now
                        });
                    }
                }

                // Archive any previously attached held cheque non-destructively BEFORE changing payment state.
                if (payment.Chqeue != null && !payment.Chqeue.IsDeleted)
                {
                    CancelHeldChequeNonDestructively(
                        payment.Chqeue,
                        paymentDate,
                        input.PaymentMethod == TypeOfPayment.Cheque
                            ? "Replaced by cleared judgment cheque"
                            : $"Cheque replaced during Legal Case settlement ({FinancialUiPresentationName(input.PaymentMethod)})",
                        userId,
                        now);
                    payment.ChqeueId = null;
                    payment.Chqeue = null!;
                }

                var balanceBefore = targetAccount.AccountValue;

                if (input.PaymentMethod == TypeOfPayment.Cash)
                {
                    var cash = new Cash
                    {
                        Amount = settleAmount,
                        ReceivedDate = paymentDate,
                        DateInsideAccount = targetAccount.AccountType == PropertyAccountType.Bank ? paymentDate : null,
                        RequiresBankAccountTransaction = true,
                        BankStateAtt = string.Empty,
                        DepositRecAtt = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<Cash>().Add(cash);
                    await db.SaveChangesAsync(cancellationToken);

                    payment.State = State.ClearPayment;
                    payment.TypeOfPayment = TypeOfPayment.Cash;
                    payment.TargetAccountId = targetAccount.Id;
                    payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                    payment.CashId = cash.Id;
                    payment.Cash = cash;
                    payment.TransferId = null;
                    payment.ChqeueId = null;
                    payment.UpdatedDate = now;
                    payment.UpdatedByUser = userId;
                    payment.Notes = AppendNote(
                        payment.Notes,
                        $"[Settled via Legal Case {(string.IsNullOrWhiteSpace(legalCase.CaseNumber) ? $"#{legalCase.Id}" : legalCase.CaseNumber)} on {paymentDate:dd MMM yyyy}]");

                    targetAccount.AccountValue = balanceBefore + settleAmount;
                    db.Set<BankAccountTransaction>().Add(new BankAccountTransaction
                    {
                        BankAccountId = targetAccount.Id,
                        TransactionType = BankAccountTransactionType.CashPaymentReceipt,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = settleAmount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = targetAccount.AccountValue,
                        TransactionDate = paymentDate,
                        Description = $"Legal Case Settlement Cash Receipt (Payment #{payment.Id:D5})",
                        PaymentId = payment.Id,
                        CashId = cash.Id,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    });
                }
                else if (input.PaymentMethod == TypeOfPayment.BankTransfer)
                {
                    var transfer = new Transfer
                    {
                        Amount = settleAmount,
                        DateOfCollect = paymentDate,
                        ReferenceNumber = refNo,
                        RequiresBankAccountTransaction = true,
                        BankStateAtt = string.Empty,
                        TransferApprovalAtt = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<Transfer>().Add(transfer);
                    await db.SaveChangesAsync(cancellationToken);

                    payment.State = State.ClearPayment;
                    payment.TypeOfPayment = TypeOfPayment.BankTransfer;
                    payment.TargetAccountId = targetAccount.Id;
                    payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                    payment.TransferId = transfer.Id;
                    payment.Transfer = transfer;
                    payment.CashId = null;
                    payment.ChqeueId = null;
                    payment.UpdatedDate = now;
                    payment.UpdatedByUser = userId;
                    payment.Notes = AppendNote(
                        payment.Notes,
                        $"[Settled via Legal Case {(string.IsNullOrWhiteSpace(legalCase.CaseNumber) ? $"#{legalCase.Id}" : legalCase.CaseNumber)} on {paymentDate:dd MMM yyyy}]");

                    targetAccount.AccountValue = balanceBefore + settleAmount;
                    db.Set<BankAccountTransaction>().Add(new BankAccountTransaction
                    {
                        BankAccountId = targetAccount.Id,
                        TransactionType = BankAccountTransactionType.TransferPaymentReceipt,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = settleAmount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = targetAccount.AccountValue,
                        TransactionDate = paymentDate,
                        Description = string.IsNullOrWhiteSpace(refNo)
                            ? $"Legal Case Settlement Bank Transfer (Payment #{payment.Id:D5})"
                            : $"Legal Case Settlement Bank Transfer {refNo} (Payment #{payment.Id:D5})",
                        PaymentId = payment.Id,
                        TransferId = transfer.Id,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    });
                }
                else
                {
                    var batch = new ChequeBankBatch
                    {
                        BatchNumber = $"LCB-{legalCase.Id}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                        SubmissionDate = paymentDate,
                        BankAccountsId = targetAccount.Id,
                        Notes = $"Legal Case #{legalCase.Id} settlement",
                        BankReceiptReference = refNo,
                        BankReceiptDate = paymentDate,
                        BankReceiptAttachment = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<ChequeBankBatch>().Add(batch);
                    await db.SaveChangesAsync(cancellationToken);

                    var settledCheque = new Cheque
                    {
                        BankName = !string.IsNullOrWhiteSpace(payment.ScheduledChequeBankName) ? payment.ScheduledChequeBankName : targetAccount.BankName,
                        ChequeNo = !string.IsNullOrWhiteSpace(refNo) ? refNo : (!string.IsNullOrWhiteSpace(payment.ScheduledChequeNumber) ? payment.ScheduledChequeNumber : $"LC-{payment.Id}"),
                        Amount = settleAmount,
                        ReceivedDate = paymentDate,
                        DateInsideAccount = paymentDate,
                        DateOfCollect = paymentDate,
                        Status = ChequeStatus.Withdrawn,
                        BankAccountsId = targetAccount.Id,
                        ChequeBankBatchId = batch.Id,
                        CopyAtt = string.Empty,
                        DateOfCollectAtt = string.Empty,
                        BankStateAtt = string.Empty,
                        ReturnReason = string.Empty,
                        ReturnNotes = string.Empty,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<Cheque>().Add(settledCheque);
                    await db.SaveChangesAsync(cancellationToken);

                    payment.State = State.ClearPayment;
                    payment.TypeOfPayment = TypeOfPayment.Cheque;
                    payment.TargetAccountId = targetAccount.Id;
                    payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                    payment.ChqeueId = settledCheque.Id;
                    payment.Chqeue = settledCheque;
                    payment.CashId = null;
                    payment.TransferId = null;
                    payment.UpdatedDate = now;
                    payment.UpdatedByUser = userId;
                    payment.Notes = AppendNote(
                        payment.Notes,
                        $"[Settled via Legal Case {(string.IsNullOrWhiteSpace(legalCase.CaseNumber) ? $"#{legalCase.Id}" : legalCase.CaseNumber)} on {paymentDate:dd MMM yyyy}]");

                    var journal = new ChequeSettlementJournal
                    {
                        ChequeId = settledCheque.Id,
                        PaymentId = payment.Id,
                        BankAccountId = targetAccount.Id,
                        Amount = settleAmount,
                        RequiresBankAccountTransaction = true,
                        SettlementType = ChequeSettlementType.Clearance,
                        SettlementDate = paymentDate,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    };
                    db.Set<ChequeSettlementJournal>().Add(journal);
                    await db.SaveChangesAsync(cancellationToken);

                    targetAccount.AccountValue = balanceBefore + settleAmount;
                    db.Set<BankAccountTransaction>().Add(new BankAccountTransaction
                    {
                        BankAccountId = targetAccount.Id,
                        TransactionType = BankAccountTransactionType.ChequeClearance,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = settleAmount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = targetAccount.AccountValue,
                        TransactionDate = paymentDate,
                        Description = $"Legal Case Settlement Cheque #{settledCheque.ChequeNo} Clearance",
                        PaymentId = payment.Id,
                        ChequeId = settledCheque.Id,
                        ChequeSettlementJournalId = journal.Id,
                        CreatedByUser = userId,
                        UpdatedByUser = userId,
                        UpdatedDate = now
                    });
                }

                if (linkedInstallment != null)
                {
                    linkedInstallment.Amount = settleAmount;
                    linkedInstallment.PaidAmount = settleAmount;
                    linkedInstallment.Status = ScheduledInstallmentStatus.Paid;
                    linkedInstallment.UpdatedDate = now;
                    linkedInstallment.UpdatedByUser = userId;
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            legalCase.RecoveredAmount += totalSettledNow;
            legalCase.JudgmentDate = paymentDate;
            if (!string.IsNullOrWhiteSpace(judgmentSummary))
            {
                legalCase.JudgmentSummary = AppendNote(legalCase.JudgmentSummary, judgmentSummary);
            }
            legalCase.UpdatedDate = now;
            legalCase.UpdatedByUser = userId;

            var stillFrozen = await db.Set<Models.Entities.Payment>()
                .Where(p => !p.IsDeleted && p.LegalCaseId == legalCase.Id && p.State == State.FrozenLegal)
                .ToListAsync(cancellationToken);

            if (stillFrozen.Count == 0)
            {
                legalCase.Status = LegalCaseStatus.SettledPaid;
                legalCase.ClosedAt = DateTime.UtcNow;
            }
            else if (input.CloseRemainderAsBadDebt)
            {
                var stillFrozenIds = stillFrozen.Select(p => p.Id).ToArray();
                var remainingInsts = await db.Set<ScheduledInstallment>()
                    .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && stillFrozenIds.Contains(i.LegacyPaymentId.Value))
                    .ToListAsync(cancellationToken);

                decimal writtenOff = 0m;
                foreach (var rem in stillFrozen)
                {
                    rem.State = State.BadDebt;
                    rem.UpdatedDate = now;
                    rem.UpdatedByUser = userId;
                    writtenOff += rem.Amount;
                }
                foreach (var ri in remainingInsts)
                {
                    ri.Status = ScheduledInstallmentStatus.BadDebt;
                    ri.UpdatedDate = now;
                    ri.UpdatedByUser = userId;
                }

                legalCase.BadDebtAmount += writtenOff;
                legalCase.Status = LegalCaseStatus.PartiallySettled;
                legalCase.ClosedAt = DateTime.UtcNow;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ContractLifecycleResult.Success(
                $"Recorded legal recovery of AED {totalSettledNow:N2} into {targetAccount.AccountName} on {paymentDate:dd MMM yyyy}.",
                legalCase.ContractId,
                legalCase.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ContractLifecycleResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<ContractLifecycleResult> MarkLegalCaseBadDebtAsync(
        MarkLegalCaseBadDebtInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.LegalCaseId <= 0)
            return ContractLifecycleResult.Failure("Invalid legal case.");

        var judgmentDate = input.JudgmentDate == default ? Today : input.JudgmentDate.Date;
        var summary = input.JudgmentSummary?.Trim() ?? string.Empty;
        var userId = AuditUserId;
        var now = Now;

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var db = unitOfWork.Context;
            var legalCase = await db.Set<LegalCase>()
                .FirstOrDefaultAsync(lc => !lc.IsDeleted && lc.Id == input.LegalCaseId, cancellationToken);

            if (legalCase == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Legal case not found.");
            }

            if (legalCase.Status != LegalCaseStatus.Open)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("This legal case is already closed.");
            }

            var frozenPayments = await db.Set<Models.Entities.Payment>()
                .Where(p => !p.IsDeleted && p.LegalCaseId == legalCase.Id && p.State == State.FrozenLegal)
                .ToListAsync(cancellationToken);

            var paymentIds = frozenPayments.Select(p => p.Id).ToArray();
            var frozenInstallments = paymentIds.Length == 0
                ? []
                : await db.Set<ScheduledInstallment>()
                    .Where(i => !i.IsDeleted && (i.LegalCaseId == legalCase.Id || (i.LegacyPaymentId.HasValue && paymentIds.Contains(i.LegacyPaymentId.Value)))
                                && i.Status == ScheduledInstallmentStatus.FrozenLegal)
                    .ToListAsync(cancellationToken);

            decimal badDebtTotal = 0m;
            foreach (var p in frozenPayments)
            {
                p.State = State.BadDebt;
                p.UpdatedDate = now;
                p.UpdatedByUser = userId;
                badDebtTotal += p.Amount;
            }

            foreach (var inst in frozenInstallments)
            {
                inst.Status = ScheduledInstallmentStatus.BadDebt;
                inst.UpdatedDate = now;
                inst.UpdatedByUser = userId;
            }

            legalCase.BadDebtAmount += badDebtTotal;
            legalCase.JudgmentDate = judgmentDate;
            if (!string.IsNullOrWhiteSpace(summary))
            {
                legalCase.JudgmentSummary = AppendNote(legalCase.JudgmentSummary, summary);
            }
            legalCase.ClosedAt = DateTime.UtcNow;
            legalCase.Status = legalCase.RecoveredAmount > 0m
                ? LegalCaseStatus.PartiallySettled
                : LegalCaseStatus.Uncollectible;
            legalCase.UpdatedDate = now;
            legalCase.UpdatedByUser = userId;

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ContractLifecycleResult.Success(
                $"Marked AED {badDebtTotal:N2} as permanently Uncollectible (Bad Debt).",
                legalCase.ContractId,
                legalCase.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ContractLifecycleResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<EarlyTerminationPreviewViewModel?> PreviewEarlyTerminationAsync(
        int contractId,
        DateTime actualTerminationDate,
        CancellationToken cancellationToken = default)
    {
        var db = unitOfWork.Context;
        var contract = await db.Set<Models.Entities.Contract>()
            .AsNoTracking()
            .Include(c => c.Unit)
            .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Chqeue)
            .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Cash)
            .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Transfer)
            .FirstOrDefaultAsync(c => !c.IsDeleted && c.Id == contractId, cancellationToken);

        if (contract == null)
            return null;

        var cutoff = actualTerminationDate.Date;
        var multiUnits = await db.Set<Models.Entities.MultiUnit>()
            .AsNoTracking()
            .Include(m => m.Unit)
            .Where(m => !m.IsDeleted && m.ContractId == contractId && m.Unit != null && !m.Unit.IsDeleted)
            .Select(m => m.Unit.Name)
            .ToListAsync(cancellationToken);

        var unitNames = new[] { contract.Unit?.Name ?? string.Empty }
            .Concat(multiUnits)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct();
        var unitCodesSummary = string.Join(", ", unitNames);

        var preservedItems = new List<EarlyTerminationPreviewItemViewModel>();
        var voidedItems = new List<EarlyTerminationPreviewItemViewModel>();
        var cancelledChequeIds = new HashSet<int>();

        foreach (var p in contract.Payments.Where(x => !x.IsDeleted).OrderBy(x => x.Date).ThenBy(x => x.Id))
        {
            var isPaid = p.State == State.ClearPayment;
            var chequeNo = p.Chqeue?.ChequeNo ?? (string.IsNullOrWhiteSpace(p.ScheduledChequeNumber) ? null : p.ScheduledChequeNumber);

            if (p.Date.Date <= cutoff || isPaid || p.State is State.FrozenLegal or State.BadDebt or State.Voided)
            {
                var isUnpaidArrears = p.Date.Date <= cutoff && p.State is State.PendingPayment or State.BouncePayment;
                preservedItems.Add(new EarlyTerminationPreviewItemViewModel(
                    p.Id, p.Date, p.Amount, p.State, p.TypeOfPayment, chequeNo, p.Chqeue?.Status, isPaid, isUnpaidArrears));
            }
            else
            {
                voidedItems.Add(new EarlyTerminationPreviewItemViewModel(
                    p.Id, p.Date, p.Amount, p.State, p.TypeOfPayment, chequeNo, p.Chqeue?.Status, false, false));

                if (p.Chqeue != null && !p.Chqeue.IsDeleted
                    && p.Chqeue.Status is ChequeStatus.Received or ChequeStatus.SentToBank or ChequeStatus.Returned)
                {
                    cancelledChequeIds.Add(p.Chqeue.Id);
                }
            }
        }

        // Also count uncollected ScheduledInstallment PaymentTransaction cheques strictly after cutoff
        var extraTxCheques = await db.Set<PaymentTransaction>()
            .AsNoTracking()
            .Where(t => !t.IsDeleted
                        && !t.ScheduledInstallment.IsDeleted
                        && t.ScheduledInstallment.ContractId == contractId
                        && t.ScheduledInstallment.DueDate > cutoff
                        && t.ChequeId.HasValue
                        && t.Cheque != null
                        && !t.Cheque.IsDeleted
                        && (t.Cheque.Status == ChequeStatus.Received
                            || t.Cheque.Status == ChequeStatus.SentToBank
                            || t.Cheque.Status == ChequeStatus.Returned))
            .Select(t => t.ChequeId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var chqId in extraTxCheques)
        {
            cancelledChequeIds.Add(chqId);
        }

        var unpaidArrears = preservedItems.Where(x => x.IsUnpaidArrears).ToList();

        return new EarlyTerminationPreviewViewModel(
            contract.Id,
            cutoff,
            unitCodesSummary,
            cutoff <= Today,
            cutoff,
            preservedItems.Count,
            preservedItems.Count(x => x.IsPaid),
            unpaidArrears.Count,
            unpaidArrears.Sum(x => x.Amount),
            voidedItems.Count,
            voidedItems.Sum(x => x.Amount),
            cancelledChequeIds.Count,
            preservedItems,
            voidedItems);
    }

    public async Task<ContractLifecycleResult> TerminateEarlyAsync(
        EarlyTerminationInput input,
        CancellationToken cancellationToken = default)
    {
        if (input.ContractId <= 0)
            return ContractLifecycleResult.Failure("Invalid contract.");
        if (input.ActualTerminationDate == default)
            return ContractLifecycleResult.Failure("Actual Termination Date is required.");

        var cutoff = input.ActualTerminationDate.Date;
        var reason = input.Reason?.Trim() ?? string.Empty;
        var voidReason = string.IsNullOrWhiteSpace(reason) ? "Early Termination" : $"Early Termination: {reason}";
        var userId = AuditUserId;
        var now = Now;
        var today = Today;

        using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var db = unitOfWork.Context;
            var contract = await db.Set<Models.Entities.Contract>()
                .Include(c => c.Unit)
                .Include(c => c.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Chqeue)
                .FirstOrDefaultAsync(c => !c.IsDeleted && c.Id == input.ContractId, cancellationToken);

            if (contract == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure("Contract not found.");
            }

            if (contract.ContractState != ContractState.New)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ContractLifecycleResult.Failure(
                    $"Only an Active contract can be early-terminated (current status: {contract.ContractState}).");
            }

            contract.ContractState = ContractState.EarlyTerminated;
            contract.ActualTerminationDate = cutoff;
            contract.TerminationReason = reason;
            contract.UpdatedDate = now;
            contract.UpdatedByUser = userId;

            var futureUnpaidPayments = contract.Payments
                .Where(p => !p.IsDeleted
                            && p.Date.Date > cutoff
                            && p.State is State.PendingPayment or State.BouncePayment)
                .ToList();

            var futureIds = futureUnpaidPayments.Select(p => p.Id).ToArray();
            var installmentsByPaymentId = futureIds.Length == 0
                ? new Dictionary<int, ScheduledInstallment>()
                : await db.Set<ScheduledInstallment>()
                    .Include(i => i.Transactions.Where(t => !t.IsDeleted))
                    .Where(i => !i.IsDeleted && i.LegacyPaymentId.HasValue && futureIds.Contains(i.LegacyPaymentId.Value))
                    .ToDictionaryAsync(i => i.LegacyPaymentId!.Value, cancellationToken);

            var voidedCount = 0;
            decimal voidedAmount = 0m;

            foreach (var p in futureUnpaidPayments)
            {
                installmentsByPaymentId.TryGetValue(p.Id, out var inst);

                if (p.Chqeue != null && !p.Chqeue.IsDeleted
                    && p.Chqeue.Status is ChequeStatus.Received or ChequeStatus.SentToBank or ChequeStatus.Returned)
                {
                    CancelHeldChequeNonDestructively(
                        p.Chqeue,
                        cutoff,
                        voidReason,
                        userId,
                        now);
                }

                p.State = State.Voided;
                p.VoidedAt = DateTime.UtcNow;
                p.VoidReason = voidReason;
                p.UpdatedDate = now;
                p.UpdatedByUser = userId;
                voidedCount++;
                voidedAmount += p.Amount;

                if (inst != null && inst.PaidAmount == 0m)
                {
                    inst.Status = ScheduledInstallmentStatus.Voided;
                    inst.VoidedAt = DateTime.UtcNow;
                    inst.VoidReason = voidReason;
                    inst.UpdatedDate = now;
                    inst.UpdatedByUser = userId;
                }
            }

            // Cancel any uncollected ScheduledInstallment PaymentTransaction cheques strictly after cutoff
            var futureTxCheques = await db.Set<PaymentTransaction>()
                .Include(t => t.Cheque)
                .Where(t => !t.IsDeleted
                            && !t.ScheduledInstallment.IsDeleted
                            && t.ScheduledInstallment.ContractId == contract.Id
                            && t.ScheduledInstallment.DueDate > cutoff
                            && t.Cheque != null
                            && !t.Cheque.IsDeleted
                            && (t.Cheque.Status == ChequeStatus.Received
                                || t.Cheque.Status == ChequeStatus.SentToBank
                                || t.Cheque.Status == ChequeStatus.Returned))
                .Select(t => t.Cheque!)
                .ToListAsync(cancellationToken);

            foreach (var chq in futureTxCheques)
            {
                CancelHeldChequeNonDestructively(chq, cutoff, voidReason, userId, now);
            }

            // Unit Availability Rule
            if (cutoff <= today)
            {
                await ReleaseContractUnitsAsync(contract, now, today, userId, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var unitMessage = cutoff <= today
                ? "Unit marked Vacant / Available immediately."
                : $"Unit remains Occupied until scheduled release on {cutoff:dd MMM yyyy}.";

            return ContractLifecycleResult.Success(
                $"Contract early-terminated effective {cutoff:dd MMM yyyy}. Voided {voidedCount} future installment(s) (AED {voidedAmount:N2}). {unitMessage}",
                contract.Id);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ContractLifecycleResult.Failure(ex.InnerException?.Message ?? ex.Message);
        }
    }

    public async Task<LegalCasesReportViewModel> GetLegalCasesReportAsync(
        string? statusFilter = "all",
        string? search = null,
        int? openCaseId = null,
        CancellationToken cancellationToken = default)
    {
        var db = unitOfWork.Context;
        var cases = await db.Set<LegalCase>()
            .AsNoTracking()
            .Include(lc => lc.Contract).ThenInclude(c => c.Tenant)
            .Include(lc => lc.Contract).ThenInclude(c => c.Unit).ThenInclude(u => u.Project)
            .Include(lc => lc.Payments.Where(p => !p.IsDeleted))
            .Where(lc => !lc.IsDeleted && !lc.Contract.IsDeleted)
            .OrderByDescending(lc => lc.OpenedDate)
            .ThenByDescending(lc => lc.Id)
            .ToListAsync(cancellationToken);

        var contractIds = cases.Select(c => c.ContractId).Distinct().ToArray();
        var multiUnitsByContract = contractIds.Length == 0
            ? new Dictionary<int, List<string>>()
            : (await db.Set<Models.Entities.MultiUnit>()
                    .AsNoTracking()
                    .Include(m => m.Unit)
                    .Where(m => !m.IsDeleted && contractIds.Contains(m.ContractId) && m.Unit != null && !m.Unit.IsDeleted)
                    .ToListAsync(cancellationToken))
                .GroupBy(m => m.ContractId)
                .ToDictionary(g => g.Key, g => g.Select(m => m.Unit.Name).ToList());

        var allRows = cases.Select(lc =>
        {
            var extraUnits = multiUnitsByContract.GetValueOrDefault(lc.ContractId) ?? [];
            var unitNames = new[] { lc.Contract.Unit?.Name ?? string.Empty }.Concat(extraUnits)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct();
            var contractRef = !string.IsNullOrWhiteSpace(lc.Contract.InvoiceNo)
                ? lc.Contract.InvoiceNo.Trim()
                : !string.IsNullOrWhiteSpace(lc.Contract.TawtheeqNo)
                    ? lc.Contract.TawtheeqNo.Trim()
                    : $"Contract #{lc.ContractId}";
            var currentFrozen = lc.Payments.Where(p => !p.IsDeleted && p.State == State.FrozenLegal).Sum(p => p.Amount);

            return new LegalCaseListItemViewModel(
                lc.Id,
                lc.ContractId,
                contractRef,
                lc.CaseNumber,
                $"{lc.Contract.Tenant?.FirstName} {lc.Contract.Tenant?.LastName}".Trim(),
                lc.Contract.Unit?.Project?.Name ?? "Property",
                $"Unit {string.Join(", ", unitNames)}",
                lc.OpenedDate,
                lc.FrozenTotalSnapshot,
                currentFrozen,
                lc.RecoveredAmount,
                lc.BadDebtAmount,
                lc.Status,
                lc.JudgmentDate,
                lc.UnitReleasedAtEscalation);
        }).ToList();

        var inDisputeOpenTotal = allRows.Where(r => r.Status == LegalCaseStatus.Open).Sum(r => r.CurrentFrozenRemaining);
        var openCasesCount = allRows.Count(r => r.Status == LegalCaseStatus.Open);
        var recoveredPaidTotal = allRows.Sum(r => r.RecoveredAmount);
        var uncollectibleBadDebtTotal = allRows.Sum(r => r.BadDebtAmount);

        var normalizedFilter = statusFilter?.Trim().ToLowerInvariant() switch
        {
            "open" => "open",
            "settled" => "settled",
            "baddebt" => "baddebt",
            _ => "all"
        };

        IEnumerable<LegalCaseListItemViewModel> filtered = normalizedFilter switch
        {
            "open" => allRows.Where(r => r.Status == LegalCaseStatus.Open),
            "settled" => allRows.Where(r => r.Status is LegalCaseStatus.SettledPaid or LegalCaseStatus.PartiallySettled),
            "baddebt" => allRows.Where(r => r.Status == LegalCaseStatus.Uncollectible || r.BadDebtAmount > 0m),
            _ => allRows
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(r =>
                r.CaseNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.TenantName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.UnitSummary.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.PropertyName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.ContractReference.Contains(term, StringComparison.OrdinalIgnoreCase)
                || $"#{r.Id}".Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return new LegalCasesReportViewModel(
            inDisputeOpenTotal,
            openCasesCount,
            recoveredPaidTotal,
            uncollectibleBadDebtTotal,
            allRows.Count,
            normalizedFilter,
            search?.Trim(),
            openCaseId,
            filtered.ToList());
    }

    public async Task<LegalCaseDetailDrawerViewModel?> GetLegalCaseDetailsAsync(
        int legalCaseId,
        CancellationToken cancellationToken = default)
    {
        var db = unitOfWork.Context;
        var lc = await db.Set<LegalCase>()
            .AsNoTracking()
            .Include(x => x.Contract).ThenInclude(c => c.Tenant)
            .Include(x => x.Contract).ThenInclude(c => c.Unit).ThenInclude(u => u.Project)
            .Include(x => x.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.Chqeue)
            .Include(x => x.Payments.Where(p => !p.IsDeleted)).ThenInclude(p => p.TargetAccount)
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.Id == legalCaseId, cancellationToken);

        if (lc == null)
            return null;

        var projectId = lc.Contract.Unit?.ProjectId ?? 0;
        var propertyLinks = await db.Set<PropertyBankAccount>()
            .AsNoTracking()
            .Where(l => !l.IsDeleted && l.ProjectId == projectId && l.IsActive)
            .ToListAsync(cancellationToken);

        var defaultCashId = propertyLinks.FirstOrDefault(l => l.RoutingRole == RoutingRole.CashCollection)?.BankAccountId;
        var defaultBankId = propertyLinks.FirstOrDefault(l => l.RoutingRole == RoutingRole.PrimaryBank)?.BankAccountId
            ?? lc.Contract.Unit?.Project?.BankAccountsId;
        var propertyBankIds = propertyLinks.Select(l => l.BankAccountId).ToHashSet();

        var allAccounts = await db.Set<BankAccounts>()
            .AsNoTracking()
            .Where(a => !a.IsDeleted)
            .OrderByDescending(a => propertyBankIds.Contains(a.Id))
            .ThenBy(a => a.AccountType)
            .ThenBy(a => a.AccountName)
            .Select(a => new LegalCaseAccountOptionViewModel(
                a.Id,
                a.AccountName,
                a.AccountType,
                a.AccountValue,
                a.Id == defaultBankId || a.Id == defaultCashId,
                a.BankName))
            .ToListAsync(cancellationToken);

        var extraUnits = await db.Set<Models.Entities.MultiUnit>()
            .AsNoTracking()
            .Include(m => m.Unit)
            .Where(m => !m.IsDeleted && m.ContractId == lc.ContractId && m.Unit != null && !m.Unit.IsDeleted)
            .Select(m => m.Unit.Name)
            .ToListAsync(cancellationToken);

        var unitNames = new[] { lc.Contract.Unit?.Name ?? string.Empty }.Concat(extraUnits)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct();

        var contractRef = !string.IsNullOrWhiteSpace(lc.Contract.InvoiceNo)
            ? lc.Contract.InvoiceNo.Trim()
            : !string.IsNullOrWhiteSpace(lc.Contract.TawtheeqNo)
                ? lc.Contract.TawtheeqNo.Trim()
                : $"Contract #{lc.ContractId}";

        var installments = lc.Payments
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Date)
            .ThenBy(p => p.Id)
            .Select(p => new LegalCaseDrawerInstallmentViewModel(
                p.Id,
                p.Date,
                p.Amount,
                p.State,
                p.TypeOfPayment,
                p.Chqeue?.ChequeNo ?? (string.IsNullOrWhiteSpace(p.ScheduledChequeNumber) ? null : p.ScheduledChequeNumber),
                p.Chqeue?.Status,
                p.Notes,
                p.TargetAccount?.AccountName))
            .ToList();

        var currentFrozenRemaining = installments
            .Where(i => i.State == State.FrozenLegal)
            .Sum(i => i.Amount);

        return new LegalCaseDetailDrawerViewModel(
            lc.Id,
            lc.ContractId,
            contractRef,
            lc.CaseNumber,
            lc.OpenedDate,
            lc.Status,
            $"{lc.Contract.Tenant?.FirstName} {lc.Contract.Tenant?.LastName}".Trim(),
            lc.Contract.Unit?.Project?.Name ?? "Property",
            $"Unit {string.Join(", ", unitNames)}",
            lc.FrozenTotalSnapshot,
            currentFrozenRemaining,
            lc.RecoveredAmount,
            lc.BadDebtAmount,
            lc.JudgmentDate,
            lc.JudgmentSummary,
            lc.Notes,
            lc.ClosedAt,
            lc.UnitReleasedAtEscalation,
            defaultCashId,
            defaultBankId,
            installments,
            allAccounts);
    }

    private async Task ReleaseContractUnitsAsync(
        Models.Entities.Contract contract,
        DateTime now,
        DateTime today,
        string userId,
        CancellationToken cancellationToken)
    {
        var db = unitOfWork.Context;
        var unitIds = await db.Set<Models.Entities.MultiUnit>()
            .Where(m => !m.IsDeleted && m.ContractId == contract.Id)
            .Select(m => m.UnitId)
            .ToListAsync(cancellationToken);

        unitIds.Add(contract.UnitId);
        var distinctUnitIds = unitIds.Distinct().ToArray();

        var units = await db.Set<Models.Entities.Unit>()
            .Where(u => !u.IsDeleted && distinctUnitIds.Contains(u.Id))
            .ToListAsync(cancellationToken);

        foreach (var unit in units)
        {
            if (unit.State != UnitState.Vacant)
            {
                unit.State = UnitState.Vacant;
                unit.UpdatedDate = now;
                unit.UpdatedByUser = userId;
                db.Set<Models.Entities.UnitHistory>().Add(new Models.Entities.UnitHistory
                {
                    UnitId = unit.Id,
                    Date = today,
                    State = UnitState.Vacant,
                    UpdatedDate = now,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                });
            }
        }
    }

    private static void CancelHeldChequeNonDestructively(
        Cheque cheque,
        DateTime cancelDate,
        string reason,
        string userId,
        DateTime now)
    {
        var prev = cheque.Status;
        cheque.Status = ChequeStatus.Cancelled;
        cheque.ReturnedDate ??= cancelDate;
        if (string.IsNullOrWhiteSpace(cheque.ReturnReason))
        {
            cheque.ReturnReason = reason;
        }
        cheque.ReturnNotes = AppendNote(
            cheque.ReturnNotes,
            $"[Cancelled on {cancelDate:dd MMM yyyy}; previous status: {prev}; reason: {reason}]");
        cheque.UpdatedDate = now;
        cheque.UpdatedByUser = userId;
    }

    private static string AppendNote(string? existing, string addition) =>
        string.IsNullOrWhiteSpace(existing)
            ? addition
            : $"{existing.TrimEnd()}\n{addition}";

    private static string FinancialUiPresentationName(TypeOfPayment method) => method switch
    {
        TypeOfPayment.BankTransfer => "Bank Transfer",
        TypeOfPayment.Cheque => "Cheque",
        _ => "Cash"
    };
}
