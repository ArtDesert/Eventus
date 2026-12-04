using Eventus.AppServices.Data.Domain.Bookings;
using Eventus.AppServices.Data.Enums.Bookings;
using Eventus.AppServices.Exceptions;

namespace Eventus.Tests.Unit.Bookings;

public class BookingDomainTests
{
    private static Booking BuildConfirmedBooking()
    {
        var booking = TestDataFactory.PendingBooking;
        booking.Confirm();
        return booking;
    }

    private static Booking BuildRejectedBooking()
    {
        var booking = TestDataFactory.PendingBooking;
        booking.Reject();
        return booking;
    }

    private static void AssertProcessedBooking(Booking booking, BookingStatus expectedStatus, DateTime createdAt)
    {
        Assert.Equal(TestDataFactory.BookingId, booking.Id);
        Assert.Equal(TestDataFactory.EventId, booking.EventId);
        Assert.Equal(expectedStatus, booking.Status);
        Assert.Equal(createdAt, booking.CreatedAt);
        Assert.NotNull(booking.ProcessedAt);
        Assert.True(booking.ProcessedAt >= booking.CreatedAt);
    }

    public static TheoryData<string, Guid, Guid, string> IncorrectRequests => new()
    {
        { "EmptyBookingId", Guid.Empty, TestDataFactory.EventId, nameof(Booking.Id) },
        { "EmptyEventId", TestDataFactory.BookingId, Guid.Empty, nameof(Booking.EventId) }
    };

    #region NegativeCases

    [Fact]
    public void ConfirmBooking_ConfirmedBooking_ThrowsBookingProcessingException()
    {
        // Arrange
        var booking = BuildConfirmedBooking();
        var processedAt = booking.ProcessedAt;

        // Act & Assert
        Assert.Throws<BookingProcessingException>(booking.Confirm);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Fact]
    public void ConfirmBooking_RejectedBooking_ThrowsBookingProcessingException()
    {
        // Arrange
        var booking = BuildRejectedBooking();

        // Act & Assert
        Assert.Throws<BookingProcessingException>(booking.Confirm);
        Assert.Equal(BookingStatus.Rejected, booking.Status);
    }

    [Fact]
    public void RejectBooking_ConfirmedBooking_ThrowsBookingProcessingException()
    {
        // Arrange
        var booking = BuildConfirmedBooking();

        // Act & Assert
        Assert.Throws<BookingProcessingException>(booking.Reject);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public void RejectBooking_RejectedBooking_ThrowsBookingProcessingException()
    {
        // Arrange
        var booking = BuildRejectedBooking();
        var processedAt = booking.ProcessedAt;

        // Act & Assert
        Assert.Throws<BookingProcessingException>(booking.Reject);
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Fact]
    public void TryRejectBooking_ConfirmedBooking_ReturnsFalseAndKeepsStatus()
    {
        // Arrange
        var booking = BuildConfirmedBooking();

        // Act
        var isRejected = booking.TryReject();

        // Assert
        Assert.False(isRejected);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public void TryRejectBooking_RejectedBooking_ReturnsFalseAndKeepsProcessedAt()
    {
        // Arrange
        var booking = BuildRejectedBooking();
        var processedAt = booking.ProcessedAt;

        // Act
        var isRejected = booking.TryReject();

        // Assert
        Assert.False(isRejected);
        Assert.Equal(BookingStatus.Rejected, booking.Status);
        Assert.Equal(processedAt, booking.ProcessedAt);
    }

    [Theory]
    [MemberData(nameof(IncorrectRequests))]
    public void CreateBooking_IncorrectRequests_ThrowsDomainValidationException(
        string _, Guid bookingId, Guid eventId, string field)
    {
        // Arrange
        // Act
        var exception = Assert.Throws<DomainValidationException>(() => new Booking(bookingId, eventId));

        // Assert
        Assert.Equal(field, exception.ProblemFieldName);
    }

    #endregion

    #region PositiveCases

    [Fact]
    public void ConfirmBooking_PendingBooking_ConfirmsBooking()
    {
        // Arrange
        var booking = TestDataFactory.PendingBooking;
        var createdAt = booking.CreatedAt;

        // Act
        booking.Confirm();

        // Assert
        AssertProcessedBooking(booking, BookingStatus.Confirmed, createdAt);
    }

    [Fact]
    public void RejectBooking_PendingBooking_RejectsBooking()
    {
        // Arrange
        var booking = TestDataFactory.PendingBooking;
        var createdAt = booking.CreatedAt;

        // Act
        booking.Reject();

        // Assert
        AssertProcessedBooking(booking, BookingStatus.Rejected, createdAt);
    }

    [Fact]
    public void TryRejectBooking_PendingBooking_ReturnsTrueAndRejectsBooking()
    {
        // Arrange
        var booking = TestDataFactory.PendingBooking;
        var createdAt = booking.CreatedAt;

        // Act
        var isRejected = booking.TryReject();

        // Assert
        Assert.True(isRejected);
        AssertProcessedBooking(booking, BookingStatus.Rejected, createdAt);
    }

    [Fact]
    public void CreateBooking_CorrectRequests_ReturnsPendingBooking()
    {
        // Arrange
        var bookingId = TestDataFactory.BookingId;
        var eventId = TestDataFactory.EventId;

        // Act
        var actual = new Booking(bookingId, eventId);

        // Assert
        Assert.NotNull(actual);
        Assert.Equal(bookingId, actual.Id);
        Assert.Equal(eventId, actual.EventId);
        Assert.Equal(BookingStatus.Pending, actual.Status);
        Assert.NotEqual(default, actual.CreatedAt);
        Assert.Null(actual.ProcessedAt);
    }

    #endregion
}