using Eventus.Api.Contracts.Dto.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Services.Bookings;

namespace Eventus.Tests.Integration.Bookings.Fake;

public class BookingsThrowingService : IBookingsService
{
    public Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken token)
    {
        throw new InvalidOperationException();
    }

    public Task<BookingDto> GetBookingByIdAsync(Guid id, CancellationToken token)
    {
        throw new InvalidOperationException();
    }

    public Task<IReadOnlyList<Guid>> GetPendingBookingIdsAsync(int limit, CancellationToken token)
    {
        throw new InvalidOperationException();
    }

    public Task<BookingResult> ConfirmBookingAsync(Guid bookingId, CancellationToken token)
    {
        throw new InvalidOperationException();
    }

    public Task<bool> RejectBookingAsync(Guid bookingId, CancellationToken token)
    {
        throw new InvalidOperationException();
    }
}