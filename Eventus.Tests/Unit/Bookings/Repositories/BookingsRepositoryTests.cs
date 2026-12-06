using Eventus.Api.Contracts.Dto.Bookings;
using Eventus.AppServices.Repositories.Bookings;
using Eventus.AppServices.Services.Bookings;

namespace Eventus.Tests.Unit.Bookings.Repositories;

public class BookingsRepositoryTests : InMemoryDbTestsBase
{
    private Task<BookingDto> CreateBookingAsync(Guid eventId) =>
        ExecuteInScopeAsync<IBookingsService, BookingDto>(service => service.CreateBookingAsync(eventId, Token));

    private Task<IReadOnlyList<Guid>> GetPendingIdsAsync(int limit = 100) =>
        ExecuteInScopeAsync<IBookingsRepository, IReadOnlyList<Guid>>(
            repository => repository.GetPendingIdsAsync(limit, Token));

    [Fact]
    public async Task GetPendingIds_DifferentStatuses_ReturnsOnlyPendingBookings()
    {
        // Arrange
        const int totalSeats = 10;
        var @event = await CreateEventAsync(totalSeats);
        var pending = await CreateBookingAsync(@event.Id);
        var confirmed = await CreateBookingAsync(@event.Id);
        var rejected = await CreateBookingAsync(@event.Id);
        await ExecuteInScopeAsync<IBookingsService>(service => service.ConfirmBookingAsync(confirmed.Id, Token));
        await ExecuteInScopeAsync<IBookingsService>(service => service.RejectBookingAsync(rejected.Id, Token));

        // Act
        var actual = await GetPendingIdsAsync();

        // Assert
        Assert.Equal([pending.Id], actual);
    }

    [Fact]
    public async Task GetPendingIds_LimitIsLessThanPendingCount_ReturnsOldestBookings()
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
        var actual = await GetPendingIdsAsync(limit: 2);

        // Assert
        Assert.Equal([first.Id, second.Id], actual);
    }

    [InlineData(0)]
    [InlineData(-1)]
    [Theory]
    public async Task GetPendingIds_IncorrectLimit_ThrowsException(int limit)
    {
        // Arrange
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => GetPendingIdsAsync(limit));
    }
}