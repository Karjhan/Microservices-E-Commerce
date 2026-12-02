using Application.Abstractions.Filtering;
using Application.Abstractions.Persistence;
using Application.Abstractions.Privacy;
using Domain.Entities;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Ingest;

public class IngestEventsHandler(
    IBotDetector bots,
    AdminRequestFilter adminFilter,
    IDailySaltProvider salts,
    IVisitorHasher hasher,
    ITrafficRepository repository,
    StoreCalendar calendar,
    TimeProvider clock) : IRequestHandler<IngestEventsCommand>
{
    public async Task Handle(IngestEventsCommand request, CancellationToken ct)
    {
        if (adminFilter.ShouldDrop || bots.IsBot(request.UserAgent))
        {
            return;
        }

        var now = clock.GetUtcNow();
        var accepted = request.Events
            .Select(e => EventNormalizer.Normalize(e, now.UtcDateTime))
            .OfType<NormalizedEvent>()
            .OrderBy(e => e.OccurredAt)
            .ToList();

        if (accepted.Count == 0)
        {
            return;
        }

        var salt = await salts.GetSaltAsync(calendar.LocalDate(now), ct);
        var visitorHash = hasher.Hash(salt, request.ClientAddress, request.UserAgent);

        var visits = new Dictionary<string, Visit>();

        foreach (var e in accepted)
        {
            if (e.Kind != EventKind.PageView)
            {
                repository.AddSearchQuery(new SearchQuery
                {
                    OccurredAt = e.OccurredAt,
                    Source = e.Source,
                    QueryNormalized = e.Query!,
                    ResultCount = e.ResultCount
                });
                continue;
            }

            if (!visits.TryGetValue(e.SessionKey, out var current))
            {
                current = await repository.FindLatestVisitAsync(visitorHash, e.SessionKey, ct);
            }

            var visit = VisitSessionizer.Assign(current, visitorHash, e.SessionKey, e.OccurredAt);
            if (!ReferenceEquals(visit, current))
            {
                repository.AddVisit(visit);
            }

            visit.RecordPageView(e.OccurredAt, e.Path!, e.ProductId);
            visits[e.SessionKey] = visit;
        }

        await repository.SaveChangesAsync(ct);
    }
}
