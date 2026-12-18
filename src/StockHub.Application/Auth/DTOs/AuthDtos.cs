using System.ComponentModel.DataAnnotations;
using StockHub.Domain.Enums;

namespace StockHub.Application.Auth.DTOs;

public sealed record RegisterRequest(
    [Required, MinLength(3), MaxLength(50)] string Username,
    [Required, EmailAddress, MaxLength(150)] string Email,
    [Required, MinLength(2), MaxLength(150)] string FullName,
    [Required, MinLength(8), MaxLength(100)] string Password);

public sealed record LoginRequest(
    [Required] string UsernameOrEmail,
    [Required] string Password);

public sealed record RefreshTokenRequest(
    [Required] string RefreshToken);

public sealed record LogoutRequest(
    [Required] string RefreshToken);

public sealed record AuthUserDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    UserRole Role);

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    AuthUserDto User);
