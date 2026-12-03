using Application.Abstractions.Persistence;
using Application.Features.Reports.BestSellers;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Time;
using Shared.Security.Authorization;

namespace Orders.Endpoints.Reports;

public static class BestSellersEndpoint
{
    public static IEndpointRouteBuilder MapBestSellers(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/reports/best-sellers", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                string? sortBy,
                int? limit,
                IMediator mediator,
                CancellationToken ct) =>
            {
                BestSellerSort? sort = null;
                if (!string.IsNullOrWhiteSpace(sortBy))
                {
                    var name = Enum.GetNames<BestSellerSort>()
                        .FirstOrDefault(n => n.Equals(sortBy.Trim(), StringComparison.OrdinalIgnoreCase))
                        ?? throw new ArgumentException("'sortBy' must be 'units' or 'revenue'.");

                    sort = Enum.Parse<BestSellerSort>(name);
                }

                var result = await mediator.Send(
                    new GetBestSellersQuery(ReportPeriod.ParseDay(fromDate, "from"), ReportPeriod.ParseDay(toDate, "to"), sort, limit), ct);
                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}
