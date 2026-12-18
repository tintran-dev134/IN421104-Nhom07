using Microsoft.Extensions.Logging;
using StockHub.Application.Auth.DTOs;
using StockHub.Application.Auth.Interfaces;
using StockHub.Application.Common.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Auth.Services;

/// <summary>
/// Cài đặt nghiệp vụ xác thực: Argon2id + JWT Access Token + Refresh Token xoay vòng/thu hồi.
/// </summary>
public sealed class AuthService : IAuthService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        ILogger<AuthService> logger)
    {
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedUsername = request.Username.Trim();
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var userRepo = _unitOfWork.Repository<User>();

        var usernameExists = await userRepo.AnyAsync(
            u => u.Username == normalizedUsername,
            cancellationToken);
        if (usernameExists)
        {
            throw new ConflictException($"Username '{normalizedUsername}' is already taken.");
        }

        var emailExists = await userRepo.AnyAsync(
            u => u.Email == normalizedEmail,
            cancellationToken);
        if (emailExists)
        {
            throw new ConflictException($"Email '{normalizedEmail}' is already registered.");
        }

        var passwordHash = _passwordHasher.Hash(request.Password);

        // Đăng ký công khai mặc định gán vai trò thấp nhất (Staff) để chống leo thang đặc quyền
        var user = User.Create(
            normalizedUsername,
            normalizedEmail,
            request.FullName,
            passwordHash,
            UserRole.Staff);

        await userRepo.AddAsync(user, cancellationToken);

        var response = await IssueTokenPairAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Registered new user {UserId} with role {Role}", user.Id, user.Role);
        return response;
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var identifier = request.UsernameOrEmail.Trim();
        var normalizedEmail = identifier.ToLowerInvariant();

        var userRepo = _unitOfWork.Repository<User>();
        var user = await userRepo.FirstOrDefaultAsync(
            u => u.Username == identifier || u.Email == normalizedEmail,
            asNoTracking: true,
            cancellationToken: cancellationToken);

        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for identifier {Identifier}", identifier);
            throw new UnauthorizedException("Invalid username/email or password.");
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Inactive user {UserId} attempted to login", user.Id);
            throw new ForbiddenException("Your account is deactivated.");
        }

        var response = await IssueTokenPairAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} logged in successfully", user.Id);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tokenHash = _jwtTokenService.HashToken(request.RefreshToken);
        var tokenRepo = _unitOfWork.Repository<RefreshToken>();

        var existingToken = await tokenRepo.FirstOrDefaultAsync(
            t => t.TokenHash == tokenHash,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        var now = DateTime.UtcNow;
        if (existingToken is null || !existingToken.IsActive(now))
        {
            _logger.LogWarning("Invalid or revoked refresh token used");
            throw new UnauthorizedException("Invalid or expired refresh token.");
        }

        var user = await _unitOfWork.Repository<User>().GetByIdAsync(existingToken.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedException("User account is unavailable.");
        }

        var newRawRefreshToken = _jwtTokenService.GenerateRefreshToken();
        var newRefreshTokenHash = _jwtTokenService.HashToken(newRawRefreshToken);

        // Xoay vòng Refresh Token: thu hồi token cũ và liên kết tới token mới
        existingToken.Revoke(now, newRefreshTokenHash);
        tokenRepo.Update(existingToken);

        var newRefreshToken = RefreshToken.Create(
            user.Id,
            newRefreshTokenHash,
            now.AddDays(_jwtTokenService.RefreshTokenDays));

        await tokenRepo.AddAsync(newRefreshToken, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = _jwtTokenService.GenerateAccessToken(user);
        _logger.LogInformation("Rotated refresh token for user {UserId}", user.Id);

        return BuildAuthResponse(user, accessToken, newRawRefreshToken, now);
    }

    public async Task LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tokenHash = _jwtTokenService.HashToken(request.RefreshToken);
        var tokenRepo = _unitOfWork.Repository<RefreshToken>();

        var existingToken = await tokenRepo.FirstOrDefaultAsync(
            t => t.TokenHash == tokenHash,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        if (existingToken is null || existingToken.IsRevoked)
        {
            return;
        }

        existingToken.Revoke(DateTime.UtcNow);
        tokenRepo.Update(existingToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Revoked refresh token for user {UserId}", existingToken.UserId);
    }

    private async Task<AuthResponse> IssueTokenPairAsync(User user, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var accessToken = _jwtTokenService.GenerateAccessToken(user);
        var rawRefreshToken = _jwtTokenService.GenerateRefreshToken();
        var refreshTokenHash = _jwtTokenService.HashToken(rawRefreshToken);

        var refreshToken = RefreshToken.Create(
            user.Id,
            refreshTokenHash,
            now.AddDays(_jwtTokenService.RefreshTokenDays));

        await _unitOfWork.Repository<RefreshToken>().AddAsync(refreshToken, cancellationToken);

        return BuildAuthResponse(user, accessToken, rawRefreshToken, now);
    }

    private AuthResponse BuildAuthResponse(
        User user,
        string accessToken,
        string rawRefreshToken,
        DateTime utcNow)
    {
        return new AuthResponse(
            accessToken,
            rawRefreshToken,
            utcNow.AddMinutes(_jwtTokenService.AccessTokenMinutes),
            new AuthUserDto(user.Id, user.Username, user.Email, user.FullName, user.Role));
    }
}
