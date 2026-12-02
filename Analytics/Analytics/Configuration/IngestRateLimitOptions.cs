namespace Analytics.Configuration;

public class IngestRateLimitOptions
{
    public const string SectionName = "Analytics:RateLimit";
    public const string PolicyName = "ingest";

    public int PermitLimit { get; set; } = 60;
    public int WindowSeconds { get; set; } = 60;
    public int SegmentsPerWindow { get; set; } = 6;
}