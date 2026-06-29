using System.Net;
using System.Text.Json;
using AspNetCoreOpenAI.Options;
using AspNetCoreOpenAI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;

namespace AspNetCoreOpenAI.Tests.Services;

public class OpenAIServiceTests
{
    private readonly Mock<IOptionsSnapshot<OpenAIOptions>> _optionsMock;
    private readonly Mock<ILogger<OpenAIService>> _loggerMock;
    private readonly OpenAIOptions _options;

    public OpenAIServiceTests()
    {
        _options = new OpenAIOptions
        {
            ApiKey = "test-key",
            Model = "gpt-4o",
            Temperature = 0.7,
            MaxTokens = 1000
        };

        _optionsMock = new Mock<IOptionsSnapshot<OpenAIOptions>>();
        _optionsMock.Setup(x => x.Value).Returns(_options);

        _loggerMock = new Mock<ILogger<OpenAIService>>();
    }

    [Fact]
    public async Task GenerateAsync_ValidPrompt_ReturnsResponse()
    {
        // Arrange
        var httpClient = CreateMockHttpClient(HttpStatusCode.OK, new
        {
            choices = new[]
            {
                new
                {
                    message = new { role = "assistant", content = "DI is a design pattern..." }
                }
            },
            usage = new { prompt_tokens = 10, completion_tokens = 25, total_tokens = 35 }
        });

        var service = new OpenAIService(httpClient, _optionsMock.Object, _loggerMock.Object);

        // Act
        var result = await service.GenerateAsync("Explain DI");

        // Assert
        Assert.Equal("DI is a design pattern...", result);
    }

    [Fact]
    public async Task GenerateAsync_ApiError_ThrowsHttpRequestException()
    {
        // Arrange
        var httpClient = CreateMockHttpClient(HttpStatusCode.Unauthorized, new
        {
            error = new { message = "Invalid API key" }
        });

        var service = new OpenAIService(httpClient, _optionsMock.Object, _loggerMock.Object);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.GenerateAsync("test"));

        Assert.Contains("401", exception.Message);
    }

    [Fact]
    public async Task GenerateAsync_EmptyResponse_ThrowsInvalidOperationException()
    {
        // Arrange
        var httpClient = CreateMockHttpClient(HttpStatusCode.OK, new
        {
            choices = Array.Empty<object>()
        });

        var service = new OpenAIService(httpClient, _optionsMock.Object, _loggerMock.Object);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GenerateAsync("test"));
    }

    [Fact]
    public async Task GenerateAsync_Cancellation_ThrowsOperationCanceledException()
    {
        // Arrange
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        var httpClient = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };

        var service = new OpenAIService(httpClient, _optionsMock.Object, _loggerMock.Object);

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => service.GenerateAsync("test"));
    }

    private static HttpClient CreateMockHttpClient(HttpStatusCode statusCode, object responseBody)
    {
        var json = JsonSerializer.Serialize(responseBody);
        var httpResponse = new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json)
        };

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(httpResponse);

        return new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
    }
}
