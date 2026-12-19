using StockHub.Application.Common.Pagination;
using StockHub.Application.Users.DTOs;

namespace StockHub.Application.Users.Interfaces;

/// <summary>
/// Use Case quản lý tài khoản người dùng và phân quyền kho (UserWarehouses).
/// </summary>
public interface IUserService
{
    Task<PagedResult<UserResponse>> GetUsersAsync(PaginationQuery query, CancellationToken cancellationToken = default);

    Task<UserResponse> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserResponse> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    Task<UserResponse> UpdateRoleAsync(Guid userId, UpdateUserRoleRequest request, CancellationToken cancellationToken = default);

    Task<UserResponse> UpdateStatusAsync(Guid userId, UpdateUserStatusRequest request, CancellationToken cancellationToken = default);

    Task<UserResponse> AssignWarehousesAsync(Guid userId, AssignWarehousesRequest request, CancellationToken cancellationToken = default);
}
