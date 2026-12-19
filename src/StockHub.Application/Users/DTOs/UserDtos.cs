using System.ComponentModel.DataAnnotations;
using StockHub.Domain.Enums;

namespace StockHub.Application.Users.DTOs;

public sealed record CreateUserRequest(
    [Required, MinLength(3), MaxLength(50)] string Username,
    [Required, EmailAddress, MaxLength(150)] string Email,
    [Required, MinLength(2), MaxLength(150)] string FullName,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required] UserRole Role);

public sealed record UpdateUserRoleRequest(
    [Required] UserRole Role);

public sealed record UpdateUserStatusRequest(
    bool IsActive);

public sealed record AssignWarehousesRequest(
    [Required] IReadOnlyCollection<Guid> WarehouseIds);

public sealed record UserResponse(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAt,
    IReadOnlyList<Guid> WarehouseIds);
