using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockHub.Application.Auth.Interfaces;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Inventory.Interfaces;
using StockHub.Infrastructure.Persistence;
using StockHub.Infrastructure.Persistence.Reports;
using StockHub.Infrastructure.Persistence.Repositories;
using StockHub.Infrastructure.Security;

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

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IInventoryReportService, DapperInventoryReportService>();

        services.Configure<JwtOptions>(options =>
        {
            var section = configuration.GetSection(JwtOptions.SectionName);
            options.Issuer = section[nameof(JwtOptions.Issuer)] ?? options.Issuer;
            options.Audience = section[nameof(JwtOptions.Audience)] ?? options.Audience;
            options.SecretKey = section[nameof(JwtOptions.SecretKey)] ?? string.Empty;
            if (int.TryParse(section[nameof(JwtOptions.AccessTokenMinutes)], out var accessMinutes))
            {
                options.AccessTokenMinutes = accessMinutes;
            }
            if (int.TryParse(section[nameof(JwtOptions.RefreshTokenDays)], out var refreshDays))
            {
                options.RefreshTokenDays = refreshDays;
            }
        });
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        return services;
    }
}
