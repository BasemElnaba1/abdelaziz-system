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
        public ProjectManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public ProjectOperationResult CreateNew(CreateProjectViewModel newProject)
        {
            var validation = ValidateProject(newProject, preserveExistingPrimaryOwner: false);
            if (!validation.Succeeded)
            {
                return validation;
            }

            TryGetDesiredProjectOwnerships(newProject.ProjectOwnerships, out var ownerships);
            if (!ProjectUtilityAccountCodec.TrySerialize(
                    newProject.ElectricityAndWaterAccounts,
                    out var utilityAccounts))
            {
                return ProjectOperationResult.Failure(
                    nameof(newProject.ElectricityAndWaterAccounts),
                    "Enter at least one valid electricity and water account.");
            }

            var project = newProject.ProjectViewModelToModel();
            project.ElectricityAndWaterAcoount = utilityAccounts;
            var currentUser = ApplicationUserService.GetUser();
            if (currentUser == null)
            {
                return ProjectOperationResult.Failure(string.Empty,
                    "Your session has expired. Sign in and try again.");
            }

            project.CreatedByUser = currentUser.Id;
            project.UpdatedByUser = currentUser.Id;
            project.OwnerId = ownerships.FirstOrDefault()?.OwnerId;
            project.BankAccountsId = project.OwnerId.HasValue
                ? newProject.BankAccountId
                : null;

            foreach (var ownership in ownerships)
            {
                project.ProjectOwners.Add(new Models.Entities.ProjectOwner
                {
                    OwnerId = ownership.OwnerId,
                    OwnershipPercentage = ownership.Percentage
                });
            }

            _unitOfWork.ProjectRepository.Add(project);
            _unitOfWork.CommitChanges();
            return ProjectOperationResult.Success();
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

        public ProjectOperationResult Edit(EditProjectViewModel project)
        {
            var currentProject = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(project.Id);
            if (currentProject == null)
            {
                return ProjectOperationResult.Failure(string.Empty, "This property no longer exists.");
            }

            project.OwnerId = currentProject.OwnerId;
            var validation = ValidateProject(project, preserveExistingPrimaryOwner: true);
            if (!validation.Succeeded)
            {
                return validation;
            }

            if (!SynchronizeProjectOwnerships(currentProject, project.ProjectOwnerships))
            {
                return ProjectOperationResult.Failure(nameof(project.ProjectOwnerships),
                    "The property ownership could not be updated. Review the selected owners and percentages.");
            }

            if (!ProjectUtilityAccountCodec.TrySerialize(
                    project.ElectricityAndWaterAccounts,
                    out var utilityAccounts))
            {
                return ProjectOperationResult.Failure(
                    nameof(project.ElectricityAndWaterAccounts),
                    "Enter at least one valid electricity and water account.");
            }

            currentProject.Name = project.Name;
            currentProject.Address = project.Address;
            currentProject.ElectricityAndWaterAcoount = utilityAccounts;
            currentProject.Emirates = project.Emirates;
            currentProject.UpdatedDate = DateTime.Now;
            currentProject.NoofUnits = project.NoofUnits;
            currentProject.PlotNo = project.PlotNo;
            currentProject.PrpNo = project.PRPNo;
            currentProject.LandNo = project.LandNo;
            currentProject.TypeOfProject = project.TypeOfProject;
            currentProject.BankAccountsId = currentProject.OwnerId.HasValue
                ? project.BankAccountId
                : null;
            _unitOfWork.ProjectRepository.Edit(currentProject);
            _unitOfWork.CommitChanges();
            return ProjectOperationResult.Success();
        }

        private bool SynchronizeProjectOwnerships(
            Models.Entities.Project project,
            IReadOnlyList<ProjectOwnerEditViewModel>? submittedRows)
        {
            if (!TryGetDesiredProjectOwnerships(submittedRows, out var desired))
            {
                return false;
            }

            var desiredByOwner = desired.ToDictionary(row => row.OwnerId);
            foreach (var existing in project.ProjectOwners.ToList())
            {
                if (!desiredByOwner.TryGetValue(existing.OwnerId, out var replacement))
                {
                    if (project.OwnerId == existing.OwnerId)
                    {
                        project.OwnerId = null;
                        project.Owner = null;
                        project.BankAccountsId = null;
                        project.BankAccounts = null;
                    }

                    _unitOfWork.ProjectRepository.RemoveOwnership(existing);
                    continue;
                }

                existing.OwnershipPercentage = replacement.Percentage;
                desiredByOwner.Remove(existing.OwnerId);
            }

            foreach (var addition in desiredByOwner.Values)
            {
                project.ProjectOwners.Add(new Models.Entities.ProjectOwner
                {
                    ProjectId = project.Id,
                    OwnerId = addition.OwnerId,
                    OwnershipPercentage = addition.Percentage
                });
            }

            return true;
        }

        private bool TryGetDesiredProjectOwnerships(
            IReadOnlyList<ProjectOwnerEditViewModel>? submittedRows,
            out List<SubmittedProjectOwnership> desired)
        {
            var submitted = (submittedRows ?? [])
                .Where(row => row.OwnerId.HasValue || row.OwnershipPercentage.HasValue)
                .ToList();

            if (submitted.Any(row => !row.OwnerId.HasValue
                                     || row.OwnerId.Value <= 0
                                     || !row.OwnershipPercentage.HasValue
                                     || row.OwnershipPercentage.Value < 0.01m
                                     || row.OwnershipPercentage.Value > 100m))
            {
                desired = [];
                return false;
            }

            desired = submitted
                .Select(row => new SubmittedProjectOwnership(
                    row.OwnerId!.Value,
                    row.OwnershipPercentage!.Value))
                .ToList();

            if (desired.Select(row => row.OwnerId).Distinct().Count() != desired.Count
                || desired.Sum(row => row.Percentage) > 100m)
            {
                desired = [];
                return false;
            }

            var validOwnerIds = _unitOfWork.OwnerRepository.GetAllNotDeleted()
                .Select(owner => owner.Id)
                .ToHashSet();
            if (desired.Any(row => !validOwnerIds.Contains(row.OwnerId)))
            {
                desired = [];
                return false;
            }

            return true;
        }

        public EditProjectViewModel? GetForEdit(int id)
        {
            var project = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(id);
            if (project == null)
            {
                return null;
            }

            var utilityAccounts = ProjectUtilityAccountCodec.Deserialize(
                project.ElectricityAndWaterAcoount);

            return new EditProjectViewModel
            {
                Id = project.Id,
                Name = project.Name,
                Address = project.Address,
                Emirates = project.Emirates,
                PRPNo = project.PrpNo,
                PlotNo = project.PlotNo,
                LandNo = project.LandNo,
                ElectricityAndWaterAcoount = utilityAccounts[0],
                ElectricityAndWaterAccounts = utilityAccounts,
                TypeOfProject = project.TypeOfProject,
                NoofUnits = project.NoofUnits,
                UnitsCount = project.UnitsCount,
                OwnerId = project.OwnerId,
                BankAccountId = project.BankAccountsId,
                ProjectOwnerships = project.ProjectOwners
                    .Where(ownership => !ownership.Owner.IsDeleted)
                    .OrderBy(ownership => ownership.Owner.Name)
                    .Select(ownership => new ProjectOwnerEditViewModel
                    {
                        OwnerId = ownership.OwnerId,
                        OwnerName = ownership.Owner.Name,
                        OwnershipPercentage = ownership.OwnershipPercentage,
                        IsExisting = true
                    })
                    .ToList()
            };
        }

        public ViewProjectViewModel? Get(int id)
        {
            if (_unitOfWork.ProjectRepository.IsExist(id))
            {
                var project = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(id);
                var viewModelProject = project.ProjectModelToViewModel();
                viewModelProject.Owner = project.Owner?.OwnerModelToViewModel();
                viewModelProject.BankAccount = project.BankAccounts?.BankAccountModelToViewModel();
                viewModelProject.ProjectOwners = project.ProjectOwners
                    .Where(ownership => !ownership.Owner.IsDeleted)
                    .OrderBy(ownership => ownership.Owner.Name)
                    .Select(ownership => new ProjectOwnerSummaryViewModel
                    {
                        OwnerId = ownership.OwnerId,
                        OwnerName = ownership.Owner.Name,
                        OwnershipPercentage = ownership.OwnershipPercentage
                    })
                    .ToList();
                viewModelProject.RemainingUnits = Math.Max(viewModelProject.NoofUnits - viewModelProject.UnitsCount, 0);
                viewModelProject.AssignedOwnershipPercentage = viewModelProject.ProjectOwners
                    .Sum(ownership => ownership.OwnershipPercentage);
                viewModelProject.RemainingOwnershipPercentage = Math.Max(
                    0,
                    100 - viewModelProject.AssignedOwnershipPercentage);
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
                project.Owner = item.Owner?.OwnerModelToViewModel();
                project.RemainingUnits = Math.Max(project.NoofUnits - project.UnitsCount, 0);
                projectViewModel.Add(project);
            }

            return projectViewModel;
        }

        public ProjectIndexViewModel BuildIndexViewModel()
        {
            var projects = GetAllProjects();
            return new ProjectIndexViewModel(
                projects,
                projects.Select(project => project.Emirates).Distinct().ToList());
        }

        public CreateProjectViewModel BuildCreateViewModel()
        {
            var project = new CreateProjectViewModel
            {
                ProjectOwnerships = [new ProjectOwnerEditViewModel()]
            };
            PrepareCreateViewModel(project);
            return project;
        }

        public void PrepareCreateViewModel(CreateProjectViewModel project)
        {
            PrepareFormOptions(project);
        }

        public void PrepareEditViewModel(EditProjectViewModel project)
        {
            var owners = GetAllOwners();
            PrepareFormOptions(project, owners);

            var ownerNames = owners.ToDictionary(owner => owner.Id, owner => owner.Name);
            var persistedOwnerIds = (Get(project.Id)?.ProjectOwners ?? [])
                .Select(ownership => ownership.OwnerId)
                .ToHashSet();

            foreach (var row in project.ProjectOwnerships ?? [])
            {
                if (!row.OwnerId.HasValue)
                {
                    continue;
                }

                row.OwnerName = ownerNames.GetValueOrDefault(row.OwnerId.Value, "Unknown owner");
                row.IsExisting = persistedOwnerIds.Remove(row.OwnerId.Value);
            }
        }

        private void PrepareFormOptions(
            ViewProjectViewModel project,
            IReadOnlyCollection<ViewOwnerViewModel>? owners = null)
        {
            project.ElectricityAndWaterAccounts ??= [];
            if (project.ElectricityAndWaterAccounts.Count == 0)
            {
                project.ElectricityAndWaterAccounts.Add(string.Empty);
            }

            owners ??= GetAllOwners();
            project.OwnerOptions = owners
                .OrderBy(owner => owner.Name)
                .Select(owner => new ProjectOwnerOptionViewModel
                {
                    OwnerId = owner.Id,
                    Name = owner.Name
                })
                .ToList();
            project.BankAccountOptions = project.OwnerId.HasValue
                ? GetBankAccountsByOwnersId(project.OwnerId.Value).ToList()
                : [];
        }

        private ProjectOperationResult ValidateProject(
            ViewProjectViewModel project,
            bool preserveExistingPrimaryOwner)
        {
            var errors = new List<ProjectOperationError>();
            var validOwnerIds = _unitOfWork.OwnerRepository.GetAllNotDeleted()
                .Select(owner => owner.Id)
                .ToHashSet();
            var selectedOwnerIds = new HashSet<int>();
            decimal submittedTotal = 0;
            var ownershipRows = project.ProjectOwnerships ?? [];

            for (var index = 0; index < ownershipRows.Count; index++)
            {
                var row = ownershipRows[index];
                if (!row.OwnerId.HasValue && !row.OwnershipPercentage.HasValue)
                {
                    continue;
                }

                if (!row.OwnerId.HasValue || !validOwnerIds.Contains(row.OwnerId.Value))
                {
                    errors.Add(new ProjectOperationError(
                        $"ProjectOwnerships[{index}].OwnerId", "Select a valid owner."));
                }
                else if (!selectedOwnerIds.Add(row.OwnerId.Value))
                {
                    errors.Add(new ProjectOperationError(
                        $"ProjectOwnerships[{index}].OwnerId",
                        "The same owner cannot be selected more than once."));
                }

                if (!row.OwnershipPercentage.HasValue)
                {
                    errors.Add(new ProjectOperationError(
                        $"ProjectOwnerships[{index}].OwnershipPercentage",
                        "Enter an ownership percentage."));
                }
                else if (row.OwnershipPercentage.Value is < 0.01m or > 100m)
                {
                    errors.Add(new ProjectOperationError(
                        $"ProjectOwnerships[{index}].OwnershipPercentage",
                        "Ownership percentage must be greater than 0 and no more than 100."));
                }
                else
                {
                    submittedTotal += row.OwnershipPercentage.Value;
                }
            }

            if (submittedTotal > 100m)
            {
                errors.Add(new ProjectOperationError(nameof(project.ProjectOwnerships),
                    "Total project ownership cannot exceed 100%."));
            }

            if (!preserveExistingPrimaryOwner)
            {
                project.OwnerId = ownershipRows
                    .FirstOrDefault(row => row.OwnerId is > 0)
                    ?.OwnerId;
            }

            if (project.BankAccountId.HasValue
                && (!project.OwnerId.HasValue
                    || !_unitOfWork.BankAccountRepository.BelongsToOwner(
                        project.BankAccountId.Value,
                        project.OwnerId.Value)))
            {
                errors.Add(new ProjectOperationError(nameof(project.BankAccountId),
                    "Select a valid bank account for the project's primary owner."));
            }

            return errors.Count == 0
                ? ProjectOperationResult.Success()
                : ProjectOperationResult.Failure(errors);
        }

        private sealed record SubmittedProjectOwnership(int OwnerId, decimal Percentage);
    }
}
