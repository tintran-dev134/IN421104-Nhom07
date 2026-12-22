using Microsoft.Extensions.DependencyInjection;
using StockHub.Application.Approvals.Interfaces;
using StockHub.Application.Approvals.Services;
using StockHub.Application.Auth.Interfaces;
using StockHub.Application.Auth.Services;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Inventory.Interfaces;
using StockHub.Application.Inventory.Services;
using StockHub.Application.Patterns.Notification;
using StockHub.Application.Patterns.StockAdjustment;
using StockHub.Application.Products.Interfaces;
using StockHub.Application.Products.Services;
using StockHub.Application.Users.Interfaces;
using StockHub.Application.Users.Services;
using StockHub.Application.Vouchers.Interfaces;
using StockHub.Application.Vouchers.Services;
using StockHub.Application.Warehouses.Interfaces;
using StockHub.Application.Warehouses.Services;

namespace StockHub.Application;

/// <summary>
/// Đăng ký các dịch vụ và Design Patterns tầng Application vào DI container.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Strategy Pattern: Stock Adjustment (Import / Export)
        services.AddScoped<IStockAdjustmentStrategy, ImportStockStrategy>();
        services.AddScoped<IStockAdjustmentStrategy, ExportStockStrategy>();
        services.AddScoped<IStockAdjustmentStrategyResolver, StockAdjustmentStrategyResolver>();

        // Factory Pattern: Notification Channels (Email / InApp / Log)
        services.AddScoped<INotificationChannel, EmailNotificationChannel>();
        services.AddScoped<INotificationChannel, InAppNotificationChannel>();
        services.AddScoped<INotificationChannel, LogNotificationChannel>();
        services.AddScoped<INotificationChannelFactory, NotificationChannelFactory>();

        // Use Cases: Auth & Users / IDOR Guard
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IWarehouseAccessService, WarehouseAccessService>();

        // Use Cases: Warehouses, Products, Inventory & Vouchers
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<IApprovalService, ApprovalService>();

        return services;
    }
}
