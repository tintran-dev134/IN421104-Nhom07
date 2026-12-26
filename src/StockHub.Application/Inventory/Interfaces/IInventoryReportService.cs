using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;

namespace StockHub.Application.Inventory.Interfaces;

/// <summary>
/// Dịch vụ báo cáo tồn kho và lịch sử nhập/xuất bằng Dapper với truy vấn tham số hóa chống SQL Injection.
/// </summary>
public interface IInventoryReportService
{
    Task<PagedResult<InventorySummaryReportItem>> GetInventorySummaryReportAsync(
        InventorySummaryReportQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<VoucherHistoryReportItem>> GetVoucherHistoryReportAsync(
        VoucherHistoryReportQuery query,
        CancellationToken cancellationToken = default);
}
