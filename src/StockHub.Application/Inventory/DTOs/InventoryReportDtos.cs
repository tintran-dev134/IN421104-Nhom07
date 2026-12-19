using StockHub.Application.Common.Pagination;
using StockHub.Domain.Enums;

namespace StockHub.Application.Inventory.DTOs;

public sealed class InventorySummaryReportQuery : PaginationQuery
{
    public Guid? WarehouseId { get; set; }
}

public sealed record InventorySummaryReportItem(
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    int ProductCount,
    long TotalQuantity,
    decimal TotalStockValue);

public sealed class VoucherHistoryReportQuery : PaginationQuery
{
    public Guid? WarehouseId { get; set; }
    public VoucherType? Type { get; set; }
    public VoucherStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public sealed record VoucherHistoryReportItem(
    Guid VoucherId,
    string VoucherCode,
    string WarehouseCode,
    string WarehouseName,
    string Type,
    string Status,
    int TotalItems,
    long TotalQuantity,
    DateTime CreatedAt,
    DateTime? ApprovedAt);
