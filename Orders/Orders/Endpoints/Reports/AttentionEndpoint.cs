using Application.Features.Reports.Attention;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Time;
using Shared.Security.Authorization;

namespace Orders.Endpoints.Reports;

public static class AttentionEndpoint
{
    public static IEndpointRouteBuilder MapOrdersAttention(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/attention", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                int? limit,
                IMediator mediator,
                CancellationToken ct) =>
            {
                var result = await mediator.Send(new GetOrdersAttentionQuery(ReportPeriod.ParseDay(fromDate, "from"), ReportPeriod.ParseDay(toDate, "to"), limit), ct);
                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}
