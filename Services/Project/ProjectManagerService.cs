using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Project
{
    public class ProjectManagerService : IProjectManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public ProjectManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateProjectViewModel newProject)
        {
            var project = newProject.ProjectViewModelToModel();
            project.Owner = _unitOfWork.OwnerRepository.Get(newProject.OwnerId);
            _unitOfWork.ProjectRepository.Add(project);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            if (!_unitOfWork.ProjectRepository.InRelations(id))
            {
                resutl = _unitOfWork.ProjectRepository.Remove(id);
                _unitOfWork.CommitChanges();
            }

            return resutl;
        }

        public IEnumerable<ViewAccountViewModel> GetBankAccountsByOwnersId(int id)
        {
            return _unitOfWork.BankAccountRepository.GetAllByOwnerId(id).Select(l => l.BankAccountModelToViewModel());
        }

        public void Edit(EditProjectViewModel project)
        {
            var currentProject = _unitOfWork.ProjectRepository.Get(project.Id);
            currentProject.Name = project.Name;
            currentProject.Owner = _unitOfWork.OwnerRepository.Get(project.OwnerId);
            currentProject.OwnerId = project.OwnerId;
            currentProject.Address = project.Address;
            currentProject.ElectricityAndWaterAcoount = project.ElectricityAndWaterAcoount;
            currentProject.Emirates = project.Emirates;
            currentProject.UpdatedDate = DateTime.Now;
            currentProject.NoofUnits = project.NoofUnits;
            currentProject.PlotNo = project.PlotNo;
            currentProject.PrpNo = project.PRPNo;
            currentProject.LandNo = project.LandNo;
            currentProject.TypeOfProject = project.TypeOfProject;
            currentProject.BankAccountsId = project.BankAccountId;
            _unitOfWork.ProjectRepository.Edit(currentProject);
            _unitOfWork.CommitChanges();
        }

        public ViewProjectViewModel Get(int id)
        {
            if (_unitOfWork.ProjectRepository.IsExist(id))
            {
                var project = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(id);
                var viewModelProject = project.ProjectModelToViewModel();
                viewModelProject.Owner = project.Owner.OwnerModelToViewModel();
                viewModelProject.BankAccount = project.BankAccounts.BankAccountModelToViewModel();
                return viewModelProject;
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


        public List<ViewProjectViewModel> GetAllProjects()
        {
            var projects = _unitOfWork.ProjectRepository.GetAllIncludeOwners();
            List<ViewProjectViewModel> projectViewModel = new List<ViewProjectViewModel>();
            foreach (var item in projects)
            {
                var project = item.ProjectModelToViewModel();
                project.Owner = item.Owner.OwnerModelToViewModel();
                projectViewModel.Add(project);
            }

            return projectViewModel;
        }
    }
}
