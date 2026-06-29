namespace AspNetCoreOpenAI.Services;

/// <summary>
/// Abstraction over any AI text-generation provider.
///
/// Why an interface?
///   - Controllers depend on this abstraction, not on a concrete implementation.
///   - Providers (OpenAI, Azure OpenAI, Anthropic, Gemini, Ollama, etc.) can be swapped
///     by registering a different implementation — zero controller changes required.
///   - Unit tests can mock/fake the interface without making real HTTP calls or paying
///     for API usage.
/// </summary>
public interface IAIService
{
    /// <summary>
    /// Send a prompt to the AI provider and return the generated text response.
    /// </summary>
    /// <param name="prompt">The user's input prompt.</param>
    /// <param name="cancellationToken">Propagates cancellation signals.</param>
    /// <returns>The generated response text.</returns>
    Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken = default);
}
