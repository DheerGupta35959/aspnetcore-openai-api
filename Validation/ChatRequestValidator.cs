using AspNetCoreOpenAI.Models;
using FluentValidation;

namespace AspNetCoreOpenAI.Validation;

/// <summary>
/// Validates incoming <see cref="ChatRequest"/> instances before they reach the controller.
///
/// Validation rules:
///   - Prompt must not be null or empty.
///   - Prompt must not exceed 32,768 characters (~24K tokens for GPT-4o).
///     This prevents abuse and limits maximum cost per request.
///   - Prompt is trimmed of whitespace before validation (FluentValidation's
///     default behavior for empty checks).
///
/// Why FluentValidation instead of data annotations?
///   - Complex/cross-field rules are easier to express (e.g., conditional validation).
///   - Validation logic is separated from the model class (single responsibility).
///   - Integrates natively with ASP.NET Core's validation pipeline.
/// </summary>
public class ChatRequestValidator : AbstractValidator<ChatRequest>
{
    // Max prompt length: ~24K tokens for English text (rough heuristic).
    // This value can be tuned based on the model's context window and budget.
    private const int MaxPromptLength = 32_768;

    public ChatRequestValidator()
    {
        RuleFor(x => x.Prompt)
            .NotNull().WithMessage("Prompt is required.")
            .NotEmpty().WithMessage("Prompt cannot be empty.")
            .MaximumLength(MaxPromptLength)
                .WithMessage($"Prompt must not exceed {MaxPromptLength} characters.");

        // Optional: reject prompts consisting only of whitespace
        RuleFor(x => x.Prompt)
            .Must(p => !string.IsNullOrWhiteSpace(p))
                .When(x => x.Prompt is not null)
            .WithMessage("Prompt cannot consist only of whitespace.");
    }
}
