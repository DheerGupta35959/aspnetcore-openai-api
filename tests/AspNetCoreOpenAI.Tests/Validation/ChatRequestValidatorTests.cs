using AspNetCoreOpenAI.Models;
using AspNetCoreOpenAI.Validation;
using FluentValidation.TestHelper;

namespace AspNetCoreOpenAI.Tests.Validation;

public class ChatRequestValidatorTests
{
    private readonly ChatRequestValidator _validator = new();

    [Fact]
    public void Validate_NullPrompt_HasError()
    {
        var request = new ChatRequest { Prompt = null! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Prompt);
    }

    [Fact]
    public void Validate_EmptyPrompt_HasError()
    {
        var request = new ChatRequest { Prompt = string.Empty };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Prompt);
    }

    [Fact]
    public void Validate_WhitespacePrompt_HasError()
    {
        var request = new ChatRequest { Prompt = "   " };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Prompt);
    }

    [Fact]
    public void Validate_ValidPrompt_NoErrors()
    {
        var request = new ChatRequest { Prompt = "Explain dependency injection" };
        var result = _validator.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_ExcessivelyLongPrompt_HasError()
    {
        var request = new ChatRequest { Prompt = new string('a', 32_769) };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Prompt);
    }

    [Fact]
    public void Validate_MaxLengthPrompt_NoError()
    {
        var request = new ChatRequest { Prompt = new string('a', 32_768) };
        var result = _validator.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }
}
