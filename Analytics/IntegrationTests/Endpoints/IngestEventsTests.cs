using System.Net;
using System.Text;
using Domain.Enums;
using FluentAssertions;
using Infrastructure.Persistence;
using IntegrationTests.Helpers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Security.TestSupport;
using static IntegrationTests.Helpers.IngestClient;

namespace IntegrationTests.Endpoints;

public class IngestEventsTests(AnalyticsApiFactory factory) : IClassFixture<AnalyticsApiFactory>
{
    private const string ProductId = "3f2a0000-0000-0000-0000-00000000000a";

    private async Task<T> Query<T>(Func<AnalyticsDbContext, Task<T>> read)
    {
        using var scope = factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>());
    }

    [Fact]
    public async Task Valid_page_views_are_accepted_and_stored_as_one_visit()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(
            [PageView("/products"), PageView($"/products/{ProductId}"), PageView($"/products/{ProductId}")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var visits = await Query(db => db.Visits.Include(v => v.PageViews).AsNoTracking().ToListAsync());
        visits.Should().ContainSingle();
        visits[0].PageViewCount.Should().Be(3);
        visits[0].PageViews.Count(p => p.ProductId == Guid.Parse(ProductId)).Should().Be(2);
        visits[0].VisitorHash.Should().HaveCount(32);
    }

    [Fact]
    public async Task Query_strings_and_fragments_are_never_stored()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(
            [PageView($"/products/{ProductId}?email=secret@example.com&token=abc#section")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var view = await Query(db => db.PageViews.AsNoTracking().SingleAsync());
        view.Path.Should().Be($"/products/{ProductId}");
        view.ProductId.Should().Be(Guid.Parse(ProductId));
    }

    [Fact]
    public async Task Pages_without_a_product_have_no_product_id()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        await client.PostEventsAsync([PageView("/cart")]);

        (await Query(db => db.PageViews.AsNoTracking().SingleAsync())).ProductId.Should().BeNull();
    }

    [Fact]
    public async Task Search_and_assistant_events_are_stored_normalized()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(
            [Search("  PLA   Tough ", 0), Search("Is PETG food safe?", 2, "assistant")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var rows = await Query(db => db.SearchQueries.AsNoTracking().OrderBy(q => q.Id).ToListAsync());
        rows.Should().HaveCount(2);
        rows[0].QueryNormalized.Should().Be("pla tough");
        rows[0].Source.Should().Be(SearchSource.Search);
        rows[0].ResultCount.Should().Be(0);
        rows[1].QueryNormalized.Should().Be("is petg food safe?");
        rows[1].Source.Should().Be(SearchSource.Assistant);
        (await Query(db => db.Visits.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Repeat_requests_from_the_same_visitor_continue_the_same_visit()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.20");
        await client.PostEventsAsync([PageView("/cart")], forwardedFor: "198.51.100.20");

        var visits = await Query(db => db.Visits.AsNoTracking().ToListAsync());
        visits.Should().ContainSingle();
        visits[0].PageViewCount.Should().Be(2);
    }

    [Fact]
    public async Task The_same_session_key_from_another_address_is_another_visitor()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.20");
        await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.21");

        var visits = await Query(db => db.Visits.AsNoTracking().ToListAsync());
        visits.Should().HaveCount(2);
        visits[0].VisitorHash.Should().NotEqual(visits[1].VisitorHash);
    }

    [Fact]
    public async Task One_salt_row_exists_for_the_current_day()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        await client.PostEventsAsync([PageView("/products")]);
        await client.PostEventsAsync([PageView("/cart")]);

        var salts = await Query(db => db.DailyVisitorSalts.AsNoTracking().ToListAsync());
        salts.Should().NotBeEmpty();
        salts.Select(s => s.Day).Should().OnlyHaveUniqueItems();
        salts.Should().OnlyContain(s => s.Salt.Length == 32);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)")]
    [InlineData("curl/8.5.0")]
    [InlineData("Mozilla/5.0 AppleWebKit/537.36 HeadlessChrome/120.0.0.0 Safari/537.36")]
    [InlineData(null)]
    public async Task Bot_traffic_is_accepted_and_dropped(string? userAgent)
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync([PageView("/products"), Search("pla", 1)], userAgent);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Query(db => db.Visits.CountAsync())).Should().Be(0);
        (await Query(db => db.PageViews.CountAsync())).Should().Be(0);
        (await Query(db => db.SearchQueries.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Administrator_traffic_is_accepted_and_dropped()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient().AsAdmin();

        using var response = await client.PostEventsAsync([PageView("/products"), Search("pla", 1)]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Query(db => db.Visits.CountAsync())).Should().Be(0);
        (await Query(db => db.SearchQueries.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Signed_in_customers_are_counted_without_any_identity_being_kept()
    {
        await factory.ResetAsync();
        var customerId = Guid.NewGuid();
        using var client = factory.CreateClient().WithBearer(TestTokens.Customer(customerId, "customer@store.test"));

        using var response = await client.PostEventsAsync([PageView("/products")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Query(db => db.Visits.CountAsync())).Should().Be(1);

        var stored = await Query(db => db.Database
            .SqlQueryRaw<string>("""SELECT row_to_json(t)::text AS "Value" FROM "Visits" t""")
            .ToListAsync());
        stored.Should().OnlyContain(row => !row.Contains(customerId.ToString()) && !row.Contains("customer@store.test"));
    }

    [Fact]
    public async Task Nothing_identifying_is_written_to_any_table()
    {
        await factory.ResetAsync();
        const string ip = "198.51.100.77";
        const string agent = "Mozilla/5.0 (X11; Linux x86_64) Distinctive/9.9.9 Chrome/120.0.0.0 Safari/537.36";
        using var client = factory.CreateClient();

        await client.PostEventsAsync(
            [PageView($"/products/{ProductId}?email=secret@example.com"), Search("pla", 1)],
            agent,
            ip);

        var rows = new List<string>();
        foreach (var table in new[] { "Visits", "PageViews", "SearchQueries", "DailyVisitorSalts" })
        {
            var sql = $"SELECT row_to_json(t)::text AS \"Value\" FROM \"{table}\" t";
            rows.AddRange(await Query(db => db.Database.SqlQueryRaw<string>(sql).ToListAsync()));
        }

        var everything = string.Join('\n', rows);
        everything.Should().NotBeEmpty();
        everything.Should().NotContain(ip);
        everything.Should().NotContain("Distinctive");
        everything.Should().NotContain("secret@example.com");
        everything.Should().NotContain("email=");
    }

    [Fact]
    public async Task Invalid_events_are_dropped_and_valid_ones_in_the_same_batch_are_kept()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(
        [
            PageView("/products"),
            PageView("not-a-path"),
            PageView("/old", DateTimeOffset.UtcNow.AddDays(-3)),
            PageView("/future", DateTimeOffset.UtcNow.AddHours(2)),
            PageView("/short-key", sessionKey: "short"),
            new { type = "login", occurredAt = DateTimeOffset.UtcNow, sessionKey = SessionKey, path = "/x" }
        ]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var paths = await Query(db => db.PageViews.AsNoTracking().Select(p => p.Path).ToListAsync());
        paths.Should().Equal("/products");
    }

    [Fact]
    public async Task Malformed_json_is_a_bad_request()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/analytics/events")
        {
            Content = new StringContent("{ not json", Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserAgent);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_empty_batch_is_a_bad_request()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync([]);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_missing_events_list_is_a_bad_request()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/analytics/events")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserAgent);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task More_than_twenty_events_is_a_bad_request()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(Enumerable.Range(0, 21).Select(_ => PageView("/products")));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Query(db => db.PageViews.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Twenty_events_are_accepted()
    {
        await factory.ResetAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync(Enumerable.Range(0, 20).Select(_ => PageView("/products")));

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await Query(db => db.PageViews.CountAsync())).Should().Be(20);
    }

    [Fact]
    public async Task Requests_past_the_rate_limit_are_refused_with_429()
    {
        await using var limited = factory.WithWebHostBuilder(host => host.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Analytics:RateLimit:PermitLimit"] = "3" })));
        using var client = limited.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            using var accepted = await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.30");
            accepted.StatusCode.Should().Be(HttpStatusCode.Accepted);
        }

        using var refused = await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.30");
        refused.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        using var otherClient = await client.PostEventsAsync([PageView("/products")], forwardedFor: "198.51.100.31");
        otherClient.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Cross_origin_ingest_needs_no_credentials()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostEventsAsync([PageView("/products")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
    }
}