using System.Text.Json;
using Application.Features.Ingest;
using Contracts.Events;
using MediatR;
using Microsoft.AspNetCore.Http.Features;
using Analytics.Configuration;

namespace Analytics.Endpoints;

public static class IngestEventsEndpoint
{
    public const int MaxEventsPerRequest = 20;
    public const int MaxBodyBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapIngestEvents(this IEndpointRouteBuilder app)
    {
        app.MapPost("/events", async (HttpContext http, IMediator mediator, CancellationToken ct) =>
            {
                var sizeLimit = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (sizeLimit is { IsReadOnly: false })
                {
                    sizeLimit.MaxRequestBodySize = MaxBodyBytes;
                }

                IngestEventsRequest? body;
                try
                {
                    body = await JsonSerializer.DeserializeAsync<IngestEventsRequest>(
                        http.Request.Body, JsonSerializerOptions.Web, ct);
                }
                catch (JsonException)
                {
                    return Results.BadRequest(new { error = "The request body is not valid JSON." });
                }
                catch (BadHttpRequestException ex)
                {
                    return Results.StatusCode(ex.StatusCode);
                }

                if (body?.Events is not { Count: >= 1 and <= MaxEventsPerRequest } events)
                {
                    return Results.BadRequest(new { error = $"Send between 1 and {MaxEventsPerRequest} events." });
                }

                await mediator.Send(
                    new IngestEventsCommand(
                        events.OfType<EventDto>().ToList(),
                        http.Connection.RemoteIpAddress?.ToString(),
                        http.Request.Headers.UserAgent.ToString()),
                    ct);

                return Results.Accepted();
            })
            .AllowAnonymous()
            .RequireRateLimiting(IngestRateLimitOptions.PolicyName);

        return app;
    }
}