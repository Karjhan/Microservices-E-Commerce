using System.Net.Http.Json;

namespace IntegrationTests.Helpers;

public static class IngestClient
{
    public const string BrowserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    public const string SessionKey = "k_integration_session_0001";

    public static object PageView(string path, DateTimeOffset? at = null, string sessionKey = SessionKey) => new
    {
        type = "page_view",
        occurredAt = at ?? DateTimeOffset.UtcNow.AddSeconds(-5),
        sessionKey,
        path
    };

    public static object Search(string query, int resultCount, string type = "search", string sessionKey = SessionKey) => new
    {
        type,
        occurredAt = DateTimeOffset.UtcNow.AddSeconds(-5),
        sessionKey,
        query,
        resultCount
    };

    public static Task<HttpResponseMessage> PostEventsAsync(
        this HttpClient client,
        IEnumerable<object> events,
        string? userAgent = BrowserAgent,
        string? forwardedFor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/analytics/events")
        {
            Content = JsonContent.Create(new { events })
        };

        if (userAgent is not null)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        }

        if (forwardedFor is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        }

        return client.SendAsync(request);
    }
}