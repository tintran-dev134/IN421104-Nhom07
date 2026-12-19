using StockHub.Application.Common.Pagination;
using StockHub.Application.Warehouses.DTOs;

namespace StockHub.Application.Warehouses.Interfaces;

public interface IWarehouseService
{
    Task<PagedResult<WarehouseResponse>> GetWarehousesAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default);

    Task<WarehouseResponse> GetByIdAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default);

    Task<WarehouseResponse> CreateAsync(
        CreateWarehouseRequest request,
        CancellationToken cancellationToken = default);

    Task<WarehouseResponse> UpdateAsync(
        Guid warehouseId,
        UpdateWarehouseRequest request,
        CancellationToken cancellationToken = default);

    Task<WarehouseResponse> UpdateStatusAsync(
        Guid warehouseId,
        UpdateWarehouseStatusRequest request,
        CancellationToken cancellationToken = default);
}
