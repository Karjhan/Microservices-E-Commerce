namespace Application.DTOs;

public sealed record TrafficFiguresDto(int Visits, int UniqueVisitors, int PageViews);

public sealed record TrafficSummaryDto(
    DateOnly From,
    DateOnly To,
    int Visits,
    int UniqueVisitors,
    int PageViews,
    TrafficFiguresDto? Previous);

public sealed record TrafficPointDto(DateOnly Date, int Visits, int PageViews);

public sealed record PageViewsSeriesDto(
    DateOnly From,
    DateOnly To,
    string Bucket,
    IReadOnlyList<TrafficPointDto> Points);

public sealed record ProductViewsDto(Guid ProductId, int Views);

public sealed record TopProductsDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<ProductViewsDto> Items);

public sealed record SearchTermDto(string Query, string Source, int Count);

public sealed record TopSearchesDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<SearchTermDto> Items,
    IReadOnlyList<SearchTermDto> ZeroResultQueries);
