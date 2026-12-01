using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskManagerLE.Data;
using TaskManagerLE.Models;

namespace TaskManagerLE.Tests;

// A real SQLite database that lives in memory for the length of one test.
// An in-memory SQLite database only exists while its connection is open,
// so we open one connection up front and close it in Dispose.
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly TimeProvider _timeProvider;

    // The context stamps CreatedAtUtc/UpdatedAtUtc from this clock, so pass the
    // test's FakeTimeProvider to keep those values predictable.
    public TestDatabase(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // The retrying strategy makes SQLite follow the same transaction rule as the real app.
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection, sqlite =>
                sqlite.ExecutionStrategy(dependencies => new RetryingTestExecutionStrategy(dependencies)))
            .Options;

        // Builds the tables from the EF model (not from the SQL Server migrations).
        using ApplicationDbContext context = CreateContext();
        context.Database.EnsureCreated();
    }

    // A new context each time, like each web request gets its own.
    // Use separate contexts for seeding, acting and checking, so a check reads
    // what is really in the database, not objects the context still remembers.
    public ApplicationDbContext CreateContext() => new(_options, _timeProvider);

    // Projects need a real owner row: SQLite enforces the foreign key to AspNetUsers.
    // Each id doubles as the username, e.g. AddUsers("alice", "bob").
    public void AddUsers(params string[] userIds)
    {
        using ApplicationDbContext context = CreateContext();
        foreach (string id in userIds)
            context.Users.Add(new ApplicationUser { Id = id, UserName = id });
        context.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();
}
