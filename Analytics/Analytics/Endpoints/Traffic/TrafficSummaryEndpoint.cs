using Application.Features.Traffic.Summary;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Analytics.Endpoints.Traffic;

public static class TrafficSummaryEndpoint
{
    public static IEndpointRouteBuilder MapTrafficSummary(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/traffic/summary", async (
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

                var result = await mediator.Send(
                    new GetTrafficSummaryQuery(
                        ReportPeriod.ParseDay(fromDate, "from"),
                        ReportPeriod.ParseDay(toDate, "to"),
                        compare == "previous"),
                    ct);

                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}