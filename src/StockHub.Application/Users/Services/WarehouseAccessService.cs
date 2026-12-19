using StockHub.Application.Common.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Users.Services;

/// <summary>
/// Kiểm tra quyền truy cập kho dựa trên JWT Claims (sub, role) và bảng UserWarehouses để chống IDOR.
/// </summary>
public sealed class WarehouseAccessService : IWarehouseAccessService
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;

    public WarehouseAccessService(ICurrentUserService currentUserService, IUnitOfWork unitOfWork)
    {
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
    }

    public async Task EnsureCanAccessWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        if (warehouseId == Guid.Empty)
        {
            throw new BadRequestException("WarehouseId cannot be empty.");
        }

        var userId = _currentUserService.GetRequiredUserId();
        var role = _currentUserService.GetRequiredRole();

        // Manager và Accountant có quyền truy cập toàn bộ các kho theo ma trận RBAC 3 role
        if (role == UserRole.Manager || role == UserRole.Accountant)
        {
            return;
        }

        var hasAccess = await _unitOfWork.Repository<UserWarehouse>().AnyAsync(
            uw => uw.UserId == userId && uw.WarehouseId == warehouseId,
            cancellationToken);

        if (!hasAccess)
        {
            throw new ForbiddenException("Bạn không có quyền truy cập dữ liệu của kho này.");
        }
    }
}
