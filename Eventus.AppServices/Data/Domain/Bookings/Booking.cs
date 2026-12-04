using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Exceptions;

namespace Eventus.AppServices.Data.Domain.Bookings;

public class Booking
{
    public Guid Id { get; private set; }

    public Guid EventId { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public Event Event { get; private set; } = null!;

    /// <summary>
    /// Constructor for EF Core.
    /// </summary>
    private Booking()
    {
    }

    public Booking(Guid id, Guid eventId)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("Booking id is default.", nameof(Id));
        }

        if (eventId == Guid.Empty)
        {
            throw new DomainValidationException("Event id is default.", nameof(EventId));
        }

        Id = id;
        EventId = eventId;
        Status = BookingStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public void Confirm()
    {
        if (Status != BookingStatus.Pending)
        {
            throw new BookingProcessingException(
                $"You cannot complete the booking if the status is not pending. Current status is: '{Status}'");
        }

        Status = BookingStatus.Confirmed;
        ProcessedAt = DateTime.UtcNow;
    }

    public void Reject()
    {
        if (!TryReject())
        {
            throw new BookingProcessingException(
                $"You cannot reject the booking if the status is not pending. Current status is: '{Status}'");
        }
    }

    public bool TryReject()
    {
        if (Status != BookingStatus.Pending)
        {
            return false;
        }

        Status = BookingStatus.Rejected;
        ProcessedAt = DateTime.UtcNow;
        return true;
    }
}