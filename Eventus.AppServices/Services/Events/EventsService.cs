using Eventus.Api.Contracts.Dto.Events;
using Eventus.AppServices.Data;
using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.Exceptions;
using Eventus.AppServices.Repositories.Events;

namespace Eventus.AppServices.Services.Events;

internal sealed class EventsService(IEventsRepository eventsRepository) : IEventsService
{
    public async Task<PaginatedEventsResultDto> GetEventsByFilterAsync(
        GetEventsByFilterRequest request, CancellationToken token)
    {
        var result = await eventsRepository.GetByFilterAsync(request, token);

        return new PaginatedEventsResultDto
        {
            TotalCount = result.TotalCount,
            Items = [.. result.Items.Select(MapToEventDto)],
            Page = request.Page,
            ItemsCount = result.Items.Count,
        };
    }

    public async Task<EventDto> GetEventByIdAsync(Guid id, CancellationToken token)
    {
        var @event = await eventsRepository.GetByIdAsync(id, token)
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

        await eventsRepository.CreateAsync(@event, token);

        return MapToEventDto(@event);
    }

    public async Task UpdateEventAsync(UpdateEventRequest request, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var @event = await eventsRepository.GetByIdAsync(request.Id, token)
                         ?? throw new NotFoundException($"Event with ID: {request.Id} not found.");

            @event.Update(request.Title, request.Description, request.StartAt, request.EndAt);
            await eventsRepository.UpdateAsync(@event, token);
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
            if (!await eventsRepository.DeleteAsync(id, token))
            {
                throw new NotFoundException($"Event with ID: {id} not found.");
            }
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