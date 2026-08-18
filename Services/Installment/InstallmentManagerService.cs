using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Installment;

namespace HossamFullAuth.Services.Installment;

public class InstallmentManagerService : IInstallmentManagerService
{
    private readonly IUnitOfWork _unitOfWork;

    public InstallmentManagerService(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public bool CreateNew(CreateInstallmentViewModel newInstallment)
    {
        _unitOfWork.InstallmentRepository.Add(newInstallment.InstallmentViewModelToModel());
        return _unitOfWork.CommitChanges() > 0;
    }

    public bool Delete(int id) => _unitOfWork.InstallmentRepository.Remove(id) && _unitOfWork.CommitChanges() > 0;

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
        if (model.BankAccounts != null)
            model.BankAccounts.Owner = installment.BankAccounts?.Owner?.OwnerModelToViewModel();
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
        var ownerId = model.Investment?.OwnerId ?? 0;
        model.BankAccountOptions = ownerId == 0
            ? []
            : _unitOfWork.BankAccountRepository.GetAllByOwnerId(ownerId)
                .Select(account => account.BankAccountModelToViewModel()).ToList();
        return model;
    }

    public bool Pay(ViewInstallmentViewModel installment, string mapPath)
    {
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
        account.AccountValue -= current.Amount;
        _unitOfWork.InstallmentRepository.Edit(current);
        _unitOfWork.BankAccountRepository.Edit(account);
        _unitOfWork.CommitChanges();
        return true;
    }

    public bool Check(int installmentId, int installmentBankAccountsId)
    {
        var installment = _unitOfWork.InstallmentRepository.Get(installmentId);
        return installment != null && CanUseAccount(installment, installmentBankAccountsId);
    }

    public bool Edit(ViewInstallmentViewModel installment, string mapPath)
    {
        var current = _unitOfWork.InstallmentRepository.Get(installment.Id);
        if (current == null || current.State != InstallmentState.Clear || !CanUseAccount(current, installment.BankAccountsId))
            return false;
        var previousAccount = _unitOfWork.BankAccountRepository.Get(current.BankAccountsId);
        var newAccount = _unitOfWork.BankAccountRepository.Get(installment.BankAccountsId);
        if (previousAccount == null || newAccount == null) return false;

        current.BankAccountsId = installment.BankAccountsId;
        current.CheckAttachment = AttachmentService.CheckFileAbleToSave(installment.CheckAtt)
            ? AttachmentService.SaveImg(installment.CheckAtt, mapPath, "Investment") : current.CheckAttachment;
        current.ReceiptAttachment = AttachmentService.CheckFileAbleToSave(installment.ReceiptAtt)
            ? AttachmentService.SaveImg(installment.ReceiptAtt, mapPath, "Investment") : current.ReceiptAttachment;
        newAccount.AccountValue -= current.Amount;
        previousAccount.AccountValue += current.Amount;
        _unitOfWork.InstallmentRepository.Edit(current);
        _unitOfWork.BankAccountRepository.Edit(newAccount);
        _unitOfWork.BankAccountRepository.Edit(previousAccount);
        _unitOfWork.CommitChanges();
        return true;
    }

    private bool CanUseAccount(Models.Entities.Installment installment, int accountId)
    {
        var investment = _unitOfWork.InvestmentRepository.Get(installment.InvestmentId);
        var account = _unitOfWork.BankAccountRepository.Get(accountId);
        return investment != null && account != null
            && account.OwnerId == investment.OwnerId
            && installment.Amount < account.AccountValue;
    }

    public ViewInstallmentViewModel? Get(int id) =>
        _unitOfWork.InstallmentRepository.Get(id)?.InstallmentModelToViewModel();

    public List<ViewInstallmentViewModel> GetAllInstallments() =>
        _unitOfWork.InstallmentRepository.GetRecentInstallments()
            .Select(item => item.InstallmentModelToViewModel()).ToList();
}
