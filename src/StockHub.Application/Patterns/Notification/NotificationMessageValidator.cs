namespace StockHub.Application.Patterns.Notification;

internal static class NotificationMessageValidator
{
    public static void Validate(ApprovalNotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.VoucherId == Guid.Empty)
        {
            throw new ArgumentException("VoucherId cannot be empty.", nameof(message));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message.VoucherCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.AccountantEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.ApprovalLink);
    }
}
