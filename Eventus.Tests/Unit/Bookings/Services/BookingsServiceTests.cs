using Eventus.Api.Contracts.Dto.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Exceptions;
using Eventus.AppServices.Services.Bookings;
using Eventus.AppServices.Services.Events;
using ContractBookingStatus = Eventus.Api.Contracts.Enums.Bookings.BookingStatus;

namespace Eventus.Tests.Unit.Bookings.Services;

public class BookingsServiceTests : InMemoryDbTestsBase
{
    private Task<BookingDto> CreateBookingAsync(Guid eventId) =>
        ExecuteInScopeAsync<IBookingsService, BookingDto>(service => service.CreateBookingAsync(eventId, Token));

    private Task<BookingDto> GetBookingAsync(Guid bookingId) =>
        ExecuteInScopeAsync<IBookingsService, BookingDto>(service => service.GetBookingByIdAsync(bookingId, Token));

    private Task<bool> RejectBookingAsync(Guid bookingId) =>
        ExecuteInScopeAsync<IBookingsService, bool>(service => service.RejectBookingAsync(bookingId, Token));

    private Task<BookingResult> ConfirmBookingAsync(Guid bookingId) =>
        ExecuteInScopeAsync<IBookingsService, BookingResult>(service => service.ConfirmBookingAsync(bookingId, Token));

    private Task<IReadOnlyList<Guid>> GetPendingBookingIdsAsync(int limit = 100) =>
        ExecuteInScopeAsync<IBookingsService, IReadOnlyList<Guid>>(
            service => service.GetPendingBookingIdsAsync(limit, Token));

    private async Task<int> GetAvailableSeatsAsync(Guid eventId)
    {
        var @event = await FindEventAsync(eventId);
        Assert.NotNull(@event);
        return @event.AvailableSeats;
    }

    #region NegativeCases

    [Fact]
    public async Task CreateBooking_NonExistentEvent_ThrowsNotFoundException()
    {
        // Arrange
        var eventId = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => CreateBookingAsync(eventId));
    }

    [Fact]
    public async Task CreateBooking_SeatsExhausted_ThrowsNoAvailableSeatsException()
    {
        // Arrange
        const int totalSeats = 1;
        var @event = await CreateEventAsync(totalSeats);
        await CreateBookingAsync(@event.Id);
        Assert.Equal(0, await GetAvailableSeatsAsync(@event.Id));

        // Act & Assert
        await Assert.ThrowsAsync<NoAvailableSeatsException>(() => CreateBookingAsync(@event.Id));
        Assert.Equal(1, await CountBookingsAsync(@event.Id));
    }

    [Fact]
    public async Task GetBookingById_NonExistentBooking_ThrowsNotFoundException()
    {
        // Arrange
        var bookingId = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => GetBookingAsync(bookingId));
    }

    [Fact]
    public async Task RejectBooking_AlreadyRejectedBooking_DoesNotReleaseSeatTwice()
    {
        // Arrange
        const int totalSeats = 2;
        var @event = await CreateEventAsync(totalSeats);
        var booking = await CreateBookingAsync(@event.Id);
        await CreateBookingAsync(@event.Id);
        Assert.True(await RejectBookingAsync(booking.Id));
        var oldAvailableSeats = await GetAvailableSeatsAsync(@event.Id);

        // Act
        var isRejected = await RejectBookingAsync(booking.Id);

        // Assert
        Assert.False(isRejected);
        Assert.Equal(oldAvailableSeats, await GetAvailableSeatsAsync(@event.Id));
    }

    [Fact]
    public async Task RejectBooking_NonExistentBooking_ReturnsFalse()
    {
        // Arrange
        var bookingId = Guid.NewGuid();

        // Act
        var isRejected = await RejectBookingAsync(bookingId);

        // Assert
        Assert.False(isRejected);
    }

    [Fact]
    public async Task ConfirmBooking_EventDeletedWithBookings_ThrowsNotFoundException()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var booking = await CreateBookingAsync(@event.Id);
        await ExecuteInScopeAsync<IEventsService>(service => service.DeleteEventAsync(@event.Id, Token));

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => ConfirmBookingAsync(booking.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => GetBookingAsync(booking.Id));
    }

    #endregion

    #region PositiveCases

    [Fact]
    public async Task CreateBooking_EventWithAvailableSeats_SavesPendingBooking()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);

        // Act
        var booking = await CreateBookingAsync(@event.Id);

        // Assert
        Assert.Equal(@event.Id, booking.EventId);
        Assert.Equal(ContractBookingStatus.Pending, booking.Status);
        Assert.Null(booking.ProcessedAt);

        var saved = await GetBookingAsync(booking.Id);
        Assert.Equal(ContractBookingStatus.Pending, saved.Status);
        Assert.Contains(booking.Id, await GetPendingBookingIdsAsync());
    }

    [Fact]
    public async Task CreateBooking_EventWithAvailableSeats_DecreasesAvailableSeatsByOne()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);

        // Act
        await CreateBookingAsync(@event.Id);

        // Assert
        Assert.Equal(totalSeats - 1, await GetAvailableSeatsAsync(@event.Id));
    }

    [Fact]
    public async Task CreateBooking_UpToSeatsLimit_AllBookingsSucceedWithUniqueIds()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var bookings = new BookingDto[totalSeats];

        // Act
        for (var i = 0; i < bookings.Length; ++i)
        {
            bookings[i] = await CreateBookingAsync(@event.Id);
        }

        // Assert
        Assert.Equal(0, await GetAvailableSeatsAsync(@event.Id));
        Assert.Distinct(bookings.Select(b => b.Id));
        Assert.Equal(totalSeats, await CountBookingsAsync(@event.Id));
    }

    [Fact]
    public async Task GetPendingBookingIds_DifferentStatuses_ReturnsOnlyPendingBookings()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var pending = await CreateBookingAsync(@event.Id);
        var confirmed = await CreateBookingAsync(@event.Id);
        var rejected = await CreateBookingAsync(@event.Id);
        await ConfirmBookingAsync(confirmed.Id);
        await RejectBookingAsync(rejected.Id);

        // Act
        var actual = await GetPendingBookingIdsAsync();

        // Assert
        Assert.Equal([pending.Id], actual);
    }

    [Fact]
    public async Task GetPendingBookingIds_LimitIsLessThanPendingCount_ReturnsOldestBookings()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var first = await CreateBookingAsync(@event.Id);
        await Task.Delay(10);
        var second = await CreateBookingAsync(@event.Id);
        await Task.Delay(10);
        await CreateBookingAsync(@event.Id);

        // Act
        var actual = await GetPendingBookingIdsAsync(limit: 2);

        // Assert
        Assert.Equal([first.Id, second.Id], actual);
    }

    [Fact]
    public async Task ConfirmBooking_PendingBooking_ConfirmsBookingAndKeepsSeatReserved()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var pendingBooking = await CreateBookingAsync(@event.Id);

        // Act
        var bookingResult = await ConfirmBookingAsync(pendingBooking.Id);

        // Assert
        Assert.Equal(BookingResult.Confirmed, bookingResult);
        var actual = await GetBookingAsync(pendingBooking.Id);
        Assert.Equal(ContractBookingStatus.Confirmed, actual.Status);
        Assert.NotNull(actual.ProcessedAt);
        Assert.Equal(totalSeats - 1, await GetAvailableSeatsAsync(@event.Id));
    }

    [Fact]
    public async Task RejectBooking_PendingBooking_RejectsBookingAndRestoresAvailableSeats()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var pendingBooking = await CreateBookingAsync(@event.Id);
        Assert.Equal(totalSeats - 1, await GetAvailableSeatsAsync(@event.Id));

        // Act
        var isRejected = await RejectBookingAsync(pendingBooking.Id);

        // Assert
        Assert.True(isRejected);
        Assert.Equal(totalSeats, await GetAvailableSeatsAsync(@event.Id));

        var actual = await GetBookingAsync(pendingBooking.Id);
        Assert.Equal(ContractBookingStatus.Rejected, actual.Status);
        Assert.NotNull(actual.ProcessedAt);
    }

    [Fact]
    public async Task RejectBooking_ThenCreateBooking_SameSeatCanBeBookedAgain()
    {
        // Arrange
        const int totalSeats = 1;
        var @event = await CreateEventAsync(totalSeats);
        var pendingBooking = await CreateBookingAsync(@event.Id);
        await RejectBookingAsync(pendingBooking.Id);
        var rejectedBooking = await GetBookingAsync(pendingBooking.Id);
        Assert.Equal(ContractBookingStatus.Rejected, rejectedBooking.Status);
        Assert.NotNull(rejectedBooking.ProcessedAt);

        // Act
        var newBooking = await CreateBookingAsync(@event.Id);

        // Assert
        Assert.NotEqual(rejectedBooking.Id, newBooking.Id);
        Assert.Equal(ContractBookingStatus.Pending, newBooking.Status);
        Assert.Equal(0, await GetAvailableSeatsAsync(@event.Id));
    }

    [Fact]
    public async Task ConfirmBooking_RejectedBooking_ReturnsAlreadyProcessedResult()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var pendingBooking = await CreateBookingAsync(@event.Id);
        await RejectBookingAsync(pendingBooking.Id);

        // Act
        var bookingResult = await ConfirmBookingAsync(pendingBooking.Id);

        // Assert
        Assert.Equal(BookingResult.AlreadyProcessed, bookingResult);
        var actualBooking = await GetBookingAsync(pendingBooking.Id);
        Assert.Equal(ContractBookingStatus.Rejected, actualBooking.Status);
        Assert.Equal(totalSeats, await GetAvailableSeatsAsync(@event.Id));
    }

    #endregion

    #region Concurrency

    /// <summary>
    /// 5 seats, 20 concurrent requests (each in its own scope, as in real HTTP requests):
    /// exactly 5 succeed, 15 throw NoAvailableSeatsException, AvailableSeats == 0.
    /// </summary>
    [Fact]
    public async Task CreateBooking_ConcurrentOverBooking_OnlyAvailableSeatsAreBooked()
    {
        // Arrange
        const int totalSeats = 5;
        const int concurrentRequests = 20;
        var @event = await CreateEventAsync(totalSeats);

        // Act
        var exceptions = await Task.WhenAll(Enumerable.Range(0, concurrentRequests)
            .Select(_ => Record.ExceptionAsync(() => CreateBookingAsync(@event.Id))));

        // Assert
        Assert.Equal(totalSeats, exceptions.Count(ex => ex == null));
        Assert.Equal(concurrentRequests - totalSeats, exceptions.Count(ex => ex is NoAvailableSeatsException));
        Assert.Equal(0, await GetAvailableSeatsAsync(@event.Id));
        Assert.Equal(totalSeats, await CountBookingsAsync(@event.Id));
    }

    /// <summary>
    /// 10 seats, 10 concurrent requests (each in its own scope): 10 bookings with unique ids.
    /// </summary>
    [Fact]
    public async Task CreateBooking_ConcurrentRequestsUpToSeatsLimit_AllBookingIdsAreUnique()
    {
        // Arrange
        const int totalSeats = 10;
        const int concurrentRequests = 10;
        var @event = await CreateEventAsync(totalSeats);

        // Act
        var bookings = await Task.WhenAll(Enumerable.Range(0, concurrentRequests)
            .Select(_ => CreateBookingAsync(@event.Id)));

        // Assert
        Assert.Distinct(bookings.Select(b => b.Id));
        Assert.Equal(0, await GetAvailableSeatsAsync(@event.Id));
    }

    #endregion
}