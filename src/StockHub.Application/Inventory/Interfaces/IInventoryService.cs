using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;

namespace StockHub.Application.Inventory.Interfaces;

public interface IInventoryService
{
    Task<PagedResult<WarehouseStockResponse>> GetStocksAsync(
        InventoryStockQuery query,
        CancellationToken cancellationToken = default);
}
