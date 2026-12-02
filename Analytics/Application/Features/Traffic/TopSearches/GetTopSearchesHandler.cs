using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Traffic.TopSearches;

public class GetTopSearchesHandler(ITrafficRepository repository, StoreCalendar calendar)
    : IRequestHandler<GetTopSearchesQuery, TopSearchesDto>
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    public async Task<TopSearchesDto> Handle(GetTopSearchesQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);
        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);
        var fromUtc = period.Utc.StartUtc.UtcDateTime;
        var toUtc = period.Utc.EndUtc.UtcDateTime;

        var top = await repository.GetTopSearchesAsync(fromUtc, toUtc, limit, zeroResultOnly: false, ct);
        var zeroResults = await repository.GetTopSearchesAsync(fromUtc, toUtc, limit, zeroResultOnly: true, ct);

        return new TopSearchesDto(period.From, period.To, Map(top), Map(zeroResults));
    }

    private static IReadOnlyList<SearchTermDto> Map(IReadOnlyList<SearchRow> rows) =>
        rows.Select(r => new SearchTermDto(r.Query, r.Source.ToString().ToLowerInvariant(), r.Count)).ToList();
}