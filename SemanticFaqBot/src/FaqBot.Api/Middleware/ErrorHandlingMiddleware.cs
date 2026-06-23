using System.Net;
using System.Text.Json;

namespace FaqBot.Api.Middleware;

/// <summary>Phase 4: Global structured error handler — converts exceptions to RFC 7807 Problem Details.</summary>
public class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(context, ex);
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, Exception ex)
    {
        context.Response.ContentType = "application/problem+json";

        (int status, string title) = ex switch
        {
            KeyNotFoundException  => (404, "Not Found"),
            ArgumentException     => (400, "Bad Request"),
            OperationCanceledException => (499, "Request Cancelled"),
            HttpRequestException  => (502, "Upstream Service Error"),
            _                     => (500, "Internal Server Error")
        };

        context.Response.StatusCode = status;

        var problem = new
        {
            type   = $"https://httpstatuses.com/{status}",
            title,
            status,
            detail = ex.Message,
            traceId = context.TraceIdentifier
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
