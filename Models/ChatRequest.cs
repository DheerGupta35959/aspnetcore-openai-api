namespace AspNetCoreOpenAI.Models;

/// <summary>
/// Represents a chat completion request sent to the AI provider.
/// </summary>
public class ChatRequest
{
    /// <summary>
    /// The user's prompt/question to send to the AI model.
    /// </summary>
    public string Prompt { get; set; } = string.Empty;
}
