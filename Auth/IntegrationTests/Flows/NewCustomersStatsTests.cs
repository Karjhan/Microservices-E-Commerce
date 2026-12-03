using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Persistence;
using IntegrationTests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared.Security.Authorization;
using Shared.Security.TestSupport;
using Shared.Security.Time;

namespace IntegrationTests.Flows;

[Collection("Integration")]
public class NewCustomersStatsTests : IClassFixture<AuthApiFactory>
{
    private static readonly StoreCalendar Calendar = new("Europe/Bucharest");

    private readonly AuthApiFactory _factory;
    private readonly AuthDbContext _db;

    public NewCustomersStatsTests(AuthApiFactory factory)
    {
        _factory = factory;
        var scope = factory.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        _db.Database.EnsureDeleted();
        _db.Database.Migrate();
    }

    private async Task AddUserAsync(string role, DateTimeOffset createdAt)
    {
        var email = $"{Guid.NewGuid():N}@test.com";
        _db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = email,
            PasswordHash = "x",
            Role = role,
            CreatedAt = createdAt.UtcDateTime
        });
        await _db.SaveChangesAsync();
    }

    private HttpClient Admin() => _factory.CreateClient().AsAdmin();

    [Fact]
    public async Task Counts_only_customers_created_in_the_period_in_the_store_time_zone()
    {
        var day = new DateOnly(2019, 3, 15);
        var start = Calendar.StartOfDayUtc(day);
        var nextStart = Calendar.StartOfDayUtc(day.AddDays(1));

        await AddUserAsync(Roles.Customer, start);
        await AddUserAsync(Roles.Customer, nextStart.AddSeconds(-1));
        await AddUserAsync(Roles.Customer, start.AddHours(5));
        await AddUserAsync(Roles.Customer, start.AddSeconds(-1));
        await AddUserAsync(Roles.Customer, nextStart);
        await AddUserAsync(Roles.Admin, start.AddHours(1));

        using var response = await Admin().GetAsync("/auth/admin/stats/new-customers?from=2019-03-15&to=2019-03-15");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("count").GetInt32().Should().Be(3);
        body.GetProperty("from").GetString().Should().Be("2019-03-15");
        body.GetProperty("to").GetString().Should().Be("2019-03-15");
        body.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            new[] { "from", "to", "count" }, "only a count is returned, no accounts (FR-009)");
    }

    [Fact]
    public async Task A_period_without_sign_ups_counts_zero()
    {
        using var response = await Admin().GetAsync("/auth/admin/stats/new-customers?from=2019-06-01&to=2019-06-30");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("count").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Customers_and_signed_out_visitors_are_refused()
    {
        const string path = "/auth/admin/stats/new-customers?from=2019-06-01&to=2019-06-30";

        using var anonymous = _factory.CreateClient();
        using var customer = _factory.CreateClient().AsCustomer();
        using var legacy = _factory.CreateClient().WithBearer(TestTokens.Create("Manager"));

        (await anonymous.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await customer.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await legacy.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/auth/admin/stats/new-customers")]
    [InlineData("/auth/admin/stats/new-customers?from=2019-06-01")]
    [InlineData("/auth/admin/stats/new-customers?from=2019-06-30&to=2019-06-01")]
    [InlineData("/auth/admin/stats/new-customers?from=2018-01-01&to=2019-12-31")]
    [InlineData("/auth/admin/stats/new-customers?from=yesterday&to=2019-06-01")]
    public async Task Invalid_periods_are_refused_with_400(string path)
    {
        using var response = await Admin().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, path);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("invalid_period");
    }
}
