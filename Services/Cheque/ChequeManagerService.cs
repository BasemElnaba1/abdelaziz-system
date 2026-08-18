using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Cheque;

namespace HossamFullAuth.Services.Cheques;

public class ChequeManagerService : IChequeManagerService
{
    private readonly IUnitOfWork _unitOfWork;

    public ChequeManagerService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public IReadOnlyList<ViewChequeViewModel> GetAll() => _unitOfWork.ChequeRepository
        .GetAllNotDeleted()
        .OrderByDescending(cheque => cheque.ReceivedDate)
        .ThenByDescending(cheque => cheque.Id)
        .Select(cheque => cheque.ChequeModelToViewModel())
        .ToList();

    public ChequeIndexViewModel GetIndexPage(DateTime asOf)
    {
        var cheques = GetAll();
        return new ChequeIndexViewModel(
            cheques,
            cheques.Count,
            cheques.Count(cheque => cheque.ReceivedDate.AddMonths(6) >= asOf),
            cheques.Sum(cheque => cheque.Amount));
    }

    public ViewChequeViewModel? Get(int id)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(id);
        return cheque == null || cheque.IsDeleted
            ? null
            : cheque.ChequeModelToViewModel();
    }

    public int? Create(CreateChequeViewModel viewModel)
    {
        var currentUser = ApplicationUserService.GetUser();
        if (currentUser == null)
        {
            return null;
        }

        var cheque = viewModel.ChequeViewModelToModel();
        cheque.CopyAtt ??= string.Empty;
        cheque.DateOfCollectAtt ??= string.Empty;
        cheque.BankStateAtt ??= string.Empty;
        cheque.CreatedByUser = currentUser.Id;
        cheque.UpdatedByUser = currentUser.Id;

        _unitOfWork.ChequeRepository.Add(cheque);
        _unitOfWork.CommitChanges();
        return cheque.Id;
    }

    public bool Edit(ViewChequeViewModel viewModel)
    {
        var cheque = _unitOfWork.ChequeRepository.Get(viewModel.Id);
        if (cheque == null || cheque.IsDeleted)
        {
            return false;
        }

        cheque.BankName = viewModel.BankName;
        cheque.ChequeNo = viewModel.ChequeNo;
        cheque.ReceivedDate = viewModel.ReceivedDate;
        cheque.DateInsideAccount = viewModel.DateInsideAccount;
        cheque.DateOfCollect = viewModel.DateOfCollect;
        cheque.Amount = viewModel.Amount;

        // Attachment fields are intentionally preserved. The current compatibility
        // shim does not provide a functional upload implementation for this module.
        _unitOfWork.ChequeRepository.Edit(cheque);
        _unitOfWork.CommitChanges();
        return true;
    }
}
