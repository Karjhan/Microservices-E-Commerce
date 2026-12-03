namespace Contracts.Events;

public record IngestEventsRequest(IReadOnlyList<EventDto>? Events);
