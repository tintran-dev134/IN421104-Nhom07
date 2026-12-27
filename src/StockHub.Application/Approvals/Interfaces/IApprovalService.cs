using StockHub.Application.Approvals.DTOs;

namespace StockHub.Application.Approvals.Interfaces;

/// <summary>
/// Use Case điều phối gửi duyệt phiếu kho và tạo one-time approval token.
/// </summary>
public interface IApprovalService
{
    Task<SubmitApprovalResponse> SubmitForApprovalAsync(
        Guid voucherId,
        SubmitApprovalRequest request,
        CancellationToken cancellationToken = default);

    Task<ApprovalPreviewResponse> PreviewByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default);

    Task<ApprovalExecutionResponse> ApproveAsync(
        ApproveVoucherRequest request,
        CancellationToken cancellationToken = default);

    Task<ApprovalExecutionResponse> RejectAsync(
        RejectVoucherRequest request,
        CancellationToken cancellationToken = default);
}
