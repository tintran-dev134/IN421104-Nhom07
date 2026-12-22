using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
}
