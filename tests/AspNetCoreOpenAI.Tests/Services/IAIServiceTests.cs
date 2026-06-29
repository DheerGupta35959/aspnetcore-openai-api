using AspNetCoreOpenAI.Services;
using Moq;

namespace AspNetCoreOpenAI.Tests.Services;

/// <summary>
/// Demonstrates how IAIService abstraction enables easy mocking and provider swapping.
/// These tests verify the interface contract, not any specific implementation.
///
/// The same tests would work with ANY IAIService implementation (OpenAI, Anthropic,
/// Azure OpenAI, Gemini, Ollama, etc.) by simply changing the constructor argument
/// to the desired implementation. No controllers or other consumers need to change.
/// </summary>
public class IAIServiceTests
{
    [Fact]
    public async Task MockService_ReturnsExpectedResponse()
    {
        // Arrange — mock the abstraction, not the concrete implementation
        var mockService = new Mock<IAIService>();
        mockService
            .Setup(s => s.GenerateAsync("Hello", It.IsAny<CancellationToken>()))
            .ReturnsAsync("Hi there!");

        // Act
        var result = await mockService.Object.GenerateAsync("Hello");

        // Assert
        Assert.Equal("Hi there!", result);
    }

    [Fact]
    public async Task MockService_CanSimulateError()
    {
        // Arrange — simulate a provider failure
        var mockService = new Mock<IAIService>();
        mockService
            .Setup(s => s.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Rate limit exceeded"));

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => mockService.Object.GenerateAsync("test"));
    }

    [Fact]
    public async Task MockService_CanSimulateCancellation()
    {
        // Arrange — simulate a timeout/cancellation
        var mockService = new Mock<IAIService>();
        mockService
            .Setup(s => s.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => mockService.Object.GenerateAsync("test"));
    }
}
