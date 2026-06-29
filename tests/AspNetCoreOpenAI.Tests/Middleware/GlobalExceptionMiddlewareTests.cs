using System.Net;
using System.Text.Json;
using AspNetCoreOpenAI.Middleware;
using AspNetCoreOpenAI.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;

namespace AspNetCoreOpenAI.Tests.Middleware;

public class GlobalExceptionMiddlewareTests
{
    private readonly Mock<ILogger<GlobalExceptionMiddleware>> _loggerMock;

    public GlobalExceptionMiddlewareTests()
    {
        _loggerMock = new Mock<ILogger<GlobalExceptionMiddleware>>();
    }

    [Fact]
    public async Task InvokeAsync_NoException_PassesThrough()
    {
        // Arrange
        var invoked = false;
        var middleware = new GlobalExceptionMiddleware(
            _ => { invoked = true; return Task.CompletedTask; },
            _loggerMock.Object);

        var context = new DefaultHttpContext();

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.True(invoked);
    }

    [Fact]
    public async Task InvokeAsync_Exception_Returns500WithErrorResponse()
    {
        // Arrange
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Test error"),
            _loggerMock.Object);

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        var errorResponse = JsonSerializer.Deserialize<ErrorResponse>(body);

        Assert.NotNull(errorResponse);
        Assert.Equal("Unable to process request.", errorResponse.Message);
    }

    [Fact]
    public async Task InvokeAsync_HttpRequestExceptionWithStatusCode_PreservesStatusCode()
    {
        // Arrange
        var middleware = new GlobalExceptionMiddleware(
            _ =>
            {
                var ex = new HttpRequestException("Not found")
                {
                    Data = { ["StatusCode"] = StatusCodes.Status429TooManyRequests }
                };
                throw ex;
            },
            _loggerMock.Object);

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_OperationCanceledException_Returns499()
    {
        // Arrange
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(),
            _loggerMock.Object);

        var context = new DefaultHttpContext();

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(499, context.Response.StatusCode);
    }
}
