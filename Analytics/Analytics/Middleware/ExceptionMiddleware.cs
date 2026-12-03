using System.Net;

namespace Analytics.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ArgumentException ex)
        {
            await Handle(context, ex, HttpStatusCode.BadRequest);
        }
        catch (Exception ex)
        {
            await Handle(context, ex, HttpStatusCode.InternalServerError);
        }
    }

    private async Task Handle(HttpContext context, Exception ex, HttpStatusCode status)
    {
        if (status == HttpStatusCode.InternalServerError)
            _logger.LogError(ex, "Unhandled exception");
        else
            _logger.LogInformation("Request refused: ({Status}) {Message}", (int)status, ex.Message);

        if (context.Response.HasStarted)
            throw ex;

        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(new
        {
            type = $"https://httpstatuses.example/{(int)status}",
            title = status == HttpStatusCode.BadRequest ? "Bad Request" : "Internal Server Error",
            status = (int)status,
            detail = ex.Message,
            error = ex.Message,
            traceId = context.TraceIdentifier
        }, options: null, contentType: "application/problem+json");
    }
}