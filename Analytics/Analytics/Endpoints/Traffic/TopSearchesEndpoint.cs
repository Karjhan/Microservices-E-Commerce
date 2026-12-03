using Application.Features.Traffic.TopSearches;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Analytics.Endpoints.Traffic;

public static class TopSearchesEndpoint
{
    public static IEndpointRouteBuilder MapTopSearches(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/traffic/top-searches", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                int? limit,
                IMediator mediator,
                CancellationToken ct) =>
            {
                var result = await mediator.Send(
                    new GetTopSearchesQuery(
                        ReportPeriod.ParseDay(fromDate, "from"),
                        ReportPeriod.ParseDay(toDate, "to"),
                        limit),
                    ct);

                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}