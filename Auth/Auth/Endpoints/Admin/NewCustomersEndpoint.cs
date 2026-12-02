using Application.Features.Stats;
using Contracts.Responses;
using Microsoft.AspNetCore.Mvc;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Auth.Endpoints.Admin;

public static class NewCustomersEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/auth/admin/stats/new-customers", async (
            [FromQuery(Name = "from")] string? fromDate,
            [FromQuery(Name = "to")] string? toDate,
            HttpContext context,
            NewCustomersHandler handler,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var query = new NewCustomersQuery(
                    ReportPeriod.ParseDay(fromDate, "from"),
                    ReportPeriod.ParseDay(toDate, "to"));

                return Results.Ok(await handler.Handle(query, cancellationToken));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new ErrorResponse
                {
                    Message = ex.Message,
                    Code = "invalid_period",
                    TraceId = context.TraceIdentifier
                });
            }
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly);
    }
}
