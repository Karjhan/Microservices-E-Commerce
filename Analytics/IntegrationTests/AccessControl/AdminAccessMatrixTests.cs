using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using IntegrationTests.Helpers;
using Shared.Security.TestSupport;

namespace IntegrationTests.AccessControl;

[Trait("Category", "AccessControl")]
public class AdminAccessMatrixTests : IntegrationTestBase
{
    public AdminAccessMatrixTests(AnalyticsApiFactory factory) : base(factory) { }

    public enum Caller
    {
        Anonymous,
        InvalidSignature,
        Expired,
        Customer,
        LegacyManager,
        LegacySupport
    }

    public static IEnumerable<object[]> AdminRoutes() =>
    [
        ["traffic-summary", "GET", "/analytics/admin/traffic/summary?from=2026-11-01&to=2026-11-07"],
        ["page-views-series", "GET", "/analytics/admin/traffic/page-views-series?from=2026-11-01&to=2026-11-07"],
        ["top-products", "GET", "/analytics/admin/traffic/top-products?from=2026-11-01&to=2026-11-07"],
        ["top-searches", "GET", "/analytics/admin/traffic/top-searches?from=2026-11-01&to=2026-11-07"],
        ["audit", "GET", "/analytics/admin/audit"]
    ];

    public static IEnumerable<object[]> RefusedCallers() =>
        Enum.GetValues<Caller>().Select(c => new object[] { c });

    [Theory]
    [MemberData(nameof(RefusedCallers))]
    public async Task Every_admin_route_refuses_non_admin_callers(Caller caller)
    {
        var (expectedStatus, expectedCode) = caller switch
        {
            Caller.Anonymous or Caller.InvalidSignature or Caller.Expired
                => (HttpStatusCode.Unauthorized, "unauthenticated"),
            _ => (HttpStatusCode.Forbidden, "forbidden")
        };

        foreach (var route in AdminRoutes())
        {
            var (name, method, path) = ((string)route[0], (string)route[1], (string)route[2]);

            using var client = CreateClient(caller);
            using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

            response.StatusCode.Should().Be(expectedStatus, $"{name} as {caller}");

            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("code").GetString().Should().Be(expectedCode, $"{name} as {caller}");

            if (expectedStatus == HttpStatusCode.Unauthorized)
            {
                response.Headers.WwwAuthenticate.Should().Contain(h => h.Scheme == "Bearer", $"{name} as {caller}");
            }
        }
    }

    [Fact]
    public async Task Admin_is_allowed_on_every_admin_route()
    {
        foreach (var route in AdminRoutes())
        {
            var (name, method, path) = ((string)route[0], (string)route[1], (string)route[2]);

            using var response = await Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

            response.StatusCode.Should().Be(HttpStatusCode.OK, name);
        }
    }

    [Fact]
    public async Task Ingest_stays_open_to_anonymous_callers()
    {
        using var anonymous = Factory.CreateClient();

        using var response = await anonymous.PostEventsAsync([IngestClient.PageView("/products")]);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Refusals_are_recorded_in_the_audit_trail_with_the_actor_when_known()
    {
        await Factory.ResetAsync();
        var customerId = Guid.NewGuid();
        using var customer = Factory.CreateClient().WithBearer(TestTokens.Customer(customerId, "customer@store.test"));
        using var anonymous = Factory.CreateClient();
        const string path = "/analytics/admin/traffic/summary";

        (await customer.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await anonymous.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var audit = await Client.GetFromJsonAsync<JsonElement>("/analytics/admin/audit?pageSize=100");
        var entries = audit.GetProperty("items").EnumerateArray()
            .Where(e => e.GetProperty("action").GetString() == "access.denied"
                        && e.GetProperty("targetId").GetString() == $"GET {path}")
            .ToList();

        entries.Should().HaveCount(2);
        entries.Should().OnlyContain(e => e.GetProperty("outcome").GetString() == "refused");
        entries.Should().Contain(e => e.GetProperty("actorId").GetString() == customerId.ToString());
        entries.Should().Contain(e => e.GetProperty("actorId").ValueKind == JsonValueKind.Null);
    }

    private HttpClient CreateClient(Caller caller)
    {
        var client = Factory.CreateClient();
        return caller switch
        {
            Caller.Anonymous => client,
            Caller.InvalidSignature => client.WithBearer(TestTokens.WrongSignature()),
            Caller.Expired => client.WithBearer(TestTokens.Expired()),
            Caller.Customer => client.AsCustomer(),
            Caller.LegacyManager => client.WithBearer(TestTokens.Create("Manager")),
            Caller.LegacySupport => client.WithBearer(TestTokens.Create("Support")),
            _ => throw new ArgumentOutOfRangeException(nameof(caller))
        };
    }
}