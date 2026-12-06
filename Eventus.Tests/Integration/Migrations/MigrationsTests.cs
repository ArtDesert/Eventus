using Eventus.AppServices.Data.Domain.Bookings;
using Microsoft.EntityFrameworkCore;

namespace Eventus.Tests.Integration.Migrations;

/// <summary>
/// The database is created by <see cref="RepositoryTestsBase.InitializeAsync"/> via migrations,
/// these tests check the resulting schema.
/// </summary>
[Collection("Postgres")]
public class MigrationsTests(PostgresFixture fixture) : RepositoryTestsBase(fixture)
{
    [Fact]
    public async Task Migrate_EmptyDatabase_AppliesAllMigrations()
    {
        // Arrange
        await using var context = CreateContext();

        // Act
        var applied = await context.Database.GetAppliedMigrationsAsync(Token);
        var pending = await context.Database.GetPendingMigrationsAsync(Token);

        // Assert
        Assert.NotEmpty(applied);
        Assert.Equal(context.Database.GetMigrations(), applied);
        Assert.Empty(pending);
    }


    [Fact]
    public async Task Migrations_MatchCurrentModel_HaveNoPendingModelChanges()
    {
        // Arrange
        await using var context = CreateContext();

        // Act
        var hasPendingChanges = context.Database.HasPendingModelChanges();

        // Assert
        Assert.False(hasPendingChanges, "The model has changes that are not covered by migrations.");
    }


    [Fact]
    public async Task Migrate_EmptyDatabase_DeletesBookingsByCascadeOnDatabaseLevel()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(new Booking(Guid.NewGuid(), @event.Id), new Booking(Guid.NewGuid(), @event.Id));
        await using var context = CreateContext();

        // Act: plain SQL bypasses EF Core, so only the foreign key can delete the bookings.
        await context.Database.ExecuteSqlAsync($"DELETE FROM eventus.events WHERE id = {@event.Id}", Token);

        // Assert
        Assert.Equal(0, await CountBookingsAsync());
    }
}