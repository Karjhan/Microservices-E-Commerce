using Application.Features.Reports.Attention;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Payments.Endpoints.Reports;

public static class PaymentsAttentionEndpoint
{
    public static IEndpointRouteBuilder MapPaymentsAttention(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/attention", async (
                [FromQuery(Name = "from")] string? fromDate,
                [FromQuery(Name = "to")] string? toDate,
                int? page,
                int? pageSize,
                IMediator mediator,
                CancellationToken ct) =>
            {
                var result = await mediator.Send(
                    new GetPaymentsAttentionQuery(
                        ReportPeriod.ParseDay(fromDate, "from"),
                        ReportPeriod.ParseDay(toDate, "to"),
                        page,
                        pageSize),
                    ct);
                return Results.Ok(result);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}
