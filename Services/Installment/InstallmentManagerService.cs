using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Installment;

namespace HossamFullAuth.Services.Installment;

public class InstallmentManagerService : IInstallmentManagerService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser? _currentUser;

    public InstallmentManagerService(IUnitOfWork unitOfWork, ICurrentUser? currentUser = null)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public bool CreateNew(CreateInstallmentViewModel newInstallment)
    {
        _unitOfWork.InstallmentRepository.Add(newInstallment.InstallmentViewModelToModel());
        return _unitOfWork.CommitChanges() > 0;
    }

    public bool Delete(int id) => _unitOfWork.InstallmentRepository.SoftDelete(id) && _unitOfWork.CommitChanges() > 0;

    public IEnumerable<CustomizeInstallmentViewModel> GetAllInstallmentsToJson() =>
        _unitOfWork.InstallmentRepository.GetAllInstallmentsToJson()
            .Select(item => item.CustomizeViewInstallmentViewModel()).ToList();

    public ViewInstallmentViewModel? GetIncludeAll(int id)
    {
        var installment = _unitOfWork.InstallmentRepository.GetIncludeAll(id);
        if (installment == null) return null;

        var model = installment.InstallmentModelToViewModel();
        model.BankAccounts = installment.BankAccounts?.BankAccountModelToViewModel();
        model.Investment = installment.Investment?.InvestmentModelToViewModel();
        if (model.Investment != null && installment.Investment != null)
        {
            model.Investment.BankAccounts = installment.Investment.BankAccounts?.BankAccountModelToViewModel();
            model.Investment.Owner = installment.Investment.Owner?.OwnerModelToViewModel();
        }
        return model;
    }

    public ViewInstallmentViewModel? GetForEdit(int id)
    {
        var model = GetIncludeAll(id);
        return model?.State == InstallmentState.Clear ? PrepareAccounts(model) : null;
    }

    public ViewInstallmentViewModel? GetForPayment(int id)
    {
        var model = GetIncludeAll(id);
        return model?.State == InstallmentState.Pending ? PrepareAccounts(model) : null;
    }

    private ViewInstallmentViewModel PrepareAccounts(ViewInstallmentViewModel model)
    {
        model.BankAccountOptions = _unitOfWork.BankAccountRepository.GetAllNotDeleted()
            .Where(account => !account.IsDeleted)
            .Select(account => account.BankAccountModelToViewModel()).ToList();
        return model;
    }

    public bool Pay(ViewInstallmentViewModel installment, string mapPath)
    {
        using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var current = _unitOfWork.InstallmentRepository.Get(installment.Id);
        if (current == null || current.State != InstallmentState.Pending || !CanUseAccount(current, installment.BankAccountsId))
            return false;
        var account = _unitOfWork.BankAccountRepository.Get(installment.BankAccountsId);
        if (account == null) return false;

        current.BankAccountsId = installment.BankAccountsId;
        current.CheckAttachment = AttachmentService.CheckFileAbleToSave(installment.CheckAtt)
            ? AttachmentService.SaveImg(installment.CheckAtt, mapPath, "Investment") : null;
        current.ReceiptAttachment = AttachmentService.CheckFileAbleToSave(installment.ReceiptAtt)
            ? AttachmentService.SaveImg(installment.ReceiptAtt, mapPath, "Investment") : null;
        current.State = InstallmentState.Clear;
        var balanceBefore = account.AccountValue;
        account.AccountValue -= current.Amount;
        current.RequiresBankAccountTransaction = true;
        _unitOfWork.InstallmentRepository.Edit(current);
        _unitOfWork.BankAccountRepository.Edit(account);
        var userId = _currentUser?.UserId ?? current.UpdatedByUser;
        _unitOfWork.BankAccountTransactionRepository.Add(
            new Models.Entities.BankAccountTransaction
            {
                BankAccount = account,
                BankAccountId = account.Id,
                TransactionType = BankAccountTransactionType.InstallmentPayment,
                Direction = BankAccountTransactionDirection.Debit,
                Amount = current.Amount,
                BalanceBefore = balanceBefore,
                BalanceAfter = account.AccountValue,
                TransactionDate = current.Date,
                Description = $"Installment #{current.Id} payment",
                Installment = current,
                InstallmentId = current.Id,
                CreatedByUser = userId,
                UpdatedByUser = userId
            });
        _unitOfWork.CommitChanges();
        transaction.Commit();
        return true;
    }

    public bool Check(int installmentId, int installmentBankAccountsId)
    {
        var installment = _unitOfWork.InstallmentRepository.Get(installmentId);
        return installment != null && CanUseAccount(installment, installmentBankAccountsId);
    }

    public bool Edit(ViewInstallmentViewModel installment, string mapPath)
    {
        using var transaction = _unitOfWork.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var current = _unitOfWork.InstallmentRepository.Get(installment.Id);
        if (current == null || current.State != InstallmentState.Clear || !CanUseAccount(current, installment.BankAccountsId))
            return false;
        var previousAccount = _unitOfWork.BankAccountRepository.Get(current.BankAccountsId);
        var newAccount = _unitOfWork.BankAccountRepository.Get(installment.BankAccountsId);
        if (previousAccount == null || newAccount == null) return false;
        if (previousAccount.Id != newAccount.Id
            && (_unitOfWork.BankAccountTransactionRepository.Exists(
                    BankAccountTransactionType.InstallmentTransferDebit, current.Id)
                || _unitOfWork.BankAccountTransactionRepository.Exists(
                    BankAccountTransactionType.InstallmentTransferCredit, current.Id)))
            return false;

        current.BankAccountsId = installment.BankAccountsId;
        current.CheckAttachment = AttachmentService.CheckFileAbleToSave(installment.CheckAtt)
            ? AttachmentService.SaveImg(installment.CheckAtt, mapPath, "Investment") : current.CheckAttachment;
        current.ReceiptAttachment = AttachmentService.CheckFileAbleToSave(installment.ReceiptAtt)
            ? AttachmentService.SaveImg(installment.ReceiptAtt, mapPath, "Investment") : current.ReceiptAttachment;
        if (previousAccount.Id != newAccount.Id)
        {
            var previousBefore = previousAccount.AccountValue;
            var newBefore = newAccount.AccountValue;
            previousAccount.AccountValue += current.Amount;
            newAccount.AccountValue -= current.Amount;
            current.RequiresBankAccountTransaction = true;
            var userId = _currentUser?.UserId ?? current.UpdatedByUser;
            _unitOfWork.BankAccountTransactionRepository.Add(
                new Models.Entities.BankAccountTransaction
                {
                    BankAccount = previousAccount,
                    BankAccountId = previousAccount.Id,
                    TransactionType = BankAccountTransactionType.InstallmentTransferCredit,
                    Direction = BankAccountTransactionDirection.Credit,
                    Amount = current.Amount,
                    BalanceBefore = previousBefore,
                    BalanceAfter = previousAccount.AccountValue,
                    TransactionDate = DateTime.UtcNow,
                    Description = $"Installment #{current.Id} account transfer reversal",
                    Installment = current,
                    InstallmentId = current.Id,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                });
            _unitOfWork.BankAccountTransactionRepository.Add(
                new Models.Entities.BankAccountTransaction
                {
                    BankAccount = newAccount,
                    BankAccountId = newAccount.Id,
                    TransactionType = BankAccountTransactionType.InstallmentTransferDebit,
                    Direction = BankAccountTransactionDirection.Debit,
                    Amount = current.Amount,
                    BalanceBefore = newBefore,
                    BalanceAfter = newAccount.AccountValue,
                    TransactionDate = DateTime.UtcNow,
                    Description = $"Installment #{current.Id} account transfer payment",
                    Installment = current,
                    InstallmentId = current.Id,
                    CreatedByUser = userId,
                    UpdatedByUser = userId
                });
        }
        _unitOfWork.InstallmentRepository.Edit(current);
        _unitOfWork.BankAccountRepository.Edit(newAccount);
        _unitOfWork.BankAccountRepository.Edit(previousAccount);
        _unitOfWork.CommitChanges();
        transaction.Commit();
        return true;
    }

    private bool CanUseAccount(Models.Entities.Installment installment, int accountId)
    {
        var investment = _unitOfWork.InvestmentRepository.Get(installment.InvestmentId);
        var account = _unitOfWork.BankAccountRepository.Get(accountId);
        return investment != null && account != null
            && !account.IsDeleted
            && installment.Amount < account.AccountValue;
    }

    public ViewInstallmentViewModel? Get(int id) =>
        _unitOfWork.InstallmentRepository.Get(id)?.InstallmentModelToViewModel();

    public List<ViewInstallmentViewModel> GetAllInstallments() =>
        _unitOfWork.InstallmentRepository.GetRecentInstallments()
            .Select(item => item.InstallmentModelToViewModel()).ToList();
}
