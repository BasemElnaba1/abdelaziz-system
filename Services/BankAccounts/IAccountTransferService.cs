using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Accounts;

public interface IAccountTransferService
{
    Task<decimal?> GetAccountBalanceAsync(int accountId, CancellationToken cancellationToken = default);

    Task<AccountTransferWorkspaceViewModel> GetWorkspaceAsync(
        int? projectId = null,
        int? accountId = null,
        AccountTransferStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<AccountTransferOperationResult> CreateTransferAsync(
        CreateAccountTransferInput input,
        CancellationToken cancellationToken = default);

    Task<AccountTransferOperationResult> ReverseTransferAsync(
        int transferId,
        string reason,
        CancellationToken cancellationToken = default);

    Task<string?> GetAttachmentPathAsync(int transferId, CancellationToken cancellationToken = default);
}
