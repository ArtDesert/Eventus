using Eventus.AppServices.Data.Domain.Bookings;

namespace Eventus.AppServices.Repositories.Bookings;

public interface IBookingsRepository
{
    /// <summary>
    /// Returns the tracked booking: its changes are saved by the next save of any repository in the same scope.
    /// </summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken token);

    /// <summary>
    /// Returns ids of the oldest pending bookings.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetPendingIdsAsync(int limit, CancellationToken token);

    /// <summary>
    /// Adds the booking. All tracked changes of the scope (e.g. the reserved seat of the event)
    /// are saved together with it in one transaction.
    /// </summary>
    Task CreateAsync(Booking booking, CancellationToken token);

    /// <summary>
    /// Updates the booking. All tracked changes of the scope (e.g. the released seat of the event)
    /// are saved together with it in one transaction.
    /// </summary>
    Task UpdateAsync(Booking booking, CancellationToken token);
}