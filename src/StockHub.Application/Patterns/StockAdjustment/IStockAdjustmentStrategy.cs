using StockHub.Domain.Entities;
using StockHub.Domain.Enums;

namespace StockHub.Application.Patterns.StockAdjustment;

/// <summary>
/// Strategy Pattern interface for adjusting warehouse stock quantities based on voucher type.
/// </summary>
public interface IStockAdjustmentStrategy
{
    /// <summary>
    /// The voucher type handled by this strategy.
    /// </summary>
    VoucherType SupportedType { get; }

    /// <summary>
    /// Applies stock adjustments for all items in the given voucher against the provided warehouse stock collection.
    /// </summary>
    /// <param name="voucher">The stock voucher being approved.</param>
    /// <param name="stocks">Tracked warehouse stock records for the voucher's warehouse.</param>
    void Apply(StockVoucher voucher, ICollection<WarehouseStock> stocks);
}
