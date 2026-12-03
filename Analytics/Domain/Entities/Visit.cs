namespace Domain.Entities;

public class Visit
{
    public long Id { get; set; }
    public byte[] VisitorHash { get; set; } = [];
    public string SessionKey { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public int PageViewCount { get; set; }

    public List<PageView> PageViews { get; set; } = [];

    public static Visit Start(byte[] visitorHash, string sessionKey, DateTime startedAt) => new()
    {
        VisitorHash = visitorHash,
        SessionKey = sessionKey,
        StartedAt = startedAt,
        LastSeenAt = startedAt
    };

    public PageView RecordPageView(DateTime occurredAt, string path, Guid? productId)
    {
        var pageView = new PageView
        {
            OccurredAt = occurredAt,
            Path = path,
            ProductId = productId,
            Visit = this
        };

        PageViews.Add(pageView);
        PageViewCount++;

        if (occurredAt > LastSeenAt)
        {
            LastSeenAt = occurredAt;
        }

        if (occurredAt < StartedAt)
        {
            StartedAt = occurredAt;
        }

        return pageView;
    }
}
