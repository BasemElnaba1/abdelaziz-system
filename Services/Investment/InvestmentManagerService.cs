using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Installment;
using HossamFullAuth.ViewModels.Investment;

namespace HossamFullAuth.Services.Investment;

public class InvestmentManagerService : IInvestmentManagerService
{
    private readonly IUnitOfWork _unitOfWork;

    public InvestmentManagerService(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public CreateInvestmentViewModel? BuildCreateViewModel()
    {
        var model = new CreateInvestmentViewModel();
        PrepareCreateViewModel(model);
        return model.OwnerOptions.Count == 0 ? null : model;
    }

    public void PrepareCreateViewModel(CreateInvestmentViewModel viewModel)
    {
        viewModel.OwnerOptions = _unitOfWork.OwnerRepository.GetAllNotDeleted()
            .Select(owner => owner.OwnerModelToViewModel()).ToList();
        if (viewModel.OwnerId == 0)
        {
            viewModel.OwnerId = viewModel.OwnerOptions.FirstOrDefault()?.Id ?? 0;
        }
        viewModel.BankAccountOptions = viewModel.OwnerId == 0
            ? []
            : _unitOfWork.BankAccountRepository.GetAllByOwnerId(viewModel.OwnerId)
                .Select(account => account.BankAccountModelToViewModel()).ToList();
    }

    public InvestmentOperationResult CreateNew(CreateInvestmentViewModel newInvestment, InvestmentInstallmentSubmission submission)
    {
        var result = new InvestmentOperationResult();
        if (!_unitOfWork.OwnerRepository.IsExist(newInvestment.OwnerId))
            result.AddError(nameof(newInvestment.OwnerId), "The selected owner was not found.");
        if (!_unitOfWork.BankAccountRepository.BelongsToOwner(newInvestment.BankAccountsId, newInvestment.OwnerId))
            result.AddError(nameof(newInvestment.BankAccountsId), "The selected bank account does not belong to this owner.");
        if (submission.Dates.Count < newInvestment.NoOfInstallments || submission.Amounts.Count < newInvestment.NoOfInstallments)
        {
            result.AddError(nameof(newInvestment.Installments), "Enter a date and amount for every installment.");
            return result;
        }

        var installments = new List<ViewInstallmentViewModel>();
        for (var index = 0; index < newInvestment.NoOfInstallments; index++)
        {
            if (!DateTime.TryParse(submission.Dates[index], out var date))
            {
                result.AddError(nameof(newInvestment.Installments), $"Installment {index + 1} has an invalid date.");
                continue;
            }
            if (!decimal.TryParse(submission.Amounts[index], out var amount) || amount <= 0)
            {
                result.AddError(nameof(newInvestment.Installments), $"Installment {index + 1} has an invalid amount.");
                continue;
            }
            installments.Add(new ViewInstallmentViewModel
            {
                Date = date,
                State = InstallmentState.Pending,
                BankAccountsId = newInvestment.BankAccountsId,
                Amount = amount
            });
        }
        if (!result.Succeeded) return result;

        newInvestment.Installments = installments;
        var investment = newInvestment.InvestmentViewModelToModel();
        investment.Installments = installments.Select(item => item.InstallmentViewModelToModel()).ToList();
        _unitOfWork.InvestmentRepository.Add(investment);
        _unitOfWork.CommitChanges();
        return result;
    }

    public bool Delete(int id) => _unitOfWork.InvestmentRepository.Remove(id) && _unitOfWork.CommitChanges() > 0;

    public ViewInvestmentViewModel? GetIncludeAll(int id)
    {
        var investment = _unitOfWork.InvestmentRepository.GetIncludeAll(id);
        if (investment == null) return null;
        investment.Installments = _unitOfWork.InstallmentRepository.GetAllByInvestment(id);
        var model = investment.InvestmentModelToViewModel();
        model.Owner = investment.Owner?.OwnerModelToViewModel();
        model.BankAccounts = investment.BankAccounts?.BankAccountModelToViewModel();
        foreach (var installment in investment.Installments)
        {
            var installmentModel = installment.InstallmentModelToViewModel();
            installmentModel.BankAccounts = installment.BankAccounts?.BankAccountModelToViewModel();
            model.Installments.Add(installmentModel);
        }
        return model;
    }

    public void Edit(EditInvestmentViewModel investment)
    {
        var current = _unitOfWork.InvestmentRepository.Get(investment.Id);
        if (current == null) return;
        current.Amount = investment.Amount;
        current.BankAccountsId = investment.BankAccountsId;
        current.Name = investment.Name;
        current.NoOfInstallments = investment.NoOfInstallments;
        current.OwnerId = investment.OwnerId;
        _unitOfWork.InvestmentRepository.Edit(current);
        _unitOfWork.CommitChanges();
    }

    public ViewInvestmentViewModel? Get(int id) => _unitOfWork.InvestmentRepository.Get(id)?.InvestmentModelToViewModel();

    public List<ViewInvestmentViewModel> GetAllInvestments() => _unitOfWork.InvestmentRepository.GetRecentInvestments()
        .Select(investment =>
        {
            var model = investment.InvestmentModelToViewModel();
            model.Owner = investment.Owner?.OwnerModelToViewModel();
            model.BankAccounts = investment.BankAccounts?.BankAccountModelToViewModel();
            return model;
        }).ToList();
}
