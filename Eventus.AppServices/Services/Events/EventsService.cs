using Eventus.Api.Contracts.Dto.Events;
using Eventus.AppServices.Data;
using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.DataAccess;
using Eventus.AppServices.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Eventus.AppServices.Services.Events;

internal sealed class EventsService(AppDbContext dbContext) : IEventsService
{
    public async Task<PaginatedEventsResultDto> GetEventsByFilterAsync(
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

        return new PaginatedEventsResultDto
        {
            TotalCount = totalCount,
            Items = [.. items.Select(MapToEventDto)],
            Page = request.Page,
            ItemsCount = items.Count,
        };
    }

    public async Task<EventDto> GetEventByIdAsync(Guid id, CancellationToken token)
    {
        var @event = await dbContext.Events
                         .AsNoTracking()
                         .FirstOrDefaultAsync(e => e.Id == id, token)
                     ?? throw new NotFoundException($"Event with ID: {id} not found.");

        return MapToEventDto(@event);
    }

    public async Task<EventDto> CreateEventAsync(CreateEventRequest request, CancellationToken token)
    {
        var @event = new Event(
            Guid.NewGuid(),
            request.Title,
            request.Description,
            request.StartAt,
            request.EndAt,
            request.TotalSeats);

        dbContext.Events.Add(@event);
        await dbContext.SaveChangesAsync(token);

        return MapToEventDto(@event);
    }

    public async Task UpdateEventAsync(UpdateEventRequest request, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var @event = await dbContext.Events.FirstOrDefaultAsync(e => e.Id == request.Id, token)
                         ?? throw new NotFoundException($"Event with ID: {request.Id} not found.");

            @event.Update(request.Title, request.Description, request.StartAt, request.EndAt);
            await dbContext.SaveChangesAsync(token);
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    public async Task DeleteEventAsync(Guid id, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            // Bookings are loaded so that the cascade delete also works for providers without foreign keys.
            var @event = await dbContext.Events
                             .Include(e => e.Bookings)
                             .FirstOrDefaultAsync(e => e.Id == id, token)
                         ?? throw new NotFoundException($"Event with ID: {id} not found.");

            dbContext.Events.Remove(@event);
            await dbContext.SaveChangesAsync(token);
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    private static EventDto MapToEventDto(Event @event)
    {
        return new EventDto
        {
            Id = @event.Id,
            Title = @event.Title,
            Description = @event.Description,
            StartAt = @event.StartAt,
            EndAt = @event.EndAt,
            TotalSeats = @event.TotalSeats,
            AvailableSeats = @event.AvailableSeats
        };
    }
}