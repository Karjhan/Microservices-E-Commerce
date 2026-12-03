namespace Infrastructure.Configuration;

public class RetentionOptions
{
    public const string SectionName = "Analytics:Retention";

    public int Months { get; set; } = 13;
    public int JobIntervalHours { get; set; } = 24;
}