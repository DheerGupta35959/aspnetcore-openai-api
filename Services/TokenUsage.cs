namespace AspNetCoreOpenAI.Services;

/// <summary>
/// Captures token consumption for a single AI completion request.
/// Used for cost tracking, monitoring, and capacity planning.
/// </summary>
public class TokenUsage
{
    /// <summary>Tokens consumed by the input prompt.</summary>
    public int PromptTokens { get; init; }

    /// <summary>Tokens consumed by the model's generated response.</summary>
    public int CompletionTokens { get; init; }

    /// <summary>Total tokens consumed (prompt + completion).</summary>
    public int TotalTokens => PromptTokens + CompletionTokens;

    /// <summary>
    /// Estimated cost in USD based on current OpenAI GPT-4o pricing
    /// ($2.50 / 1M input tokens, $10.00 / 1M output tokens).
    /// Update these constants when pricing changes or when switching models.
    /// </summary>
    public decimal EstimatedCostUsd =>
        PromptTokens * (2.50m / 1_000_000m) +
        CompletionTokens * (10.00m / 1_000_000m);
}
