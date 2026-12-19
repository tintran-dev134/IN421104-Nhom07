using StockHub.Domain.Entities;

namespace StockHub.Application.Auth.Interfaces;

/// <summary>
/// Dịch vụ phát hành JWT Access Token và sinh/băm Refresh Token.
/// </summary>
public interface IJwtTokenService
{
    int AccessTokenMinutes { get; }

    int RefreshTokenDays { get; }

    string GenerateAccessToken(User user);

    string GenerateRefreshToken();

    string HashToken(string rawToken);
}
