using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Unit;
using HossamFullAuth.ViewModels.UnitHistory;

namespace HossamFullAuth.Services.Unit
{
    public class UnitManagerService : IUnitManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public UnitManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateUnitViewModel unit)
        {
            Models.Entities.Project project;
            switch (unit.IndividualUnit)
            {
                case true:
                    var temppProject = _unitOfWork.ProjectRepository.Add(new Models.Entities.Project()
                    {
                        Id = 0,
                        Address = unit.Address,
                        ElectricityAndWaterAcoount = unit.ElectricityAndWaterAcoount,
                        Emirates = unit.Emirates,
                        Name = unit.Name,
                        OwnerId = unit.OwnerId,
                        Owner = _unitOfWork.OwnerRepository.Get(unit.OwnerId),
                        PlotNo = unit.PlotNo,
                        LandNo = unit.LandNo,
                        PrpNo = unit.PremiseNo,
                        NoofUnits = 1,
                        UnitsCount = 1,
                        TypeOfProject = TypeOfProject.Building,
                       BankAccountsId = unit.BankAccountId
                    });
                    var tempunit = unit.UnitViewModelToModel();
                    tempunit.Project = temppProject;
                    _unitOfWork.UnitRepository.Add(tempunit);
                    _unitOfWork.CommitChanges();
                    break;
                case false:
                    var tempProject = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                    var tempUnit = unit.UnitViewModelToModel();
                    tempUnit.Project = tempProject;
                    _unitOfWork.UnitRepository.Add(tempUnit);
                    _unitOfWork.CommitChanges();
                    project = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                    project.UnitsCount = project.UnitsCount + 1;
                    _unitOfWork.CommitChanges();
                    break;
            }

            return true;
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            var unit = _unitOfWork.UnitRepository.Get(id);
            if (unit.State == UnitState.Vacant)
            {

                resutl = _unitOfWork.UnitRepository.Remove(id);
                _unitOfWork.CommitChanges();
                var project = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                project.UnitsCount = project.UnitsCount != 0 ? project.UnitsCount - 1 : 0;
                _unitOfWork.CommitChanges();
            }

            return resutl;
        }

        public void Edit(EditUnitViewModel unit)
        {
            var currentUnit = _unitOfWork.UnitRepository.Get(unit.Id);
            currentUnit.FloorNo = unit.FloorNo;
            currentUnit.Name = unit.Name;
            currentUnit.NumberOfRooms = unit.NumberOfRooms;
            currentUnit.PremiseNo = unit.PremiseNo;
            currentUnit.ProjectId = currentUnit.ProjectId;
            currentUnit.State = unit.State;
            currentUnit.TawtheeqNo = unit.TawtheeqNo;
            currentUnit.TypeOfUnit = unit.TypeOfUnit;
            currentUnit.UpdatedDate = DateTime.Now;
            _unitOfWork.UnitRepository.Edit(currentUnit);
            _unitOfWork.CommitChanges();
        }

        public ViewUnitViewModel Get(int id)
        {
            var unit = _unitOfWork.UnitRepository.GetIncludeProjectAndOwner(id);
            if (unit != null)
            {
                var unitViewModel = unit.UnitModelToViewModel();
                unitViewModel.Project = unit.Project.ProjectModelToViewModel();
                unitViewModel.Project.Owner = unit.Project.Owner.OwnerModelToViewModel();
                return unitViewModel;
            }

            return null;
        }

        public List<ViewOwnerViewModel> GetAllOwners()
        {
            var owners = _unitOfWork.OwnerRepository.GetAllNotDeleted();
            List<ViewOwnerViewModel> ownerViewModel = new List<ViewOwnerViewModel>();
            foreach (var item in owners)
            {
                ownerViewModel.Add(item.OwnerModelToViewModel());
            }

            return ownerViewModel;
        }

        public List<ViewUnitHistoryViewModel> GetUnitHistory(int id)
        {
            return _unitOfWork.UnitHistoryRepository.GetByUnitId(id).Select(o => o.UnitHistoryModelToViewModel())
                .ToList();
        }

        public IEnumerable<ViewAccountViewModel> GetBankAccountsByOwnersId(int id)
        {
            return _unitOfWork.BankAccountRepository.GetAllByOwnerId(id).Select(l=>l.BankAccountModelToViewModel());
        }

        public List<ViewProjectViewModel> GetAllProjects()
        {
            var projects = _unitOfWork.ProjectRepository.GetAllNotDeleted();
            List<ViewProjectViewModel> projectsViewModel = new List<ViewProjectViewModel>();
            foreach (var item in projects)
            {
                if (item.NoofUnits != item.UnitsCount)
                {
                    projectsViewModel.Add(item.ProjectModelToViewModel());
                }
            }

            return projectsViewModel;
        }

        public List<ViewUnitViewModel> GetAllUnits()
        {
            var units = _unitOfWork.UnitRepository.GetAllNotDeletedIncludeProjectAndOwner();
            List<ViewUnitViewModel> unitViewModel = new List<ViewUnitViewModel>();
            foreach (var item in units)
            {
                var tempUnit = item.UnitModelToViewModel();
                tempUnit.Project = item.Project.ProjectModelToViewModel();
                tempUnit.Project.Owner = item.Project.Owner.OwnerModelToViewModel();
                unitViewModel.Add(tempUnit);
            }

            return unitViewModel;
        }
    }
}