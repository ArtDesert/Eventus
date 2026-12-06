using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Repositories.Bookings;
using Eventus.AppServices.Repositories.Events;
using Microsoft.EntityFrameworkCore;

namespace Eventus.Tests.Integration.Bookings.Tests;

[Collection("Postgres")]
public class BookingsRepositoryTests(PostgresFixture fixture) : RepositoryTestsBase(fixture)
{
    private static Booking NewBooking(Guid eventId) => new(Guid.NewGuid(), eventId);

    #region CreateAsync

    [Fact]
    public async Task CreateBooking_NewBooking_SavesBookingToDatabase()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        var booking = NewBooking(@event.Id);

        // Act
        await using (var context = CreateContext())
        {
            await new BookingsRepository(context).CreateAsync(booking, Token);
        }

        // Assert
        var savedBooking = await FindBookingAsync(booking.Id);
        Assert.NotNull(savedBooking);
        Assert.Equal(@event.Id, savedBooking.EventId);
        Assert.Equal(BookingStatus.Pending, savedBooking.Status);
        Assert.Null(savedBooking.ProcessedAt);
        AssertDateEqual(booking.CreatedAt, savedBooking.CreatedAt);
        Assert.Equal(1, await CountBookingsAsync());
    }

    [Fact]
    public async Task CreateBooking_WithReservingSeats_SavesBookingAndSeatInOneSave()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        var booking = NewBooking(@event.Id);

        // Act: the same scenario as in BookingsService - one context for both repositories.
        await using (var context = CreateContext())
        {
            var trackedEvent = await new EventsRepository(context).GetByIdAsync(@event.Id, Token);
            Assert.NotNull(trackedEvent);
            Assert.True(trackedEvent.TryReserveSeats());
            await new BookingsRepository(context).CreateAsync(booking, Token);
        }

        // Assert
        Assert.NotNull(await FindBookingAsync(booking.Id));
        var savedEvent = await FindEventAsync(@event.Id);
        Assert.NotNull(savedEvent);
        Assert.Equal(@event.TotalSeats - 1, savedEvent.AvailableSeats);
    }

    [Fact]
    public async Task CreateBooking_EventDoesNotExist_ThrowsDbUpdateException()
    {
        // Arrange
        await using var context = CreateContext();

        // Act & Assert
        await Assert.ThrowsAsync<DbUpdateException>(
            () => new BookingsRepository(context).CreateAsync(NewBooking(Guid.NewGuid()), Token));
    }

    [Fact]
    public async Task CreateBooking_FailedSave_DoesNotSaveReservedSeat()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var existingBooking = NewBooking(@event.Id);
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(existingBooking);

        // Act: the booking id already exists, so the whole save (booking + seat) is rolled back.
        await using (var context = CreateContext())
        {
            var trackedEvent = await new EventsRepository(context).GetByIdAsync(@event.Id, Token);
            Assert.NotNull(trackedEvent);
            trackedEvent.TryReserveSeats();
            var duplicate = new Booking(existingBooking.Id, @event.Id);

            await Assert.ThrowsAsync<DbUpdateException>(
                () => new BookingsRepository(context).CreateAsync(duplicate, Token));
        }

        // Assert
        var savedEvent = await FindEventAsync(@event.Id);
        Assert.NotNull(savedEvent);
        Assert.Equal(@event.TotalSeats, savedEvent.AvailableSeats);
        Assert.Equal(1, await CountBookingsAsync());
    }

    #endregion

    #region GetByIdAsync

    [Fact]
    public async Task GetById_BookingExists_ReturnsTrackedBookingWithAllFields()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var booking = NewBooking(@event.Id);
        booking.Confirm();
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(booking);
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetByIdAsync(booking.Id, Token);

        // Assert
        Assert.NotNull(actual);
        Assert.Equal(booking.Id, actual.Id);
        Assert.Equal(@event.Id, actual.EventId);
        Assert.Equal(BookingStatus.Confirmed, actual.Status);
        AssertDateEqual(booking.CreatedAt, actual.CreatedAt);
        Assert.NotNull(actual.ProcessedAt);
        AssertDateEqual(booking.ProcessedAt!.Value, actual.ProcessedAt.Value);
        Assert.Equal(EntityState.Unchanged, context.Entry(actual).State);
    }

    [Fact]
    public async Task GetById_BookingDoesNotExist_ReturnsNull()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(NewBooking(@event.Id));
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetByIdAsync(Guid.NewGuid(), Token);

        // Assert
        Assert.Null(actual);
    }

    #endregion

    #region GetPendingIdsAsync

    [Fact]
    public async Task GetPendingIds_DifferentStatuses_ReturnsOnlyPendingBookings()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var pending = NewBooking(@event.Id);
        var confirmed = NewBooking(@event.Id);
        confirmed.Confirm();
        var rejected = NewBooking(@event.Id);
        rejected.Reject();
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(pending, confirmed, rejected);
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetPendingIdsAsync(10, Token);

        // Assert
        Assert.Equal([pending.Id], actual);
    }

    [Fact]
    public async Task GetPendingIds_BookingsInsertedInRandomOrder_ReturnsOldestFirst()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var bookings = await CreateBookingsWithIncreasingCreatedAtAsync(@event.Id, 3);
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(bookings[2], bookings[0], bookings[1]);
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetPendingIdsAsync(10, Token);

        // Assert
        Assert.Equal(bookings.Select(b => b.Id), actual);
    }

    [Fact]
    public async Task GetPendingIds_LimitIsLessThanPendingCount_ReturnsOldestBookings()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var bookings = await CreateBookingsWithIncreasingCreatedAtAsync(@event.Id, 3);
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(bookings[2], bookings[1], bookings[0]);
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetPendingIdsAsync(2, Token);

        // Assert
        Assert.Equal([bookings[0].Id, bookings[1].Id], actual);
    }

    [Fact]
    public async Task GetPendingIds_NoPendingBookings_ReturnsEmptyList()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var confirmed = NewBooking(@event.Id);
        confirmed.Confirm();
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(confirmed);
        await using var context = CreateContext();

        // Act
        var actual = await new BookingsRepository(context).GetPendingIdsAsync(10, Token);

        // Assert
        Assert.Empty(actual);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetPendingIds_IncorrectLimit_ThrowsArgumentOutOfRangeException(int limit)
    {
        // Arrange
        await using var context = CreateContext();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new BookingsRepository(context).GetPendingIdsAsync(limit, Token));
    }

    #endregion

    #region UpdateAsync

    [Fact]
    public async Task UpdateBooking_DetachedConfirmedBooking_SavesStatusAndProcessedAt()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        var booking = NewBooking(@event.Id);
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(booking);
        booking.Confirm();

        // Act: the booking is not tracked by this context, the repository has to attach it.
        await using (var context = CreateContext())
        {
            await new BookingsRepository(context).UpdateAsync(booking, Token);
        }

        // Assert
        var saved = await FindBookingAsync(booking.Id);
        Assert.NotNull(saved);
        Assert.Equal(BookingStatus.Confirmed, saved.Status);
        Assert.NotNull(saved.ProcessedAt);
        AssertDateEqual(booking.ProcessedAt!.Value, saved.ProcessedAt.Value);
    }

    [Fact]
    public async Task UpdateBooking_RejectWithReleasingSeat_SavesBookingAndSeatInOneSave()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        @event.TryReserveSeats();
        var booking = NewBooking(@event.Id);
        await SeedEventsAsync(@event);
        await SeedBookingsAsync(booking);

        // Act: the same scenario as in BookingsService - one context for both repositories.
        await using (var context = CreateContext())
        {
            var bookingsRepository = new BookingsRepository(context);
            var trackedBooking = await bookingsRepository.GetByIdAsync(booking.Id, Token);
            var trackedEvent = await new EventsRepository(context).GetByIdAsync(@event.Id, Token);
            Assert.NotNull(trackedBooking);
            Assert.NotNull(trackedEvent);
            Assert.True(trackedBooking.TryReject());
            trackedEvent.ReleaseSeats();

            await bookingsRepository.UpdateAsync(trackedBooking, Token);
        }

        // Assert
        var savedBooking = await FindBookingAsync(booking.Id);
        Assert.NotNull(savedBooking);
        Assert.Equal(BookingStatus.Rejected, savedBooking.Status);
        var savedEvent = await FindEventAsync(@event.Id);
        Assert.NotNull(savedEvent);
        Assert.Equal(@event.TotalSeats, savedEvent.AvailableSeats);
    }

    [Fact]
    public async Task UpdateBooking_BookingDoesNotExist_ThrowsDbUpdateConcurrencyException()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        await using var context = CreateContext();

        // Act & Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => new BookingsRepository(context).UpdateAsync(NewBooking(@event.Id), Token));
    }

    #endregion

    /// <summary>
    /// Creates bookings with strictly increasing CreatedAt (more than the database precision apart).
    /// </summary>
    private static async Task<Booking[]> CreateBookingsWithIncreasingCreatedAtAsync(Guid eventId, int count)
    {
        var bookings = new Booking[count];
        for (var i = 0; i < count; ++i)
        {
            bookings[i] = NewBooking(eventId);
            await Task.Delay(TimeSpan.FromMilliseconds(5));
        }

        return bookings;
    }
}
