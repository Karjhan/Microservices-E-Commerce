using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Enums;
using FluentAssertions;
using IntegrationTests.Helpers;
using Shared.Security.TestSupport;
using static IntegrationTests.Helpers.TrafficSeed;

namespace IntegrationTests.Endpoints;

public class TrafficReportsTests(AnalyticsApiFactory factory) : IClassFixture<AnalyticsApiFactory>
{
    private HttpClient Admin() => factory.CreateClient().AsAdmin();

    private async Task SeedPeriodAsync()
    {
        await factory.ResetAsync();
        await SeedAsync(factory, db =>
        {
            AddVisit(db, 1, "k_visitor_one_session_01", Utc(2026, 11, 10, 8),
                ("/products/" + ProductOne, ProductOne, 0),
                ("/products/" + ProductOne, ProductOne, 1),
                ("/products", null, 2));
            AddVisit(db, 1, "k_visitor_one_session_02", Utc(2026, 11, 10, 15),
                ("/products/" + ProductTwo, ProductTwo, 0));
            AddVisit(db, 2, "k_visitor_two_session_01", Utc(2026, 11, 11, 9),
                ("/products/" + ProductOne, ProductOne, 0),
                ("/products/" + ProductTwo, ProductTwo, 1));
            AddVisit(db, 2, "k_visitor_two_session_00", Utc(2026, 11, 9, 9),
                ("/products", null, 0));

            AddSearch(db, Utc(2026, 11, 10, 9), SearchSource.Search, "pla", 5, 2);
            AddSearch(db, Utc(2026, 11, 10, 10), SearchSource.Search, "unobtainium", 0, 3);
            AddSearch(db, Utc(2026, 11, 10, 11), SearchSource.Assistant, "is petg safe?", 0);
            AddSearch(db, Utc(2026, 11, 10, 12), SearchSource.Assistant, "pla", 2);
            AddSearch(db, Utc(2026, 11, 20, 12), SearchSource.Search, "outside period", 0, 5);
        });
    }

    [Fact]
    public async Task Summary_counts_visits_unique_visitors_and_page_views_for_the_period()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var summary = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/summary?from=2026-11-10&to=2026-11-11");

        summary.GetProperty("visits").GetInt32().Should().Be(3);
        summary.GetProperty("uniqueVisitors").GetInt32().Should().Be(2);
        summary.GetProperty("pageViews").GetInt32().Should().Be(6);
        summary.GetProperty("previous").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Summary_compares_with_the_previous_period_when_asked()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var summary = await client.GetFromJsonAsync<JsonElement>(
            "/analytics/admin/traffic/summary?from=2026-11-10&to=2026-11-11&compare=previous");

        var previous = summary.GetProperty("previous");
        previous.GetProperty("visits").GetInt32().Should().Be(1);
        previous.GetProperty("uniqueVisitors").GetInt32().Should().Be(1);
        previous.GetProperty("pageViews").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Summary_of_an_empty_period_is_all_zeros()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var summary = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/summary?from=2026-01-01&to=2026-01-07");

        summary.GetProperty("visits").GetInt32().Should().Be(0);
        summary.GetProperty("uniqueVisitors").GetInt32().Should().Be(0);
        summary.GetProperty("pageViews").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Series_has_a_point_for_every_day_with_store_day_boundaries()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var series = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/page-views-series?from=2026-11-09&to=2026-11-12");

        series.GetProperty("bucket").GetString().Should().Be("day");
        var points = series.GetProperty("points").EnumerateArray().ToList();
        points.Select(p => p.GetProperty("date").GetString()).Should().Equal("2026-11-09", "2026-11-10", "2026-11-11", "2026-11-12");
        points.Select(p => p.GetProperty("visits").GetInt32()).Should().Equal(1, 2, 1, 0);
        points.Select(p => p.GetProperty("pageViews").GetInt32()).Should().Equal(1, 4, 2, 0);
    }

    [Fact]
    public async Task A_visit_just_after_local_midnight_belongs_to_the_next_store_day()
    {
        await factory.ResetAsync();
        await SeedAsync(factory, db =>
        {
            AddVisit(db, 3, "k_midnight_session_0001", Utc(2026, 11, 10, 21, 59), ("/products", null, 0));
            AddVisit(db, 3, "k_midnight_session_0002", Utc(2026, 11, 10, 22, 1), ("/products", null, 0));
        });
        using var client = Admin();

        var series = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/page-views-series?from=2026-11-10&to=2026-11-11");

        var points = series.GetProperty("points").EnumerateArray().ToList();
        points.Select(p => p.GetProperty("visits").GetInt32()).Should().Equal(1, 1);
    }

    [Fact]
    public async Task Top_products_are_ranked_by_page_views()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var top = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/top-products?from=2026-11-10&to=2026-11-11");

        var items = top.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("productId").GetGuid()).Should().Equal(ProductOne, ProductTwo);
        items.Select(i => i.GetProperty("views").GetInt32()).Should().Equal(3, 2);
    }

    [Fact]
    public async Task Top_products_honour_the_limit()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var top = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/top-products?from=2026-11-10&to=2026-11-11&limit=1");

        top.GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Top_searches_are_ranked_by_count_and_exclude_other_periods()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var top = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/top-searches?from=2026-11-10&to=2026-11-11");

        var items = top.GetProperty("items").EnumerateArray()
            .Select(i => (i.GetProperty("query").GetString(), i.GetProperty("source").GetString(), i.GetProperty("count").GetInt32()))
            .ToList();
        items.Should().Equal(
            ("unobtainium", "search", 3),
            ("pla", "search", 2),
            ("is petg safe?", "assistant", 1),
            ("pla", "assistant", 1));
    }

    [Fact]
    public async Task Zero_result_queries_are_listed_separately()
    {
        await SeedPeriodAsync();
        using var client = Admin();

        var top = await client.GetFromJsonAsync<JsonElement>("/analytics/admin/traffic/top-searches?from=2026-11-10&to=2026-11-11");

        var zero = top.GetProperty("zeroResultQueries").EnumerateArray()
            .Select(i => (i.GetProperty("query").GetString(), i.GetProperty("source").GetString(), i.GetProperty("count").GetInt32()))
            .ToList();
        zero.Should().Equal(("unobtainium", "search", 3), ("is petg safe?", "assistant", 1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=2026-11-10")]
    [InlineData("?from=nope&to=2026-11-11")]
    [InlineData("?from=2026-11-12&to=2026-11-10")]
    [InlineData("?from=2024-01-01&to=2026-11-10")]
    public async Task Invalid_periods_are_bad_requests(string query)
    {
        using var client = Admin();

        foreach (var path in new[] { "summary", "page-views-series", "top-products", "top-searches" })
        {
            using var response = await client.GetAsync($"/analytics/admin/traffic/{path}{query}");

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, path);
        }
    }
}