using Microsoft.Extensions.Logging;

namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// In-App channel implementation for dispatching one-time voucher approval links.
/// </summary>
public sealed class InAppNotificationChannel : INotificationChannel
{
    private readonly ILogger<InAppNotificationChannel> _logger;

    public InAppNotificationChannel(ILogger<InAppNotificationChannel> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public NotificationChannelType ChannelType => NotificationChannelType.InApp;

    public Task SendApprovalLinkAsync(
        ApprovalNotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        NotificationMessageValidator.Validate(message);
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Created in-app approval notification for Voucher {VoucherCode} ({VoucherId}) assigned to {AccountantEmail}, expires at {ExpiresAt:O}",
            message.VoucherCode,
            message.VoucherId,
            message.AccountantEmail,
            message.ExpiresAt);

        return Task.CompletedTask;
    }
}
