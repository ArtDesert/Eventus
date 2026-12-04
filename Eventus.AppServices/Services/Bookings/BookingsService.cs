using Eventus.Api.Contracts.Dto.Bookings;
using Eventus.AppServices.Data;
using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.DataAccess;
using Eventus.AppServices.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Eventus.AppServices.Services.Bookings;

internal sealed class BookingsService(AppDbContext dbContext) : IBookingsService
{
    public async Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var @event = await dbContext.Events.FirstOrDefaultAsync(e => e.Id == eventId, token)
                         ?? throw new NotFoundException($"Event with ID: {eventId} not found.");

            if (!@event.TryReserveSeats())
            {
                throw new NoAvailableSeatsException($"No available seats for event {@event.Id}.");
            }

            var booking = new Booking(Guid.NewGuid(), eventId);
            dbContext.Bookings.Add(booking);

            // Point of no return: the booking and the reserved seat are saved together even if the request is canceled.
            await dbContext.SaveChangesAsync(CancellationToken.None);

            return MapToBookingDto(booking);
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    public async Task<BookingDto> GetBookingByIdAsync(Guid id, CancellationToken token)
    {
        var booking = await dbContext.Bookings
                          .AsNoTracking()
                          .FirstOrDefaultAsync(b => b.Id == id, token)
                      ?? throw new NotFoundException($"Booking with ID: {id} not found.");

        return MapToBookingDto(booking);
    }

    public async Task<IReadOnlyList<Guid>> GetPendingBookingIdsAsync(int limit, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        return await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Status == BookingStatus.Pending)
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Id)
            .Take(limit)
            .ToListAsync(token);
    }

    public async Task<BookingResult> ConfirmBookingAsync(Guid bookingId, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var booking = await dbContext.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, token)
                          ?? throw new NotFoundException($"Booking with ID: {bookingId} not found.");

            if (booking.Status != BookingStatus.Pending)
            {
                return BookingResult.AlreadyProcessed;
            }

            booking.Confirm();
            await dbContext.SaveChangesAsync(token);

            return BookingResult.Confirmed;
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    public async Task<bool> RejectBookingAsync(Guid bookingId, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var booking = await dbContext.Bookings
                .Include(b => b.Event)
                .FirstOrDefaultAsync(b => b.Id == bookingId, token);

            // The seat is released only on the transition from Pending, so it cannot be released twice.
            if (booking == null || !booking.TryReject())
            {
                return false;
            }

            booking.Event.ReleaseSeats();

            // The rejected booking and the released seat are saved in one transaction.
            await dbContext.SaveChangesAsync(token);

            return true;
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    private static BookingDto MapToBookingDto(Booking booking)
    {
        return new BookingDto
        {
            Id = booking.Id,
            EventId = booking.EventId,
            Status = MapBookingStatus(booking.Status),
            CreatedAt = booking.CreatedAt,
            ProcessedAt = booking.ProcessedAt,
        };
    }

    private static Api.Contracts.Enums.Bookings.BookingStatus MapBookingStatus(BookingStatus status) =>
        status switch
        {
            BookingStatus.Unknown => Api.Contracts.Enums.Bookings.BookingStatus.Unknown,
            BookingStatus.Pending => Api.Contracts.Enums.Bookings.BookingStatus.Pending,
            BookingStatus.Confirmed => Api.Contracts.Enums.Bookings.BookingStatus.Confirmed,
            BookingStatus.Rejected => Api.Contracts.Enums.Bookings.BookingStatus.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
}