using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Data.Dto.Events;
using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Eventus.AppServices.Repositories.Events;

internal sealed class EventsRepository(AppDbContext dbContext) : IEventsRepository
{
    public async Task<PaginatedEventsResult> GetByFilterAsync(
        GetEventsByFilterRequest request, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.PageSize, 1);

        var query = dbContext.Events.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            var title = request.Title.ToLower();
            query = query.Where(e => e.Title.ToLower().Contains(title));
        }

        if (request.From != null)
        {
            query = query.Where(e => e.StartAt >= request.From);
        }

        if (request.To != null)
        {
            query = query.Where(e => e.EndAt <= request.To);
        }

        var totalCount = await query.CountAsync(token);
        var items = await query
            .OrderBy(e => e.StartAt)
            .ThenBy(e => e.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(token);

        return new PaginatedEventsResult(totalCount, items);
    }

    public Task<Event?> GetByIdAsync(Guid id, CancellationToken token) =>
        dbContext.Events.FirstOrDefaultAsync(e => e.Id == id, token);

    public async Task CreateAsync(Event @event, CancellationToken token)
    {
        dbContext.Events.Add(@event);
        await dbContext.SaveChangesAsync(token);
    }

    public async Task UpdateAsync(Event @event, CancellationToken token)
    {
        dbContext.Events.Update(@event);
        await dbContext.SaveChangesAsync(token);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken token)
    {
        // Bookings are loaded so that the cascade delete also works for providers without foreign keys (InMemory).
        var @event = await dbContext.Events
            .Include(e => e.Bookings)
            .FirstOrDefaultAsync(e => e.Id == id, token);

        if (@event == null)
        {
            return false;
        }

        dbContext.Events.Remove(@event);
        await dbContext.SaveChangesAsync(token);
        return true;
    }
}