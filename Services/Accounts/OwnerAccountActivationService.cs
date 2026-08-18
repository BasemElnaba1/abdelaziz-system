using System.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Security;
using Microsoft.AspNetCore.Identity;

namespace HossamFullAuth.Services.Accounts;

public sealed class OwnerAccountActivationService : IOwnerAccountActivationService
{
    private readonly UserManager<Users> _userManager;
    private readonly IUnitOfWork _unitOfWork;

    public OwnerAccountActivationService(UserManager<Users> userManager, IUnitOfWork unitOfWork)
    {
        _userManager = userManager;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> CanActivate(string userId, string token)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user != null
               && await _userManager.IsInRoleAsync(user, ApplicationRoles.Owner)
               && await _unitOfWork.OwnerRepository.IsActivePortalUserAsync(userId)
               && await _userManager.VerifyUserTokenAsync(
                   user,
                   TokenOptions.DefaultProvider,
                   UserManager<Users>.ResetPasswordTokenPurpose,
                   token);
    }

    public Task<bool> IsUsableOwnerPortalUser(string userId) =>
        _unitOfWork.OwnerRepository.IsUsablePortalUserAsync(userId);

    public async Task<OwnerAccountActivationResult> Activate(string userId, string token, string password)
    {
        if (!await CanActivate(userId, token))
            return OwnerAccountActivationResult.InvalidRequest();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return OwnerAccountActivationResult.InvalidRequest();

        await using var transaction = await _unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable);
        var reset = await _userManager.ResetPasswordAsync(user, token, password);
        if (!reset.Succeeded)
        {
            await transaction.RollbackAsync();
            return reset.Errors.Any(error => error.Code == "InvalidToken")
                ? OwnerAccountActivationResult.InvalidRequest()
                : OwnerAccountActivationResult.Failure(reset.Errors.Select(error => error.Description));
        }

        user.EmailConfirmed = true;
        user.LockoutEnabled = true;
        user.LockoutEnd = null;
        var update = await _userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            await transaction.RollbackAsync();
            return OwnerAccountActivationResult.Failure(update.Errors.Select(error => error.Description));
        }

        await transaction.CommitAsync();
        return OwnerAccountActivationResult.Success();
    }
}
