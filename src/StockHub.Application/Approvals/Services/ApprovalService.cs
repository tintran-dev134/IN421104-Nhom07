using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using StockHub.Application.Approvals.DTOs;
using StockHub.Application.Approvals.Interfaces;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Patterns.Notification;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Approvals.Services;

/// <summary>
/// Use Case gửi duyệt phiếu kho: kiểm tra IDOR, chuyển trạng thái PendingApproval,
/// sinh token ngẫu nhiên 32 bytes, lưu SHA-256 hash + ExpiresAt (24h) và gọi Factory gửi link.
/// </summary>
public sealed class ApprovalService : IApprovalService
{
    private const string DefaultApprovalBaseUrl = "https://stockhub.local/approvals/review";
    private const int TokenByteLength = 32;
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(24);

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IWarehouseAccessService _warehouseAccessService;
    private readonly INotificationChannelFactory _notificationChannelFactory;
    private readonly ILogger<ApprovalService> _logger;

    public ApprovalService(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IWarehouseAccessService warehouseAccessService,
        INotificationChannelFactory notificationChannelFactory,
        ILogger<ApprovalService> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _warehouseAccessService = warehouseAccessService;
        _notificationChannelFactory = notificationChannelFactory;
        _logger = logger;
    }

    public async Task<SubmitApprovalResponse> SubmitForApprovalAsync(
        Guid voucherId,
        SubmitApprovalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (voucherId == Guid.Empty)
        {
            throw new BadRequestException("VoucherId cannot be empty.");
        }

        ValidateSubmitRequest(request);

        var currentUserId = _currentUserService.GetRequiredUserId();

        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == voucherId,
                asNoTracking: false,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"Voucher '{voucherId}' was not found.");

        await _warehouseAccessService.EnsureCanAccessWarehouseAsync(voucher.WarehouseId, cancellationToken);

        if (voucher.Status != VoucherStatus.Draft)
        {
            throw new ConflictException(
                $"Voucher '{voucher.VoucherCode}' cannot be submitted for approval because its status is '{voucher.Status}'. Only Draft vouchers can be submitted.");
        }

        // Load voucher items with tracking so EF Core relationship fixup populates voucher.Items.
        var items = await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
            i => i.StockVoucherId == voucher.Id,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        if (items.Count == 0 && voucher.Items.Count == 0)
        {
            throw new BadRequestException("Cannot submit an empty voucher without any items.");
        }

        var rawToken = GenerateOneTimeToken();
        var tokenHash = HashToken(rawToken);
        var expiresAt = DateTime.UtcNow.Add(TokenLifetime);

        voucher.SubmitForApproval();

        var approvalToken = ApprovalToken.Create(
            voucher.Id,
            tokenHash,
            request.AccountantEmail,
            expiresAt);

        await _unitOfWork.Repository<ApprovalToken>().AddAsync(approvalToken, cancellationToken);
        _unitOfWork.Repository<StockVoucher>().Update(voucher);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var approvalLink = BuildApprovalLink(request.ApprovalBaseUrl, rawToken);
        var channel = _notificationChannelFactory.CreateChannel(request.Channel);
        var message = new ApprovalNotificationMessage(
            voucher.Id,
            voucher.VoucherCode,
            approvalToken.AccountantEmail,
            approvalLink,
            expiresAt);

        await channel.SendApprovalLinkAsync(message, cancellationToken);

        _logger.LogInformation(
            "Submitted voucher {VoucherId} ({VoucherCode}) for approval by user {UserId} via {Channel}; token expires at {ExpiresAt:O}",
            voucher.Id,
            voucher.VoucherCode,
            currentUserId,
            request.Channel,
            expiresAt);

        return new SubmitApprovalResponse(
            voucher.Id,
            voucher.VoucherCode,
            voucher.Status,
            approvalToken.AccountantEmail,
            request.Channel,
            expiresAt,
            approvalLink);
    }

    private static void ValidateSubmitRequest(SubmitApprovalRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.AccountantEmail)
            || !MailAddress.TryCreate(request.AccountantEmail.Trim(), out _))
        {
            throw new BadRequestException("AccountantEmail must be a valid email address.");
        }

        if (!Enum.IsDefined(request.Channel))
        {
            throw new BadRequestException($"Notification channel '{request.Channel}' is not supported.");
        }
    }

    private static string GenerateOneTimeToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string rawToken)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    private static string BuildApprovalLink(string? approvalBaseUrl, string rawToken)
    {
        var baseUrl = string.IsNullOrWhiteSpace(approvalBaseUrl)
            ? DefaultApprovalBaseUrl
            : approvalBaseUrl.Trim().TrimEnd('/');

        return $"{baseUrl}?token={Uri.EscapeDataString(rawToken)}";
    }
}
