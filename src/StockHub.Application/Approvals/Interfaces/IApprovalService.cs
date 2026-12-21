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
}
