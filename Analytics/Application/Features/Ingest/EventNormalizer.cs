using System.Text;
using Contracts.Events;
using Domain.Enums;

namespace Application.Features.Ingest;

public enum EventKind
{
    PageView,
    Search,
    Assistant
}

public sealed record NormalizedEvent(
    EventKind Kind,
    DateTime OccurredAt,
    string SessionKey,
    string? Path,
    Guid? ProductId,
    string? Query,
    int ResultCount)
{
    public SearchSource Source => Kind == EventKind.Assistant ? SearchSource.Assistant : SearchSource.Search;
}

public static class EventNormalizer
{
    public const int MaxPathLength = 300;
    public const int MaxQueryLength = 200;
    public const int MinSessionKeyLength = 16;
    public const int MaxSessionKeyLength = 64;

    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    public static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    private const string ProductPrefix = "/products/";

    public static NormalizedEvent? Normalize(EventDto dto, DateTime nowUtc)
    {
        var kind = dto.Type switch
        {
            "page_view" => EventKind.PageView,
            "search" => EventKind.Search,
            "assistant" => EventKind.Assistant,
            _ => (EventKind?)null
        };

        if (kind is null || dto.OccurredAt is null || !IsValidSessionKey(dto.SessionKey))
        {
            return null;
        }

        var occurredAt = dto.OccurredAt.Value.UtcDateTime;
        if (occurredAt < nowUtc - MaxAge || occurredAt > nowUtc + MaxFutureSkew)
        {
            return null;
        }

        if (kind == EventKind.PageView)
        {
            var path = NormalizePath(dto.Path);
            return path is null
                ? null
                : new NormalizedEvent(kind.Value, occurredAt, dto.SessionKey!, path, ParseProductId(path), null, 0);
        }

        var query = NormalizeQuery(dto.Query);
        if (query is null || dto.ResultCount is null or < 0)
        {
            return null;
        }

        return new NormalizedEvent(kind.Value, occurredAt, dto.SessionKey!, null, null, query, dto.ResultCount.Value);
    }

    public static string? NormalizePath(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw[0] != '/')
        {
            return null;
        }

        var end = raw.IndexOfAny(['?', '#']);
        var path = end >= 0 ? raw[..end] : raw;

        if (path.Length == 0 || path.Length > MaxPathLength || path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            return null;
        }

        return path;
    }

    public static string? NormalizeQuery(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var builder = new StringBuilder(raw.Length);
        var pendingSpace = false;

        foreach (var c in raw.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.Length is 0 or > MaxQueryLength ? null : builder.ToString();
    }

    public static Guid? ParseProductId(string path)
    {
        if (!path.StartsWith(ProductPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var segment = path[ProductPrefix.Length..].TrimEnd('/');
        return !segment.Contains('/') && Guid.TryParseExact(segment, "D", out var id) ? id : null;
    }

    private static bool IsValidSessionKey(string? key) =>
        key is { Length: >= MinSessionKeyLength and <= MaxSessionKeyLength }
        && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}
