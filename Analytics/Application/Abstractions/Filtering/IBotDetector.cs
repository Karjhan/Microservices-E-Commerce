namespace Application.Abstractions.Filtering;

public interface IBotDetector
{
    bool IsBot(string? userAgent);
}
