using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Exceptions;

namespace Eventus.AppServices.Data.Domain.Events;

public class Event
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    public Guid Id { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public DateTime StartAt { get; private set; }

    public DateTime EndAt { get; private set; }

    public int TotalSeats { get; private set; }

    public int AvailableSeats { get; private set; }

    public ICollection<Booking> Bookings { get; private set; } = new List<Booking>();

    /// <summary>
    /// Constructor for EF Core.
    /// </summary>
    private Event()
    {
        Title = null!;
    }

    public Event(Guid id, string title, string? description, DateTime startAt, DateTime endAt, int totalSeats)
    {
        Validate(id, title, description, startAt, endAt, totalSeats, totalSeats);

        Id = id;
        Title = title;
        Description = description;
        StartAt = startAt;
        EndAt = endAt;
        TotalSeats = totalSeats;
        AvailableSeats = totalSeats;
    }

    public void Update(string title, string? description, DateTime startAt, DateTime endAt)
    {
        Validate(Id, title, description, startAt, endAt, TotalSeats, AvailableSeats);

        Title = title;
        Description = description;
        StartAt = startAt;
        EndAt = endAt;
    }

    public bool TryReserveSeats(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        if (count > AvailableSeats)
        {
            return false;
        }

        AvailableSeats -= count;
        return true;
    }

    public void ReleaseSeats(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        if (count > TotalSeats - AvailableSeats)
        {
            throw new InvalidOperationException(
                $"Cannot release {count} seats: only {TotalSeats - AvailableSeats} reserved for event {Id}.");
        }

        AvailableSeats += count;
    }

    private static void Validate(
        Guid id,
        string title,
        string? description,
        DateTime startAt,
        DateTime endAt,
        int totalSeats,
        int availableSeats)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("Event id is default.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Title is required.", nameof(Title));
        }

        if (title.Length > TitleMaxLength)
        {
            throw new DomainValidationException(
                $"Title must not be longer than {TitleMaxLength} characters.", nameof(Title));
        }

        if (description?.Length > DescriptionMaxLength)
        {
            throw new DomainValidationException(
                $"Description must not be longer than {DescriptionMaxLength} characters.", nameof(Description));
        }

        if (startAt == default)
        {
            throw new DomainValidationException("Start date must be filled.", nameof(StartAt));
        }

        if (endAt == default)
        {
            throw new DomainValidationException("End date must be filled.", nameof(EndAt));
        }

        if (startAt > endAt)
        {
            throw new DomainValidationException("Start date must not be later than end date.", nameof(StartAt));
        }

        if (totalSeats <= 0)
        {
            throw new DomainValidationException("Total count of seats must be more than zero.", nameof(TotalSeats));
        }

        if (availableSeats < 0 || availableSeats > totalSeats)
        {
            throw new DomainValidationException(
                "Available count of seats must not be less than zero or more than total count of seats.",
                nameof(AvailableSeats));
        }
    }
}