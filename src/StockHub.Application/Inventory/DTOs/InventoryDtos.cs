using StockHub.Application.Common.Pagination;

namespace StockHub.Application.Inventory.DTOs;

public sealed class InventoryStockQuery : PaginationQuery
{
    public Guid? WarehouseId { get; set; }
    public Guid? ProductId { get; set; }
}

public sealed record WarehouseStockResponse(
    Guid Id,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    string Unit,
    int Quantity,
    DateTime UpdatedAt);
