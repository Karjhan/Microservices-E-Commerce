using Application.Features.Traffic.PageViewsSeries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Analytics.Endpoints.Traffic;

public static class PageViewsSeriesEndpoint
{
    public static IEndpointRouteBuilder MapPageViewsSeries(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/traffic/page-views-series", async (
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

                var result = await mediator.Send(
                    new GetPageViewsSeriesQuery(
                        ReportPeriod.ParseDay(fromDate, "from"),
                        ReportPeriod.ParseDay(toDate, "to")),
                    ct);

                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}