namespace AspNetCoreOpenAI.Models;

/// <summary>
/// A consistent error response returned to API clients.
/// Raw provider errors are never exposed — only sanitized, user-friendly messages.
/// </summary>
public class ErrorResponse
{
    /// <summary>
    /// A human-readable error message.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Optional correlation/trace ID for debugging (not exposed to end users by default).
    /// </summary>
    public string? TraceId { get; set; }
}
