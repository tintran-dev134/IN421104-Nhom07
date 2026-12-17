using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockHub.Domain.Entities;

namespace StockHub.Infrastructure.Persistence.Configurations;

internal sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("Warehouses");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.Code)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(w => w.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(w => w.Address)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(w => w.IsActive)
            .IsRequired();

        builder.Property(w => w.CreatedAt)
            .IsRequired();

        builder.HasIndex(w => w.Code).IsUnique();

        builder.Navigation(w => w.Stocks).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.UserWarehouses).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(w => w.Vouchers).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(w => w.Stocks)
            .WithOne(ws => ws.Warehouse)
            .HasForeignKey(ws => ws.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(w => w.UserWarehouses)
            .WithOne(uw => uw.Warehouse)
            .HasForeignKey(uw => uw.WarehouseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(w => w.Vouchers)
            .WithOne(v => v.Warehouse)
            .HasForeignKey(v => v.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products", t =>
        {
            t.HasCheckConstraint("CK_Products_UnitPrice_NonNegative", "\"UnitPrice\" >= 0");
        });

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Sku)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.Unit)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(p => p.UnitPrice)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(p => p.IsActive)
            .IsRequired();

        builder.Property(p => p.CreatedAt)
            .IsRequired();

        builder.HasIndex(p => p.Sku).IsUnique();

        builder.Navigation(p => p.WarehouseStocks).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.WarehouseStocks)
            .WithOne(ws => ws.Product)
            .HasForeignKey(ws => ws.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WarehouseStockConfiguration : IEntityTypeConfiguration<WarehouseStock>
{
    public void Configure(EntityTypeBuilder<WarehouseStock> builder)
    {
        builder.ToTable("WarehouseStocks", t =>
        {
            t.HasCheckConstraint("CK_WarehouseStocks_Quantity_NonNegative", "\"Quantity\" >= 0");
        });

        builder.HasKey(ws => ws.Id);

        builder.Property(ws => ws.Quantity)
            .IsRequired();

        builder.Property(ws => ws.UpdatedAt)
            .IsRequired();

        // PostgreSQL xmin system column for optimistic concurrency control
        builder.Property(ws => ws.Version)
            .IsRowVersion();

        builder.HasIndex(ws => new { ws.WarehouseId, ws.ProductId }).IsUnique();
    }
}
