namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Supported channels for delivering one-time voucher approval links to accountants.
/// </summary>
public enum NotificationChannelType
{
    Email = 1,
    InApp = 2,
    Log = 3
}
