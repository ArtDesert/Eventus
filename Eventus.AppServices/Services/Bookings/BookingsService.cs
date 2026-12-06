using Eventus.Api.Contracts.Dto.Bookings;
using Eventus.AppServices.Data;
using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Exceptions;
using Eventus.AppServices.Repositories.Bookings;
using Eventus.AppServices.Repositories.Events;

namespace Eventus.AppServices.Services.Bookings;

internal sealed class BookingsService(
    IBookingsRepository bookingsRepository,
    IEventsRepository eventsRepository) : IBookingsService
{
    public async Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var @event = await eventsRepository.GetByIdAsync(eventId, token)
                         ?? throw new NotFoundException($"Event with ID: {eventId} not found.");

            if (!@event.TryReserveSeats())
            {
                throw new NoAvailableSeatsException($"No available seats for event {@event.Id}.");
            }

            var booking = new Booking(Guid.NewGuid(), eventId);

            // The booking and the reserved seat are saved in one transaction.
            // Point of no return: they are saved even if the request is canceled.
            await bookingsRepository.CreateAsync(booking, CancellationToken.None);

            return MapToBookingDto(booking);
        }
        finally
        {
            EventsBookingsSemaphore.Semaphore.Release();
        }
    }

    public async Task<BookingDto> GetBookingByIdAsync(Guid id, CancellationToken token)
    {
        var booking = await bookingsRepository.GetByIdAsync(id, token)
                      ?? throw new NotFoundException($"Booking with ID: {id} not found.");

        return MapToBookingDto(booking);
    }

    public async Task<BookingResult> ConfirmBookingAsync(Guid bookingId, CancellationToken token)
    {
        await EventsBookingsSemaphore.Semaphore.WaitAsync(token);
        try
        {
            var booking = await bookingsRepository.GetByIdAsync(bookingId, token)
                          ?? throw new NotFoundException($"Booking with ID: {bookingId} not found.");

            if (booking.Status != BookingStatus.Pending)
            {
                return BookingResult.AlreadyProcessed;
            }

            booking.Confirm();
            await bookingsRepository.UpdateAsync(booking, token);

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
            var booking = await bookingsRepository.GetByIdAsync(bookingId, token);

            // The seat is released only on the transition from Pending, so it cannot be released twice.
            if (booking == null || !booking.TryReject())
            {
                return false;
            }

            // The event cannot be missing: bookings are deleted together with their event.
            var @event = await eventsRepository.GetByIdAsync(booking.EventId, token)
                         ?? throw new NotFoundException($"Event with ID: {booking.EventId} not found.");
            @event.ReleaseSeats();

            // The rejected booking and the released seat are saved in one transaction.
            await bookingsRepository.UpdateAsync(booking, token);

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