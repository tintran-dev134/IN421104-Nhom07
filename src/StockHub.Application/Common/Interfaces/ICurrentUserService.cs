using StockHub.Domain.Enums;

namespace StockHub.Application.Common.Interfaces;

/// <summary>
/// Truy xuất thông tin định danh và vai trò người dùng hiện tại từ JWT Claims (chống IDOR).
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }

    UserRole? Role { get; }

    bool IsAuthenticated { get; }

    Guid GetRequiredUserId();

    UserRole GetRequiredRole();
}
