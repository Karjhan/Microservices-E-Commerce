using Contracts.Events;
using MediatR;

namespace Application.Features.Ingest;

public record IngestEventsCommand(
    IReadOnlyList<EventDto> Events,
    string? ClientAddress,
    string? UserAgent) : IRequest;
