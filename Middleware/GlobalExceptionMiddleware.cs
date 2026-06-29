using System.Diagnostics;
using System.Text.Json;
using AspNetCoreOpenAI.Models;

namespace AspNetCoreOpenAI.Middleware;

/// <summary>
/// Global exception handling middleware.
///
/// Catches all unhandled exceptions and returns a consistent JSON error response
/// so that:
///   - Clients always receive a uniform error shape.
///   - Raw provider errors (OpenAI stack traces, API key hints, etc.) are NEVER
///     exposed to the client — a security and branding requirement.
///   - Internal server errors are logged in full for debugging, but the client
///     only sees a sanitized message.
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
        {
            // Client disconnected or server-initiated timeout.
            // Log at Debug level because this is often benign.
            _logger.LogDebug("Request was cancelled.");
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (HttpRequestException ex) when (ex.Data.Contains("StatusCode"))
        {
            // This is an exception we threw ourselves with a preserved status code
            // (e.g., from OpenAIService when OpenAI returns 4xx/5xx).
            var statusCode = (int)ex.Data["StatusCode"]!;

            _logger.LogError(ex,
                "AI provider returned non-success status code {StatusCode}.",
                statusCode);

            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";

            var errorResponse = new ErrorResponse
            {
                Message = statusCode switch
                {
                    StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden
                        => "AI service authentication failed. Contact the administrator.",
                    StatusCodes.Status429TooManyRequests
                        => "AI provider rate limit exceeded. Please retry later.",
                    _ => "Unable to process request."
                },
                TraceId = Activity.Current?.Id ?? context.TraceIdentifier
            };

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(errorResponse));
        }
        catch (Exception ex)
        {
            // Catch-all for any unexpected exception.
            _logger.LogError(ex, "An unhandled exception occurred.");

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";

            var errorResponse = new ErrorResponse
            {
                Message = "Unable to process request.",
                TraceId = Activity.Current?.Id ?? context.TraceIdentifier
            };

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(errorResponse));
        }
    }
}
