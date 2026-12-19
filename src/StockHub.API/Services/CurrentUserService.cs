using System.Security.Claims;
using StockHub.Application.Common.Interfaces;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.API.Services;

/// <summary>
/// Đọc UserId (sub) và Role trực tiếp từ JWT Claims trong HttpContext, tuyệt đối không nhận từ body/query.
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var rawId = user?.FindFirst("sub")?.Value
                        ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return Guid.TryParse(rawId, out var id) ? id : null;
        }
    }

    public UserRole? Role
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var rawRole = user?.FindFirst("role")?.Value
                          ?? user?.FindFirst(ClaimTypes.Role)?.Value;

            return Enum.TryParse<UserRole>(rawRole, ignoreCase: true, out var role) ? role : null;
        }
    }

    public Guid GetRequiredUserId() =>
        UserId ?? throw new UnauthorizedException("Missing or invalid user identifier claim.");

    public UserRole GetRequiredRole() =>
        Role ?? throw new UnauthorizedException("Missing or invalid user role claim.");
}
