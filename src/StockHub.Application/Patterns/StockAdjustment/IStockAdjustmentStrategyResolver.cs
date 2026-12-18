using StockHub.Domain.Enums;

namespace StockHub.Application.Patterns.StockAdjustment;

/// <summary>
/// Resolves the appropriate <see cref="IStockAdjustmentStrategy"/> for a given <see cref="VoucherType"/>.
/// </summary>
public interface IStockAdjustmentStrategyResolver
{
    /// <summary>
    /// Returns the strategy registered for the specified <paramref name="voucherType"/>.
    /// </summary>
    IStockAdjustmentStrategy Resolve(VoucherType voucherType);
}
