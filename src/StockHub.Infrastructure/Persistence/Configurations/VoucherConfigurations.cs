using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockHub.Domain.Entities;

namespace StockHub.Infrastructure.Persistence.Configurations;

internal sealed class StockVoucherConfiguration : IEntityTypeConfiguration<StockVoucher>
{
    public void Configure(EntityTypeBuilder<StockVoucher> builder)
    {
        builder.ToTable("StockVouchers");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.VoucherCode)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(v => v.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(v => v.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(v => v.Note)
            .HasMaxLength(500);

        builder.Property(v => v.RejectionReason)
            .HasMaxLength(500);

        builder.Property(v => v.CreatedAt)
            .IsRequired();

        // PostgreSQL xmin system column for optimistic concurrency control
        builder.Property(v => v.Version)
            .IsRowVersion();

        builder.HasIndex(v => v.VoucherCode).IsUnique();
        builder.HasIndex(v => new { v.WarehouseId, v.Status });

        builder.HasOne(v => v.Creator)
            .WithMany()
            .HasForeignKey(v => v.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(v => v.Approver)
            .WithMany()
            .HasForeignKey(v => v.ApprovedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(v => v.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(v => v.ApprovalTokens).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(v => v.Items)
            .WithOne(i => i.StockVoucher)
            .HasForeignKey(i => i.StockVoucherId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(v => v.ApprovalTokens)
            .WithOne(t => t.StockVoucher)
            .HasForeignKey(t => t.StockVoucherId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class StockVoucherItemConfiguration : IEntityTypeConfiguration<StockVoucherItem>
{
    public void Configure(EntityTypeBuilder<StockVoucherItem> builder)
    {
        builder.ToTable("StockVoucherItems", t =>
        {
            t.HasCheckConstraint("CK_StockVoucherItems_Quantity_Positive", "\"Quantity\" > 0");
        });

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Quantity)
            .IsRequired();

        builder.HasIndex(i => new { i.StockVoucherId, i.ProductId }).IsUnique();

        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ApprovalTokenConfiguration : IEntityTypeConfiguration<ApprovalToken>
{
    public void Configure(EntityTypeBuilder<ApprovalToken> builder)
    {
        builder.ToTable("ApprovalTokens");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TokenHash)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(t => t.AccountantEmail)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(t => t.ExpiresAt)
            .IsRequired();

        builder.Property(t => t.IsUsed)
            .IsRequired();

        builder.Property(t => t.CreatedAt)
            .IsRequired();

        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.StockVoucherId);
    }
}
