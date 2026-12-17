using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Patterns.StockAdjustment;

/// <summary>
/// Default DI-backed resolver that maps <see cref="VoucherType"/> to registered <see cref="IStockAdjustmentStrategy"/> implementations.
/// </summary>
public sealed class StockAdjustmentStrategyResolver : IStockAdjustmentStrategyResolver
{
    private readonly IReadOnlyDictionary<VoucherType, IStockAdjustmentStrategy> _strategies;

    public StockAdjustmentStrategyResolver(IEnumerable<IStockAdjustmentStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);

        var map = new Dictionary<VoucherType, IStockAdjustmentStrategy>();
        foreach (var strategy in strategies)
        {
            if (!map.TryAdd(strategy.SupportedType, strategy))
            {
                throw new InvalidOperationException(
                    $"Duplicate stock adjustment strategy registered for voucher type '{strategy.SupportedType}'.");
            }
        }

        _strategies = map;
    }

    public IStockAdjustmentStrategy Resolve(VoucherType voucherType)
    {
        if (!_strategies.TryGetValue(voucherType, out var strategy))
        {
            throw new BadRequestException($"No stock adjustment strategy is registered for voucher type '{voucherType}'.");
        }

        return strategy;
    }
}
