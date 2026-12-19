using System.Linq.Expressions;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;
using StockHub.Application.Inventory.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;

namespace StockHub.Application.Inventory.Services;

/// <summary>
/// Use Case tra cứu tồn kho theo kho/sản phẩm có phân trang, sort whitelist và kiểm soát IDOR.
/// </summary>
public sealed class InventoryService : IInventoryService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IWarehouseAccessService _warehouseAccessService;

    public InventoryService(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IWarehouseAccessService warehouseAccessService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _warehouseAccessService = warehouseAccessService;
    }

    public async Task<PagedResult<WarehouseStockResponse>> GetStocksAsync(
        InventoryStockQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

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
                return PagedResult<WarehouseStockResponse>.Empty(query.PageNumber, query.PageSize);
            }
        }

        var keyword = query.Keyword?.Trim().ToLowerInvariant();
        var warehouseId = query.WarehouseId;
        var productId = query.ProductId;

        Expression<Func<WarehouseStock, bool>> predicate = ws =>
            (!warehouseId.HasValue || ws.WarehouseId == warehouseId.Value)
            && (!productId.HasValue || ws.ProductId == productId.Value)
            && (allowedWarehouseIds == null || allowedWarehouseIds.Contains(ws.WarehouseId))
            && (string.IsNullOrWhiteSpace(keyword)
                || ws.Warehouse.Code.ToLower().Contains(keyword)
                || ws.Warehouse.Name.ToLower().Contains(keyword)
                || ws.Product.Sku.ToLower().Contains(keyword)
                || ws.Product.Name.ToLower().Contains(keyword));

        var orderBy = BuildOrderBy(query.SortBy, query.SortDescending);

        var paged = await _unitOfWork.Repository<WarehouseStock>().GetPagedAsync(
            query,
            predicate,
            orderBy,
            cancellationToken);

        if (paged.Items.Count == 0)
        {
            return PagedResult<WarehouseStockResponse>.Empty(paged.PageNumber, paged.PageSize);
        }

        var warehouseIds = paged.Items.Select(x => x.WarehouseId).Distinct().ToList();
        var productIds = paged.Items.Select(x => x.ProductId).Distinct().ToList();

        var warehouses = (await _unitOfWork.Repository<Warehouse>().ListAsync(
                w => warehouseIds.Contains(w.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken))
            .ToDictionary(w => w.Id);

        var products = (await _unitOfWork.Repository<Product>().ListAsync(
                p => productIds.Contains(p.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken))
            .ToDictionary(p => p.Id);

        var items = paged.Items.Select(ws =>
        {
            warehouses.TryGetValue(ws.WarehouseId, out var wh);
            products.TryGetValue(ws.ProductId, out var pr);
            return new WarehouseStockResponse(
                ws.Id,
                ws.WarehouseId,
                wh?.Code ?? string.Empty,
                wh?.Name ?? string.Empty,
                ws.ProductId,
                pr?.Sku ?? string.Empty,
                pr?.Name ?? string.Empty,
                pr?.Unit ?? string.Empty,
                ws.Quantity,
                ws.UpdatedAt);
        }).ToList();

        return new PagedResult<WarehouseStockResponse>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    internal static Func<IQueryable<WarehouseStock>, IOrderedQueryable<WarehouseStock>> BuildOrderBy(
        string? sortBy,
        bool sortDescending)
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "quantity" => q => sortDescending
                ? q.OrderByDescending(x => x.Quantity).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Quantity).ThenBy(x => x.Id),
            "warehousecode" => q => sortDescending
                ? q.OrderByDescending(x => x.Warehouse.Code).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Warehouse.Code).ThenBy(x => x.Id),
            "productsku" => q => sortDescending
                ? q.OrderByDescending(x => x.Product.Sku).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Product.Sku).ThenBy(x => x.Id),
            "productname" => q => sortDescending
                ? q.OrderByDescending(x => x.Product.Name).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Product.Name).ThenBy(x => x.Id),
            _ => q => sortDescending
                ? q.OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id)
                : q.OrderBy(x => x.UpdatedAt).ThenBy(x => x.Id)
        };
    }
}
