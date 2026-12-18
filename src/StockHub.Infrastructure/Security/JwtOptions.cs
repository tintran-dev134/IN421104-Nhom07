namespace StockHub.Infrastructure.Security;

/// <summary>
/// Cấu hình phát hành và xác thực JWT Access/Refresh Token.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "StockHub.API";

    public string Audience { get; set; } = "StockHub.Client";

    public string SecretKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;
}
