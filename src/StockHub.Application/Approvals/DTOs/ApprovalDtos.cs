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

/// <summary>
/// Dòng mặt hàng trong bản xem trước phiếu cần duyệt kèm tồn kho hiện tại.
/// </summary>
public sealed record ApprovalPreviewItem(
    Guid ProductId,
    string ProductSku,
    string ProductName,
    string Unit,
    int Quantity,
    int AvailableStock);

/// <summary>
/// Thông tin chi tiết phiếu khi Kế toán mở liên kết duyệt một lần (chỉ đọc, không tiêu thụ token).
/// </summary>
public sealed record ApprovalPreviewResponse(
    Guid VoucherId,
    string VoucherCode,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    VoucherType Type,
    VoucherStatus Status,
    string? Note,
    string? RejectionReason,
    string CreatorFullName,
    string CreatorUsername,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    bool IsUsed,
    bool IsExpired,
    IReadOnlyList<ApprovalPreviewItem> Items);
