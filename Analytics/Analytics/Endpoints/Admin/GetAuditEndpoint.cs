using Application.Features.Audit;
using MediatR;
using Shared.Security.Authorization;

namespace Analytics.Endpoints.Admin;

public static class GetAuditEndpoint
{
    public static IEndpointRouteBuilder MapGetAudit(this IEndpointRouteBuilder app)
    {
        app.MapGet("/admin/audit", async (
                int? page,
                int? pageSize,
                IMediator mediator,
                CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetAuditQuery(page, pageSize), ct)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        return app;
    }
}