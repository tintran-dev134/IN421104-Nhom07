using Microsoft.EntityFrameworkCore;
using StockHub.Domain.Entities;

namespace StockHub.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext cho hệ thống quản lý kho StockHub (PostgreSQL).
/// </summary>
public sealed class StockHubDbContext : DbContext
{
    public StockHubDbContext(DbContextOptions<StockHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserWarehouse> UserWarehouses => Set<UserWarehouse>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<WarehouseStock> WarehouseStocks => Set<WarehouseStock>();
    public DbSet<StockVoucher> StockVouchers => Set<StockVoucher>();
    public DbSet<StockVoucherItem> StockVoucherItems => Set<StockVoucherItem>();
    public DbSet<ApprovalToken> ApprovalTokens => Set<ApprovalToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StockHubDbContext).Assembly);
    }
}
