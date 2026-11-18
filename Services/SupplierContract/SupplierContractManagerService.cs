using System.Data;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.SupplierContractViewModel;

namespace HossamFullAuth.Services.SupplierContract;

public sealed class SupplierContractManagerService(
    IUnitOfWork unitOfWork,
    ISupplierContractQueryService queries,
    IExpenseScheduleService expenseSchedules,
    IFileStorageService fileStorage,
    ILogger<SupplierContractManagerService> logger) : ISupplierContractManagerService
{
    private const string ProtectedSourceError =
        "This source cannot be changed because one or more related expenses already have financial posting history.";

    public Task<SupplierContractIndexViewModel> GetIndexAsync(int? supplierId, CancellationToken cancellationToken = default) =>
        queries.GetIndexAsync(supplierId, cancellationToken);

    public Task<CreateSupplierContractPageViewModel> GetCreateAsync(int? supplierId, CancellationToken cancellationToken = default) =>
        queries.GetCreateAsync(supplierId, cancellationToken);

    public Task<EditSupplierContractPageViewModel?> GetEditAsync(int contractId, CancellationToken cancellationToken = default) =>
        queries.GetEditAsync(contractId, cancellationToken);

    public Task<SupplierContractDetailsViewModel?> GetDetailsAsync(int contractId, CancellationToken cancellationToken = default) =>
        queries.GetDetailsAsync(contractId, cancellationToken);

    public Task PopulateOptionsAsync(SupplierContractFormViewModel model, CancellationToken cancellationToken = default) =>
        queries.PopulateOptionsAsync(model, cancellationToken);

    public Task<IReadOnlyList<SupplierContractOptionViewModel>> GetSupplierServicesAsync(int supplierId, CancellationToken cancellationToken = default) =>
        queries.GetSupplierServicesAsync(supplierId, cancellationToken);

    public Task<IReadOnlyList<SupplierContractOptionViewModel>> GetProjectUnitsAsync(int projectId, CancellationToken cancellationToken = default) =>
        queries.GetProjectUnitsAsync(projectId, cancellationToken);

    public async Task<SupplierContractOperationResult> CreateAsync(
        CreateSupplierContractPageViewModel model,
        CancellationToken cancellationToken = default)
    {
        var validation = await ValidateRelationshipsAsync(model, false, cancellationToken);
        if (validation is not null) return SupplierContractOperationResult.Failure(validation);

        if (model.NumberOfPayments > 120 || model.Payments == null || model.Payments.Count != model.NumberOfPayments)
            return SupplierContractOperationResult.Failure("Enter one installment for each payment.");
        if (model.Payments.Any(p => p == null || p.Amount <= 0 || p.Amount > 999999999999.99m
            || decimal.Round(p.Amount, 2) != p.Amount || p.DueDate == default
            || p.BankName?.Length > 200 || p.BankAccountNumber?.Length > 100 || p.ChequeNumber?.Length > 100))
            return SupplierContractOperationResult.Failure("Enter a positive installment amount with up to two decimal places, a due date, and valid bank and cheque details.");
        if (model.Payments.Sum(p => p.Amount) != model.Amount)
            return SupplierContractOperationResult.Failure("Installment amounts must equal the contract amount.");

        string? newAttachmentKey = null;
        try
        {
            if (model.Attachment is not null)
                newAttachmentKey = fileStorage.Save(model.Attachment, "supplier-contracts");
        }
        catch (FileValidationException exception)
        {
            return SupplierContractOperationResult.Failure(exception.Message);
        }

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var contract = unitOfWork.SupplierContractRepository.Add(new Models.Entities.SupplierContract
            {
                SupplierId = model.SupplierId,
                TypeOfServiceId = SelectedServices(model).Cast<int?>().FirstOrDefault(),
                Services = SelectedServices(model).Select(id => new Models.Entities.SupplierContractService { TypeOfServiceId = id }).ToList(),
                ProjectId = model.ProjectId,
                UnitId = model.IsUnitSpecific ? model.UnitId : null,
                CoverageType = model.CoverageType,
                StartDate = model.StartDate.Date,
                EndDate = model.EndDate.Date,
                Amount = model.Amount,
                NOOfPayment = model.NumberOfPayments,
                CopyAtt = newAttachmentKey ?? string.Empty,
                IsClosed = false
            });
            unitOfWork.CommitChanges();

            if (!expenseSchedules.QueueForSupplierContract(contract.Id, model.Payments))
            {
                transaction.Rollback();
                DeleteNewAttachment(newAttachmentKey);
                return SupplierContractOperationResult.Failure("The expense schedule could not be created.");
            }

            unitOfWork.CommitChanges();
            transaction.Commit();
            return SupplierContractOperationResult.Success(contract.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            DeleteNewAttachment(newAttachmentKey);
            logger.LogError(exception,
                "Supplier contract creation rolled back for supplier {SupplierId}", model.SupplierId);
            throw;
        }
    }

    public async Task<SupplierContractOperationResult> EditAsync(
        EditSupplierContractPageViewModel model,
        CancellationToken cancellationToken = default)
    {
        var contract = unitOfWork.SupplierContractRepository.GetWithServices(model.Id);
        if (contract is null || contract.IsDeleted)
            return SupplierContractOperationResult.Failure("Supplier contract was not found.");
        if (contract.SupplierId != model.SupplierId)
            return SupplierContractOperationResult.Failure("The supplier on an existing contract cannot be changed.");

        var existingServices = contract.Services.Select(link => link.TypeOfServiceId).ToHashSet();
        if (existingServices.Count == 0 && contract.TypeOfServiceId.HasValue)
            existingServices.Add(contract.TypeOfServiceId.Value);
        if (!Enum.IsDefined(model.CoverageType)) return SupplierContractOperationResult.Failure("Select a valid coverage type.");
        var selectedServices = SelectedServices(model);

        if (existingServices.Count == 0 && selectedServices.Count > 0)
            return SupplierContractOperationResult.Failure(
                "A service cannot be assigned retroactively to a legacy contract.");

        var validation = await ValidateRelationshipsAsync(
            model,
            allowLegacyUnspecifiedService: existingServices.Count == 0,
            cancellationToken);
        if (validation is not null) return SupplierContractOperationResult.Failure(validation);

        var requestedUnitId = model.IsUnitSpecific ? model.UnitId : null;
        var changesExpenseAttribution = contract.ProjectId != model.ProjectId
                                        || contract.UnitId != requestedUnitId
                                        || !existingServices.SetEquals(selectedServices);
        if (changesExpenseAttribution
            && unitOfWork.ExpensesRepository.HasFinancialPostingHistoryForContract(contract.Id))
            return SupplierContractOperationResult.Failure(ProtectedSourceError);

        string? newAttachmentKey = null;
        try
        {
            if (model.Attachment is not null)
                newAttachmentKey = fileStorage.Save(model.Attachment, "supplier-contracts");
        }
        catch (FileValidationException exception)
        {
            return SupplierContractOperationResult.Failure(exception.Message);
        }

        var oldAttachmentKey = contract.CopyAtt;
        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (changesExpenseAttribution
                && unitOfWork.ExpensesRepository.HasFinancialPostingHistoryForContract(contract.Id))
            {
                transaction.Rollback();
                DeleteNewAttachment(newAttachmentKey);
                return SupplierContractOperationResult.Failure(ProtectedSourceError);
            }

            contract.TypeOfServiceId = selectedServices.Cast<int?>().FirstOrDefault();
            foreach (var link in contract.Services.Where(link => !selectedServices.Contains(link.TypeOfServiceId)).ToList())
                unitOfWork.SupplierContractRepository.RemoveService(link);
            foreach (var id in selectedServices.Where(id => !contract.Services.Any(link => link.TypeOfServiceId == id)))
                contract.Services.Add(new Models.Entities.SupplierContractService { TypeOfServiceId = id });
            contract.ProjectId = model.ProjectId;
            contract.UnitId = requestedUnitId;
            contract.CoverageType = model.CoverageType;
            contract.StartDate = model.StartDate.Date;
            contract.EndDate = model.EndDate.Date;
            contract.Amount = model.Amount;
            contract.IsClosed = model.IsClosed;
            if (newAttachmentKey is not null) contract.CopyAtt = newAttachmentKey;

            var scheduleResult = expenseSchedules.SynchronizeSupplierContractSchedule(
                contract.Id,
                model.NumberOfPayments);
            if (!scheduleResult.Succeeded)
            {
                transaction.Rollback();
                DeleteNewAttachment(newAttachmentKey);
                return SupplierContractOperationResult.Failure(
                    scheduleResult.Error ?? "The expense schedule could not be updated.");
            }

            unitOfWork.CommitChanges();
            transaction.Commit();
            if (newAttachmentKey is not null && !string.IsNullOrWhiteSpace(oldAttachmentKey))
                fileStorage.Delete(oldAttachmentKey);
            return SupplierContractOperationResult.Success(contract.Id);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            DeleteNewAttachment(newAttachmentKey);
            logger.LogError(exception,
                "Supplier contract update rolled back for contract {SupplierContractId}", model.Id);
            throw;
        }
    }

    public SupplierContractOperationResult Close(int contractId)
    {
        if (!unitOfWork.SupplierContractRepository.CloseContract(contractId))
            return SupplierContractOperationResult.Failure("Supplier contract was not found.");
        unitOfWork.CommitChanges();
        return SupplierContractOperationResult.Success(contractId);
    }

    public SupplierContractOperationResult Delete(int contractId)
    {
        if (!unitOfWork.SupplierContractRepository.IsExist(contractId))
            return SupplierContractOperationResult.Failure("Supplier contract was not found.");

        using var transaction = unitOfWork.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            unitOfWork.ExpensesRepository.SoftDeleteForContract(contractId);
            if (!unitOfWork.SupplierContractRepository.SoftDeleteSupplierContract(contractId))
                return SupplierContractOperationResult.Failure("Supplier contract could not be deleted.");
            unitOfWork.CommitChanges();
            transaction.Commit();
            return SupplierContractOperationResult.Success(contractId);
        }
        catch (Exception exception)
        {
            transaction.Rollback();
            logger.LogError(exception,
                "Supplier contract deletion rolled back for contract {SupplierContractId}", contractId);
            throw;
        }
    }

    public Task<string?> GetAttachmentKeyAsync(int contractId, CancellationToken cancellationToken = default) =>
        queries.GetAttachmentKeyAsync(contractId, cancellationToken);

    public List<ViewSupplierContractViewModel> GetSupplierContractToClose(DateTime now, DateTime addMonths) =>
        unitOfWork.SupplierContractRepository.GetSupplierContractToClose(now, addMonths)
            .Select(contract => new ViewSupplierContractViewModel
            {
                SupplierContractId = contract.Id,
                CoverageType = contract.CoverageType,
                StartDate = contract.StartDate,
                EndDate = contract.EndDate,
                Amount = contract.Amount,
                SupplierId = contract.SupplierId,
                Supplier = new ViewModels.Supplier.ViewSupplierViewModel
                {
                    Name = contract.Supplier.Name,
                    PhoneNumber = contract.Supplier.PhoneNumber,
                    PhoneNumber2 = contract.Supplier.PhoneNumber2
                }
            }).ToList();

    private async Task<string?> ValidateRelationshipsAsync(
        SupplierContractFormViewModel model,
        bool allowLegacyUnspecifiedService,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(model.CoverageType)) return "Select a valid coverage type.";
        var selectedServices = SelectedServices(model);
        if (selectedServices.Count == 0 && !allowLegacyUnspecifiedService)
            return "Select a service provided by the supplier.";
        foreach (var serviceId in selectedServices)
            if (!await queries.SupplierOffersServiceAsync(model.SupplierId, serviceId, cancellationToken))
                return "The selected service is not provided by this supplier.";
        if (!await queries.ProjectExistsAsync(model.ProjectId, cancellationToken))
            return "The selected property was not found.";
        if (model.IsUnitSpecific)
        {
            if (!model.UnitId.HasValue)
                return "Select a unit for a unit-specific contract.";
            if (!await queries.UnitBelongsToProjectAsync(model.UnitId.Value, model.ProjectId, cancellationToken))
                return "The selected unit does not belong to the selected property.";
        }
        else if (model.UnitId.HasValue)
        {
            return "A whole-property contract cannot have a unit.";
        }
        if (model.EndDate.Date < model.StartDate.Date)
            return "End Date must be on or after Start Date.";
        if (model.Amount <= 0)
            return "Contract Amount must be greater than zero.";
        if (model.NumberOfPayments < 1)
            return "Number of Payments must be at least one.";
        return null;
    }

    private static List<int> SelectedServices(SupplierContractFormViewModel model) =>
        model.TypeOfServiceIds.Count > 0
            ? model.TypeOfServiceIds.Distinct().Order().ToList()
            : model.TypeOfServiceId.HasValue ? [model.TypeOfServiceId.Value] : [];

    private void DeleteNewAttachment(string? key)
    {
        if (!string.IsNullOrWhiteSpace(key)) fileStorage.Delete(key);
    }
}
