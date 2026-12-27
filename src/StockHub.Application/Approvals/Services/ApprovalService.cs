using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using StockHub.Application.Approvals.DTOs;
using StockHub.Application.Approvals.Interfaces;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Patterns.Notification;
using StockHub.Application.Patterns.StockAdjustment;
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
    private readonly IStockAdjustmentStrategyResolver _stockAdjustmentStrategyResolver;
    private readonly ILogger<ApprovalService> _logger;

    public ApprovalService(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IWarehouseAccessService warehouseAccessService,
        INotificationChannelFactory notificationChannelFactory,
        IStockAdjustmentStrategyResolver stockAdjustmentStrategyResolver,
        ILogger<ApprovalService> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _warehouseAccessService = warehouseAccessService;
        _notificationChannelFactory = notificationChannelFactory;
        _stockAdjustmentStrategyResolver = stockAdjustmentStrategyResolver;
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

    public async Task<ApprovalPreviewResponse> PreviewByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new BadRequestException("Vui lòng cung cấp mã liên kết duyệt.");
        }

        var tokenHash = HashToken(rawToken);
        var utcNow = DateTime.UtcNow;

        var approvalToken = await _unitOfWork.Repository<ApprovalToken>().FirstOrDefaultAsync(
                t => t.TokenHash == tokenHash,
                asNoTracking: true,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException("Liên kết duyệt không tồn tại hoặc không hợp lệ.");

        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == approvalToken.StockVoucherId,
                asNoTracking: true,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy phiếu kho tương ứng.");

        var warehouse = await _unitOfWork.Repository<Warehouse>().GetByIdAsync(
            voucher.WarehouseId,
            cancellationToken);

        var creator = await _unitOfWork.Repository<User>().GetByIdAsync(
            voucher.CreatedBy,
            cancellationToken);

        var items = await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
            i => i.StockVoucherId == voucher.Id,
            asNoTracking: true,
            cancellationToken: cancellationToken);

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = productIds.Count == 0
            ? new Dictionary<Guid, Product>()
            : (await _unitOfWork.Repository<Product>().ListAsync(
                p => productIds.Contains(p.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken))
                .ToDictionary(p => p.Id);

        var stocks = productIds.Count == 0
            ? new Dictionary<Guid, int>()
            : (await _unitOfWork.Repository<WarehouseStock>().ListAsync(
                s => s.WarehouseId == voucher.WarehouseId && productIds.Contains(s.ProductId),
                asNoTracking: true,
                cancellationToken: cancellationToken))
                .ToDictionary(s => s.ProductId, s => s.Quantity);

        var previewItems = items
            .Select(i =>
            {
                products.TryGetValue(i.ProductId, out var product);
                stocks.TryGetValue(i.ProductId, out var available);
                return new ApprovalPreviewItem(
                    i.ProductId,
                    product?.Sku ?? string.Empty,
                    product?.Name ?? string.Empty,
                    product?.Unit ?? string.Empty,
                    i.Quantity,
                    available);
            })
            .OrderBy(i => i.ProductSku)
            .ToList();

        return new ApprovalPreviewResponse(
            voucher.Id,
            voucher.VoucherCode,
            voucher.WarehouseId,
            warehouse?.Code ?? string.Empty,
            warehouse?.Name ?? string.Empty,
            voucher.Type,
            voucher.Status,
            voucher.Note,
            voucher.RejectionReason,
            creator?.FullName ?? creator?.Username ?? string.Empty,
            creator?.Username ?? string.Empty,
            voucher.CreatedAt,
            approvalToken.ExpiresAt,
            approvalToken.IsUsed,
            approvalToken.ExpiresAt <= utcNow,
            previewItems);
    }

    public async Task<ApprovalExecutionResponse> ApproveAsync(
        ApproveVoucherRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var approverId = _currentUserService.GetRequiredUserId();
        var utcNow = DateTime.UtcNow;

        var (approvalToken, voucher) = await ValidateTokenAndVoucherAsync(
            request.Token,
            utcNow,
            cancellationToken);

        var items = await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
            i => i.StockVoucherId == voucher.Id,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        if (items.Count == 0 && voucher.Items.Count == 0)
        {
            throw new BadRequestException("Cannot approve an empty voucher without any items.");
        }

        var productIds = voucher.Items.Select(i => i.ProductId).Distinct().ToList();
        var existingStocks = (await _unitOfWork.Repository<WarehouseStock>().ListAsync(
            s => s.WarehouseId == voucher.WarehouseId && productIds.Contains(s.ProductId),
            asNoTracking: false,
            cancellationToken: cancellationToken)).ToList();

        var existingStockIds = existingStocks.Select(s => s.Id).ToHashSet();

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var strategy = _stockAdjustmentStrategyResolver.Resolve(voucher.Type);
            strategy.Apply(voucher, existingStocks);

            var newStocks = existingStocks.Where(s => !existingStockIds.Contains(s.Id)).ToList();
            if (newStocks.Count > 0)
            {
                await _unitOfWork.Repository<WarehouseStock>().AddRangeAsync(newStocks, cancellationToken);
            }

            approvalToken.MarkAsUsed(utcNow);
            voucher.Approve(approverId, utcNow);

            _unitOfWork.Repository<ApprovalToken>().Update(approvalToken);
            _unitOfWork.Repository<StockVoucher>().Update(voucher);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        _logger.LogInformation(
            "Approved voucher {VoucherId} ({VoucherCode}) by user {UserId}",
            voucher.Id,
            voucher.VoucherCode,
            approverId);

        return new ApprovalExecutionResponse(
            voucher.Id,
            voucher.VoucherCode,
            voucher.Status,
            approverId,
            utcNow,
            null);
    }

    public async Task<ApprovalExecutionResponse> RejectAsync(
        RejectVoucherRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new BadRequestException("Rejection reason is required.");
        }

        var approverId = _currentUserService.GetRequiredUserId();
        var utcNow = DateTime.UtcNow;

        var (approvalToken, voucher) = await ValidateTokenAndVoucherAsync(
            request.Token,
            utcNow,
            cancellationToken);

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            approvalToken.MarkAsUsed(utcNow);
            voucher.Reject(approverId, request.Reason, utcNow);

            _unitOfWork.Repository<ApprovalToken>().Update(approvalToken);
            _unitOfWork.Repository<StockVoucher>().Update(voucher);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        _logger.LogInformation(
            "Rejected voucher {VoucherId} ({VoucherCode}) by user {UserId}",
            voucher.Id,
            voucher.VoucherCode,
            approverId);

        return new ApprovalExecutionResponse(
            voucher.Id,
            voucher.VoucherCode,
            voucher.Status,
            approverId,
            utcNow,
            voucher.RejectionReason);
    }

    private async Task<(ApprovalToken Token, StockVoucher Voucher)> ValidateTokenAndVoucherAsync(
        string rawToken,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new BadRequestException("Approval token is required.");
        }

        var tokenHash = HashToken(rawToken);
        var approvalToken = await _unitOfWork.Repository<ApprovalToken>().FirstOrDefaultAsync(
                t => t.TokenHash == tokenHash,
                asNoTracking: false,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException("Approval token was not found.");

        if (approvalToken.IsUsed)
        {
            throw new ConflictException("Approval token has already been used.");
        }

        if (approvalToken.ExpiresAt <= utcNow)
        {
            throw new BadRequestException("Approval token has expired.");
        }

        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == approvalToken.StockVoucherId,
                asNoTracking: false,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"Voucher '{approvalToken.StockVoucherId}' was not found.");

        if (voucher.Status != VoucherStatus.PendingApproval)
        {
            throw new ConflictException(
                $"Voucher '{voucher.VoucherCode}' cannot be processed because its status is '{voucher.Status}'.");
        }

        return (approvalToken, voucher);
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
