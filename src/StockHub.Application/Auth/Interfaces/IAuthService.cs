using StockHub.Application.Auth.DTOs;

namespace StockHub.Application.Auth.Interfaces;

/// <summary>
/// Use Case xử lý đăng ký, đăng nhập, làm mới và thu hồi phiên đăng nhập.
/// </summary>
public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default);
}
