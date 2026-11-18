using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.SoftDelete;

public sealed class SoftDeleteTests
{
    [Fact]
    public async Task SoftDelete_CalledTwice_DoesNotRestoreEntity()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project();
        database.Context.Projects.Add(project);
        await database.Context.SaveChangesAsync();

        var first = database.UnitOfWork.ProjectRepository.SoftDelete(project.Id);
        database.UnitOfWork.CommitChanges();
        var second = database.UnitOfWork.ProjectRepository.SoftDelete(project.Id);
        database.UnitOfWork.CommitChanges();

        Assert.True(first);
        Assert.False(second);
        Assert.True(await database.Context.Projects.IgnoreQueryFilters()
            .Where(item => item.Id == project.Id)
            .Select(item => item.IsDeleted)
            .SingleAsync());
    }

    [Fact]
    public async Task NormalRepositoryReads_ExcludeSoftDeletedEntity()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project();
        database.Context.Projects.Add(project);
        await database.Context.SaveChangesAsync();
        project.IsDeleted = true;
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        Assert.Null(database.UnitOfWork.ProjectRepository.Get(project.Id));
        Assert.DoesNotContain(database.UnitOfWork.ProjectRepository.GetAllNotDeleted(), item => item.Id == project.Id);
        Assert.Contains(database.UnitOfWork.ProjectRepository.GetAllIncludingDeleted(), item => item.Id == project.Id);
    }

    [Fact]
    public async Task Restore_ExplicitlyRestoresDeletedEntity()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project();
        database.Context.Projects.Add(project);
        await database.Context.SaveChangesAsync();
        database.UnitOfWork.ProjectRepository.SoftDelete(project.Id);
        database.UnitOfWork.CommitChanges();

        var restored = database.UnitOfWork.ProjectRepository.Restore(project.Id);
        database.UnitOfWork.CommitChanges();

        Assert.True(restored);
        Assert.NotNull(database.UnitOfWork.ProjectRepository.Get(project.Id));
    }

    [Fact]
    public async Task SqliteFixture_EnforcesForeignKeys()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        Assert.True(await database.ForeignKeysEnabledAsync());
    }
}
