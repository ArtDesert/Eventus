using Eventus.Api.Contracts.Dto.Events;
using Eventus.AppServices.Data.Requests.Events;
using Eventus.AppServices.Exceptions;
using Eventus.AppServices.Services.Bookings;
using Eventus.AppServices.Services.Events;

namespace Eventus.Tests.Unit.Events.Services;

public class EventsServiceTests : InMemoryDbTestsBase
{
    #region PositiveCases

    [Fact]
    public async Task CreateEvent_CorrectRequest_SavesAndReturnsCreatedEvent()
    {
        // Arrange
        var request = new CreateEventRequest(
            "Test",
            "Description",
            new DateTime(2000, 1, 1),
            new DateTime(2005, 1, 1),
            10);

        // Act
        var actual = await ExecuteInScopeAsync<IEventsService, EventDto>(
            service => service.CreateEventAsync(request, Token));

        // Assert
        Assert.NotEqual(Guid.Empty, actual.Id);
        Assert.Equal(request.Title, actual.Title);
        Assert.Equal(request.Description, actual.Description);
        Assert.Equal(request.StartAt, actual.StartAt);
        Assert.Equal(request.EndAt, actual.EndAt);
        Assert.Equal(request.TotalSeats, actual.TotalSeats);
        Assert.Equal(request.TotalSeats, actual.AvailableSeats);

        var saved = await FindEventAsync(actual.Id);
        Assert.NotNull(saved);
        Assert.Equal(request.Title, saved.Title);
        Assert.Equal(request.TotalSeats, saved.AvailableSeats);
    }

    [Fact]
    public async Task GetEventById_ExistingEvent_ReturnsEvent()
    {
        // Arrange
        var @event = await CreateEventAsync(totalSeats: 10);

        // Act
        var actual = await ExecuteInScopeAsync<IEventsService, EventDto>(
            service => service.GetEventByIdAsync(@event.Id, Token));

        // Assert
        Assert.Equal(@event.Id, actual.Id);
        Assert.Equal(@event.Title, actual.Title);
        Assert.Equal(@event.Description, actual.Description);
        Assert.Equal(@event.StartAt, actual.StartAt);
        Assert.Equal(@event.EndAt, actual.EndAt);
        Assert.Equal(@event.TotalSeats, actual.TotalSeats);
        Assert.Equal(@event.AvailableSeats, actual.AvailableSeats);
    }

    [Fact]
    public async Task GetEventsByFilter_SecondPage_ReturnsTotalCountAndPageItems()
    {
        // Arrange
        const int eventsCount = 5;
        var events = Enumerable.Range(0, eventsCount)
            .Select(i => TestDataFactory.BuildEvent(
                eventId: Guid.NewGuid(),
                startAt: TestDataFactory.StartDate.AddDays(i),
                endAt: TestDataFactory.EndDate.AddDays(i)))
            .ToArray();
        await SeedAsync(events);
        var request = new GetEventsByFilterRequest(null, null, null, 2, 2);

        // Act
        var actual = await ExecuteInScopeAsync<IEventsService, PaginatedEventsResultDto>(
            service => service.GetEventsByFilterAsync(request, Token));

        // Assert
        Assert.Equal(eventsCount, actual.TotalCount);
        Assert.Equal(2, actual.Page);
        Assert.Equal(2, actual.ItemsCount);
        Assert.Equal(events.Skip(2).Take(2).Select(e => e.Id), actual.Items.Select(e => e.Id));
    }

    [Fact]
    public async Task UpdateEvent_ExistingEvent_SavesChangesAndPreservesSeats()
    {
        // Arrange
        var @event = await CreateEventAsync(totalSeats: 10);
        await ExecuteInScopeAsync<IBookingsService>(service => service.CreateBookingAsync(@event.Id, Token));
        var request = new UpdateEventRequest(
            @event.Id,
            "New title",
            null,
            @event.StartAt.AddDays(1),
            @event.EndAt.AddDays(1));

        // Act
        await ExecuteInScopeAsync<IEventsService>(service => service.UpdateEventAsync(request, Token));

        // Assert
        var actual = await FindEventAsync(@event.Id);
        Assert.NotNull(actual);
        Assert.Equal(request.Title, actual.Title);
        Assert.Null(actual.Description);
        Assert.Equal(request.StartAt, actual.StartAt);
        Assert.Equal(request.EndAt, actual.EndAt);
        Assert.Equal(10, actual.TotalSeats);
        Assert.Equal(9, actual.AvailableSeats);
    }

    [Fact]
    public async Task DeleteEvent_ExistingEvent_DeletesEvent()
    {
        // Arrange
        var @event = await CreateEventAsync(totalSeats: 10);

        // Act
        await ExecuteInScopeAsync<IEventsService>(service => service.DeleteEventAsync(@event.Id, Token));

        // Assert
        Assert.Null(await FindEventAsync(@event.Id));
    }

    [Fact]
    public async Task DeleteEvent_EventWithBookings_DeletesEventWithBookings()
    {
        // Arrange
        var @event = await CreateEventAsync(totalSeats: 10);
        await ExecuteInScopeAsync<IBookingsService>(service => service.CreateBookingAsync(@event.Id, Token));
        await ExecuteInScopeAsync<IBookingsService>(service => service.CreateBookingAsync(@event.Id, Token));
        Assert.Equal(2, await CountBookingsAsync(@event.Id));

        // Act
        await ExecuteInScopeAsync<IEventsService>(service => service.DeleteEventAsync(@event.Id, Token));

        // Assert
        Assert.Null(await FindEventAsync(@event.Id));
        Assert.Equal(0, await CountBookingsAsync(@event.Id));
    }

    #endregion

    #region NegativeCases

    [Fact]
    public async Task GetEventById_NonExistentEvent_ThrowsNotFoundException()
    {
        // Arrange
        var id = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            ExecuteInScopeAsync<IEventsService, EventDto>(service => service.GetEventByIdAsync(id, Token)));
    }

    [Fact]
    public async Task UpdateEvent_NonExistentEvent_ThrowsNotFoundException()
    {
        // Arrange
        var request = new UpdateEventRequest(
            Guid.NewGuid(),
            "Test",
            null,
            new DateTime(2000, 1, 1),
            new DateTime(2005, 1, 1));

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            ExecuteInScopeAsync<IEventsService>(service => service.UpdateEventAsync(request, Token)));
        Assert.Null(await FindEventAsync(request.Id));
    }

    [Fact]
    public async Task UpdateEvent_InvalidRequest_ThrowsDomainValidationExceptionAndKeepsEvent()
    {
        // Arrange
        var @event = await CreateEventAsync(totalSeats: 10);
        var request = new UpdateEventRequest(@event.Id, "New title", null, @event.EndAt, @event.StartAt.AddDays(-1));

        // Act & Assert
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            ExecuteInScopeAsync<IEventsService>(service => service.UpdateEventAsync(request, Token)));
        var actual = await FindEventAsync(@event.Id);
        Assert.NotNull(actual);
        Assert.Equal(@event.Title, actual.Title);
    }

    [Fact]
    public async Task DeleteEvent_NonExistentEvent_ThrowsNotFoundException()
    {
        // Arrange
        var id = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            ExecuteInScopeAsync<IEventsService>(service => service.DeleteEventAsync(id, Token)));
    }

    #endregion
}