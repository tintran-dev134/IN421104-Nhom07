using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockHub.Infrastructure.Persistence;

namespace StockHub.Infrastructure;

/// <summary>
/// Đăng ký các dịch vụ tầng Infrastructure vào DI container.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

        services.AddDbContext<StockHubDbContext>(options =>
            options.UseNpgsql(connectionString));

        return services;
    }
}
