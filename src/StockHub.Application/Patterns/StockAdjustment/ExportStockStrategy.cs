using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Patterns.StockAdjustment;

/// <summary>
/// Stock adjustment strategy for <see cref="VoucherType.Export"/> vouchers (decreases stock while enforcing non-negative invariant).
/// </summary>
public sealed class ExportStockStrategy : IStockAdjustmentStrategy
{
    public VoucherType SupportedType => VoucherType.Export;

    public void Apply(StockVoucher voucher, ICollection<WarehouseStock> stocks)
    {
        ArgumentNullException.ThrowIfNull(voucher);
        ArgumentNullException.ThrowIfNull(stocks);

        if (voucher.Type != SupportedType)
        {
            throw new BadRequestException(
                $"Invalid strategy '{nameof(ExportStockStrategy)}' for voucher type '{voucher.Type}'.");
        }

        if (voucher.Items.Count == 0)
        {
            throw new BadRequestException("Voucher must contain at least one item to adjust stock.");
        }

        foreach (var item in voucher.Items)
        {
            var stock = stocks.FirstOrDefault(s =>
                s.WarehouseId == voucher.WarehouseId && s.ProductId == item.ProductId);

            var available = stock?.Quantity ?? 0;
            if (stock is null || available < item.Quantity)
            {
                throw new ConflictException(
                    $"Insufficient stock for product '{item.ProductId}' in warehouse '{voucher.WarehouseId}'. Available: {available}, requested: {item.Quantity}.");
            }

            stock.Decrease(item.Quantity);
        }
    }
}
