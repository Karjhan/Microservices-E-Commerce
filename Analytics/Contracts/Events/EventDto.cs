namespace Contracts.Events;

public record EventDto(
    string? Type,
    DateTimeOffset? OccurredAt,
    string? SessionKey,
    string? Path,
    string? Query,
    int? ResultCount);
