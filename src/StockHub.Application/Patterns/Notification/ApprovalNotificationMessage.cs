namespace StockHub.Application.Patterns.Notification;

/// <summary>
/// Payload containing details required to dispatch a one-time approval notification.
/// </summary>
public sealed record ApprovalNotificationMessage(
    Guid VoucherId,
    string VoucherCode,
    string AccountantEmail,
    string ApprovalLink,
    DateTime ExpiresAt);
