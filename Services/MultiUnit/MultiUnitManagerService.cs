using System;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.MultiUnit;
using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Unit;

namespace HossamFullAuth.Services.MultiUnit
{
    public class MultiUnitManagerService : IMultiUnitManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public MultiUnitManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public MultiUnitOperationResult CreateNew(ViewMultiUnitViewModel newMultiUnit)
        {
            var unit = _unitOfWork.UnitRepository.Get(newMultiUnit.UnitId);
            var contract = _unitOfWork.ContractRepository.Get(newMultiUnit.ContractId);
            if (contract == null || contract.IsDeleted || contract.ContractState != ContractState.New)
            {
                return MultiUnitOperationResult.Failure(nameof(newMultiUnit.ContractId),
                    "Select an active contract.");
            }

            if (unit == null || unit.IsDeleted || unit.State != UnitState.Vacant)
            {
                return MultiUnitOperationResult.Failure(nameof(newMultiUnit.UnitId),
                    "Select an available unit.");
            }

            unit.State = UnitState.Occupied;
            _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
            {
                Id = 0,
                UnitId = newMultiUnit.UnitId,
                Unit = unit,
                Date = contract.StartDate,
                State = UnitState.Occupied
            });
            _unitOfWork.MultiUnitRepository.Add(newMultiUnit.MultiUnitViewModelToModel());
            _unitOfWork.CommitChanges();
            return MultiUnitOperationResult.Success(contract.Id);
        }

        public MultiUnitOperationResult Delete(int id)
        {
            var temp = _unitOfWork.MultiUnitRepository.Get(id);
            if (temp != null)
            {
                var unit = _unitOfWork.UnitRepository.Get(temp.UnitId);
                if (unit == null)
                {
                    return MultiUnitOperationResult.Failure(string.Empty,
                        "The linked unit no longer exists.");
                }

                unit.State = UnitState.Vacant;
                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                {
                    Id = 0,
                    UnitId = temp.UnitId,
                    Unit = unit,
                    Date = DateTime.Now,
                    State = UnitState.Vacant
                });
                _unitOfWork.MultiUnitRepository.SoftDelete(id);
                return _unitOfWork.CommitChanges() > 0
                    ? MultiUnitOperationResult.Success(temp.ContractId)
                    : MultiUnitOperationResult.Failure(string.Empty, "The unit could not be removed.");
            }

            return MultiUnitOperationResult.Failure(string.Empty, "The linked unit no longer exists.");
        }

        public List<ViewMultiUnitViewModel> GetAllUnitsByContractId(int id)
        {
            var multiUnits = _unitOfWork.MultiUnitRepository.GetAllUnitsByContractId(id);
            List<ViewMultiUnitViewModel> multiUnitViewModel = new List<ViewMultiUnitViewModel>();
            foreach (var item in multiUnits)
            {
                var temp = item.MultiUnitModelToViewModel();
                temp.Unit = item.Unit.UnitModelToViewModel();
                temp.Unit.Project = item.Unit.Project.ProjectModelToViewModel();
                if (item.Unit.Project.Owner != null)
                {
                    temp.Unit.Project.Owner = item.Unit.Project.Owner.OwnerModelToViewModel();
                }
                multiUnitViewModel.Add(temp);
            }

            return multiUnitViewModel;
        }


        public ViewMultiUnitViewModel? Get(int id)
        {
            return _unitOfWork.MultiUnitRepository.Get(id)?.MultiUnitModelToViewModel();
        }

        public List<ViewMultiUnitViewModel> GetAllMultiUnits()
        {
            var multiUnits = _unitOfWork.MultiUnitRepository.GetRecentMultiUnits();
            List<ViewMultiUnitViewModel> multiUnitViewModel = new List<ViewMultiUnitViewModel>();
            foreach (var item in multiUnits)
            {
                var temp = item.MultiUnitModelToViewModel();
                temp.Contract = item.Contract.ContractModelToViewModel();
                temp.Unit = item.Unit.UnitModelToViewModel();
                multiUnitViewModel.Add(temp);
            }

            return multiUnitViewModel;
        }

        public ViewMultiUnitViewModel? BuildAddViewModel(int contractId)
        {
            var contract = _unitOfWork.ContractRepository.Get(contractId);
            if (contract == null || contract.IsDeleted || contract.ContractState != ContractState.New)
            {
                return null;
            }

            var model = new ViewMultiUnitViewModel { ContractId = contractId };
            PrepareAddViewModel(model);
            return model;
        }

        public void PrepareAddViewModel(ViewMultiUnitViewModel viewModel)
        {
            var projects = _unitOfWork.ProjectRepository.GetAllProjectHavingEmptyUnits()
                .Select(project => project.ProjectModelToViewModel())
                .ToList();
            viewModel.ProjectOptions = projects;
            var firstProjectId = projects.FirstOrDefault()?.Id;
            viewModel.UnitOptions = firstProjectId.HasValue
                ? _unitOfWork.UnitRepository.GetAllEmptyUnit(firstProjectId.Value)
                    .Select(unit => unit.UnitModelToViewModel())
                    .ToList()
                : [];
        }
    }
}
