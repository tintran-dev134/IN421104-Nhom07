using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Patterns.StockAdjustment;

/// <summary>
/// Stock adjustment strategy for <see cref="VoucherType.Import"/> vouchers (creates or increases stock).
/// </summary>
public sealed class ImportStockStrategy : IStockAdjustmentStrategy
{
    public VoucherType SupportedType => VoucherType.Import;

    public void Apply(StockVoucher voucher, ICollection<WarehouseStock> stocks)
    {
        ArgumentNullException.ThrowIfNull(voucher);
        ArgumentNullException.ThrowIfNull(stocks);

        if (voucher.Type != SupportedType)
        {
            throw new BadRequestException(
                $"Invalid strategy '{nameof(ImportStockStrategy)}' for voucher type '{voucher.Type}'.");
        }

        if (voucher.Items.Count == 0)
        {
            throw new BadRequestException("Voucher must contain at least one item to adjust stock.");
        }

        foreach (var item in voucher.Items)
        {
            var stock = stocks.FirstOrDefault(s =>
                s.WarehouseId == voucher.WarehouseId && s.ProductId == item.ProductId);

            if (stock is null)
            {
                stocks.Add(WarehouseStock.Create(voucher.WarehouseId, item.ProductId, item.Quantity));
            }
            else
            {
                stock.Increase(item.Quantity);
            }
        }
    }
}
