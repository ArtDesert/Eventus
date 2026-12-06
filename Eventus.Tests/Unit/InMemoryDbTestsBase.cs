using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.DataAccess;
using Eventus.AppServices.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eventus.Tests.Unit;

/// <summary>
/// Builds application services on top of the EF Core InMemory provider.
/// Every test class instance (i.e. every test) gets its own database.
/// </summary>
public abstract class InMemoryDbTestsBase : IAsyncDisposable
{
    private readonly ServiceProvider _serviceProvider;

    protected readonly CancellationToken Token = CancellationToken.None;

    protected InMemoryDbTestsBase()
    {
        var dbName = Guid.NewGuid().ToString();

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddRepositories();
        services.AddAppServices();

        _serviceProvider = services.BuildServiceProvider(validateScopes: true);
    }

    /// <summary>
    /// Executes the action in a new scope, the same way as a request or the background service does.
    /// </summary>
    protected async Task<TResult> ExecuteInScopeAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected async Task ExecuteInScopeAsync<TService>(Func<TService, Task> action)
        where TService : notnull
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    internal Task SeedAsync(params Event[] events) =>
        ExecuteInScopeAsync<AppDbContext>(async dbContext =>
        {
            dbContext.Events.AddRange(events);
            await dbContext.SaveChangesAsync(Token);
        });

    internal async Task<Event> CreateEventAsync(int totalSeats)
    {
        var @event = TestDataFactory.BuildEvent(eventId: Guid.NewGuid(), totalSeats: totalSeats);
        await SeedAsync(@event);
        return @event;
    }

    /// <summary>
    /// Reads the event from the database in a new scope, bypassing any change tracker.
    /// </summary>
    internal Task<Event?> FindEventAsync(Guid id) =>
        ExecuteInScopeAsync<AppDbContext, Event?>(dbContext =>
            dbContext.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, Token));

    internal Task<int> CountBookingsAsync(Guid eventId) =>
        ExecuteInScopeAsync<AppDbContext, int>(dbContext =>
            dbContext.Bookings.CountAsync(b => b.EventId == eventId, Token));

    public async ValueTask DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}