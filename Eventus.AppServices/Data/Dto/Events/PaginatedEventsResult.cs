using Eventus.AppServices.Data.Domain.Events;

namespace Eventus.AppServices.Data.Dto.Events;

/// <summary>
/// Page of events matched by the filter and the total count of matched events.
/// </summary>
public sealed record PaginatedEventsResult(int TotalCount, IReadOnlyList<Event> Items);