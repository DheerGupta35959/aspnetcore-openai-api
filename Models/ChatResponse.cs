namespace AspNetCoreOpenAI.Models;

/// <summary>
/// Represents a chat completion response returned to the client.
/// </summary>
public class ChatResponse
{
    /// <summary>
    /// The AI-generated answer text.
    /// </summary>
    public string Answer { get; set; } = string.Empty;
}
