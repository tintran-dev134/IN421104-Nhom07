using Microsoft.Extensions.Logging;

namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Email channel implementation for dispatching one-time voucher approval links.
/// </summary>
public sealed class EmailNotificationChannel : INotificationChannel
{
    private readonly ILogger<EmailNotificationChannel> _logger;

    public EmailNotificationChannel(ILogger<EmailNotificationChannel> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public NotificationChannelType ChannelType => NotificationChannelType.Email;

    public Task SendApprovalLinkAsync(
        ApprovalNotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        NotificationMessageValidator.Validate(message);
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Dispatching approval email for Voucher {VoucherCode} ({VoucherId}) to {AccountantEmail}, expires at {ExpiresAt:O}",
            message.VoucherCode,
            message.VoucherId,
            message.AccountantEmail,
            message.ExpiresAt);

        return Task.CompletedTask;
    }
}
