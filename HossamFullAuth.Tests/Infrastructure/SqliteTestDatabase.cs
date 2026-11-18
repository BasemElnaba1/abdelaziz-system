using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Tests.Infrastructure;

public sealed class SqliteTestDatabase : IAsyncDisposable
{
    private SqliteTestDatabase(SqliteConnection connection, AppDbContext context)
    {
        Connection = connection;
        Context = context;
        UnitOfWork = new UnitOfWork(context);
    }

    public SqliteConnection Connection { get; }
    public AppDbContext Context { get; }
    public UnitOfWork UnitOfWork { get; }

    public static async Task<SqliteTestDatabase> CreateAsync(
        IEnumerable<IInterceptor>? interceptors = null)
    {
        var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA foreign_keys = ON;";
            await command.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection);
        if (interceptors != null)
        {
            options.AddInterceptors(interceptors);
        }

        var context = new AppDbContext(options.Options, new FixedCurrentUser());
        await context.Database.EnsureCreatedAsync();
        return new SqliteTestDatabase(connection, context);
    }

    public async Task<bool> ForeignKeysEnabledAsync()
    {
        await using var command = Connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async ValueTask DisposeAsync()
    {
        UnitOfWork.Dispose();
        await Connection.DisposeAsync();
    }
}

internal sealed class FixedCurrentUser : ICurrentUser
{
    public string UserId => Builders.TestDataBuilder.AuditUserId;
    public string UserName => "Phase 7 Tests";
    public bool IsAuthenticated => true;
    public bool IsInRole(string role) => false;
}
