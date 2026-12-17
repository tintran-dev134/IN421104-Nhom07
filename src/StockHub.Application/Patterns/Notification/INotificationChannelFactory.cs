namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Factory Pattern interface for creating/selecting an <see cref="INotificationChannel"/> by channel type.
/// </summary>
public interface INotificationChannelFactory
{
    /// <summary>
    /// Returns an <see cref="INotificationChannel"/> matching <paramref name="channelType"/>.
    /// </summary>
    INotificationChannel CreateChannel(NotificationChannelType channelType);
}
