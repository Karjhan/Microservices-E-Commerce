using Application.Features.Reports.RevenueSeries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Time;
using Shared.Security.Authorization;

namespace Orders.Endpoints.Reports;

public static class RevenueSeriesEndpoint
{
    public static IEndpointRouteBuilder MapRevenueSeries(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/reports/revenue-series", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                string? bucket,
                IMediator mediator,
                CancellationToken ct) =>
            {
                if (bucket is not null && bucket != "day")
                {
                    throw new ArgumentException("'bucket' only supports 'day'.");
                }

                var result = await mediator.Send(new GetRevenueSeriesQuery(ReportPeriod.ParseDay(fromDate, "from"), ReportPeriod.ParseDay(toDate, "to")), ct);
                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}
