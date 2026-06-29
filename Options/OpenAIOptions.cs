using System.ComponentModel.DataAnnotations;

namespace AspNetCoreOpenAI.Options;

/// <summary>
/// Strongly-typed configuration options for the OpenAI API integration.
/// Bound via the Options Pattern from appsettings.json section "OpenAI".
/// </summary>
public class OpenAIOptions
{
    public const string SectionName = "OpenAI";

    /// <summary>
    /// OpenAI API key. Never hardcoded — supplied via User Secrets, environment variables,
    /// or Azure Key Vault in production.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// The model identifier to use (e.g., "gpt-4o", "gpt-4o-mini").
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string Model { get; set; } = "gpt-4o";

    /// <summary>
    /// Sampling temperature (0.0–2.0). Lower values produce more deterministic output;
    /// higher values increase creativity and variation.
    /// </summary>
    [Range(0.0, 2.0)]
    public double Temperature { get; set; } = 0.7;

    /// <summary>
    /// Maximum number of tokens the model may generate in a single completion.
    /// Protects against runaway token consumption and spiraling costs.
    /// </summary>
    [Range(1, 128_000)]
    public int MaxTokens { get; set; } = 1000;
}
