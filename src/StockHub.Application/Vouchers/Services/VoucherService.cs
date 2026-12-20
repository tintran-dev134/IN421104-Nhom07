using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Vouchers.DTOs;
using StockHub.Application.Vouchers.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Vouchers.Services;

/// <summary>
/// Use Case quản lý phiếu nhập/xuất kho (Draft CRUD, phân trang, lọc theo kho và chống IDOR theo UserWarehouses).
/// </summary>
public sealed class VoucherService : IVoucherService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IWarehouseAccessService _warehouseAccessService;
    private readonly ILogger<VoucherService> _logger;

    public VoucherService(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IWarehouseAccessService warehouseAccessService,
        ILogger<VoucherService> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _warehouseAccessService = warehouseAccessService;
        _logger = logger;
    }

    public async Task<PagedResult<VoucherResponse>> GetVouchersAsync(
        VoucherQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.FromDate.HasValue && query.ToDate.HasValue && query.FromDate.Value > query.ToDate.Value)
        {
            throw new BadRequestException("FromDate cannot be greater than ToDate.");
        }

        var role = _currentUserService.GetRequiredRole();
        var userId = _currentUserService.GetRequiredUserId();

        IReadOnlyList<Guid>? allowedWarehouseIds = null;
        if (query.WarehouseId.HasValue)
        {
            await _warehouseAccessService.EnsureCanAccessWarehouseAsync(
                query.WarehouseId.Value,
                cancellationToken);
        }
        else if (role == UserRole.Staff)
        {
            var assignments = await _unitOfWork.Repository<UserWarehouse>().ListAsync(
                uw => uw.UserId == userId,
                asNoTracking: true,
                cancellationToken: cancellationToken);

            allowedWarehouseIds = assignments.Select(a => a.WarehouseId).ToList();
            if (allowedWarehouseIds.Count == 0)
            {
                return PagedResult<VoucherResponse>.Empty(query.PageNumber, query.PageSize);
            }
        }

        var keyword = query.Keyword?.Trim().ToLowerInvariant();
        var warehouseId = query.WarehouseId;
        var type = query.Type;
        var status = query.Status;
        var fromDate = query.FromDate;
        var toDate = query.ToDate;

        Expression<Func<StockVoucher, bool>> predicate = v =>
            (!warehouseId.HasValue || v.WarehouseId == warehouseId.Value)
            && (!type.HasValue || v.Type == type.Value)
            && (!status.HasValue || v.Status == status.Value)
            && (!fromDate.HasValue || v.CreatedAt >= fromDate.Value)
            && (!toDate.HasValue || v.CreatedAt <= toDate.Value)
            && (allowedWarehouseIds == null || allowedWarehouseIds.Contains(v.WarehouseId))
            && (string.IsNullOrWhiteSpace(keyword)
                || v.VoucherCode.ToLower().Contains(keyword)
                || (v.Note != null && v.Note.ToLower().Contains(keyword)));

        var orderBy = BuildOrderBy(query.SortBy, query.SortDescending);

        var paged = await _unitOfWork.Repository<StockVoucher>().GetPagedAsync(
            query,
            predicate,
            orderBy,
            cancellationToken);

        if (paged.Items.Count == 0)
        {
            return PagedResult<VoucherResponse>.Empty(paged.PageNumber, paged.PageSize);
        }

        var responses = await MapVouchersAsync(paged.Items, cancellationToken);
        return new PagedResult<VoucherResponse>(responses, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<VoucherResponse> GetByIdAsync(
        Guid voucherId,
        CancellationToken cancellationToken = default)
    {
        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == voucherId,
                asNoTracking: true,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"Voucher '{voucherId}' was not found.");

        await _warehouseAccessService.EnsureCanAccessWarehouseAsync(voucher.WarehouseId, cancellationToken);

        var responses = await MapVouchersAsync([voucher], cancellationToken);
        return responses[0];
    }

    public async Task<VoucherResponse> CreateAsync(
        CreateVoucherRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.WarehouseId == Guid.Empty)
        {
            throw new BadRequestException("WarehouseId cannot be empty.");
        }

        if (!Enum.IsDefined(request.Type))
        {
            throw new BadRequestException("Invalid voucher type.");
        }

        await _warehouseAccessService.EnsureCanAccessWarehouseAsync(request.WarehouseId, cancellationToken);

        var warehouse = await _unitOfWork.Repository<Warehouse>().GetByIdAsync(
                request.WarehouseId,
                cancellationToken)
            ?? throw new NotFoundException($"Warehouse '{request.WarehouseId}' was not found.");

        if (!warehouse.IsActive)
        {
            throw new BadRequestException($"Warehouse '{warehouse.Code}' is inactive.");
        }

        await ValidateVoucherItemsAsync(request.Items, cancellationToken);

        var voucherCode = await ResolveVoucherCodeAsync(request.Type, request.VoucherCode, cancellationToken);
        var userId = _currentUserService.GetRequiredUserId();

        var voucher = StockVoucher.Create(
            voucherCode,
            request.WarehouseId,
            request.Type,
            userId,
            request.Note);

        var voucherItems = request.Items
            .Select(i => StockVoucherItem.Create(voucher.Id, i.ProductId, i.Quantity))
            .ToList();

        await _unitOfWork.Repository<StockVoucher>().AddAsync(voucher, cancellationToken);
        await _unitOfWork.Repository<StockVoucherItem>().AddRangeAsync(voucherItems, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Voucher {VoucherId} ({VoucherCode}) created as Draft in warehouse {WarehouseId} by user {UserId}",
            voucher.Id,
            voucher.VoucherCode,
            voucher.WarehouseId,
            userId);

        var responses = await MapVouchersAsync([voucher], cancellationToken, voucherItems);
        return responses[0];
    }

    public async Task<VoucherResponse> UpdateAsync(
        Guid voucherId,
        UpdateVoucherRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == voucherId,
                asNoTracking: false,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"Voucher '{voucherId}' was not found.");

        await _warehouseAccessService.EnsureCanAccessWarehouseAsync(voucher.WarehouseId, cancellationToken);

        EnsureDraftStatusForMutation(voucher);

        await ValidateVoucherItemsAsync(request.Items, cancellationToken);

        var existingItems = await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
            i => i.StockVoucherId == voucher.Id,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        if (existingItems.Count > 0)
        {
            _unitOfWork.Repository<StockVoucherItem>().RemoveRange(existingItems);
        }

        voucher.UpdateNote(request.Note);

        var newItems = request.Items
            .Select(i => StockVoucherItem.Create(voucher.Id, i.ProductId, i.Quantity))
            .ToList();

        await _unitOfWork.Repository<StockVoucherItem>().AddRangeAsync(newItems, cancellationToken);
        _unitOfWork.Repository<StockVoucher>().Update(voucher);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Voucher {VoucherId} ({VoucherCode}) updated in warehouse {WarehouseId}",
            voucher.Id,
            voucher.VoucherCode,
            voucher.WarehouseId);

        var responses = await MapVouchersAsync([voucher], cancellationToken, newItems);
        return responses[0];
    }

    public async Task DeleteAsync(
        Guid voucherId,
        CancellationToken cancellationToken = default)
    {
        var voucher = await _unitOfWork.Repository<StockVoucher>().FirstOrDefaultAsync(
                v => v.Id == voucherId,
                asNoTracking: false,
                cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"Voucher '{voucherId}' was not found.");

        await _warehouseAccessService.EnsureCanAccessWarehouseAsync(voucher.WarehouseId, cancellationToken);

        EnsureDraftStatusForMutation(voucher);

        var existingItems = await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
            i => i.StockVoucherId == voucher.Id,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        if (existingItems.Count > 0)
        {
            _unitOfWork.Repository<StockVoucherItem>().RemoveRange(existingItems);
        }

        _unitOfWork.Repository<StockVoucher>().Remove(voucher);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Draft voucher {VoucherId} ({VoucherCode}) deleted from warehouse {WarehouseId}",
            voucher.Id,
            voucher.VoucherCode,
            voucher.WarehouseId);
    }

    private static void EnsureDraftStatusForMutation(StockVoucher voucher)
    {
        if (voucher.Status != VoucherStatus.Draft)
        {
            throw new ConflictException(
                $"Cannot modify or delete voucher '{voucher.VoucherCode}' because its status is '{voucher.Status}'. Only Draft vouchers can be modified or deleted.");
        }
    }

    private async Task ValidateVoucherItemsAsync(
        IReadOnlyList<VoucherItemRequest>? items,
        CancellationToken cancellationToken)
    {
        if (items is null || items.Count == 0)
        {
            throw new BadRequestException("Voucher must contain at least one item.");
        }

        var seenProductIds = new HashSet<Guid>();
        foreach (var item in items)
        {
            if (item.ProductId == Guid.Empty)
            {
                throw new BadRequestException("ProductId cannot be empty.");
            }

            if (item.Quantity <= 0)
            {
                throw new BadRequestException($"Quantity for product '{item.ProductId}' must be greater than 0.");
            }

            if (!seenProductIds.Add(item.ProductId))
            {
                throw new BadRequestException($"Duplicate ProductId '{item.ProductId}' in voucher items.");
            }
        }

        var requestedProductIds = seenProductIds.ToList();
        var existingProducts = await _unitOfWork.Repository<Product>().ListAsync(
            p => requestedProductIds.Contains(p.Id),
            asNoTracking: true,
            cancellationToken: cancellationToken);

        var existingProductIds = existingProducts.Select(p => p.Id).ToHashSet();
        var missingProductId = requestedProductIds.FirstOrDefault(id => !existingProductIds.Contains(id));
        if (missingProductId != Guid.Empty)
        {
            throw new NotFoundException($"Product '{missingProductId}' was not found.");
        }
    }

    private async Task<string> ResolveVoucherCodeAsync(
        VoucherType type,
        string? requestedCode,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(requestedCode))
        {
            var normalized = requestedCode.Trim().ToUpperInvariant();
            var exists = await _unitOfWork.Repository<StockVoucher>().AnyAsync(
                v => v.VoucherCode == normalized,
                cancellationToken);

            if (exists)
            {
                throw new ConflictException($"Voucher code '{normalized}' already exists.");
            }

            return normalized;
        }

        var prefix = type == VoucherType.Import ? "PN" : "PX";
        return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private async Task<IReadOnlyList<VoucherResponse>> MapVouchersAsync(
        IReadOnlyList<StockVoucher> vouchers,
        CancellationToken cancellationToken,
        IReadOnlyList<StockVoucherItem>? overrideItems = null)
    {
        var voucherIds = vouchers.Select(v => v.Id).ToList();
        var warehouseIds = vouchers.Select(v => v.WarehouseId).Distinct().ToList();
        var creatorIds = vouchers.Select(v => v.CreatedBy).Distinct().ToList();

        var items = overrideItems
            ?? await _unitOfWork.Repository<StockVoucherItem>().ListAsync(
                i => voucherIds.Contains(i.StockVoucherId),
                asNoTracking: true,
                cancellationToken: cancellationToken);

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();

        var warehouses = (await _unitOfWork.Repository<Warehouse>().ListAsync(
                w => warehouseIds.Contains(w.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken))
            .ToDictionary(w => w.Id);

        var creators = (await _unitOfWork.Repository<User>().ListAsync(
                u => creatorIds.Contains(u.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken))
            .ToDictionary(u => u.Id);

        var products = productIds.Count == 0
            ? new Dictionary<Guid, Product>()
            : (await _unitOfWork.Repository<Product>().ListAsync(
                    p => productIds.Contains(p.Id),
                    asNoTracking: true,
                    cancellationToken: cancellationToken))
                .ToDictionary(p => p.Id);

        var itemsByVoucher = items
            .GroupBy(i => i.StockVoucherId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<VoucherItemResponse>)g.Select(i =>
                {
                    products.TryGetValue(i.ProductId, out var pr);
                    return new VoucherItemResponse(
                        i.Id,
                        i.ProductId,
                        pr?.Sku ?? string.Empty,
                        pr?.Name ?? string.Empty,
                        pr?.Unit ?? string.Empty,
                        i.Quantity);
                }).ToList());

        return vouchers.Select(v =>
        {
            warehouses.TryGetValue(v.WarehouseId, out var wh);
            creators.TryGetValue(v.CreatedBy, out var creator);
            itemsByVoucher.TryGetValue(v.Id, out var voucherItems);

            return new VoucherResponse(
                v.Id,
                v.VoucherCode,
                v.WarehouseId,
                wh?.Code ?? string.Empty,
                wh?.Name ?? string.Empty,
                v.Type,
                v.Status,
                v.Note,
                v.RejectionReason,
                v.CreatedBy,
                creator?.Username ?? string.Empty,
                v.CreatedAt,
                v.UpdatedAt,
                v.ApprovedBy,
                v.ApprovedAt,
                voucherItems ?? []);
        }).ToList();
    }

    internal static Func<IQueryable<StockVoucher>, IOrderedQueryable<StockVoucher>> BuildOrderBy(
        string? sortBy,
        bool sortDescending)
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "vouchercode" => q => sortDescending
                ? q.OrderByDescending(x => x.VoucherCode).ThenBy(x => x.Id)
                : q.OrderBy(x => x.VoucherCode).ThenBy(x => x.Id),
            "status" => q => sortDescending
                ? q.OrderByDescending(x => x.Status).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Status).ThenBy(x => x.Id),
            "type" => q => sortDescending
                ? q.OrderByDescending(x => x.Type).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Type).ThenBy(x => x.Id),
            _ => q => sortDescending
                ? q.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : q.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
        };
    }
}
