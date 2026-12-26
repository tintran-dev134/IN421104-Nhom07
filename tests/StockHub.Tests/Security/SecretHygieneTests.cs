using System.Text.Json;

namespace StockHub.Tests.Security;

public class SecretHygieneTests
{
    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    public void AppSettings_ShouldNotContainHardcodedSecretsOrDbPasswords(string fileName)
    {
        // Arrange
        var repoRoot = FindRepoRoot();
        var filePath = Path.Combine(repoRoot, "src", "StockHub.API", fileName);
        Assert.True(File.Exists(filePath), $"Missing expected config file: {filePath}");

        var content = File.ReadAllText(filePath);
        using var doc = JsonDocument.Parse(content);

        // Act & Assert
        Assert.False(content.Contains("Password=", StringComparison.OrdinalIgnoreCase),
            $"{fileName} must not contain a hardcoded database password.");

        if (doc.RootElement.TryGetProperty("Jwt", out var jwtSection))
        {
            Assert.False(
                jwtSection.TryGetProperty("SecretKey", out var secretKey) &&
                !string.IsNullOrWhiteSpace(secretKey.GetString()),
                $"{fileName} must not contain Jwt:SecretKey.");
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "StockHub.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate StockHub.slnx from test base directory.");
    }
}
