using Eventus.AppServices.Data.Domain.Events;

namespace Eventus.Tests.Unit.Events.Services.Filter.Cases;

/// <summary>
/// Expected result of the filter: total count of matched events and events of the requested page in order.
/// </summary>
public sealed record ExpectedEventsPage(int TotalCount, Event[] Items);