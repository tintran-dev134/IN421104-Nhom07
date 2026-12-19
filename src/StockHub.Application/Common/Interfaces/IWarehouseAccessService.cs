namespace StockHub.Application.Common.Interfaces;

/// <summary>
/// Kiểm tra quyền thao tác theo kho của người dùng hiện tại để ngăn chặn lỗ hổng IDOR.
/// </summary>
public interface IWarehouseAccessService
{
    Task EnsureCanAccessWarehouseAsync(Guid warehouseId, CancellationToken cancellationToken = default);
}
