using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Accounts;

public interface IBankAccountSelectionService
{
    IReadOnlyList<BankAccountSelectionOptionViewModel> GetAll();
    IReadOnlyList<BankAccountSelectionOptionViewModel> GetForProject(int projectId);
    Task<IReadOnlyList<BankAccountSelectionOptionViewModel>> GetForProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default);
    bool IsActive(int accountId);
    bool IsAllowedForProject(int accountId, int projectId);
}
