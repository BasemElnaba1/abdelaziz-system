using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Unit;

public interface IUnitOccupancySyncService
{
    Task<int> ReleaseExpiredUnitsAsync(CancellationToken cancellationToken = default);
    Task<bool> ReleaseIfExpiredAsync(int unitId, CancellationToken cancellationToken = default);
}

public sealed class UnitOccupancySyncService(
    AppDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IUnitOccupancySyncService
{
    public async Task<int> ReleaseExpiredUnitsAsync(CancellationToken cancellationToken = default)
    {
        var today = timeProvider.GetLocalNow().Date;
        var expiredUnits = await db.Units
            .Where(unit => !unit.IsDeleted
                           && unit.State == UnitState.Occupied
                           && (db.Contracts.Any(c => !c.IsDeleted && c.UnitId == unit.Id)
                               || db.MultiUnits.Any(m => !m.IsDeleted && m.UnitId == unit.Id && !m.Contract.IsDeleted))
                           && !db.Contracts.Any(c => !c.IsDeleted
                                                     && c.UnitId == unit.Id
                                                     && (c.ContractState == ContractState.New && c.EndDate >= today
                                                         || c.ContractState == ContractState.EarlyTerminated
                                                            && c.ActualTerminationDate.HasValue
                                                            && c.ActualTerminationDate.Value >= today.AddDays(1)
                                                         || c.ContractState == ContractState.LegalAction
                                                            && c.LegalCases.Any(lc => !lc.IsDeleted
                                                                                      && lc.Status == LegalCaseStatus.Open
                                                                                      && !lc.UnitReleasedAtEscalation)))
                           && !db.MultiUnits.Any(m => !m.IsDeleted
                                                      && m.UnitId == unit.Id
                                                      && !m.Contract.IsDeleted
                                                      && (m.Contract.ContractState == ContractState.New && m.Contract.EndDate >= today
                                                          || m.Contract.ContractState == ContractState.EarlyTerminated
                                                             && m.Contract.ActualTerminationDate.HasValue
                                                             && m.Contract.ActualTerminationDate.Value >= today.AddDays(1)
                                                          || m.Contract.ContractState == ContractState.LegalAction
                                                             && m.Contract.LegalCases.Any(lc => !lc.IsDeleted
                                                                                                && lc.Status == LegalCaseStatus.Open
                                                                                                && !lc.UnitReleasedAtEscalation))))
            .ToListAsync(cancellationToken);

        return await MarkUnitsVacantAsync(expiredUnits, today, cancellationToken);
    }

    public async Task<bool> ReleaseIfExpiredAsync(int unitId, CancellationToken cancellationToken = default)
    {
        var today = timeProvider.GetLocalNow().Date;
        var expiredUnits = await db.Units
            .Where(unit => unit.Id == unitId
                           && !unit.IsDeleted
                           && unit.State == UnitState.Occupied
                           && (db.Contracts.Any(c => !c.IsDeleted && c.UnitId == unit.Id)
                               || db.MultiUnits.Any(m => !m.IsDeleted && m.UnitId == unit.Id && !m.Contract.IsDeleted))
                           && !db.Contracts.Any(c => !c.IsDeleted
                                                     && c.UnitId == unit.Id
                                                     && (c.ContractState == ContractState.New && c.EndDate >= today
                                                         || c.ContractState == ContractState.EarlyTerminated
                                                            && c.ActualTerminationDate.HasValue
                                                            && c.ActualTerminationDate.Value >= today.AddDays(1)
                                                         || c.ContractState == ContractState.LegalAction
                                                            && c.LegalCases.Any(lc => !lc.IsDeleted
                                                                                      && lc.Status == LegalCaseStatus.Open
                                                                                      && !lc.UnitReleasedAtEscalation)))
                           && !db.MultiUnits.Any(m => !m.IsDeleted
                                                      && m.UnitId == unit.Id
                                                      && !m.Contract.IsDeleted
                                                      && (m.Contract.ContractState == ContractState.New && m.Contract.EndDate >= today
                                                          || m.Contract.ContractState == ContractState.EarlyTerminated
                                                             && m.Contract.ActualTerminationDate.HasValue
                                                             && m.Contract.ActualTerminationDate.Value >= today.AddDays(1)
                                                          || m.Contract.ContractState == ContractState.LegalAction
                                                             && m.Contract.LegalCases.Any(lc => !lc.IsDeleted
                                                                                                && lc.Status == LegalCaseStatus.Open
                                                                                                && !lc.UnitReleasedAtEscalation))))
            .ToListAsync(cancellationToken);

        return await MarkUnitsVacantAsync(expiredUnits, today, cancellationToken) > 0;
    }

    private async Task<int> MarkUnitsVacantAsync(
        IReadOnlyCollection<Models.Entities.Unit> expiredUnits,
        DateTime today,
        CancellationToken cancellationToken)
    {
        if (expiredUnits.Count == 0)
        {
            return 0;
        }

        var now = timeProvider.GetLocalNow().LocalDateTime;
        foreach (var unit in expiredUnits)
        {
            var auditUserId = !string.IsNullOrWhiteSpace(currentUser.UserId)
                ? currentUser.UserId
                : !string.IsNullOrWhiteSpace(unit.UpdatedByUser)
                    ? unit.UpdatedByUser
                    : !string.IsNullOrWhiteSpace(unit.CreatedByUser)
                        ? unit.CreatedByUser
                        : "system";

            unit.State = UnitState.Vacant;
            unit.UpdatedDate = now;
            unit.UpdatedByUser = auditUserId;

            db.UnitHistories.Add(new Models.Entities.UnitHistory
            {
                UnitId = unit.Id,
                Date = today,
                State = UnitState.Vacant,
                UpdatedDate = now,
                CreatedByUser = auditUserId,
                UpdatedByUser = auditUserId
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return expiredUnits.Count;
    }
}
