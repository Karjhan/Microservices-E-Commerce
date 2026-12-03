using Application.Features.Traffic.TopProducts;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Analytics.Endpoints.Traffic;

public static class TopProductsEndpoint
{
    public static IEndpointRouteBuilder MapTopProducts(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/traffic/top-products", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                int? limit,
                IMediator mediator,
                CancellationToken ct) =>
            {
                var result = await mediator.Send(
                    new GetTopProductsQuery(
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