using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Eventus.Tests.Integration;

/// <summary>
/// Base class for tests on a real PostgreSQL database.
/// The container is shared by all tests of the "Postgres" collection (<see cref="PostgresFixture"/>),
/// the database is recreated from migrations before every test, so tests do not depend on each other.
/// </summary>
public abstract class RepositoryTestsBase(PostgresFixture fixture) : IAsyncLifetime
{
    protected CancellationToken Token { get; } = CancellationToken.None;

    /// <summary>
    /// Creates a new context. Arrange, act and assert should use different contexts,
    /// otherwise the change tracker returns cached entities instead of reading the database.
    /// </summary>
    internal AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync(Token);
        await context.Database.MigrateAsync(Token);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    internal async Task SeedEventsAsync(params Event[] events)
    {
        await using var context = CreateContext();
        context.Events.AddRange(events);
        await context.SaveChangesAsync(Token);
    }

    internal async Task SeedBookingsAsync(params Booking[] bookings)
    {
        await using var context = CreateContext();
        context.Bookings.AddRange(bookings);
        await context.SaveChangesAsync(Token);
    }

    internal async Task<Event?> FindEventAsync(Guid id)
    {
        await using var context = CreateContext();
        return await context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, Token);
    }

    internal async Task<Booking?> FindBookingAsync(Guid id)
    {
        await using var context = CreateContext();
        return await context.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, Token);
    }

    internal async Task<int> CountBookingsAsync()
    {
        await using var context = CreateContext();
        return await context.Bookings.CountAsync(Token);
    }

    /// <summary>
    /// PostgreSQL stores timestamps with microsecond precision, .NET DateTime has 100 ns ticks.
    /// </summary>
    protected static void AssertDateEqual(DateTime expected, DateTime actual)
    {
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
        Assert.Equal(expected, actual, TimeSpan.FromMilliseconds(1));
    }

    protected static void AssertEventEqual(Event expected, Event actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Description, actual.Description);
        AssertDateEqual(expected.StartAt, actual.StartAt);
        AssertDateEqual(expected.EndAt, actual.EndAt);
        Assert.Equal(expected.TotalSeats, actual.TotalSeats);
        Assert.Equal(expected.AvailableSeats, actual.AvailableSeats);
    }
}
