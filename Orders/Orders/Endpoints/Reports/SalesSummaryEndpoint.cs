using Application.Features.Reports.Summary;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Time;
using Shared.Security.Authorization;

namespace Orders.Endpoints.Reports;

public static class SalesSummaryEndpoint
{
    public static IEndpointRouteBuilder MapSalesSummary(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/reports/summary", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                string? compare,
                IMediator mediator,
                CancellationToken ct) =>
            {
                if (compare is not null && compare != "previous")
                {
                    throw new ArgumentException("'compare' only supports 'previous'.");
                }

                var result = await mediator.Send(new GetSalesSummaryQuery(ReportPeriod.ParseDay(fromDate, "from"), ReportPeriod.ParseDay(toDate, "to"), compare == "previous"), ct);
                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}
