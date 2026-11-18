using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Email;

public sealed class ContractReminderService(
    AppDbContext context,
    ITenantEmailService tenantEmailService,
    TimeProvider timeProvider,
    ILogger<ContractReminderService> logger) : IContractReminderService
{
    public async Task<ContractReminderRunResult> RunAsync(
        CancellationToken cancellationToken = default)
    {
        var applicationDate = timeProvider.GetLocalNow().Date;
        var reminderDate = applicationDate.AddDays(30);
        var reminderDateEnd = reminderDate.AddDays(1);
        var secondReminderDate = applicationDate.AddDays(15);
        var secondReminderDateEnd = secondReminderDate.AddDays(1);
        var dueContracts = await context.Contracts.AsNoTracking()
            .Where(contract => !contract.IsDeleted
                               && ((contract.EndDate >= reminderDate && contract.EndDate < reminderDateEnd)
                                   || (contract.EndDate >= secondReminderDate && contract.EndDate < secondReminderDateEnd)))
            .OrderBy(contract => contract.Id)
            .Select(contract => new
            {
                contract.Id,
                contract.ContractState,
                TenantDeleted = contract.Tenant.IsDeleted,
                TenantEmail = contract.Tenant.Email
            })
            .ToListAsync(cancellationToken);

        var contractIds = new List<int>();
        foreach (var contract in dueContracts)
        {
            if (contract.ContractState != ContractState.New)
            {
                logger.LogInformation(
                    "Contract reminder skipped for contract {ContractId}: contract is not active.",
                    contract.Id);
                continue;
            }

            if (contract.TenantDeleted || string.IsNullOrWhiteSpace(contract.TenantEmail))
            {
                logger.LogInformation(
                    "Contract reminder skipped for contract {ContractId}: tenant email is missing or tenant is inactive.",
                    contract.Id);
                continue;
            }

            contractIds.Add(contract.Id);
        }

        logger.LogInformation(
            "Contract reminder check for application date {ApplicationDate}: {EligibleCount} active contract(s) end on {ReminderDate} or {SecondReminderDate}.",
            applicationDate,
            contractIds.Count,
            reminderDate,
            secondReminderDate);

        var sent = 0;
        var skipped = 0;
        var failed = 0;
        foreach (var contractId in contractIds)
        {
            try
            {
                var result = await tenantEmailService.SendContractExpiryReminderAsync(
                    contractId,
                    applicationDate,
                    cancellationToken);
                if (result.Succeeded)
                {
                    sent++;
                    logger.LogInformation(
                        "Contract reminder sent for contract {ContractId}: expiry reminder delivered.",
                        contractId);
                }
                else if (result.Skipped)
                {
                    skipped++;
                    logger.LogInformation(
                        "Contract reminder skipped for contract {ContractId}: {Reason}",
                        contractId,
                        result.Message);
                }
                else
                {
                    failed++;
                    logger.LogWarning(
                        "Contract reminder failed for contract {ContractId}: {Reason}",
                        contractId,
                        result.Message);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failed++;
                logger.LogError(exception, "Contract expiry reminder failed for contract {ContractId}", contractId);
            }
        }

        return new ContractReminderRunResult(contractIds.Count, sent, skipped, failed);
    }
}
