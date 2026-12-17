using StockHub.Domain.Enums;

namespace StockHub.Domain.Entities;

/// <summary>
/// Thực thể tài khoản người dùng hệ thống (Staff, Manager, Accountant).
/// </summary>
public sealed class User
{
    private readonly List<RefreshToken> _refreshTokens = new();
    private readonly List<UserWarehouse> _userWarehouses = new();

    public Guid Id { get; private set; }
    public string Username { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();
    public IReadOnlyCollection<UserWarehouse> UserWarehouses => _userWarehouses.AsReadOnly();

    private User() { }

    /// <summary>
    /// Khởi tạo người dùng mới với thông tin hợp lệ và trạng thái kích hoạt mặc định.
    /// </summary>
    public static User Create(
        string username,
        string email,
        string fullName,
        string passwordHash,
        UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), "Invalid user role.");
        }

        return new User
        {
            Id = Guid.NewGuid(),
            Username = username.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            FullName = fullName.Trim(),
            PasswordHash = passwordHash,
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void ChangeRole(UserRole newRole)
    {
        if (!Enum.IsDefined(newRole))
        {
            throw new ArgumentOutOfRangeException(nameof(newRole), "Invalid user role.");
        }

        Role = newRole;
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdatePasswordHash(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);
        PasswordHash = newPasswordHash;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        UpdatedAt = DateTime.UtcNow;
    }
}

/// <summary>
/// Thực thể Refresh Token lưu SHA-256 hash phục vụ xoay vòng và thu hồi phiên đăng nhập.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public bool IsRevoked { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    public User User { get; private set; } = null!;

    private RefreshToken() { }

    /// <summary>
    /// Tạo mới bản ghi RefreshToken với hash SHA-256 và thời điểm hết hạn ở tương lai.
    /// </summary>
    public static RefreshToken Create(Guid userId, string tokenHash, DateTime expiresAt)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        var now = DateTime.UtcNow;
        if (expiresAt <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), "ExpiresAt must be in the future.");
        }

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = tokenHash.Trim(),
            ExpiresAt = expiresAt,
            IsRevoked = false,
            CreatedAt = now
        };
    }

    public bool IsActive(DateTime utcNow) => !IsRevoked && ExpiresAt > utcNow;

    public void Revoke(DateTime utcNow, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        IsRevoked = true;
        RevokedAt = utcNow;
        ReplacedByTokenHash = string.IsNullOrWhiteSpace(replacedByTokenHash)
            ? null
            : replacedByTokenHash.Trim();
    }
}

/// <summary>
/// Bảng phân quyền kho cho người dùng (chống IDOR).
/// </summary>
public sealed class UserWarehouse
{
    public Guid UserId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public DateTime AssignedAt { get; private set; }

    public User User { get; private set; } = null!;
    public Warehouse Warehouse { get; private set; } = null!;

    private UserWarehouse() { }

    /// <summary>
    /// Gán quyền thao tác một kho cho người dùng.
    /// </summary>
    public static UserWarehouse Create(Guid userId, Guid warehouseId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        }

        if (warehouseId == Guid.Empty)
        {
            throw new ArgumentException("WarehouseId cannot be empty.", nameof(warehouseId));
        }

        return new UserWarehouse
        {
            UserId = userId,
            WarehouseId = warehouseId,
            AssignedAt = DateTime.UtcNow
        };
    }
}
