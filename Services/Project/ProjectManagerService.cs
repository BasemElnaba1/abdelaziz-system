using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Project;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.FileStorage;

namespace HossamFullAuth.Services.Project
{
    public class ProjectManagerService : IProjectManagerService
    {
        private readonly IFileStorageService? _fileStorage;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly IBankAccountSelectionService _bankAccountSelectionService;
        public ProjectManagerService(
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            IBankAccountSelectionService bankAccountSelectionService,
            IFileStorageService? fileStorage = null)
        {
            _fileStorage = fileStorage;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _bankAccountSelectionService = bankAccountSelectionService;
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
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
            {
                return ProjectOperationResult.Failure(string.Empty,
                    "Your session has expired. Sign in and try again.");
            }

            project.CreatedByUser = _currentUser.UserId;
            project.UpdatedByUser = _currentUser.UserId;
            project.OwnerId = ownerships.FirstOrDefault()?.OwnerId;
            project.BankAccountsId = newProject.BankAccountId;

            foreach (var ownership in ownerships)
            {
                project.ProjectOwners.Add(new Models.Entities.ProjectOwner
                {
                    OwnerId = ownership.OwnerId,
                    OwnershipPercentage = ownership.Percentage
                });
            }

            try { project.ImagePath = SaveImage(newProject.ImageUpload); }
            catch (Exception error) when (error is FileValidationException or IOException)
            { return ProjectOperationResult.Failure(nameof(newProject.ImageUpload), error.Message); }
            try
            {
                _unitOfWork.ProjectRepository.Add(project);
                _unitOfWork.CommitChanges();
                SyncPropertyBankAccounts(
                    project.Id,
                    newProject.BankAccountId,
                    newProject.CashCollectionAccountId,
                    newProject.AdditionalBankAccountIds);
                _unitOfWork.CommitChanges();
            }
            catch
            {
                DeleteImage(project.ImagePath);
                throw;
            }
            return ProjectOperationResult.Success();
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            if (!_unitOfWork.ProjectRepository.InRelations(id))
            {
                resutl = _unitOfWork.ProjectRepository.SoftDelete(id);
                _unitOfWork.CommitChanges();
            }

            return resutl;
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

            string? newImage;
            try { newImage = SaveImage(project.ImageUpload); }
            catch (Exception error) when (error is FileValidationException or IOException)
            { return ProjectOperationResult.Failure(nameof(project.ImageUpload), error.Message); }
            var oldImage = currentProject.ImagePath;
            currentProject.ImagePath = newImage ?? oldImage;
            currentProject.Name = project.Name;
            currentProject.Address = project.Address;
            currentProject.ElectricityAndWaterAcoount = utilityAccounts;
            currentProject.Emirates = project.Emirates;
            currentProject.UpdatedDate = DateTime.Now;
            currentProject.NoofUnits = project.NoofUnits;
            currentProject.PlotNo = project.PlotNo?.Trim() ?? string.Empty;
            currentProject.PrpNo = project.PRPNo?.Trim() ?? string.Empty;
            currentProject.LandNo = project.LandNo?.Trim() ?? string.Empty;
            currentProject.TypeOfProject = project.TypeOfProject;
            currentProject.BankAccountsId = project.BankAccountId;
            try
            {
                _unitOfWork.ProjectRepository.Edit(currentProject);
                SyncPropertyBankAccounts(
                    currentProject.Id,
                    project.BankAccountId,
                    project.CashCollectionAccountId,
                    project.AdditionalBankAccountIds);
                _unitOfWork.CommitChanges();
            }
            catch
            {
                currentProject.ImagePath = oldImage;
                DeleteImage(newImage);
                throw;
            }
            if (newImage != null) DeleteImage(oldImage);
            return ProjectOperationResult.Success();
        }

        private void SyncPropertyBankAccounts(
            int projectId,
            int? primaryBankAccountId,
            int? cashCollectionAccountId,
            IReadOnlyList<int>? additionalBankAccountIds)
        {
            var set = _unitOfWork.Context.Set<Models.Entities.PropertyBankAccount>();
            var existingRows = set
                .Where(a => !a.IsDeleted && a.ProjectId == projectId)
                .ToList();

            // 1. Sync Bank Accounts (PrimaryBank + Extra)
            var desiredBankIds = new List<int>();
            if (primaryBankAccountId.HasValue && primaryBankAccountId.Value > 0)
                desiredBankIds.Add(primaryBankAccountId.Value);

            if (additionalBankAccountIds != null)
            {
                foreach (var id in additionalBankAccountIds.Where(id => id > 0))
                {
                    if (!desiredBankIds.Contains(id))
                        desiredBankIds.Add(id);
                }
            }

            var existingBankRows = existingRows
                .Where(a => a.AccountType == Models.Enums.PropertyAccountType.Bank)
                .ToList();

            foreach (var row in existingBankRows)
            {
                var keep = desiredBankIds.Contains(row.BankAccountId);
                var isPrimary = primaryBankAccountId.HasValue && row.BankAccountId == primaryBankAccountId.Value;
                row.IsActive = keep;
                row.IsDefault = keep && isPrimary;
                row.RoutingRole = isPrimary ? Models.Enums.RoutingRole.PrimaryBank : Models.Enums.RoutingRole.Extra;
            }

            foreach (var accountId in desiredBankIds)
            {
                if (existingBankRows.Any(r => r.BankAccountId == accountId))
                    continue;

                var ledgerAccount = _unitOfWork.BankAccountRepository.Get(accountId);
                if (ledgerAccount == null
                    || ledgerAccount.IsDeleted
                    || ledgerAccount.AccountType != Models.Enums.PropertyAccountType.Bank)
                    continue;

                var isPrimary = primaryBankAccountId.HasValue && accountId == primaryBankAccountId.Value;
                set.Add(new Models.Entities.PropertyBankAccount
                {
                    ProjectId = projectId,
                    BankAccountId = accountId,
                    AccountType = Models.Enums.PropertyAccountType.Bank,
                    RoutingRole = isPrimary ? Models.Enums.RoutingRole.PrimaryBank : Models.Enums.RoutingRole.Extra,
                    BankName = string.IsNullOrWhiteSpace(ledgerAccount.BankName) ? ledgerAccount.AccountName : ledgerAccount.BankName,
                    AccountName = ledgerAccount.AccountName,
                    AccountNumberOrIban = string.IsNullOrWhiteSpace(ledgerAccount.AccountNumberOrIban) ? $"ACCT-{accountId}" : ledgerAccount.AccountNumberOrIban,
                    Branch = ledgerAccount.Branch ?? string.Empty,
                    IsActive = true,
                    IsDefault = isPrimary
                });
            }

            // 2. Sync Cash Collection Account (at most one active CashCollection per property)
            var existingCashRows = existingRows
                .Where(a => a.AccountType == Models.Enums.PropertyAccountType.Cash)
                .ToList();

            foreach (var row in existingCashRows)
            {
                var keep = cashCollectionAccountId.HasValue && row.BankAccountId == cashCollectionAccountId.Value;
                row.IsActive = keep;
                row.IsDefault = keep;
                row.RoutingRole = Models.Enums.RoutingRole.CashCollection;
            }

            if (cashCollectionAccountId.HasValue
                && cashCollectionAccountId.Value > 0
                && !existingCashRows.Any(r => r.BankAccountId == cashCollectionAccountId.Value))
            {
                var cashLedger = _unitOfWork.BankAccountRepository.Get(cashCollectionAccountId.Value);
                if (cashLedger != null
                    && !cashLedger.IsDeleted
                    && cashLedger.AccountType == Models.Enums.PropertyAccountType.Cash)
                {
                    set.Add(new Models.Entities.PropertyBankAccount
                    {
                        ProjectId = projectId,
                        BankAccountId = cashLedger.Id,
                        AccountType = Models.Enums.PropertyAccountType.Cash,
                        RoutingRole = Models.Enums.RoutingRole.CashCollection,
                        BankName = "Cash",
                        AccountName = cashLedger.AccountName,
                        AccountNumberOrIban = string.Empty,
                        Branch = string.Empty,
                        IsActive = true,
                        IsDefault = true
                    });
                }
            }
        }

        private string? SaveImage(IFormFile? file)
        {
            if (file == null) return null;
            if (file.Length <= 0 || file.Length > 5 * 1024 * 1024)
                throw new FileValidationException("Choose an image between 1 byte and 5 MB.");
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(Path.GetExtension(file.FileName), StringComparer.OrdinalIgnoreCase))
                throw new FileValidationException("Choose a JPG, JPEG, PNG or WebP image.");
            return (_fileStorage ?? throw new IOException("Image storage is unavailable. Please try again.")).Save(file, "property-images");
        }

        private void DeleteImage(string? key)
        {
            // Only generated property images are owned by this module; retain legacy/shared attachments.
            if (key?.StartsWith("property-images/", StringComparison.Ordinal) == true)
                _fileStorage?.Delete(key);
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
                ImagePath = project.ImagePath,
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
                CashCollectionAccountId = _unitOfWork.Context.Set<Models.Entities.PropertyBankAccount>()
                    .Where(a => !a.IsDeleted && a.ProjectId == id && a.IsActive && a.RoutingRole == Models.Enums.RoutingRole.CashCollection)
                    .OrderBy(a => a.Id)
                    .Select(a => (int?)a.BankAccountId)
                    .FirstOrDefault(),
                AdditionalBankAccountIds = _unitOfWork.Context.Set<Models.Entities.PropertyBankAccount>()
                    .Where(a => !a.IsDeleted && a.ProjectId == id && a.IsActive
                        && a.RoutingRole == Models.Enums.RoutingRole.Extra
                        && a.AccountType == Models.Enums.PropertyAccountType.Bank
                        && a.BankAccountId != project.BankAccountsId)
                    .OrderBy(a => a.Id)
                    .Select(a => a.BankAccountId)
                    .ToList(),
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
            project.ImagePath = _unitOfWork.ProjectRepository.GetProjectIncludeOwner(project.Id)?.ImagePath;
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
            var allAccounts = _unitOfWork.Context.Set<Models.Entities.BankAccounts>()
                .Where(a => !a.IsDeleted)
                .OrderBy(a => a.AccountName)
                .Select(account => new ViewModels.Account.ViewAccountViewModel
                {
                    Id = account.Id,
                    AccountName = account.AccountName,
                    AccountValue = account.AccountValue,
                    AccountType = account.AccountType,
                    BankName = account.BankName,
                    AccountNumberOrIban = account.AccountNumberOrIban,
                    Branch = account.Branch
                })
                .ToList();

            var takenCashAccountIds = _unitOfWork.Context.Set<Models.Entities.PropertyBankAccount>()
                .Where(a => !a.IsDeleted && a.IsActive && a.RoutingRole == Models.Enums.RoutingRole.CashCollection && a.ProjectId != project.Id)
                .Select(a => a.BankAccountId)
                .ToHashSet();

            project.BankAccountOptions = allAccounts;
            project.BankOnlyAccountOptions = allAccounts
                .Where(a => a.AccountType == Models.Enums.PropertyAccountType.Bank)
                .ToList();
            project.CashAccountOptions = allAccounts
                .Where(a => a.AccountType == Models.Enums.PropertyAccountType.Cash && !takenCashAccountIds.Contains(a.Id))
                .ToList();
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

            var allBankAccounts = _unitOfWork.Context.Set<Models.Entities.BankAccounts>()
                .Where(a => !a.IsDeleted)
                .Select(a => new { a.Id, a.AccountType })
                .ToDictionary(a => a.Id, a => a.AccountType);

            if (!project.BankAccountId.HasValue
                || !allBankAccounts.TryGetValue(project.BankAccountId.Value, out var primaryType)
                || primaryType != Models.Enums.PropertyAccountType.Bank)
            {
                errors.Add(new ProjectOperationError(nameof(project.BankAccountId),
                    "Select a valid Bank Account as the Primary Bank Account."));
            }

            if (project.CashCollectionAccountId.HasValue && project.CashCollectionAccountId.Value > 0)
            {
                if (!allBankAccounts.TryGetValue(project.CashCollectionAccountId.Value, out var cashType)
                    || cashType != Models.Enums.PropertyAccountType.Cash)
                {
                    errors.Add(new ProjectOperationError(nameof(project.CashCollectionAccountId),
                        "Select a valid Cash Box account for Cash Collection."));
                }
                else
                {
                    var assignedElsewhere = _unitOfWork.Context.Set<Models.Entities.PropertyBankAccount>()
                        .Any(a => !a.IsDeleted
                            && a.IsActive
                            && a.RoutingRole == Models.Enums.RoutingRole.CashCollection
                            && a.BankAccountId == project.CashCollectionAccountId.Value
                            && a.ProjectId != project.Id);
                    if (assignedElsewhere)
                    {
                        errors.Add(new ProjectOperationError(nameof(project.CashCollectionAccountId),
                            "This Cash Box is already assigned to another property. Each Cash Box can belong to at most one property."));
                    }
                }
            }

            if (project.AdditionalBankAccountIds != null)
            {
                foreach (var extraId in project.AdditionalBankAccountIds.Where(id => id > 0))
                {
                    if (!allBankAccounts.TryGetValue(extraId, out var extraType)
                        || extraType != Models.Enums.PropertyAccountType.Bank)
                    {
                        errors.Add(new ProjectOperationError(nameof(project.AdditionalBankAccountIds),
                            "Additional accounts must be Bank accounts (not Cash Boxes)."));
                        break;
                    }
                }
            }

            return errors.Count == 0
                ? ProjectOperationResult.Success()
                : ProjectOperationResult.Failure(errors);
        }

        private sealed record SubmittedProjectOwnership(int OwnerId, decimal Percentage);
    }
}
