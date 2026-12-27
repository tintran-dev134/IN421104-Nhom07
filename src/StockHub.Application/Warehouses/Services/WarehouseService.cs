using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Warehouses.DTOs;
using StockHub.Application.Warehouses.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Warehouses.Services;

/// <summary>
/// Use Case quản lý danh mục kho hàng với phân trang chuẩn và sort whitelist.
/// </summary>
public sealed class WarehouseService : IWarehouseService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<WarehouseService> _logger;
    private readonly ICurrentUserService? _currentUserService;

    public WarehouseService(
        IUnitOfWork unitOfWork,
        ILogger<WarehouseService> logger,
        ICurrentUserService? currentUserService = null)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
        _currentUserService = currentUserService;
    }

    public async Task<PagedResult<WarehouseResponse>> GetWarehousesAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        IReadOnlyList<Guid>? allowedWarehouseIds = null;
        if (_currentUserService is { IsAuthenticated: true, Role: UserRole.Staff } currentUser)
        {
            var userId = currentUser.GetRequiredUserId();
            var assignments = await _unitOfWork.Repository<UserWarehouse>().ListAsync(
                uw => uw.UserId == userId,
                asNoTracking: true,
                cancellationToken: cancellationToken);

            allowedWarehouseIds = assignments.Select(a => a.WarehouseId).ToList();
            if (allowedWarehouseIds.Count == 0)
            {
                return PagedResult<WarehouseResponse>.Empty(query.PageNumber, query.PageSize);
            }
        }

        var keyword = query.Keyword?.Trim().ToLowerInvariant();
        Expression<Func<Warehouse, bool>>? predicate = w =>
            (allowedWarehouseIds == null || allowedWarehouseIds.Contains(w.Id))
            && (string.IsNullOrWhiteSpace(keyword)
                || w.Code.ToLower().Contains(keyword)
                || w.Name.ToLower().Contains(keyword)
                || w.Address.ToLower().Contains(keyword));

        var orderBy = BuildOrderBy(query.SortBy, query.SortDescending);

        var paged = await _unitOfWork.Repository<Warehouse>().GetPagedAsync(
            query,
            predicate,
            orderBy,
            cancellationToken);

        var items = paged.Items.Select(MapToResponse).ToList();
        return new PagedResult<WarehouseResponse>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<WarehouseResponse> GetByIdAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var warehouse = await _unitOfWork.Repository<Warehouse>().GetByIdAsync(warehouseId, cancellationToken)
            ?? throw new NotFoundException($"Warehouse '{warehouseId}' was not found.");

        return MapToResponse(warehouse);
    }

    public async Task<WarehouseResponse> CreateAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Code)
            || string.IsNullOrWhiteSpace(request.Name)
            || string.IsNullOrWhiteSpace(request.Address))
        {
            throw new BadRequestException("Code, Name, and Address are required.");
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var exists = await _unitOfWork.Repository<Warehouse>().AnyAsync(
            w => w.Code == normalizedCode,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException($"Warehouse code '{normalizedCode}' already exists.");
        }

        var warehouse = Warehouse.Create(normalizedCode, request.Name, request.Address);

        await _unitOfWork.Repository<Warehouse>().AddAsync(warehouse, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Warehouse {WarehouseId} ({Code}) created", warehouse.Id, warehouse.Code);

        return MapToResponse(warehouse);
    }

    public async Task<WarehouseResponse> UpdateAsync(
        Guid warehouseId,
        UpdateWarehouseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Address))
        {
            throw new BadRequestException("Name and Address are required.");
        }

        var warehouse = await _unitOfWork.Repository<Warehouse>().GetByIdAsync(warehouseId, cancellationToken)
            ?? throw new NotFoundException($"Warehouse '{warehouseId}' was not found.");

        warehouse.Update(request.Name, request.Address);
        _unitOfWork.Repository<Warehouse>().Update(warehouse);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Warehouse {WarehouseId} updated", warehouse.Id);

        return MapToResponse(warehouse);
    }

    public async Task<WarehouseResponse> UpdateStatusAsync(
        Guid warehouseId,
        UpdateWarehouseStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var warehouse = await _unitOfWork.Repository<Warehouse>().GetByIdAsync(warehouseId, cancellationToken)
            ?? throw new NotFoundException($"Warehouse '{warehouseId}' was not found.");

        warehouse.SetActive(request.IsActive);
        _unitOfWork.Repository<Warehouse>().Update(warehouse);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Warehouse {WarehouseId} status updated to {IsActive}", warehouse.Id, request.IsActive);

        return MapToResponse(warehouse);
    }

    internal static Func<IQueryable<Warehouse>, IOrderedQueryable<Warehouse>> BuildOrderBy(
        string? sortBy,
        bool sortDescending)
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "code" => q => sortDescending
                ? q.OrderByDescending(x => x.Code).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Code).ThenBy(x => x.Id),
            "name" => q => sortDescending
                ? q.OrderByDescending(x => x.Name).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Name).ThenBy(x => x.Id),
            "address" => q => sortDescending
                ? q.OrderByDescending(x => x.Address).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Address).ThenBy(x => x.Id),
            _ => q => sortDescending
                ? q.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : q.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
        };
    }

    private static WarehouseResponse MapToResponse(Warehouse w)
        => new(w.Id, w.Code, w.Name, w.Address, w.IsActive, w.CreatedAt, w.UpdatedAt);
}
