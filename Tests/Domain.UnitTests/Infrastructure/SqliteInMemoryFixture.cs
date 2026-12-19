using Entity.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Domain.UnitTests.Infrastructure;

/// <summary>
/// Creates a private SQLite in-memory database per test.
///
/// The real EF Core SQLite provider is used, so relational behaviour that the
/// services depend on -- the unique Email index, FK constraints and genuine
/// LINQ-to-SQL translation -- is exercised for real. The database exists only
/// inside this connection and is destroyed when it is disposed, so no file on
/// disk is created, read, or modified. The production HappyInventory.db and
/// Logs.db are never touched.
/// </summary>
public sealed class SqliteInMemoryFixture : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteInMemoryFixture()
    {
        // ":memory:" lives for as long as the connection stays open, which is
        // why the connection is held for the lifetime of the fixture.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var schemaContext = CreateContext();
        schemaContext.Database.EnsureCreated();
    }

    public AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .EnableSensitiveDataLogging()
            .Options;

        return new AppDbContext(options);
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
