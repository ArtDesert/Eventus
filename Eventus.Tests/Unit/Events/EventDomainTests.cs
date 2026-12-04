using Eventus.AppServices.Data.Domain.Events;
using Eventus.AppServices.Exceptions;
using FluentAssertions;

namespace Eventus.Tests.Unit.Events;

public class EventDomainTests
{
    private static readonly string TooLongTitle = new('a', Event.TitleMaxLength + 1);
    private static readonly string TooLongDescription = new('a', Event.DescriptionMaxLength + 1);

    public static TheoryData<string, Guid, string?, string?, DateTime, DateTime, int, string> IncorrectRequests => new()
    {
        {
            "EmptyId", Guid.Empty, "Title", "Description", TestDataFactory.StartDate,
            TestDataFactory.EndDate, 10, nameof(Event.Id)
        },
        {
            "TitleIsNull", TestDataFactory.EventId, null, "Description", TestDataFactory.StartDate,
            TestDataFactory.EndDate, 10, nameof(Event.Title)
        },
        {
            "TitleIsWhiteSpace", TestDataFactory.EventId, "     ", "Description", TestDataFactory.StartDate,
            TestDataFactory.EndDate, 10, nameof(Event.Title)
        },
        {
            "TitleIsTooLong", TestDataFactory.EventId, TooLongTitle, "Description", TestDataFactory.StartDate,
            TestDataFactory.EndDate, 10, nameof(Event.Title)
        },
        {
            "DescriptionIsTooLong", TestDataFactory.EventId, "Title", TooLongDescription, TestDataFactory.StartDate,
            TestDataFactory.EndDate, 10, nameof(Event.Description)
        },
        {
            "StartDateIsDefault", TestDataFactory.EventId, "Title", "Description", default,
            TestDataFactory.EndDate, 10, nameof(Event.StartAt)
        },
        {
            "EndDateIsDefault", TestDataFactory.EventId, "Title", "Description", TestDataFactory.StartDate,
            default, 10, nameof(Event.EndAt)
        },
        {
            "StartDateIsMoreThanEndDate", TestDataFactory.EventId, "Title", "Description",
            TestDataFactory.EndDate, TestDataFactory.StartDate, 10, nameof(Event.StartAt)
        },
        {
            "TotalSeatsIsNegative", TestDataFactory.EventId, "Title", "Description",
            TestDataFactory.StartDate, TestDataFactory.EndDate, -10, nameof(Event.TotalSeats)
        },
        {
            "TotalSeatsIsZero", TestDataFactory.EventId, "Title", "Description", TestDataFactory.StartDate,
            TestDataFactory.EndDate, 0, nameof(Event.TotalSeats)
        }
    };

    public static TheoryData<string, string?, string?, DateTime, DateTime, string> IncorrectUpdateRequests => new()
    {
        { "TitleIsNull", null, "Description", TestDataFactory.StartDate, TestDataFactory.EndDate, nameof(Event.Title) },
        {
            "TitleIsWhiteSpace", "     ", "Description", TestDataFactory.StartDate, TestDataFactory.EndDate,
            nameof(Event.Title)
        },
        {
            "TitleIsTooLong", TooLongTitle, "Description", TestDataFactory.StartDate, TestDataFactory.EndDate,
            nameof(Event.Title)
        },
        {
            "DescriptionIsTooLong", "Title", TooLongDescription, TestDataFactory.StartDate, TestDataFactory.EndDate,
            nameof(Event.Description)
        },
        { "StartDateIsDefault", "Title", "Description", default, TestDataFactory.EndDate, nameof(Event.StartAt) },
        { "EndDateIsDefault", "Title", "Description", TestDataFactory.StartDate, default, nameof(Event.EndAt) },
        {
            "StartDateIsMoreThanEndDate", "Title", "Description", TestDataFactory.EndDate, TestDataFactory.StartDate,
            nameof(Event.StartAt)
        }
    };

    #region NegativeCases

    [InlineData(0)]
    [InlineData(-1)]
    [Theory]
    public void TryReserveSeats_IncorrectCount_ThrowsException(int count)
    {
        // Arrange
        var sourceEvent = TestDataFactory.Event;

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => sourceEvent.TryReserveSeats(count));
    }

    [InlineData(11, 10)]
    [InlineData(100, 10)]
    [Theory]
    public void TryReserveSeats_NotEnoughSeatsToReserve_ReturnsFalseAndKeepsAvailableSeats(int count, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);
        var oldAvailableSeats = sourceEvent.AvailableSeats;

        // Act
        var isReserved = sourceEvent.TryReserveSeats(count);

        // Assert
        Assert.False(isReserved);
        Assert.Equal(oldAvailableSeats, sourceEvent.AvailableSeats);
    }

    [InlineData(0)]
    [InlineData(-1)]
    [Theory]
    public void ReleaseSeats_IncorrectCount_ThrowsException(int count)
    {
        // Arrange
        var sourceEvent = TestDataFactory.Event;

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => sourceEvent.ReleaseSeats(count));
    }

    [InlineData(3, 4, 10)]
    [InlineData(4, 50, 10)]
    [Theory]
    public void ReleaseSeats_NotEnoughSeatsToRelease_ThrowsExceptionAndKeepsAvailableSeats(
        int reserveCount, int releaseCount, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);
        Assert.True(sourceEvent.TryReserveSeats(reserveCount));
        var oldAvailableSeats = sourceEvent.AvailableSeats;

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => sourceEvent.ReleaseSeats(releaseCount));
        Assert.Equal(oldAvailableSeats, sourceEvent.AvailableSeats);
    }

    [InlineData(1, 10)]
    [InlineData(100, 10)]
    [Theory]
    public void ReleaseSeats_NoReservedSeats_ThrowsException(
        int releaseCount, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => sourceEvent.ReleaseSeats(releaseCount));
    }

    [Theory]
    [MemberData(nameof(IncorrectRequests))]
    public void CreateEvent_IncorrectRequests_ThrowsDomainValidationException(
        string _,
        Guid id,
        string? title,
        string? description,
        DateTime startAt,
        DateTime endAt,
        int totalSeats,
        string field)
    {
        // Arrange
        // Act
        var exception = Assert.Throws<DomainValidationException>(
            () => new Event(id, title!, description, startAt, endAt, totalSeats));

        // Assert
        Assert.Equal(field, exception.ProblemFieldName);
    }

    [Theory]
    [MemberData(nameof(IncorrectUpdateRequests))]
    public void UpdateEvent_IncorrectRequests_ThrowsDomainValidationExceptionAndKeepsState(
        string _,
        string? title,
        string? description,
        DateTime startAt,
        DateTime endAt,
        string field)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: 10);
        var expected = TestDataFactory.BuildEvent(totalSeats: 10);

        // Act
        var exception = Assert.Throws<DomainValidationException>(
            () => sourceEvent.Update(title!, description, startAt, endAt));

        // Assert
        Assert.Equal(field, exception.ProblemFieldName);
        sourceEvent.Should().BeEquivalentTo(expected);
    }

    #endregion

    #region PositiveCases

    [InlineData(1, 10)]
    [InlineData(10, 10)]
    [Theory]
    public void TryReserveSeats_EnoughSeatsToReserve_ReturnsTrueAndDecreasesAvailableSeats(int count, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);
        var expected = TestDataFactory.BuildEvent(totalSeats: totalSeats);

        // Act
        var isReserved = sourceEvent.TryReserveSeats(count);

        // Assert
        Assert.True(isReserved);
        Assert.Equal(totalSeats - count, sourceEvent.AvailableSeats);
        sourceEvent.Should().BeEquivalentTo(expected, o => o.Excluding(x => x.AvailableSeats));
    }

    [InlineData(3, 1, 10)]
    [InlineData(5, 5, 10)]
    [Theory]
    public void ReleaseSeats_EnoughSeatsToRelease_IncreasesAvailableSeats(
        int reserveCount, int releaseCount, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);
        Assert.True(sourceEvent.TryReserveSeats(reserveCount));
        var oldAvailableSeats = sourceEvent.AvailableSeats;

        // Act
        sourceEvent.ReleaseSeats(releaseCount);

        // Assert
        Assert.Equal(oldAvailableSeats + releaseCount, sourceEvent.AvailableSeats);
        Assert.Equal(totalSeats, sourceEvent.TotalSeats);
    }

    [Fact]
    public void CreateEvent_CorrectRequest_ReturnsCreatedEvent()
    {
        // Arrange
        var eventId = TestDataFactory.EventId;
        const string title = "Title";
        const string description = "Description";
        const int totalSeats = 10;
        var startAt = TestDataFactory.StartDate;
        var endAt = TestDataFactory.EndDate;

        // Act
        var actual = new Event(eventId, title, description, startAt, endAt, totalSeats);

        // Assert
        Assert.NotNull(actual);
        Assert.Equal(eventId, actual.Id);
        Assert.Equal(title, actual.Title);
        Assert.Equal(description, actual.Description);
        Assert.Equal(startAt, actual.StartAt);
        Assert.Equal(endAt, actual.EndAt);
        Assert.Equal(totalSeats, actual.TotalSeats);
        Assert.Equal(totalSeats, actual.AvailableSeats);
        Assert.Empty(actual.Bookings);
    }

    [Fact]
    public void UpdateEvent_CorrectRequest_UpdatesEvent()
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: 10);
        var id = sourceEvent.Id;
        const string title = "New title";
        const string description = "New description";
        var startAt = TestDataFactory.StartDate.AddDays(1);
        var endAt = TestDataFactory.EndDate.AddDays(1);

        // Act
        sourceEvent.Update(title, description, startAt, endAt);

        // Assert
        Assert.Equal(id, sourceEvent.Id);
        Assert.Equal(title, sourceEvent.Title);
        Assert.Equal(description, sourceEvent.Description);
        Assert.Equal(startAt, sourceEvent.StartAt);
        Assert.Equal(endAt, sourceEvent.EndAt);
        Assert.Equal(10, sourceEvent.TotalSeats);
        Assert.Equal(10, sourceEvent.AvailableSeats);
    }

    [InlineData(1, 10)]
    [InlineData(10, 10)]
    [Theory]
    public void UpdateEvent_EventWithReservedSeats_PreservesAvailableSeats(int reserveCount, int totalSeats)
    {
        // Arrange
        var sourceEvent = TestDataFactory.BuildEvent(totalSeats: totalSeats);
        Assert.True(sourceEvent.TryReserveSeats(reserveCount));

        // Act
        sourceEvent.Update("New title", null, sourceEvent.StartAt, sourceEvent.EndAt);

        // Assert
        Assert.Equal(totalSeats, sourceEvent.TotalSeats);
        Assert.Equal(totalSeats - reserveCount, sourceEvent.AvailableSeats);
    }

    #endregion
}