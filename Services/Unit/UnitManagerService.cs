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
        private readonly ICurrentUser _currentUser;

        public UnitManagerService(IUnitOfWork unitOfWork, ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public UnitOperationResult CreateNew(CreateUnitViewModel unit)
        {
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            {
                return UnitOperationResult.Failure(string.Empty,
                    "Your session has expired. Sign in and try again.");
            }

            if (!unit.IndividualUnit)
            {
                var selectedProject = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                if (selectedProject == null || selectedProject.IsDeleted)
                {
                    return UnitOperationResult.Failure(nameof(unit.ProjectId), "Select a valid property.");
                }

                if (selectedProject.UnitsCount >= selectedProject.NoofUnits)
                {
                    return UnitOperationResult.Failure(nameof(unit.ProjectId),
                        "This property has reached its configured unit capacity.");
                }
            }

            unit.State = UnitState.Vacant;
            switch (unit.IndividualUnit)
            {
                case true:
                    var temppProject = _unitOfWork.ProjectRepository.Add(new Models.Entities.Project()
                    {
                        Id = 0,
                        Address = unit.Address ?? string.Empty,
                        ElectricityAndWaterAcoount = unit.ElectricityAndWaterAcoount ?? string.Empty,
                        Emirates = unit.Emirates,
                        Name = unit.Name,
                        OwnerId = unit.OwnerId,
                        Owner = _unitOfWork.OwnerRepository.Get(unit.OwnerId),
                        PlotNo = unit.PlotNo ?? string.Empty,
                        LandNo = unit.LandNo ?? string.Empty,
                        PrpNo = unit.PremiseNo,
                        NoofUnits = 1,
                        UnitsCount = 1,
                        TypeOfProject = TypeOfProject.Building,
                        BankAccountsId = unit.BankAccountId,
                        CreatedByUser = _currentUser.UserId,
                        UpdatedByUser = _currentUser.UserId
                    });
                    var tempunit = unit.UnitViewModelToModel();
                    tempunit.CreatedByUser = _currentUser.UserId;
                    tempunit.UpdatedByUser = _currentUser.UserId;
                    tempunit.Project = temppProject;
                    _unitOfWork.UnitRepository.Add(tempunit);
                    break;
                case false:
                    var tempProject = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                    var tempUnit = unit.UnitViewModelToModel();
                    tempUnit.CreatedByUser = _currentUser.UserId;
                    tempUnit.UpdatedByUser = _currentUser.UserId;
                    tempUnit.Project = tempProject;
                    _unitOfWork.UnitRepository.Add(tempUnit);
                    tempProject.UnitsCount++;
                    break;
            }

            _unitOfWork.CommitChanges();
            return UnitOperationResult.Success();
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            var unit = _unitOfWork.UnitRepository.Get(id);
            if (unit != null && unit.State == UnitState.Vacant)
            {

                resutl = _unitOfWork.UnitRepository.SoftDelete(id);
                _unitOfWork.CommitChanges();
                var project = _unitOfWork.ProjectRepository.Get(unit.ProjectId);
                if (project != null)
                {
                    project.UnitsCount = project.UnitsCount != 0 ? project.UnitsCount - 1 : 0;
                    _unitOfWork.CommitChanges();
                }
            }

            return resutl;
        }

        public UnitOperationResult Edit(EditUnitViewModel unit)
        {
            var currentUnit = _unitOfWork.UnitRepository.Get(unit.Id);
            if (currentUnit == null || currentUnit.IsDeleted)
            {
                return UnitOperationResult.Failure(string.Empty, "This unit no longer exists.");
            }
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
            return UnitOperationResult.Success();
        }

        public ViewUnitViewModel? Get(int id)
        {
            var unit = _unitOfWork.UnitRepository.GetIncludeProjectAndOwner(id);
            if (unit != null)
            {
                var unitViewModel = unit.UnitModelToViewModel();
                unitViewModel.Project = unit.Project.ProjectModelToViewModel();
                unitViewModel.Project.Owner = unit.Project.Owner?.OwnerModelToViewModel();
                if (unitViewModel.State == UnitState.Occupied)
                {
                    var today = DateTime.Today;
                    unitViewModel.ScheduledAvailableDate = _unitOfWork.Context.Set<Models.Entities.Contract>()
                        .Where(c => !c.IsDeleted
                                    && c.ContractState == ContractState.EarlyTerminated
                                    && c.ActualTerminationDate.HasValue
                                    && c.ActualTerminationDate.Value >= today.AddDays(1)
                                    && (c.UnitId == unit.Id
                                        || _unitOfWork.Context.Set<Models.Entities.MultiUnit>()
                                            .Any(m => !m.IsDeleted && m.ContractId == c.Id && m.UnitId == unit.Id)))
                        .OrderBy(c => c.ActualTerminationDate)
                        .Select(c => c.ActualTerminationDate)
                        .FirstOrDefault();
                }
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
            return _unitOfWork.BankAccountRepository.GetAllNotDeleted()
                .Where(account => !account.IsDeleted)
                .Select(account => account.BankAccountModelToViewModel());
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
                tempUnit.Project.Owner = item.Project.Owner?.OwnerModelToViewModel();
                unitViewModel.Add(tempUnit);
            }

            return unitViewModel;
        }

        public UnitIndexViewModel? BuildIndexViewModel(int? propertyId)
        {
            if (!propertyId.HasValue)
            {
                var allUnits = GetAllUnits();
                var allFloors = allUnits.Select(unit => unit.FloorNo)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(value => value).ToList();
                var allProperties = allUnits.Where(unit => unit.Project != null)
                    .Select(unit => unit.Project!).DistinctBy(project => project.Id)
                    .OrderBy(project => project.Name).ToList();
                return new UnitIndexViewModel(
                    null,
                    allUnits,
                    1,
                    allFloors,
                    allProperties,
                    new UnitSummaryViewModel(
                        allUnits.Count,
                        allUnits.Count(unit => unit.State == UnitState.Occupied),
                        allUnits.Count(unit => unit.State == UnitState.Vacant),
                        allFloors.Count));
            }

            var property = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(propertyId.Value);
            if (property == null || property.IsDeleted)
            {
                return null;
            }

            var propertyModel = property.ProjectModelToViewModel();
            propertyModel.Owner = property.Owner?.OwnerModelToViewModel();
            var units = _unitOfWork.UnitRepository.GetAllUnitbyProjectId(propertyId.Value)
                .Select(item =>
                {
                    var model = item.UnitModelToViewModel();
                    model.Project = propertyModel;
                    return model;
                })
                .ToList();
            var floors = units.Select(unit => unit.FloorNo)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value)
                .ToList();
            var properties = units.Where(unit => unit.Project != null)
                .Select(unit => unit.Project!)
                .DistinctBy(project => project.Id)
                .OrderBy(project => project.Name)
                .ToList();
            var remainingCapacity = propertyModel == null
                ? 1
                : Math.Max(propertyModel.NoofUnits - propertyModel.UnitsCount, 0);
            return new UnitIndexViewModel(
                propertyModel,
                units,
                remainingCapacity,
                floors,
                properties,
                new UnitSummaryViewModel(
                    units.Count,
                    units.Count(unit => unit.State == UnitState.Occupied),
                    units.Count(unit => unit.State == UnitState.Vacant),
                    floors.Count));
        }

        public CreateUnitViewModel? BuildCreateViewModel(int? propertyId)
        {
            var model = new CreateUnitViewModel { ProjectId = propertyId ?? 0 };
            PrepareCreateViewModel(model);
            return model.ProjectOptions.Count == 0 && model.Project == null ? null : model;
        }

        public void PrepareCreateViewModel(CreateUnitViewModel unit)
        {
            unit.ProjectOptions = GetAllProjects();
            unit.Project = unit.ProjectId > 0 ? GetProject(unit.ProjectId) : null;
        }

        public UnitProjectDetailsOptions BuildProjectDetailsOptions()
        {
            var owners = GetAllOwners();
            var firstOwnerId = owners.FirstOrDefault()?.Id;
            return new UnitProjectDetailsOptions(
                owners,
                GetAllProjects(),
                firstOwnerId.HasValue
                    ? GetBankAccountsByOwnersId(firstOwnerId.Value).ToList()
                    : []);
        }

        private ViewProjectViewModel? GetProject(int id)
        {
            var project = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(id);
            if (project == null || project.IsDeleted)
            {
                return null;
            }

            var model = project.ProjectModelToViewModel();
            model.Owner = project.Owner?.OwnerModelToViewModel();
            return model;
        }
    }
}
