namespace StockHub.Application.Auth.Interfaces;

/// <summary>
/// Dịch vụ băm và xác thực mật khẩu (Argon2id + salt).
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string storedHash);
}
