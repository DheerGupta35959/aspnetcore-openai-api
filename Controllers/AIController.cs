using AspNetCoreOpenAI.Models;
using AspNetCoreOpenAI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AspNetCoreOpenAI.Controllers;

/// <summary>
/// AI-powered chat endpoint.
///
/// The controller is intentionally thin — it only:
///   1. Validates and extracts the incoming request (model binding + validation).
///   2. Delegates to the abstracted IAIService.
///   3. Maps the result to a response DTO.
///
/// No AI logic, HTTP calls, or configuration reading happens here.
/// This keeps the controller testable, focused, and provider-agnostic.
///
/// Rate limiting via [EnableRateLimiting] ensures this endpoint is protected
/// from abuse. Without this attribute, the registered policy is never enforced.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("AiEndpoint")]
public class AIController : ControllerBase
{
    private readonly IAIService _aiService;
    private readonly ILogger<AIController> _logger;

    public AIController(IAIService aiService, ILogger<AIController> logger)
    {
        _aiService = aiService;
        _logger = logger;
    }

    /// <summary>
    /// Send a prompt to the AI model and receive a generated response.
    /// </summary>
    /// <param name="request">The chat request containing the user's prompt.</param>
    /// <param name="cancellationToken">Cancellation token from the request pipeline.</param>
    /// <returns>A chat response with the AI-generated answer.</returns>
    /// <response code="200">The AI successfully generated a response.</response>
    /// <response code="400">Validation failed — prompt is empty, null, or too long.</response>
    /// <response code="429">Too many requests — rate limit exceeded.</response>
    /// <response code="500">An unexpected server error occurred.</response>
    [HttpPost("chat")]
    [ProducesResponseType(typeof(ChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ChatAsync(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await _aiService.GenerateAsync(request.Prompt, cancellationToken);

        return Ok(new ChatResponse { Answer = answer });
    }
}
