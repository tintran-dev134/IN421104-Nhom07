using Microsoft.Extensions.Logging;

namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Structured log channel implementation for dispatching one-time voucher approval links (ideal for development/auditing).
/// </summary>
public sealed class LogNotificationChannel : INotificationChannel
{
    private readonly ILogger<LogNotificationChannel> _logger;

    public LogNotificationChannel(ILogger<LogNotificationChannel> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public NotificationChannelType ChannelType => NotificationChannelType.Log;

    public Task SendApprovalLinkAsync(
        ApprovalNotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        NotificationMessageValidator.Validate(message);
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Approval link generated for Voucher {VoucherCode} ({VoucherId}) to {AccountantEmail}: {ApprovalLink} (expires {ExpiresAt:O})",
            message.VoucherCode,
            message.VoucherId,
            message.AccountantEmail,
            message.ApprovalLink,
            message.ExpiresAt);

        return Task.CompletedTask;
    }
}
