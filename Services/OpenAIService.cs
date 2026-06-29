using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AspNetCoreOpenAI.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AspNetCoreOpenAI.Services;

/// <summary>
/// OpenAI implementation of <see cref="IAIService"/>.
///
/// Design decisions:
///   1. IHttpClientFactory — avoids socket exhaustion from creating/disposing
///      HttpClient instances; enables centralized Polly retry + timeout policies.
///   2. System.Text.Json — performant, allocation-friendly serialization included
///      in the ASP.NET Core shared framework (no extra dependencies).
///   3. IOptionsSnapshot for configuration — reads fresh settings per request
///      (supports hot-reload without restart).
///   4. CancellationToken — every async call accepts one so upstream timeouts
///      or user disconnects propagate promptly, freeing resources.
///   5. Structured logging — logs token usage, durations, and errors without
///      leaking sensitive data (API keys, full prompts in production).
/// </summary>
public sealed class OpenAIService : IAIService
{
    private readonly HttpClient _httpClient;
    private readonly IOptionsSnapshot<OpenAIOptions> _options;
    private readonly ILogger<OpenAIService> _logger;

    public OpenAIService(
        HttpClient httpClient,
        IOptionsSnapshot<OpenAIOptions> options,
        ILogger<OpenAIService> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
    }

    public async Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        var startTime = Stopwatch.StartNew();

        // ── Request body ──────────────────────────────────────────────────────
        var requestBody = new OpenAIRequest
        {
            Model = opts.Model,
            Messages =
            [
                new Message { Role = "user", Content = prompt }
            ],
            Temperature = opts.Temperature,
            MaxTokens = opts.MaxTokens
        };

        // ── Serialize ─────────────────────────────────────────────────────────
        // Using source-generated or reflection-free serialization would be ideal
        // for maximum throughput. System.Text.Json with default settings is
        // sufficient for the request rates this service is expected to handle.
        using var requestContent = JsonContent.Create(requestBody);

        // ── Send ──────────────────────────────────────────────────────────────
        // OpenAI Chat Completions API: POST https://api.openai.com/v1/chat/completions
        // Auth is carried via the "Authorization: Bearer <key>" header, configured
        // in the typed HttpClient's base pipeline (see Program.cs).
        HttpResponseMessage response;

        try
        {
            response = await _httpClient.PostAsync("v1/chat/completions", requestContent, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("OpenAI request was cancelled (timeout or user disconnect).");
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP transport error calling OpenAI.");
            throw;
        }

        // ── Handle non-success status codes ───────────────────────────────────
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "OpenAI returned {StatusCode}: {ErrorBody}",
                (int)response.StatusCode,
                errorBody);

            throw new HttpRequestException(
                $"OpenAI API returned {(int)response.StatusCode}.")
            {
                // Preserve the original status code so the global middleware can
                // map it to the correct HTTP response.
                // Data.Keys is typed as string; we box the int.
                Data = { ["StatusCode"] = (int)response.StatusCode }
            };
        }

        // ── Deserialize ───────────────────────────────────────────────────────
        var chatResponse = await response.Content.ReadFromJsonAsync<OpenAIResponse>(
            cancellationToken: cancellationToken);

        if (chatResponse?.Choices is not { Count: > 0 } choices ||
            choices[0].Message is not { Content: { } content } ||
            string.IsNullOrWhiteSpace(content))
        {
            _logger.LogWarning("OpenAI returned an empty or unexpected response structure.");

            throw new InvalidOperationException(
                "AI provider returned an unexpected response structure.");
        }

        // content is already extracted and validated by the pattern match above.
        var answer = content;
        var duration = startTime.Elapsed;

        // ── Token usage logging ───────────────────────────────────────────────
        if (chatResponse.Usage is not null)
        {
            var usage = new TokenUsage
            {
                PromptTokens = chatResponse.Usage.PromptTokens,
                CompletionTokens = chatResponse.Usage.CompletionTokens
            };

            _logger.LogInformation(
                "OpenAI success | Model: {Model} | Duration: {DurationMs}ms | " +
                "PromptTokens: {PromptTokens} | CompletionTokens: {CompletionTokens} | " +
                "TotalTokens: {TotalTokens} | EstCost: ${EstimatedCost:F6}",
                opts.Model,
                duration.TotalMilliseconds,
                usage.PromptTokens,
                usage.CompletionTokens,
                usage.TotalTokens,
                usage.EstimatedCostUsd);
        }
        else
        {
            _logger.LogInformation(
                "OpenAI success | Model: {Model} | Duration: {DurationMs}ms (no usage data returned)",
                opts.Model,
                duration.TotalMilliseconds);
        }

        return answer;
    }

    // ── Private DTOs (scoped to this file; not shared) ─────────────────────

    private sealed class OpenAIRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<Message> Messages { get; set; } = [];

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; } = 0.7;

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; } = 1000;
    }

    private sealed class Message
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class OpenAIResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }

        [JsonPropertyName("usage")]
        public Usage? Usage { get; set; }
    }

    private sealed class Choice
    {
        [JsonPropertyName("message")]
        public Message? Message { get; set; }
    }

    private sealed class Usage
    {
        [JsonPropertyName("prompt_tokens")]
        public int PromptTokens { get; set; }

        [JsonPropertyName("completion_tokens")]
        public int CompletionTokens { get; set; }

        [JsonPropertyName("total_tokens")]
        public int TotalTokens { get; set; }
    }
}
