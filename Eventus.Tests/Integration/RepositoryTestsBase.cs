using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Eventus.Tests.Integration;

public abstract class RepositoryTestsBase(PostgresFixture fixture) : IAsyncLifetime
{
    protected CancellationToken Token { get; } = CancellationToken.None;

    internal AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync(Token);
        await context.Database.MigrateAsync(Token);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public async Task SeedEventsAsync(Event[] events, CancellationToken token = default)
    {
        await using var context = CreateContext();
        foreach (var @event in events)
        {
            context.Events.Add(@event);
        }

        await context.SaveChangesAsync(Token);
    }

    public async Task SeedBookingsAsync(Booking[] bookings, CancellationToken token = default)
    {
        await using var context = CreateContext();
        foreach (var booking in bookings)
        {
            context.Bookings.Add(booking);
        }

        await context.SaveChangesAsync(Token);
    }
}