using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.Repositories.Events;
using Eventus.Tests.Unit.Events.Services.Filter.Cases;
using Eventus.Tests.Unit.Events.Services.Filter.Data;
using Microsoft.EntityFrameworkCore;

namespace Eventus.Tests.Integration.Events.Tests;

[Collection("Postgres")]
public class EventsRepositoryTests(PostgresFixture fixture) : RepositoryTestsBase(fixture)
{
    #region GetByFilterAsync

    [Theory]
    [MemberData(nameof(GetEventsByFilterTestCases.FilterByTitleTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.FilterByDatesTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.PaginatedEventsTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    [MemberData(nameof(GetEventsByFilterTestCases.CombinedFilterTestCases),
        MemberType = typeof(GetEventsByFilterTestCases))]
    public async Task GetByFilter_FilterAndPagination_ReturnsMatchedEventsInCorrectOrder(
        string _,
        GetEventsByFilterRequest request,
        ExpectedEventsPage expected)
    {
        // Arrange
        await SeedEventsAsync([.. TestEventsData.All]);
        await using var context = CreateContext();

        // Act
        var actual = await new EventsRepository(context).GetByFilterAsync(request, Token);

        // Assert
        Assert.Equal(expected.TotalCount, actual.TotalCount);
        Assert.Equal(expected.Items.Select(e => e.Id), actual.Items.Select(e => e.Id));
    }

    [Fact]
    public async Task GetByFilter_TitleWithLikeWildcards_MatchesTitleLiterally()
    {
        // Arrange
        var discount = TestDataFactory.BuildEvent(eventId: Guid.NewGuid(), title: "Sale 50% off");
        var other = TestDataFactory.BuildEvent(eventId: Guid.NewGuid(), title: "Sale 50 percent");
        await SeedEventsAsync(discount, other);
        await using var context = CreateContext();
        var request = new GetEventsByFilterRequest("50%", null, null, 1, 10);

        // Act
        var actual = await new EventsRepository(context).GetByFilterAsync(request, Token);

        // Assert
        Assert.Equal(1, actual.TotalCount);
        Assert.Equal([discount.Id], actual.Items.Select(e => e.Id));
    }

    [Fact]
    public async Task GetByFilter_EventsWithSameStartAt_OrdersById()
    {
        // Arrange
        var startAt = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var events = Enumerable.Range(0, 5)
            .Select(_ => TestDataFactory.BuildEvent(eventId: Guid.NewGuid(), startAt: startAt, endAt: startAt))
            .ToArray();
        await SeedEventsAsync(events);
        await using var context = CreateContext();
        var request = new GetEventsByFilterRequest(null, null, null, 1, 10);

        // Act
        var firstCall = await new EventsRepository(context).GetByFilterAsync(request, Token);
        var secondCall = await new EventsRepository(context).GetByFilterAsync(request, Token);

        // Assert: the order is stable, so pages do not overlap.
        Assert.Equal(5, firstCall.Items.Count);
        Assert.Equal(firstCall.Items.Select(e => e.Id), secondCall.Items.Select(e => e.Id));
    }

    [Fact]
    public async Task GetByFilter_EventExists_ReturnsAllFieldsAndDoesNotTrackEntities()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        @event.TryReserveSeats(3);
        await SeedEventsAsync(@event);
        await using var context = CreateContext();
        var request = new GetEventsByFilterRequest(null, null, null, 1, 10);

        // Act
        var actual = await new EventsRepository(context).GetByFilterAsync(request, Token);

        // Assert
        AssertEventEqual(@event, Assert.Single(actual.Items));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetByFilter_EmptyDatabase_ReturnsEmptyResult()
    {
        // Arrange
        await using var context = CreateContext();
        var request = new GetEventsByFilterRequest(null, null, null, 1, 10);

        // Act
        var actual = await new EventsRepository(context).GetByFilterAsync(request, Token);

        // Assert
        Assert.Equal(0, actual.TotalCount);
        Assert.Empty(actual.Items);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    public async Task GetByFilter_IncorrectPagination_ThrowsArgumentOutOfRangeException(int page, int pageSize)
    {
        // Arrange
        await using var context = CreateContext();
        var request = new GetEventsByFilterRequest(null, null, null, page, pageSize);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => new EventsRepository(context).GetByFilterAsync(request, Token));
    }

    #endregion

    #region GetByIdAsync

    [Fact]
    public async Task GetById_EventExists_ReturnsTrackedEventWithAllFields()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        await using var context = CreateContext();

        // Act
        var actual = await new EventsRepository(context).GetByIdAsync(@event.Id, Token);

        // Assert
        Assert.NotNull(actual);
        AssertEventEqual(@event, actual);
        Assert.Equal(EntityState.Unchanged, context.Entry(actual).State);
    }

    [Fact]
    public async Task GetById_EventDoesNotExist_ReturnsNull()
    {
        // Arrange
        await SeedEventsAsync(TestDataFactory.Event);
        await using var context = CreateContext();

        // Act
        var actual = await new EventsRepository(context).GetByIdAsync(Guid.NewGuid(), Token);

        // Assert
        Assert.Null(actual);
    }

    #endregion

    #region CreateAsync

    [Fact]
    public async Task Create_NewEvent_SavesEventToDatabase()
    {
        // Arrange
        var @event = TestDataFactory.Event;

        // Act
        await using (var context = CreateContext())
        {
            await new EventsRepository(context).CreateAsync(@event, Token);
        }

        // Assert
        var saved = await FindEventAsync(@event.Id);
        Assert.NotNull(saved);
        AssertEventEqual(@event, saved);
    }

    [Fact]
    public async Task Create_EventWithLocalDates_SavesDatesInUtc()
    {
        // Arrange
        var startAt = new DateTime(2027, 5, 1, 10, 0, 0, DateTimeKind.Local);
        var @event = TestDataFactory.BuildEvent(startAt: startAt, endAt: startAt.AddHours(2));

        // Act
        await using (var context = CreateContext())
        {
            await new EventsRepository(context).CreateAsync(@event, Token);
        }

        // Assert
        var saved = await FindEventAsync(@event.Id);
        Assert.NotNull(saved);
        AssertDateEqual(startAt.ToUniversalTime(), saved.StartAt);
        AssertDateEqual(startAt.AddHours(2).ToUniversalTime(), saved.EndAt);
    }

    [Fact]
    public async Task Create_EventWithExistingId_ThrowsDbUpdateException()
    {
        // Arrange
        await SeedEventsAsync(TestDataFactory.Event);
        await using var context = CreateContext();

        // Act & Assert
        await Assert.ThrowsAsync<DbUpdateException>(
            () => new EventsRepository(context).CreateAsync(TestDataFactory.Event, Token));
    }

    #endregion

    #region UpdateAsync

    [Fact]
    public async Task Update_DetachedEvent_SavesChangedFields()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);
        var newStartAt = new DateTime(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);
        @event.Update("New title", null, newStartAt, newStartAt.AddDays(1));
        @event.TryReserveSeats(2);

        // Act: the event is not tracked by this context, the repository has to attach it.
        await using (var context = CreateContext())
        {
            await new EventsRepository(context).UpdateAsync(@event, Token);
        }

        // Assert
        var saved = await FindEventAsync(@event.Id);
        Assert.NotNull(saved);
        AssertEventEqual(@event, saved);
    }

    [Fact]
    public async Task Update_TrackedEvent_SavesChangedFields()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);

        // Act
        await using (var context = CreateContext())
        {
            var repository = new EventsRepository(context);
            var tracked = await repository.GetByIdAsync(@event.Id, Token);
            Assert.NotNull(tracked);
            tracked.Update("New title", "New description", tracked.StartAt, tracked.EndAt);
            await repository.UpdateAsync(tracked, Token);
        }

        // Assert
        var saved = await FindEventAsync(@event.Id);
        Assert.NotNull(saved);
        Assert.Equal("New title", saved.Title);
        Assert.Equal("New description", saved.Description);
    }

    [Fact]
    public async Task Update_EventDoesNotExist_ThrowsDbUpdateConcurrencyException()
    {
        // Arrange
        await using var context = CreateContext();

        // Act & Assert
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => new EventsRepository(context).UpdateAsync(TestDataFactory.Event, Token));
    }

    #endregion

    #region DeleteAsync

    [Fact]
    public async Task Delete_EventWithBookings_DeletesEventAndItsBookings()
    {
        // Arrange
        var @event = TestDataFactory.BuildEvent(eventId: Guid.NewGuid());
        var otherEvent = TestDataFactory.BuildEvent(eventId: Guid.NewGuid());
        var otherBooking = new Booking(Guid.NewGuid(), otherEvent.Id);
        await SeedEventsAsync(@event, otherEvent);
        await SeedBookingsAsync(
            new Booking(Guid.NewGuid(), @event.Id),
            new Booking(Guid.NewGuid(), @event.Id),
            otherBooking);

        // Act
        bool isDeleted;
        await using (var context = CreateContext())
        {
            isDeleted = await new EventsRepository(context).DeleteAsync(@event.Id, Token);
        }

        // Assert
        Assert.True(isDeleted);
        Assert.Null(await FindEventAsync(@event.Id));
        Assert.NotNull(await FindEventAsync(otherEvent.Id));
        Assert.Equal(1, await CountBookingsAsync());
        Assert.NotNull(await FindBookingAsync(otherBooking.Id));
    }

    [Fact]
    public async Task Delete_EventDoesNotExist_ReturnsFalse()
    {
        // Arrange
        var @event = TestDataFactory.Event;
        await SeedEventsAsync(@event);

        // Act
        bool isDeleted;
        await using (var context = CreateContext())
        {
            isDeleted = await new EventsRepository(context).DeleteAsync(Guid.NewGuid(), Token);
        }

        // Assert
        Assert.False(isDeleted);
        Assert.NotNull(await FindEventAsync(@event.Id));
    }

    #endregion
}
