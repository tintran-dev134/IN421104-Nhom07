using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.API.Middlewares;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests;

public class GlobalExceptionHandlerTests
{
    private static GlobalExceptionHandler CreateHandler()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddProblemDetails();
        var serviceProvider = services.BuildServiceProvider();
        var problemDetailsService = serviceProvider.GetRequiredService<IProblemDetailsService>();

        return new GlobalExceptionHandler(
            problemDetailsService,
            NullLogger<GlobalExceptionHandler>.Instance,
            new FakeHostEnvironment { EnvironmentName = Environments.Production });
    }

    [Theory]
    [InlineData(typeof(BadRequestException), 400, "Bad Request")]
    [InlineData(typeof(UnauthorizedException), 401, "Unauthorized")]
    [InlineData(typeof(ForbiddenException), 403, "Forbidden")]
    [InlineData(typeof(NotFoundException), 404, "Not Found")]
    [InlineData(typeof(ConflictException), 409, "Conflict")]
    public async Task TryHandleAsync_AppException_ReturnsExpectedProblemDetailsStatus(
        Type exceptionType,
        int expectedStatus,
        string expectedTitle)
    {
        // Arrange
        var handler = CreateHandler();

        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.Request.Method = "GET";
        httpContext.Request.Path = "/api/vouchers/1";

        var exception = (Exception)Activator.CreateInstance(exceptionType, "Test error message")!;

        // Act
        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(expectedStatus, httpContext.Response.StatusCode);

        httpContext.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(problem);
        Assert.Equal(expectedStatus, problem.Status);
        Assert.Equal(expectedTitle, problem.Title);
        Assert.Equal("Test error message", problem.Detail);
    }

    [Fact]
    public async Task TryHandleAsync_UnhandledException_InProduction_HidesInternalDetail()
    {
        // Arrange
        var handler = CreateHandler();

        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();

        // Act
        var handled = await handler.TryHandleAsync(
            httpContext,
            new InvalidOperationException("Sensitive DB string"),
            CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(500, httpContext.Response.StatusCode);

        httpContext.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(problem);
        Assert.DoesNotContain("Sensitive DB string", problem.Detail ?? string.Empty);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "StockHub.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
