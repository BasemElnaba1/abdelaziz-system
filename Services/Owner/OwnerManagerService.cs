using System.ComponentModel.DataAnnotations;
using System.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Dashboard;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Owner;

public class OwnerManagerService : IOwnerManagerService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOwnerIncomeService _ownerIncomeService;
    private readonly UserManager<Users> _userManager;
    private readonly ILogger<OwnerManagerService> _logger;
    private readonly ICurrentUser _currentUser;
    private readonly HossamFullAuth.Data.AppDbContext? _context;
    private readonly HossamFullAuth.Services.Pagination.ListPagination? _pagination;

    public OwnerManagerService(
        IUnitOfWork unitOfWork,
        IOwnerIncomeService ownerIncomeService,
        UserManager<Users> userManager,
        ILogger<OwnerManagerService> logger,
        ICurrentUser currentUser, HossamFullAuth.Data.AppDbContext? context = null,
        HossamFullAuth.Services.Pagination.ListPagination? pagination = null)
    {
        _unitOfWork = unitOfWork;
        _ownerIncomeService = ownerIncomeService;
        _userManager = userManager;
        _logger = logger;
        _currentUser = currentUser;
        _context = context;
        _pagination = pagination;
    }

    public async Task<OwnerOperationResult> CreateNew(CreateOwnerViewModel newOwner)
    {
        var errors = new List<OwnerOperationError>();
        ValidatePortalInput(newOwner.EnablePortalAccess, newOwner.PortalEmail, errors);
        if (errors.Count > 0)
        {
            return Failed(errors);
        }

        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            return Failed(new OwnerOperationError(string.Empty, "Your session has expired. Sign in and try again."));
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            Users? portalUser = null;

            if (newOwner.EnablePortalAccess)
            {
                var email = newOwner.PortalEmail!.Trim();
                var duplicate = await FindIdentityAccount(email);
                if (duplicate != null)
                {
                    errors.Add(new OwnerOperationError(nameof(newOwner.PortalEmail),
                        "An Identity account already uses this email. It cannot be linked to another owner."));
                }
            }

            if (errors.Count > 0)
            {
                await transaction.RollbackAsync();
                return Failed(errors);
            }

            // Preserve the existing Owner creation path and extend the same unit of work.
            var owner = newOwner.OwnerViewModelToModel();
            owner.CreatedByUser = _currentUser.UserId;
            owner.UpdatedByUser = _currentUser.UserId;
            owner.PortalAccessEnabled = newOwner.EnablePortalAccess;
            _unitOfWork.OwnerRepository.Add(owner);
            _unitOfWork.CommitChanges();

            if (newOwner.EnablePortalAccess)
            {
                portalUser = new Users
                {
                    FullName = owner.Name,
                    Email = newOwner.PortalEmail!.Trim(),
                    UserName = newOwner.PortalEmail.Trim(),
                    EmailConfirmed = false,
                    LockoutEnabled = true,
                    LockoutEnd = DateTimeOffset.MaxValue,
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var createResult = await _userManager.CreateAsync(portalUser);
                if (!createResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    return IdentityFailure(nameof(newOwner.PortalEmail), createResult);
                }

                var roleResult = await _userManager.AddToRoleAsync(portalUser, ApplicationRoles.Owner);
                if (!roleResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    return IdentityFailure(string.Empty, roleResult);
                }

                owner.ApplicationUserId = portalUser.Id;
            }

            _unitOfWork.CommitChanges();
            var token = portalUser == null
                ? null
                : await _userManager.GeneratePasswordResetTokenAsync(portalUser);
            await transaction.CommitAsync();

            return new OwnerOperationResult
            {
                Succeeded = true,
                OwnerId = owner.Id,
                ActivationUserId = portalUser?.Id,
                ActivationToken = token
            };
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            _logger.LogWarning(exception, "Creating an owner failed because the persisted data changed.");
            return Failed(new OwnerOperationError(string.Empty,
                "The owner could not be saved because one of the selected records changed. Review the form and try again."));
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync();
            _logger.LogError(exception, "Creating an owner failed and the transaction was rolled back.");
            return Failed(new OwnerOperationError(string.Empty,
                "The owner could not be saved. No changes were committed. Try again."));
        }
    }

    public async Task<OwnerOperationResult> Edit(EditOwnerViewModel owner)
    {
        var errors = new List<OwnerOperationError>();
        ValidatePortalInput(owner.EnablePortalAccess, owner.PortalEmail, errors);
        if (errors.Count > 0)
        {
            return Failed(errors);
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var currentOwner = await _unitOfWork.OwnerRepository.GetWithPortalAccountAsync(owner.Id);

            if (currentOwner == null)
            {
                await transaction.RollbackAsync();
                return Failed(new OwnerOperationError(string.Empty, "The owner no longer exists."));
            }

            currentOwner.Name = owner.Name;
            currentOwner.TrnNo = owner.TrnNo;
            currentOwner.PhoneNo = owner.PhoneNumber;
            currentOwner.Address = owner.Address;
            currentOwner.OfficeNumber = owner.OfficeNumber;
            _unitOfWork.OwnerRepository.Edit(currentOwner);

            Users? activationUser = null;
            var portalResult = await UpdatePortalAccess(currentOwner, owner);
            if (portalResult.Errors.Count > 0)
            {
                await transaction.RollbackAsync();
                return portalResult;
            }

            if (!string.IsNullOrWhiteSpace(portalResult.ActivationUserId))
            {
                activationUser = await _userManager.FindByIdAsync(portalResult.ActivationUserId);
            }

            _unitOfWork.CommitChanges();
            var token = activationUser == null
                ? null
                : await _userManager.GeneratePasswordResetTokenAsync(activationUser);
            await transaction.CommitAsync();

            return new OwnerOperationResult
            {
                Succeeded = true,
                OwnerId = currentOwner.Id,
                ActivationUserId = activationUser?.Id,
                ActivationToken = token
            };
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            _logger.LogWarning(exception, "Updating owner {OwnerId} failed because the persisted data changed.", owner.Id);
            return Failed(new OwnerOperationError(string.Empty,
                "The owner could not be updated because one of the selected records changed. Review the form and try again."));
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync();
            _logger.LogError(exception, "Updating owner {OwnerId} failed and the transaction was rolled back.", owner.Id);
            return Failed(new OwnerOperationError(string.Empty,
                "The owner could not be updated. No changes were committed. Try again."));
        }
    }

    public async Task<bool> Delete(int id)
    {
        await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var owner = await _unitOfWork.OwnerRepository.GetWithPortalAccountAsync(id);
            if (owner == null)
            {
                await transaction.RollbackAsync();
                return false;
            }

            // Keep this check inside the serializable transaction so an ownership
            // association cannot be added between validation and the soft delete.
            var hasProjectRelationships = await _unitOfWork.OwnerRepository.HasProjectRelationshipsAsync(id);
            if (hasProjectRelationships)
            {
                await transaction.RollbackAsync();
                return false;
            }

            if (owner.ApplicationUser != null)
            {
                if (await _userManager.IsInRoleAsync(owner.ApplicationUser, ApplicationRoles.Owner))
                {
                    var roleResult = await _userManager.RemoveFromRoleAsync(
                        owner.ApplicationUser,
                        ApplicationRoles.Owner);
                    if (!roleResult.Succeeded)
                    {
                        await transaction.RollbackAsync();
                        return false;
                    }
                }

                owner.ApplicationUser.LockoutEnabled = true;
                owner.ApplicationUser.LockoutEnd = DateTimeOffset.MaxValue;
                var userResult = await _userManager.UpdateAsync(owner.ApplicationUser);
                if (!userResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    return false;
                }

                var stampResult = await _userManager.UpdateSecurityStampAsync(owner.ApplicationUser);
                if (!stampResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    return false;
                }
            }

            owner.PortalAccessEnabled = false;
            var result = _unitOfWork.OwnerRepository.SoftDelete(id);
            var taxes = _unitOfWork.TaxSettingsRepository.GetAllNotDeletedByOwnerId(id);
            foreach (var tax in taxes)
            {
                _unitOfWork.TaxSettingsRepository.SoftDelete(tax.Id);
            }

            _unitOfWork.CommitChanges();
            await transaction.CommitAsync();
            return result;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync();
            _logger.LogError(exception, "Deleting owner {OwnerId} failed and was rolled back.", id);
            return false;
        }
    }

    public ViewOwnerViewModel? Get(int id)
    {
        var owner = _unitOfWork.OwnerRepository.GetAllNotDeletedIncludeProjects()
            .FirstOrDefault(item => item.Id == id);
        return owner == null ? null : MapOwnerWithPortfolio(owner);
    }

    public List<ViewOwnerViewModel> GetAllOwners() => _unitOfWork.OwnerRepository
        .GetAllNotDeletedIncludeProjects()
        .Select(MapOwnerWithPortfolio)
        .ToList();

    public OwnerIndexViewModel BuildIndexViewModel()
    {
        var owners = GetAllOwners();
        var projects = owners.SelectMany(owner => owner.Projects)
            .DistinctBy(project => project.Id).ToList();
        return new OwnerIndexViewModel(
            owners,
            projects.Select(project => project.Emirates.ToString())
                .Distinct().OrderBy(location => location).ToList(),
            new OwnerPortfolioSummaryViewModel(
                owners.Count,
                projects.Count,
                projects.Sum(project => project.NoofUnits),
                projects.Sum(project => project.UnitsCount)));
    }

    public IReadOnlyList<ProjectOwnershipOptionViewModel> GetProjectOwnershipOptions(int? ownerId = null) =>
        _unitOfWork.ProjectRepository.GetAllWithOwnerships()
            .Select(project => new ProjectOwnershipOptionViewModel
            {
                ProjectId = project.Id,
                Name = project.Name,
                Reference = project.PrpNo,
                Location = project.Emirates.ToString(),
                AssignedToOtherOwners = project.ProjectOwners
                    .Where(ownership => !ownership.Owner.IsDeleted
                                        && (!ownerId.HasValue || ownership.OwnerId != ownerId.Value))
                    .Sum(ownership => (decimal?)ownership.OwnershipPercentage) ?? 0
            })
            .ToList();

    public async Task<OwnerDashboardViewModel?> GetPortalDashboard(
        string applicationUserId,
        CancellationToken cancellationToken = default)
    {
        var owner = await _unitOfWork.OwnerRepository.GetPortalHeaderAsync(
            applicationUserId,
            cancellationToken);
        if (owner == null)
        {
            return null;
        }

        IReadOnlyList<OwnerPortalProjectQueryModel> projectRows;
        int totalUnits, occupiedUnits, vacantUnits;
        if (_context != null && _pagination != null)
        {
            var ownerships = _context.Set<ProjectOwner>().AsNoTracking().Where(o => !o.Project.IsDeleted && !o.Owner.IsDeleted
                && o.Owner.PortalAccessEnabled && o.Owner.ApplicationUserId == applicationUserId && o.Owner.ApplicationUser != null
                && o.Owner.ApplicationUser.EmailConfirmed && o.Owner.ApplicationUser.LockoutEnd == null);
            var totals = await ownerships.GroupBy(o => 1).Select(g => new
            {
                Total = g.Sum(o => o.Project.Units.Count(u => !u.IsDeleted)),
                Occupied = g.Sum(o => o.Project.Units.Count(u => !u.IsDeleted && u.State == UnitState.Occupied)),
                Vacant = g.Sum(o => o.Project.Units.Count(u => !u.IsDeleted && u.State == UnitState.Vacant))
            }).SingleOrDefaultAsync(cancellationToken);
            totalUnits = totals?.Total ?? 0; occupiedUnits = totals?.Occupied ?? 0; vacantUnits = totals?.Vacant ?? 0;
            var q = _pagination.Value("q").ToLower();
            if (q != "") ownerships = ownerships.Where(o => (o.Project.Name + " " + o.Project.PrpNo + " " + o.Project.Address).ToLower().Contains(q));
            var page = await _pagination.ApplyAsync(ownerships.OrderBy(o => o.Project.Name).ThenBy(o => o.ProjectId), cancellationToken);
            projectRows = await page.Select(o => new OwnerPortalProjectQueryModel(o.ProjectId, o.Project.Name, o.Project.PrpNo, o.Project.Address,
                o.Project.Emirates, o.OwnershipPercentage, o.Project.Units.Count(u => !u.IsDeleted),
                o.Project.Units.Count(u => !u.IsDeleted && u.State == UnitState.Occupied), o.Project.Units.Count(u => !u.IsDeleted && u.State == UnitState.Vacant))).ToListAsync(cancellationToken);
        }
        else
        {
            projectRows = await _unitOfWork.OwnerRepository.GetPortalProjectsAsync(applicationUserId, cancellationToken: cancellationToken);
            totalUnits = projectRows.Sum(p => p.TotalUnits); occupiedUnits = projectRows.Sum(p => p.OccupiedUnits); vacantUnits = projectRows.Sum(p => p.VacantUnits);
        }
        var projects = projectRows.Select(MapPortalProject).ToList();
        var today = DateTime.Today;
        var summary = await _unitOfWork.OwnerRepository.GetPortalSummaryAsync(
            applicationUserId,
            today,
            cancellationToken);

        var dashboard = new OwnerDashboardViewModel
        {
            OwnerName = owner.OwnerName,
            PortalEmail = owner.PortalEmail,
            Projects = projects,
            TotalUnits = totalUnits,
            OccupiedUnits = occupiedUnits,
            VacantUnits = vacantUnits,
            ReturnedCheques = summary.ReturnedCheques,
            ExpiredContracts = summary.ExpiredContracts,
            OtherUnits = Math.Max(0, totalUnits - occupiedUnits - vacantUnits),
            OccupancyRate = totalUnits == 0 ? 0 : occupiedUnits * 100m / totalUnits
        };

        var income = await _ownerIncomeService.GetOwnerIncomeAsync(
            applicationUserId,
            cancellationToken: cancellationToken);
        var firstCurrentMonth = new DateTime(today.Year, today.Month, 1);
        dashboard.TotalIncome = income.TotalOwnerIncomeShare;
        dashboard.MonthlyIncome = income.Payments
            .Where(payment => payment.CollectionDate.HasValue
                             && payment.CollectionDate.Value.Year == today.Year
                             && payment.CollectionDate.Value.Month == today.Month)
            .Sum(payment => payment.OwnerIncomeShare);
        dashboard.CollectedDateUnknownCount = income.UnknownCollectionDateCount;
        dashboard.CollectedDateUnknownIncome = income.UnknownCollectionDateOwnerIncomeShare;
        var monthlyIncome = Enumerable.Range(0, 7)
            .Select(offset => firstCurrentMonth.AddMonths(offset - 6))
            .Select(month => new
            {
                Month = month,
                Amount = income.Payments
                    .Where(payment => payment.CollectionDate.HasValue
                                      && payment.CollectionDate.Value.Year == month.Year
                                      && payment.CollectionDate.Value.Month == month.Month)
                    .Sum(payment => payment.OwnerIncomeShare)
            })
            .ToList();
        var maximumIncome = monthlyIncome.Count == 0 ? 0 : monthlyIncome.Max(point => point.Amount);
        dashboard.IncomeOverview = monthlyIncome
            .Select(point => new DashboardRevenuePointModel(
                point.Month.ToString("MMM"),
                maximumIncome <= 0 ? 0 : (int)Math.Round(point.Amount / maximumIncome * 100),
                $"AED {point.Amount:N2}",
                point.Amount))
            .ToList();

        foreach (var project in dashboard.Projects)
        {
            ApplyProjectIncome(project, income.Payments, today);
        }

        dashboard.RecentPayments = income.Payments
            .Where(payment => payment.CollectionDate.HasValue)
            .OrderByDescending(payment => payment.CollectionDate)
            .ThenByDescending(payment => payment.PaymentId)
            .Take(5)
            .Select(payment => new DashboardActivityModel(
                $"{payment.ProjectName} / Unit {payment.UnitName}",
                payment.TenantName,
                $"{payment.OwnershipPercentage:0.##}% ownership share",
                payment.CollectionDate!.Value.ToString("dd MMM yyyy"),
                $"AED {payment.OwnerIncomeShare:N2}",
                "Received",
                "green",
                "OwnerDashboard",
                "Project",
                payment.ProjectId))
            .ToList();

        return dashboard;
    }

    public async Task<OwnerDashboardProjectViewModel?> GetPortalProject(
        string applicationUserId,
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var ownership = (await _unitOfWork.OwnerRepository.GetPortalProjectsAsync(
                applicationUserId,
                projectId,
                cancellationToken))
            .SingleOrDefault();
        if (ownership == null)
        {
            return null;
        }

        var project = MapPortalProject(ownership);

        var income = await _ownerIncomeService.GetOwnerIncomeAsync(
            applicationUserId,
            projectId,
            cancellationToken);
        ApplyProjectIncome(project, income.Payments, DateTime.Today);
        return project;
    }

    private static OwnerDashboardProjectViewModel MapPortalProject(
        OwnerPortalProjectQueryModel ownership)
    {
        return new OwnerDashboardProjectViewModel
        {
            ProjectId = ownership.ProjectId,
            Name = ownership.Name,
            Reference = ownership.Reference,
            Address = ownership.Address,
            Location = ownership.Location.ToString(),
            OwnershipPercentage = ownership.OwnershipPercentage,
            TotalUnits = ownership.TotalUnits,
            OccupiedUnits = ownership.OccupiedUnits,
            VacantUnits = ownership.VacantUnits,
            OccupancyRate = ownership.TotalUnits == 0
                ? 0
                : ownership.OccupiedUnits * 100m / ownership.TotalUnits
        };
    }

    private async Task<OwnerOperationResult> UpdatePortalAccess(
        Models.Entities.Owner currentOwner,
        EditOwnerViewModel model)
    {
        var wasEnabled = currentOwner.PortalAccessEnabled;
        var portalUser = currentOwner.ApplicationUser;

        if (!model.EnablePortalAccess)
        {
            if (portalUser != null && !string.IsNullOrWhiteSpace(model.PortalEmail))
            {
                var disabledEmailUpdate = await UpdatePortalIdentity(
                    portalUser,
                    model.PortalEmail.Trim(),
                    model.Name);
                if (!disabledEmailUpdate.Result.Succeeded)
                {
                    return disabledEmailUpdate.Result;
                }
            }

            currentOwner.PortalAccessEnabled = false;
            if (portalUser == null)
            {
                return new OwnerOperationResult { Succeeded = true, OwnerId = currentOwner.Id };
            }

            if (await _userManager.IsInRoleAsync(portalUser, ApplicationRoles.Owner))
            {
                var removeRole = await _userManager.RemoveFromRoleAsync(portalUser, ApplicationRoles.Owner);
                if (!removeRole.Succeeded)
                {
                    return IdentityFailure(string.Empty, removeRole);
                }
            }

            var lockoutEnabled = await _userManager.SetLockoutEnabledAsync(portalUser, true);
            if (!lockoutEnabled.Succeeded)
            {
                return IdentityFailure(string.Empty, lockoutEnabled);
            }

            var lockout = await _userManager.SetLockoutEndDateAsync(portalUser, DateTimeOffset.MaxValue);
            if (!lockout.Succeeded)
            {
                return IdentityFailure(string.Empty, lockout);
            }

            var stamp = await _userManager.UpdateSecurityStampAsync(portalUser);
            return stamp.Succeeded
                ? new OwnerOperationResult { Succeeded = true, OwnerId = currentOwner.Id }
                : IdentityFailure(string.Empty, stamp);
        }

        var email = model.PortalEmail!.Trim();
        var emailChanged = portalUser != null
                           && !string.Equals(portalUser.Email, email, StringComparison.OrdinalIgnoreCase);
        if (portalUser == null)
        {
            if (await FindIdentityAccount(email) != null)
            {
                return Failed(new OwnerOperationError(nameof(model.PortalEmail),
                    "An Identity account already uses this email. It cannot be linked to another owner."));
            }

            portalUser = new Users
            {
                FullName = model.Name,
                Email = email,
                UserName = email,
                EmailConfirmed = false,
                LockoutEnabled = true,
                LockoutEnd = DateTimeOffset.MaxValue,
                SecurityStamp = Guid.NewGuid().ToString()
            };

            var create = await _userManager.CreateAsync(portalUser);
            if (!create.Succeeded)
            {
                return IdentityFailure(nameof(model.PortalEmail), create);
            }

            currentOwner.ApplicationUserId = portalUser.Id;
            currentOwner.ApplicationUser = portalUser;
        }
        else
        {
            var identityUpdate = await UpdatePortalIdentity(portalUser, email, model.Name);
            if (!identityUpdate.Result.Succeeded)
            {
                return identityUpdate.Result;
            }

            emailChanged = identityUpdate.EmailChanged;
        }

        if (!await _userManager.IsInRoleAsync(portalUser, ApplicationRoles.Owner))
        {
            var addRole = await _userManager.AddToRoleAsync(portalUser, ApplicationRoles.Owner);
            if (!addRole.Succeeded)
            {
                return IdentityFailure(string.Empty, addRole);
            }
        }

        currentOwner.PortalAccessEnabled = true;
        var needsActivation = !wasEnabled
                              || emailChanged
                              || !await _userManager.HasPasswordAsync(portalUser);

        var activationLockout = await _userManager.SetLockoutEndDateAsync(
            portalUser,
            needsActivation ? DateTimeOffset.MaxValue : null);
        if (!activationLockout.Succeeded)
        {
            return IdentityFailure(string.Empty, activationLockout);
        }

        if (needsActivation)
        {
            var stamp = await _userManager.UpdateSecurityStampAsync(portalUser);
            if (!stamp.Succeeded)
            {
                return IdentityFailure(string.Empty, stamp);
            }
        }

        return new OwnerOperationResult
        {
            Succeeded = true,
            OwnerId = currentOwner.Id,
            ActivationUserId = needsActivation ? portalUser.Id : null
        };
    }

    private async Task<Users?> FindIdentityAccount(string email) =>
        await _userManager.FindByEmailAsync(email) ?? await _userManager.FindByNameAsync(email);

    private async Task<(OwnerOperationResult Result, bool EmailChanged)> UpdatePortalIdentity(
        Users portalUser,
        string email,
        string ownerName)
    {
        var emailAccount = await _userManager.FindByEmailAsync(email);
        var nameAccount = await _userManager.FindByNameAsync(email);
        if ((emailAccount != null && emailAccount.Id != portalUser.Id)
            || (nameAccount != null && nameAccount.Id != portalUser.Id))
        {
            return (Failed(new OwnerOperationError(nameof(ViewOwnerViewModel.PortalEmail),
                "An Identity account already uses this email. It cannot be linked to another owner.")), false);
        }

        var emailChanged = !string.Equals(portalUser.Email, email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            var setEmail = await _userManager.SetEmailAsync(portalUser, email);
            if (!setEmail.Succeeded)
            {
                return (IdentityFailure(nameof(ViewOwnerViewModel.PortalEmail), setEmail), false);
            }

            var setUserName = await _userManager.SetUserNameAsync(portalUser, email);
            if (!setUserName.Succeeded)
            {
                return (IdentityFailure(nameof(ViewOwnerViewModel.PortalEmail), setUserName), false);
            }

            portalUser.EmailConfirmed = false;
        }

        portalUser.FullName = ownerName;
        var updateUser = await _userManager.UpdateAsync(portalUser);
        return updateUser.Succeeded
            ? (new OwnerOperationResult { Succeeded = true }, emailChanged)
            : (IdentityFailure(nameof(ViewOwnerViewModel.PortalEmail), updateUser), false);
    }

    private static void ValidatePortalInput(
        bool enabled,
        string? email,
        ICollection<OwnerOperationError> errors)
    {
        if (enabled && string.IsNullOrWhiteSpace(email))
        {
            errors.Add(new OwnerOperationError(nameof(ViewOwnerViewModel.PortalEmail),
                "Portal email is required when portal access is enabled."));
            return;
        }

        if (!string.IsNullOrWhiteSpace(email) && !new EmailAddressAttribute().IsValid(email.Trim()))
        {
            errors.Add(new OwnerOperationError(nameof(ViewOwnerViewModel.PortalEmail),
                "Enter a valid portal email address."));
        }
    }

    internal static ViewOwnerViewModel MapOwnerWithPortfolio(Models.Entities.Owner owner)
    {
        var viewModel = owner.OwnerModelToViewModel();
        var ownerships = owner.ProjectOwners
            .Where(ownership => !ownership.Project.IsDeleted)
            .OrderBy(ownership => ownership.Project.Name)
            .Select(ownership => new ProjectOwnershipViewModel
            {
                ProjectId = ownership.ProjectId,
                ProjectName = ownership.Project.Name,
                ProjectReference = ownership.Project.PrpNo,
                Address = ownership.Project.Address,
                Location = ownership.Project.Emirates,
                UnitCapacity = ownership.Project.NoofUnits,
                ConfiguredUnits = ownership.Project.UnitsCount,
                OwnershipPercentage = ownership.OwnershipPercentage
            })
            .ToList();

        viewModel.PortalEmail = owner.ApplicationUser?.Email;
        viewModel.EnablePortalAccess = owner.PortalAccessEnabled;
        viewModel.ApplicationUserId = owner.ApplicationUserId;
        viewModel.PortalActivationPending = owner.PortalAccessEnabled
                                            && owner.ApplicationUser != null
                                            && (string.IsNullOrWhiteSpace(owner.ApplicationUser.PasswordHash)
                                                || owner.ApplicationUser.LockoutEnd > DateTimeOffset.UtcNow);
        viewModel.ProjectOwnerships = ownerships;
        viewModel.Projects = owner.ProjectOwners
            .Where(ownership => !ownership.Project.IsDeleted)
            .Select(ownership => ownership.Project.ProjectModelToViewModel())
            .ToList();
        viewModel.ProjectsCount = ownerships.Count;
        viewModel.UnitCapacity = ownerships.Sum(ownership => ownership.UnitCapacity);
        viewModel.ConfiguredUnits = ownerships.Sum(ownership => ownership.ConfiguredUnits);
        return viewModel;
    }

    private static OwnerOperationResult IdentityFailure(string field, IdentityResult result) =>
        Failed(result.Errors.Select(error => new OwnerOperationError(field, error.Description)));

    private static OwnerOperationResult Failed(params OwnerOperationError[] errors) => Failed((IEnumerable<OwnerOperationError>)errors);

    private static OwnerOperationResult Failed(IEnumerable<OwnerOperationError> errors) =>
        new() { Errors = errors.ToList() };

    private static void ApplyProjectIncome(
        OwnerDashboardProjectViewModel project,
        IEnumerable<OwnerIncomePayment> payments,
        DateTime today)
    {
        var projectPayments = payments
            .Where(payment => payment.ProjectId == project.ProjectId)
            .ToList();
        var monthlyPayments = projectPayments
            .Where(payment => payment.CollectionDate.HasValue
                              && payment.CollectionDate.Value.Year == today.Year
                              && payment.CollectionDate.Value.Month == today.Month)
            .ToList();

        project.TotalPropertyIncome = projectPayments.Sum(payment => payment.PropertyIncome);
        project.MonthlyPropertyIncome = monthlyPayments.Sum(payment => payment.PropertyIncome);
        project.OwnerIncomeShare = projectPayments.Sum(payment => payment.OwnerIncomeShare);
        project.MonthlyOwnerIncomeShare = monthlyPayments.Sum(payment => payment.OwnerIncomeShare);
    }
}
