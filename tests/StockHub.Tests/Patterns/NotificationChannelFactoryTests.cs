using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.Application;
using StockHub.Application.Patterns.Notification;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Patterns;

public class NotificationChannelFactoryTests
{
    [Theory]
    [InlineData(NotificationChannelType.Email, typeof(EmailNotificationChannel))]
    [InlineData(NotificationChannelType.InApp, typeof(InAppNotificationChannel))]
    [InlineData(NotificationChannelType.Log, typeof(LogNotificationChannel))]
    public void CreateChannel_ShouldReturnExpectedImplementation_ViaDependencyInjection(
        NotificationChannelType channelType,
        Type expectedImplementationType)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<INotificationChannelFactory>();

        // Act
        var channel = factory.CreateChannel(channelType);

        // Assert
        Assert.IsType(expectedImplementationType, channel);
        Assert.Equal(channelType, channel.ChannelType);
    }

    [Fact]
    public void CreateChannel_ShouldThrowBadRequest_WhenChannelIsUnsupported()
    {
        // Arrange
        var factory = new NotificationChannelFactory(
        [
            new LogNotificationChannel(NullLogger<LogNotificationChannel>.Instance)
        ]);

        // Act & Assert
        Assert.Throws<BadRequestException>(() => factory.CreateChannel(NotificationChannelType.Email));
    }

    [Fact]
    public void Constructor_ShouldThrowInvalidOperation_WhenDuplicateChannelTypesRegistered()
    {
        // Arrange
        var duplicateChannels = new INotificationChannel[]
        {
            new LogNotificationChannel(NullLogger<LogNotificationChannel>.Instance),
            new LogNotificationChannel(NullLogger<LogNotificationChannel>.Instance)
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => new NotificationChannelFactory(duplicateChannels));
    }

    [Theory]
    [InlineData(NotificationChannelType.Email)]
    [InlineData(NotificationChannelType.InApp)]
    [InlineData(NotificationChannelType.Log)]
    public async Task SendApprovalLinkAsync_ShouldSucceed_ForValidMessage(NotificationChannelType channelType)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<INotificationChannelFactory>();
        var channel = factory.CreateChannel(channelType);
        var message = new ApprovalNotificationMessage(
            Guid.NewGuid(),
            "PN-2026-001",
            "accountant@stockhub.local",
            "https://stockhub.local/approvals/approve?token=abc123",
            DateTime.UtcNow.AddHours(24));

        // Act
        var exception = await Record.ExceptionAsync(() => channel.SendApprovalLinkAsync(message));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task SendApprovalLinkAsync_ShouldThrowArgumentException_WhenMessageHasEmptyVoucherId()
    {
        // Arrange
        var channel = new EmailNotificationChannel(NullLogger<EmailNotificationChannel>.Instance);
        var invalidMessage = new ApprovalNotificationMessage(
            Guid.Empty,
            "PN-2026-001",
            "accountant@stockhub.local",
            "https://stockhub.local/approvals/approve?token=abc123",
            DateTime.UtcNow.AddHours(24));

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => channel.SendApprovalLinkAsync(invalidMessage));
    }
}
