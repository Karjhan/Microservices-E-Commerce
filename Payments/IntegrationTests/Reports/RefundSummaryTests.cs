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
public class RefundSummaryTests : IntegrationTestBase
{
    private static readonly StoreCalendar Calendar = new("Europe/Bucharest");

    public RefundSummaryTests(PaymentsApiFactory factory) : base(factory) { }

    private static DateTimeOffset NoonOf(DateOnly day) => Calendar.StartOfDayUtc(day).AddHours(12);

    private static string Q(DateOnly from, DateOnly to) => $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private async Task<Guid> SeedPaymentAsync(
        DateTimeOffset createdAt,
        PaymentStatus status,
        decimal amount = 100m,
        params (decimal Amount, DateTimeOffset At, bool Success)[] refunds)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        var payment = new Payment(
            Guid.NewGuid(), Guid.NewGuid(), amount, "EUR", PaymentMethod.CreditCard, Guid.NewGuid().ToString(), "pm_test");

        switch (status)
        {
            case PaymentStatus.Pending:
                break;
            case PaymentStatus.Processing:
                payment.MarkProcessing();
                break;
            case PaymentStatus.Completed:
                payment.MarkProcessing();
                payment.MarkCompleted("pi_test");
                break;
            case PaymentStatus.Failed:
                payment.MarkProcessing();
                payment.MarkFailed("card declined");
                break;
            case PaymentStatus.Cancelled:
                payment.MarkCancelled();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Seed completed payments and add refunds.");
        }

        db.Payments.Add(payment);
        db.Entry(payment).Property(p => p.CreatedAt).CurrentValue = createdAt.UtcDateTime;

        foreach (var refund in refunds)
        {
            var transaction = new PaymentTransaction(
                payment.Id, TransactionType.Refund, refund.Amount, "re_test", refund.Success);
            db.PaymentTransactions.Add(transaction);
            db.Entry(transaction).Property(t => t.CreatedAt).CurrentValue = refund.At.UtcDateTime;
        }

        await db.SaveChangesAsync();
        return payment.Id;
    }

    private async Task<JsonElement> GetJsonAsync(string path)
    {
        using var response = await Client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {path}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Refunded_amount_equals_the_sum_of_successful_refund_transactions_in_the_period()
    {
        var from = new DateOnly(2019, 3, 1);
        var to = new DateOnly(2019, 3, 31);

        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 2, 20)), PaymentStatus.Completed, 200m,
            (25.50m, NoonOf(new DateOnly(2019, 3, 2)), true),
            (10.25m, NoonOf(new DateOnly(2019, 3, 31)), true),
            (999m, NoonOf(new DateOnly(2019, 3, 5)), false),
            (300m, NoonOf(new DateOnly(2019, 2, 28)), true),
            (400m, NoonOf(new DateOnly(2019, 4, 1)), true));
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 3, 10)), PaymentStatus.Completed, 80m,
            (5m, NoonOf(new DateOnly(2019, 3, 15)), true));

        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(from, to)}");

        summary.GetProperty("refundedAmount").GetDecimal().Should().Be(40.75m);
        summary.GetProperty("from").GetString().Should().Be("2019-03-01");
        summary.GetProperty("to").GetString().Should().Be("2019-03-31");
        summary.GetProperty("previous").ValueKind.Should().Be(JsonValueKind.Null, "no comparison was requested");
    }

    [Fact]
    public async Task Refund_period_edges_follow_the_store_time_zone_and_are_half_open()
    {
        var day = new DateOnly(2019, 6, 15);
        var start = Calendar.StartOfDayUtc(day);
        var nextStart = Calendar.StartOfDayUtc(day.AddDays(1));

        await SeedPaymentAsync(NoonOf(day), PaymentStatus.Completed, 500m,
            (1000m, start.AddSeconds(-1), true),
            (1m, start, true),
            (2m, nextStart.AddSeconds(-1), true),
            (2000m, nextStart, true));

        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(day, day)}");

        summary.GetProperty("refundedAmount").GetDecimal().Should().Be(3m);
    }

    [Fact]
    public async Task Failed_and_pending_counts_match_the_payments_for_the_period_and_ignore_other_statuses()
    {
        var from = new DateOnly(2019, 4, 1);
        var to = new DateOnly(2019, 4, 30);

        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 3)), PaymentStatus.Failed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 4)), PaymentStatus.Failed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 5)), PaymentStatus.Pending);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 6)), PaymentStatus.Completed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 7)), PaymentStatus.Cancelled);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 4, 8)), PaymentStatus.Processing);
        // Outside the period.
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 3, 31)), PaymentStatus.Failed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 5, 1)), PaymentStatus.Pending);

        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(from, to)}");

        var failedList = await GetJsonAsync("/payments?status=Failed&page=1&pageSize=100");
        var pendingList = await GetJsonAsync("/payments?status=Pending&page=1&pageSize=100");
        bool InApril(JsonElement p) => p.GetProperty("createdAt").GetDateTime() is var d
            && d >= new DateTime(2019, 3, 31, 21, 0, 0, DateTimeKind.Utc)
            && d < new DateTime(2019, 4, 30, 21, 0, 0, DateTimeKind.Utc);

        var expectedFailed = failedList.GetProperty("items").EnumerateArray().Count(InApril);
        var expectedPending = pendingList.GetProperty("items").EnumerateArray().Count(InApril);

        summary.GetProperty("failedCount").GetInt32().Should().Be(expectedFailed).And.Be(2);
        summary.GetProperty("pendingCount").GetInt32().Should().Be(expectedPending).And.Be(1);
    }

    [Fact]
    public async Task Previous_period_is_the_equal_length_period_before()
    {
        var from = new DateOnly(2019, 8, 8);
        var to = new DateOnly(2019, 8, 14);

        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 8, 1)), PaymentStatus.Completed, 100m,
            (7m, NoonOf(new DateOnly(2019, 8, 9)), true),
            (11m, NoonOf(new DateOnly(2019, 8, 3)), true),
            (13m, NoonOf(new DateOnly(2019, 8, 7)), true));
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 8, 5)), PaymentStatus.Failed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 8, 10)), PaymentStatus.Failed);

        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(from, to)}&compare=previous");

        summary.GetProperty("refundedAmount").GetDecimal().Should().Be(7m);
        summary.GetProperty("failedCount").GetInt32().Should().Be(1);

        var previous = summary.GetProperty("previous");
        previous.GetProperty("from").GetString().Should().Be("2019-08-01");
        previous.GetProperty("to").GetString().Should().Be("2019-08-07");
        previous.GetProperty("refundedAmount").GetDecimal().Should().Be(24m);
        previous.GetProperty("failedCount").GetInt32().Should().Be(1);
        previous.GetProperty("pendingCount").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task An_empty_period_returns_zeros_not_errors()
    {
        var day = new DateOnly(2019, 9, 1);

        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(day, day)}&compare=previous");

        summary.GetProperty("refundedAmount").GetDecimal().Should().Be(0m);
        summary.GetProperty("failedCount").GetInt32().Should().Be(0);
        summary.GetProperty("pendingCount").GetInt32().Should().Be(0);
        summary.GetProperty("previous").GetProperty("refundedAmount").GetDecimal().Should().Be(0m);

        var attention = await GetJsonAsync($"/payments/admin/attention?{Q(day, day)}");
        attention.GetProperty("totalCount").GetInt32().Should().Be(0);
        attention.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Attention_lists_failed_and_pending_payments_newest_first_and_totals_match_the_summary()
    {
        var from = new DateOnly(2019, 10, 1);
        var to = new DateOnly(2019, 10, 31);

        var oldest = await SeedPaymentAsync(NoonOf(new DateOnly(2019, 10, 2)), PaymentStatus.Failed);
        var middle = await SeedPaymentAsync(NoonOf(new DateOnly(2019, 10, 9)), PaymentStatus.Pending);
        var newest = await SeedPaymentAsync(NoonOf(new DateOnly(2019, 10, 20)), PaymentStatus.Failed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 10, 21)), PaymentStatus.Completed);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 10, 22)), PaymentStatus.Cancelled);
        await SeedPaymentAsync(NoonOf(new DateOnly(2019, 9, 30)), PaymentStatus.Failed);

        var attention = await GetJsonAsync($"/payments/admin/attention?{Q(from, to)}");
        var summary = await GetJsonAsync($"/payments/admin/reports/summary?{Q(from, to)}");

        attention.GetProperty("totalCount").GetInt32().Should().Be(3)
            .And.Be(summary.GetProperty("failedCount").GetInt32() + summary.GetProperty("pendingCount").GetInt32());

        var items = attention.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("id").GetGuid()).Should().Equal(new[] { newest, middle, oldest });
        items.Select(i => i.GetProperty("status").GetString()).Should().Equal("Failed", "Pending", "Failed");
        items[0].GetProperty("failureReason").GetString().Should().Be("card declined");
        items[0].GetProperty("currency").GetString().Should().Be("EUR");
        items[0].GetProperty("method").GetString().Should().Be("CreditCard");

        var paged = await GetJsonAsync($"/payments/admin/attention?{Q(from, to)}&page=2&pageSize=2");
        paged.GetProperty("totalCount").GetInt32().Should().Be(3);
        paged.GetProperty("page").GetInt32().Should().Be(2);
        paged.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())
            .Should().Equal(new[] { oldest });
    }

    [Fact]
    public async Task Attention_without_a_period_includes_old_failed_payments()
    {
        var id = await SeedPaymentAsync(NoonOf(new DateOnly(2017, 1, 10)), PaymentStatus.Failed);

        var attention = await GetJsonAsync("/payments/admin/attention?pageSize=100");

        attention.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())
            .Should().Contain(id);
    }

    [Theory]
    [InlineData("/payments/admin/reports/summary")]
    [InlineData("/payments/admin/reports/summary?from=2019-01-01")]
    [InlineData("/payments/admin/reports/summary?from=2019-02-01&to=2019-01-01")]
    [InlineData("/payments/admin/reports/summary?from=2018-01-01&to=2019-12-31")]
    [InlineData("/payments/admin/reports/summary?from=01/02/2019&to=2019-01-31")]
    [InlineData("/payments/admin/reports/summary?from=2019-01-01&to=2019-01-31&compare=next")]
    [InlineData("/payments/admin/attention?from=2019-01-01")]
    [InlineData("/payments/admin/attention?to=2019-01-01")]
    public async Task Invalid_periods_and_parameters_are_refused_with_400(string path)
    {
        using var response = await Client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, path);
    }
}
