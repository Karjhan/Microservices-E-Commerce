using Domain.Enums;

namespace Domain.Entities;

public class SearchQuery
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public SearchSource Source { get; set; }
    public string QueryNormalized { get; set; } = string.Empty;
    public int ResultCount { get; set; }
}
