using StockHub.Application.Patterns.Notification;
using StockHub.Domain.Enums;

namespace StockHub.Application.Approvals.DTOs;

/// <summary>
/// Yêu cầu gửi duyệt phiếu kho và phát hành liên kết duyệt một lần cho Kế toán.
/// </summary>
public sealed record SubmitApprovalRequest(
    string AccountantEmail,
    NotificationChannelType Channel = NotificationChannelType.Email,
    string? ApprovalBaseUrl = null);

/// <summary>
/// Kết quả gửi duyệt phiếu kho kèm thông tin liên kết duyệt một lần.
/// </summary>
public sealed record SubmitApprovalResponse(
    Guid VoucherId,
    string VoucherCode,
    VoucherStatus Status,
    string AccountantEmail,
    NotificationChannelType Channel,
    DateTime ExpiresAt,
    string ApprovalLink);
