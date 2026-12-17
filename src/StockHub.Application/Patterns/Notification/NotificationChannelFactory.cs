using StockHub.Domain.Exceptions;

namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// DI-backed Factory Pattern implementation that selects an <see cref="INotificationChannel"/> without hardcoding concrete types.
/// </summary>
public sealed class NotificationChannelFactory : INotificationChannelFactory
{
    private readonly IReadOnlyDictionary<NotificationChannelType, INotificationChannel> _channels;

    public NotificationChannelFactory(IEnumerable<INotificationChannel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        var map = new Dictionary<NotificationChannelType, INotificationChannel>();
        foreach (var channel in channels)
        {
            if (!map.TryAdd(channel.ChannelType, channel))
            {
                throw new InvalidOperationException(
                    $"Duplicate notification channel registered for type '{channel.ChannelType}'.");
            }
        }

        _channels = map;
    }

    public INotificationChannel CreateChannel(NotificationChannelType channelType)
    {
        if (!_channels.TryGetValue(channelType, out var channel))
        {
            throw new BadRequestException($"Notification channel '{channelType}' is not supported.");
        }

        return channel;
    }
}
