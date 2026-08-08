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

        public MultiUnitManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(ViewMultiUnitViewModel newMultiUnit)
        {
            var unit = _unitOfWork.UnitRepository.Get(newMultiUnit.UnitId);
            var contract = _unitOfWork.ContractRepository.Get(newMultiUnit.ContractId);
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
            return true;
        }

        public bool Delete(int id)
        {
            var temp = _unitOfWork.MultiUnitRepository.Get(id);
            if (temp != null)
            {
                var unit = _unitOfWork.UnitRepository.Get(temp.UnitId);
                unit.State = UnitState.Vacant;
                _unitOfWork.UnitHistoryRepository.Add(new Models.Entities.UnitHistory()
                {
                    Id = 0,
                    UnitId = temp.UnitId,
                    Unit = unit,
                    Date = DateTime.Now,
                    State = UnitState.Vacant
                });
                _unitOfWork.MultiUnitRepository.Remove(id);
                return _unitOfWork.CommitChanges() > 0;
            }

            return false;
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
                temp.Unit.Project.Owner = item.Unit.Project.Owner.OwnerModelToViewModel();
                multiUnitViewModel.Add(temp);
            }

            return multiUnitViewModel;
        }


        public ViewMultiUnitViewModel Get(int id)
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
    }
}
