namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Abstraction for a notification delivery channel used by the Factory Pattern.
/// </summary>
public interface INotificationChannel
{
    /// <summary>
    /// The channel type implemented by this instance.
    /// </summary>
    NotificationChannelType ChannelType { get; }

    /// <summary>
    /// Sends a one-time approval link notification to the target accountant.
    /// </summary>
    Task SendApprovalLinkAsync(
        ApprovalNotificationMessage message,
        CancellationToken cancellationToken = default);
}
