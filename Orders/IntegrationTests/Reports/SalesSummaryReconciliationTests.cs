using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Entities;
using Domain.Enums;
using FluentAssertions;
using IntegrationTests.Helpers;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Shared.Security.Time;

namespace IntegrationTests.Reports;

[Trait("Category", "Reports")]
public class SalesSummaryReconciliationTests : IntegrationTestBase
{
    private static readonly StoreCalendar Calendar = new("Europe/Bucharest");

    public SalesSummaryReconciliationTests(OrdersApiFactory factory) : base(factory) { }

    private sealed record Line(Guid ProductId, string Name, decimal UnitPrice, int Quantity);

    private static Line L(string name, decimal price, int quantity, Guid? productId = null) =>
        new(productId ?? Guid.NewGuid(), name, price, quantity);

    private async Task<Guid> SeedAsync(
        DateTimeOffset createdAt, OrderStatus status, string currency = "EUR", params Line[] lines)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();

        var order = new Order(Guid.NewGuid(), currency);
        foreach (var line in lines.Length > 0 ? lines : [L("Widget", 10m, 1)])
        {
            order.AddItem(new OrderItem(order.Id, line.ProductId, line.Name, line.UnitPrice, line.Quantity, currency));
        }

        order.SetShippingAddress(new ShippingAddress(order.Id, "1 Test St", "Bucharest", "B", "RO", "010101"));
        order.SetRecipientEmail($"buyer-{order.Id:N}@example.com");

        switch (status)
        {
            case OrderStatus.PendingPayment:
                break;
            case OrderStatus.Paid:
                order.MarkPaid();
                break;
            case OrderStatus.Processing:
                order.MarkPaid();
                order.MarkProcessing();
                break;
            case OrderStatus.Shipped:
                order.MarkPaid();
                order.MarkProcessing();
                order.MarkShipped();
                break;
            case OrderStatus.Delivered:
                order.MarkPaid();
                order.MarkProcessing();
                order.MarkShipped();
                order.MarkDelivered();
                break;
            case OrderStatus.Cancelled:
                order.MarkCancelled("test");
                break;
            case OrderStatus.PaymentFailed:
                order.MarkPaymentFailed();
                break;
        }

        db.Orders.Add(order);
        db.Entry(order).Property(o => o.CreatedAt).CurrentValue = createdAt.UtcDateTime;
        await db.SaveChangesAsync();
        return order.Id;
    }

    private static DateTimeOffset NoonOf(DateOnly day) => Calendar.StartOfDayUtc(day).AddHours(12);

    private static string Q(DateOnly from, DateOnly to) => $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private async Task<JsonElement> GetJsonAsync(string path)
    {
        using var response = await Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {path}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static int StatusCount(JsonElement summary, string status) =>
        summary.GetProperty("ordersByStatus").EnumerateArray()
            .Single(e => e.GetProperty("status").GetString() == status)
            .GetProperty("count").GetInt32();

    [Fact]
    public async Task Summary_equals_totals_computed_from_the_orders_list_for_the_same_store_zone_period()
    {
        var from = new DateOnly(2019, 3, 1);
        var to = new DateOnly(2019, 3, 31);

        await SeedAsync(NoonOf(new DateOnly(2019, 3, 1)), OrderStatus.Paid, "EUR", L("A", 10.10m, 2));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 10)), OrderStatus.Delivered, "EUR", L("B", 33.33m, 3));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 15)), OrderStatus.Shipped, "EUR", L("C", 7.5m, 1), L("D", 2.25m, 4));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 31)), OrderStatus.Processing, "EUR", L("E", 100m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 20)), OrderStatus.PendingPayment, "EUR", L("F", 5m, 5));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 12)), OrderStatus.Cancelled, "EUR", L("G", 999m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 3, 13)), OrderStatus.PaymentFailed, "EUR", L("H", 888m, 2));
        await SeedAsync(NoonOf(new DateOnly(2019, 2, 28)), OrderStatus.Paid, "EUR", L("before", 1000m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 4, 1)), OrderStatus.Paid, "EUR", L("after", 1000m, 1));

        var summary = await GetJsonAsync($"/orders/admin/reports/summary?{Q(from, to)}");

        var range = Calendar.ToUtcRange(from, to);
        var fromParam = Uri.EscapeDataString(range.StartUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        var toParam = Uri.EscapeDataString(range.EndUtc.UtcDateTime.AddTicks(-1).ToString("O", CultureInfo.InvariantCulture));
        var list = await GetJsonAsync($"/orders?fromDate={fromParam}&toDate={toParam}&pageSize=100");
        var orders = list.GetProperty("items").EnumerateArray().ToList();

        orders.Should().HaveCount(7, "the list for the period holds every status, and nothing outside it");

        var counted = orders.Where(o => o.GetProperty("status").GetString() is not ("Cancelled" or "PaymentFailed")).ToList();
        var expectedRevenue = counted.Sum(o => o.GetProperty("totalAmount").GetDecimal());

        summary.GetProperty("grossRevenue").GetDecimal().Should().Be(expectedRevenue);
        summary.GetProperty("orderCount").GetInt32().Should().Be(counted.Count);
        summary.GetProperty("averageOrderValue").GetDecimal()
            .Should().Be(Math.Round(expectedRevenue / counted.Count, 2, MidpointRounding.AwayFromZero));
        summary.GetProperty("currency").GetString().Should().Be("EUR");
        summary.GetProperty("from").GetString().Should().Be("2019-03-01");
        summary.GetProperty("to").GetString().Should().Be("2019-03-31");

        foreach (var status in Enum.GetNames<OrderStatus>())
        {
            StatusCount(summary, status).Should().Be(
                orders.Count(o => o.GetProperty("status").GetString() == status), $"status {status}");
        }

        expectedRevenue.Should().Be(261.69m);
        summary.GetProperty("previous").ValueKind.Should().Be(JsonValueKind.Null, "no comparison was requested");
    }

    [Fact]
    public async Task Cancelled_and_failed_orders_are_excluded_from_revenue_but_listed_in_the_status_breakdown()
    {
        var day = new DateOnly(2019, 5, 10);
        await SeedAsync(NoonOf(day), OrderStatus.Paid, "EUR", L("kept", 40m, 1));
        await SeedAsync(NoonOf(day), OrderStatus.Cancelled, "EUR", L("cancelled", 500m, 1));
        await SeedAsync(NoonOf(day), OrderStatus.PaymentFailed, "EUR", L("failed", 600m, 1));

        var summary = await GetJsonAsync($"/orders/admin/reports/summary?{Q(day, day)}");

        summary.GetProperty("grossRevenue").GetDecimal().Should().Be(40m);
        summary.GetProperty("orderCount").GetInt32().Should().Be(1);
        summary.GetProperty("averageOrderValue").GetDecimal().Should().Be(40m);
        StatusCount(summary, "Paid").Should().Be(1);
        StatusCount(summary, "Cancelled").Should().Be(1);
        StatusCount(summary, "PaymentFailed").Should().Be(1);
        summary.GetProperty("ordersByStatus").GetArrayLength().Should().Be(Enum.GetValues<OrderStatus>().Length);
    }

    [Fact]
    public async Task Period_edges_follow_the_store_time_zone_and_are_half_open()
    {
        var day = new DateOnly(2019, 6, 15);
        var start = Calendar.StartOfDayUtc(day);
        var nextStart = Calendar.StartOfDayUtc(day.AddDays(1));

        await SeedAsync(start.AddSeconds(-1), OrderStatus.Paid, "EUR", L("previous day", 1000m, 1));
        await SeedAsync(start, OrderStatus.Paid, "EUR", L("first instant", 1m, 1));
        await SeedAsync(nextStart.AddSeconds(-1), OrderStatus.Paid, "EUR", L("last second", 2m, 1));
        await SeedAsync(nextStart, OrderStatus.Paid, "EUR", L("next day", 2000m, 1));

        var summary = await GetJsonAsync($"/orders/admin/reports/summary?{Q(day, day)}");

        summary.GetProperty("orderCount").GetInt32().Should().Be(2);
        summary.GetProperty("grossRevenue").GetDecimal().Should().Be(3m);
    }

    [Fact]
    public async Task Previous_period_is_the_equal_length_period_before_and_matches_its_own_summary()
    {
        var from = new DateOnly(2019, 8, 8);
        var to = new DateOnly(2019, 8, 14);
        var previousFrom = new DateOnly(2019, 8, 1);
        var previousTo = new DateOnly(2019, 8, 7);

        await SeedAsync(NoonOf(new DateOnly(2019, 8, 9)), OrderStatus.Paid, "EUR", L("now", 50m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 8, 2)), OrderStatus.Paid, "EUR", L("then 1", 20m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 8, 6)), OrderStatus.Delivered, "EUR", L("then 2", 30m, 2));
        await SeedAsync(NoonOf(new DateOnly(2019, 8, 6)), OrderStatus.Cancelled, "EUR", L("then cancelled", 70m, 1));

        var withComparison = await GetJsonAsync($"/orders/admin/reports/summary?{Q(from, to)}&compare=previous");
        var previousAlone = await GetJsonAsync($"/orders/admin/reports/summary?{Q(previousFrom, previousTo)}");

        var previous = withComparison.GetProperty("previous");
        previous.GetProperty("from").GetString().Should().Be("2019-08-01");
        previous.GetProperty("to").GetString().Should().Be("2019-08-07");
        previous.GetProperty("grossRevenue").GetDecimal().Should().Be(80m);
        previous.GetProperty("orderCount").GetInt32().Should().Be(2);
        previous.GetProperty("averageOrderValue").GetDecimal().Should().Be(40m);

        previous.GetProperty("grossRevenue").GetDecimal()
            .Should().Be(previousAlone.GetProperty("grossRevenue").GetDecimal());
        previous.GetProperty("orderCount").GetInt32()
            .Should().Be(previousAlone.GetProperty("orderCount").GetInt32());
        previous.GetProperty("ordersByStatus").GetRawText()
            .Should().Be(previousAlone.GetProperty("ordersByStatus").GetRawText());

        withComparison.GetProperty("grossRevenue").GetDecimal().Should().Be(50m);
    }

    [Fact]
    public async Task An_empty_period_returns_zeros_not_errors()
    {
        var day = new DateOnly(2019, 9, 1);

        var summary = await GetJsonAsync($"/orders/admin/reports/summary?{Q(day, day)}&compare=previous");

        summary.GetProperty("grossRevenue").GetDecimal().Should().Be(0m);
        summary.GetProperty("orderCount").GetInt32().Should().Be(0);
        summary.GetProperty("averageOrderValue").GetDecimal().Should().Be(0m);
        summary.GetProperty("currency").GetString().Should().Be("EUR");
        summary.GetProperty("ordersByStatus").EnumerateArray().Should().OnlyContain(e => e.GetProperty("count").GetInt32() == 0);
        summary.GetProperty("previous").GetProperty("orderCount").GetInt32().Should().Be(0);

        var series = await GetJsonAsync($"/orders/admin/reports/revenue-series?{Q(day, day)}");
        series.GetProperty("points").GetArrayLength().Should().Be(1);

        var sellers = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}");
        sellers.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Revenue_series_has_one_point_per_store_day_and_adds_up_to_the_summary()
    {
        var from = new DateOnly(2019, 10, 1);
        var to = new DateOnly(2019, 10, 7);

        await SeedAsync(NoonOf(new DateOnly(2019, 10, 1)), OrderStatus.Paid, "EUR", L("a", 10m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 10, 1)), OrderStatus.Paid, "EUR", L("b", 5m, 2));
        await SeedAsync(NoonOf(new DateOnly(2019, 10, 4)), OrderStatus.Delivered, "EUR", L("c", 7.25m, 1));
        await SeedAsync(NoonOf(new DateOnly(2019, 10, 4)), OrderStatus.Cancelled, "EUR", L("excluded", 400m, 1));
        await SeedAsync(new DateTimeOffset(2019, 10, 6, 23, 30, 0, TimeSpan.Zero), OrderStatus.Paid, "EUR", L("late", 9m, 1));

        var series = await GetJsonAsync($"/orders/admin/reports/revenue-series?{Q(from, to)}&bucket=day");
        var summary = await GetJsonAsync($"/orders/admin/reports/summary?{Q(from, to)}");

        series.GetProperty("bucket").GetString().Should().Be("day");
        var points = series.GetProperty("points").EnumerateArray().ToList();
        points.Select(p => p.GetProperty("date").GetString()).Should().Equal(
            "2019-10-01", "2019-10-02", "2019-10-03", "2019-10-04", "2019-10-05", "2019-10-06", "2019-10-07");

        points.Select(p => p.GetProperty("revenue").GetDecimal()).Should().Equal(20m, 0m, 0m, 7.25m, 0m, 0m, 9m);
        points.Select(p => p.GetProperty("orderCount").GetInt32()).Should().Equal(2, 0, 0, 1, 0, 0, 1);

        points.Sum(p => p.GetProperty("revenue").GetDecimal()).Should().Be(summary.GetProperty("grossRevenue").GetDecimal());
        points.Sum(p => p.GetProperty("orderCount").GetInt32()).Should().Be(summary.GetProperty("orderCount").GetInt32());
    }

    [Fact]
    public async Task Best_sellers_rank_by_units_or_revenue_and_ignore_cancelled_and_failed_orders()
    {
        var day = new DateOnly(2019, 11, 5);
        var cheapBulk = Guid.NewGuid();
        var pricey = Guid.NewGuid();
        var middle = Guid.NewGuid();
        var ghost = Guid.NewGuid();

        await SeedAsync(NoonOf(day), OrderStatus.Paid, "EUR", L("Cheap bulk", 2m, 10, cheapBulk), L("Pricey", 90m, 1, pricey));
        await SeedAsync(NoonOf(day), OrderStatus.Delivered, "EUR", L("Cheap bulk", 2m, 5, cheapBulk), L("Middle", 12m, 4, middle));
        await SeedAsync(NoonOf(day), OrderStatus.Cancelled, "EUR", L("Ghost", 1m, 1000, ghost));
        await SeedAsync(NoonOf(day), OrderStatus.PaymentFailed, "EUR", L("Ghost", 1m, 1000, ghost));

        var byUnits = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}&sortBy=units");
        var byRevenue = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}&sortBy=revenue");
        var byDefault = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}");

        byUnits.GetProperty("sortBy").GetString().Should().Be("units");
        byUnits.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("productName").GetString())
            .Should().Equal("Cheap bulk", "Middle", "Pricey");
        var first = byUnits.GetProperty("items")[0];
        first.GetProperty("productId").GetGuid().Should().Be(cheapBulk);
        first.GetProperty("units").GetInt32().Should().Be(15);
        first.GetProperty("revenue").GetDecimal().Should().Be(30m);

        byRevenue.GetProperty("sortBy").GetString().Should().Be("revenue");
        byRevenue.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("productName").GetString())
            .Should().Equal("Pricey", "Middle", "Cheap bulk");

        byDefault.GetProperty("sortBy").GetString().Should().Be("units");
    }

    [Fact]
    public async Task Best_sellers_limit_is_applied_and_capped_at_fifty()
    {
        var day = new DateOnly(2019, 12, 3);
        var lines = Enumerable.Range(1, 55).Select(i => L($"Product {i:00}", 1m, i)).ToArray();
        await SeedAsync(NoonOf(day), OrderStatus.Paid, "EUR", lines);

        var limited = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}&limit=3");
        var capped = await GetJsonAsync($"/orders/admin/reports/best-sellers?{Q(day, day)}&limit=500");

        limited.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("productName").GetString())
            .Should().Equal("Product 55", "Product 54", "Product 53");
        capped.GetProperty("items").GetArrayLength().Should().Be(50);
    }

    [Fact]
    public async Task Attention_counts_paid_and_processing_orders_oldest_first_and_ignores_shipped_ones()
    {
        var awaiting = new List<Guid>
        {
            await SeedAsync(new DateTimeOffset(2018, 1, 5, 10, 0, 0, TimeSpan.Zero), OrderStatus.Paid),
            await SeedAsync(new DateTimeOffset(2018, 1, 3, 10, 0, 0, TimeSpan.Zero), OrderStatus.Processing),
            await SeedAsync(new DateTimeOffset(2018, 1, 4, 10, 0, 0, TimeSpan.Zero), OrderStatus.Paid)
        };
        await SeedAsync(new DateTimeOffset(2018, 1, 2, 10, 0, 0, TimeSpan.Zero), OrderStatus.Shipped);
        await SeedAsync(new DateTimeOffset(2018, 1, 2, 10, 0, 0, TimeSpan.Zero), OrderStatus.Delivered);
        await SeedAsync(new DateTimeOffset(2018, 1, 2, 10, 0, 0, TimeSpan.Zero), OrderStatus.PendingPayment);
        await SeedAsync(new DateTimeOffset(2018, 1, 2, 10, 0, 0, TimeSpan.Zero), OrderStatus.Cancelled);

        var attention = await GetJsonAsync("/orders/admin/attention?from=2018-01-01&to=2018-01-31");

        attention.GetProperty("count").GetInt32().Should().Be(3);
        var items = attention.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("id").GetGuid())
            .Should().Equal(new[] { awaiting[1], awaiting[2], awaiting[0] }, "the longest-waiting order comes first");
        items.Should().OnlyContain(i => i.GetProperty("status").GetString() == "Paid"
                                        || i.GetProperty("status").GetString() == "Processing");
        items[0].GetProperty("recipientEmail").GetString().Should().EndWith("@example.com");

        var limited = await GetJsonAsync("/orders/admin/attention?from=2018-01-01&to=2018-01-31&limit=2");
        limited.GetProperty("count").GetInt32().Should().Be(3, "the count is always complete");
        limited.GetProperty("items").GetArrayLength().Should().Be(2);

        var outside = await GetJsonAsync("/orders/admin/attention?from=2018-02-01&to=2018-02-28");
        outside.GetProperty("count").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Attention_without_a_period_covers_every_awaiting_order_including_old_ones()
    {
        var id = await SeedAsync(new DateTimeOffset(2017, 6, 1, 10, 0, 0, TimeSpan.Zero), OrderStatus.Paid);

        var attention = await GetJsonAsync("/orders/admin/attention?limit=50");

        attention.GetProperty("count").GetInt32().Should().BeGreaterThan(0);
        attention.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())
            .Should().Contain(id);
    }

    [Theory]
    [InlineData("/orders/admin/reports/summary")]
    [InlineData("/orders/admin/reports/summary?from=2019-01-01")]
    [InlineData("/orders/admin/reports/summary?to=2019-01-01")]
    [InlineData("/orders/admin/reports/summary?from=2019-02-01&to=2019-01-01")]
    [InlineData("/orders/admin/reports/summary?from=2018-01-01&to=2019-12-31")]
    [InlineData("/orders/admin/reports/summary?from=not-a-date&to=2019-01-01")]
    [InlineData("/orders/admin/reports/summary?from=2019-01-01&to=2019-01-31&compare=next")]
    [InlineData("/orders/admin/reports/revenue-series?from=2019-01-01&to=2019-01-31&bucket=week")]
    [InlineData("/orders/admin/reports/revenue-series?from=2019-02-01&to=2019-01-01")]
    [InlineData("/orders/admin/reports/best-sellers?from=2019-01-01&to=2019-01-31&sortBy=popularity")]
    [InlineData("/orders/admin/reports/best-sellers?to=2019-01-31")]
    [InlineData("/orders/admin/attention?from=2019-01-01")]
    [InlineData("/orders/admin/attention?to=2019-01-01")]
    public async Task Invalid_periods_and_parameters_are_refused_with_400(string path)
    {
        using var response = await Client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, path);
    }

    [Fact]
    public async Task A_period_of_exactly_366_days_is_accepted()
    {
        using var response = await Client.GetAsync("/orders/admin/reports/revenue-series?from=2016-01-01&to=2016-12-31");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var series = await response.Content.ReadFromJsonAsync<JsonElement>();
        series.GetProperty("points").GetArrayLength().Should().Be(366);
    }
}
