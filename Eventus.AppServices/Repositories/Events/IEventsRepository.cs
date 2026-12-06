using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Data.Dto.Events;
using Eventus.AppServices.Data.Requests.Events;

namespace Eventus.AppServices.Repositories.Events;

public interface IEventsRepository
{
    Task<PaginatedEventsResult> GetByFilterAsync(GetEventsByFilterRequest request, CancellationToken token);

    /// <summary>
    /// Returns the tracked event: its changes are saved by the next save of any repository in the same scope.
    /// </summary>
    Task<Event?> GetByIdAsync(Guid id, CancellationToken token);

    Task CreateAsync(Event @event, CancellationToken token);

    Task UpdateAsync(Event @event, CancellationToken token);

    /// <summary>
    /// Deletes the event together with its bookings.
    /// </summary>
    /// <returns><c>false</c> if the event does not exist.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken token);
}