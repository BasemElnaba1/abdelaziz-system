using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HossamFullAuth.Tests.Infrastructure;

public sealed class FailingSaveChangesInterceptor : SaveChangesInterceptor
{
    private int _saveCount;

    public int? FailOnSaveNumber { get; set; }

    public void FailOnNextSave() => FailOnSaveNumber = _saveCount + 1;

    private void ThrowWhenArmed()
    {
        _saveCount++;
        if (FailOnSaveNumber == _saveCount)
        {
            throw new TestPersistenceException($"Forced failure on SaveChanges call {_saveCount}.");
        }
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ThrowWhenArmed();
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ThrowWhenArmed();
        return ValueTask.FromResult(result);
    }
}

public sealed class TestPersistenceException(string message) : Exception(message);
