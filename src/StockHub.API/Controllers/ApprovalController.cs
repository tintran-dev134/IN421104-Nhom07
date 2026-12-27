using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockHub.Application.Approvals.DTOs;
using StockHub.Application.Approvals.Interfaces;

namespace StockHub.API.Controllers;

[ApiController]
[Route("api/approvals")]
[Authorize]
public sealed class ApprovalController : ControllerBase
{
    private readonly IApprovalService _approvalService;

    public ApprovalController(IApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    /// <summary>
    /// Gửi duyệt phiếu kho: chuyển trạng thái PendingApproval, sinh token ngẫu nhiên 32 bytes,
    /// lưu SHA-256 hash + ExpiresAt (24h) và gửi liên kết duyệt một lần qua Notification Factory.
    /// </summary>
    [HttpPost("vouchers/{voucherId:guid}/submit")]
    [Authorize(Policy = "RequireStaff")]
    [ProducesResponseType(typeof(SubmitApprovalResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubmitApprovalResponse>> Submit(
        Guid voucherId,
        [FromBody] SubmitApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _approvalService.SubmitForApprovalAsync(voucherId, request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Xem chi tiết phiếu kho theo token một lần (chỉ đọc, không tiêu thụ token).
    /// </summary>
    [HttpGet("preview")]
    [Authorize(Policy = "RequireAccountant")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(ApprovalPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApprovalPreviewResponse>> Preview(
        [FromQuery] string token,
        CancellationToken cancellationToken)
    {
        var result = await _approvalService.PreviewByTokenAsync(token, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Kế toán duyệt phiếu qua liên kết một lần: cập nhật tồn kho bằng Strategy Pattern + xmin,
    /// đảm bảo tồn kho >= 0 và vô hiệu hóa token sau 1 lần sử dụng.
    /// </summary>
    [HttpPost("approve")]
    [Authorize(Policy = "RequireAccountant")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(ApprovalExecutionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApprovalExecutionResponse>> Approve(
        [FromBody] ApproveVoucherRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _approvalService.ApproveAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Kế toán từ chối phiếu qua liên kết một lần kèm lý do; không thay đổi tồn kho.
    /// </summary>
    [HttpPost("reject")]
    [Authorize(Policy = "RequireAccountant")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(ApprovalExecutionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApprovalExecutionResponse>> Reject(
        [FromBody] RejectVoucherRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _approvalService.RejectAsync(request, cancellationToken);
        return Ok(result);
    }
}
