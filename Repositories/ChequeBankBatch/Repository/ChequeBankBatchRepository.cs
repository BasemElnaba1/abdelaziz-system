using HossamFullAuth.Repositories.ChequeBankBatch.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Repositories.ChequeBankBatch.Repository;

public sealed class ChequeBankBatchRepository(DbContext context)
    : Repositories.Repository<Models.Entities.ChequeBankBatch>(context), IChequeBankBatchRepository
{
    public Models.Entities.ChequeBankBatch? GetWithDetails(int id) => entities
            .Include(batch => batch.BankAccounts)
        .Include(batch => batch.CreatedBy)
        .Include(batch => batch.Cheques.Where(cheque => !cheque.IsDeleted))
        .SingleOrDefault(batch => batch.Id == id && !batch.IsDeleted);

    public IReadOnlyList<Models.Entities.ChequeBankBatch> GetAllWithDetails() => entities
        .AsNoTracking()
            .Include(batch => batch.BankAccounts)
        .Include(batch => batch.CreatedBy)
        .Include(batch => batch.Cheques.Where(cheque => !cheque.IsDeleted))
        .Where(batch => !batch.IsDeleted)
        .OrderByDescending(batch => batch.SubmissionDate)
        .ThenByDescending(batch => batch.Id)
        .ToList();
}
