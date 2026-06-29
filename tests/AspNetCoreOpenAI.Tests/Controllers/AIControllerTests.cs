using AspNetCoreOpenAI.Controllers;
using AspNetCoreOpenAI.Models;
using AspNetCoreOpenAI.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace AspNetCoreOpenAI.Tests.Controllers;

public class AIControllerTests
{
    private readonly Mock<IAIService> _aiServiceMock;
    private readonly Mock<ILogger<AIController>> _loggerMock;
    private readonly AIController _controller;

    public AIControllerTests()
    {
        _aiServiceMock = new Mock<IAIService>();
        _loggerMock = new Mock<ILogger<AIController>>();

        _controller = new AIController(_aiServiceMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task ChatAsync_ValidRequest_ReturnsOkWithResponse()
    {
        // Arrange
        var prompt = "Explain dependency injection";
        var expectedAnswer = "Dependency injection is a design pattern...";

        _aiServiceMock
            .Setup(x => x.GenerateAsync(prompt, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAnswer);

        var request = new ChatRequest { Prompt = prompt };

        // Act
        var result = await _controller.ChatAsync(request, CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ChatResponse>(okResult.Value);
        Assert.Equal(expectedAnswer, response.Answer);
    }

    [Fact]
    public async Task ChatAsync_ServiceThrowsException_PropagatesToMiddleware()
    {
        // Arrange
        _aiServiceMock
            .Setup(x => x.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("API error"));

        var request = new ChatRequest { Prompt = "test" };

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => _controller.ChatAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task ChatAsync_Cancellation_ThrowsOperationCanceledException()
    {
        // Arrange
        _aiServiceMock
            .Setup(x => x.GenerateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var request = new ChatRequest { Prompt = "test" };

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _controller.ChatAsync(request, CancellationToken.None));
    }
}
