namespace Shared.Security.Time;

public sealed record ReportPeriod(DateOnly From, DateOnly To, UtcRange Utc)
{
    public const int MaxDays = 366;

    public int Days => To.DayNumber - From.DayNumber + 1;

    public static DateOnly? ParseDay(string? raw, string name)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var day))
        {
            throw new ArgumentException($"'{name}' must be a date in the form YYYY-MM-DD.");
        }

        return day;
    }

    public static ReportPeriod Create(DateOnly? from, DateOnly? to, StoreCalendar calendar)
    {
        if (from is null)
        {
            throw new ArgumentException("'from' is required (YYYY-MM-DD).");
        }

        if (to is null)
        {
            throw new ArgumentException("'to' is required (YYYY-MM-DD).");
        }

        return Create(from.Value, to.Value, calendar);
    }

    public static ReportPeriod Create(DateOnly from, DateOnly to, StoreCalendar calendar)
    {
        if (to < from)
        {
            throw new ArgumentException("'to' must not be before 'from'.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
        {
            throw new ArgumentException($"The period must not be longer than {MaxDays} days.");
        }

        return new ReportPeriod(from, to, calendar.ToUtcRange(from, to));
    }

    public ReportPeriod Previous(StoreCalendar calendar)
    {
        var (from, to) = calendar.PreviousPeriod(From, To);
        return new ReportPeriod(from, to, calendar.ToUtcRange(from, to));
    }
}
