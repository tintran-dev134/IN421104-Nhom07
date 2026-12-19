using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using StockHub.Application.Auth.Interfaces;

namespace StockHub.Infrastructure.Security;

/// <summary>
/// Băm và xác thực mật khẩu bằng Argon2id + salt (Memory: 64 MB, Iterations: 4, Parallelism: 2).
/// </summary>
public sealed class Argon2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int MemorySizeKb = 65536; // 64 MB
    private const int Iterations = 4;
    private const int DegreeOfParallelism = 2;

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = ComputeArgon2idHash(password, salt, MemorySizeKb, Iterations, DegreeOfParallelism);

        return $"$argon2id$v=19$m={MemorySizeKb},t={Iterations},p={DegreeOfParallelism}$" +
               $"{Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        // Format: $argon2id$v=19$m=65536,t=4,p=2$<saltBase64>$<hashBase64>
        var parts = storedHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || !string.Equals(parts[0], "argon2id", StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryParseParameters(parts[2], out var memoryKb, out var iterations, out var parallelism))
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[3]);
            var expectedHash = Convert.FromBase64String(parts[4]);
            var actualHash = ComputeArgon2idHash(password, salt, memoryKb, iterations, parallelism, expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] ComputeArgon2idHash(
        string password,
        byte[] salt,
        int memoryKb,
        int iterations,
        int parallelism,
        int outputLength = HashSize)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            MemorySize = memoryKb,
            Iterations = iterations,
            DegreeOfParallelism = parallelism
        };

        return argon2.GetBytes(outputLength);
    }

    private static bool TryParseParameters(
        string segment,
        out int memoryKb,
        out int iterations,
        out int parallelism)
    {
        memoryKb = 0;
        iterations = 0;
        parallelism = 0;

        foreach (var item in segment.Split(','))
        {
            var kv = item.Split('=');
            if (kv.Length != 2 || !int.TryParse(kv[1], out var val) || val <= 0)
            {
                return false;
            }

            switch (kv[0])
            {
                case "m": memoryKb = val; break;
                case "t": iterations = val; break;
                case "p": parallelism = val; break;
                default: return false;
            }
        }

        return memoryKb > 0 && iterations > 0 && parallelism > 0;
    }
}
