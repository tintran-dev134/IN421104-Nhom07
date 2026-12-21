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

/// <summary>
/// Yêu cầu Kế toán duyệt phiếu qua token một lần.
/// </summary>
public sealed record ApproveVoucherRequest(string Token);

/// <summary>
/// Yêu cầu Kế toán từ chối phiếu qua token một lần kèm lý do.
/// </summary>
public sealed record RejectVoucherRequest(string Token, string Reason);

/// <summary>
/// Kết quả sau khi duyệt hoặc từ chối phiếu thành công.
/// </summary>
public sealed record ApprovalExecutionResponse(
    Guid VoucherId,
    string VoucherCode,
    VoucherStatus Status,
    Guid ProcessedBy,
    DateTime ProcessedAt,
    string? RejectionReason);
