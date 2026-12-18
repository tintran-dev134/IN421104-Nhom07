using Microsoft.Extensions.DependencyInjection;
using StockHub.Application;
using StockHub.Application.Patterns.StockAdjustment;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Patterns;

public class StockAdjustmentStrategyTests
{
    private static readonly Guid WarehouseId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();
    private static readonly Guid StaffId = Guid.NewGuid();

    [Fact]
    public void ImportStrategy_Apply_ShouldCreateNewStock_WhenProductDoesNotExistInWarehouse()
    {
        // Arrange
        var voucher = StockVoucher.Create("PN-001", WarehouseId, VoucherType.Import, StaffId);
        voucher.AddItem(ProductId, 25);
        var stocks = new List<WarehouseStock>();
        var strategy = new ImportStockStrategy();

        // Act
        strategy.Apply(voucher, stocks);

        // Assert
        var created = Assert.Single(stocks);
        Assert.Equal(WarehouseId, created.WarehouseId);
        Assert.Equal(ProductId, created.ProductId);
        Assert.Equal(25, created.Quantity);
    }

    [Fact]
    public void ImportStrategy_Apply_ShouldIncreaseExistingStock_WhenProductExistsInWarehouse()
    {
        // Arrange
        var voucher = StockVoucher.Create("PN-002", WarehouseId, VoucherType.Import, StaffId);
        voucher.AddItem(ProductId, 15);
        var existingStock = WarehouseStock.Create(WarehouseId, ProductId, 10);
        var stocks = new List<WarehouseStock> { existingStock };
        var strategy = new ImportStockStrategy();

        // Act
        strategy.Apply(voucher, stocks);

        // Assert
        Assert.Single(stocks);
        Assert.Equal(25, existingStock.Quantity);
    }

    [Fact]
    public void ImportStrategy_Apply_ShouldThrowBadRequest_WhenVoucherTypeIsExport()
    {
        // Arrange
        var voucher = StockVoucher.Create("PX-001", WarehouseId, VoucherType.Export, StaffId);
        voucher.AddItem(ProductId, 5);
        var stocks = new List<WarehouseStock>();
        var strategy = new ImportStockStrategy();

        // Act & Assert
        Assert.Throws<BadRequestException>(() => strategy.Apply(voucher, stocks));
    }

    [Fact]
    public void ExportStrategy_Apply_ShouldDecreaseStock_WhenSufficientQuantityExists()
    {
        // Arrange
        var voucher = StockVoucher.Create("PX-002", WarehouseId, VoucherType.Export, StaffId);
        voucher.AddItem(ProductId, 10);
        var existingStock = WarehouseStock.Create(WarehouseId, ProductId, 10);
        var stocks = new List<WarehouseStock> { existingStock };
        var strategy = new ExportStockStrategy();

        // Act
        strategy.Apply(voucher, stocks);

        // Assert
        Assert.Equal(0, existingStock.Quantity);
    }

    [Fact]
    public void ExportStrategy_Apply_ShouldThrowConflict_WhenStockIsInsufficient()
    {
        // Arrange
        var voucher = StockVoucher.Create("PX-003", WarehouseId, VoucherType.Export, StaffId);
        voucher.AddItem(ProductId, 12);
        var existingStock = WarehouseStock.Create(WarehouseId, ProductId, 5);
        var stocks = new List<WarehouseStock> { existingStock };
        var strategy = new ExportStockStrategy();

        // Act & Assert
        Assert.Throws<ConflictException>(() => strategy.Apply(voucher, stocks));
        Assert.Equal(5, existingStock.Quantity);
    }

    [Fact]
    public void ExportStrategy_Apply_ShouldThrowConflict_WhenStockRecordDoesNotExist()
    {
        // Arrange
        var voucher = StockVoucher.Create("PX-004", WarehouseId, VoucherType.Export, StaffId);
        voucher.AddItem(ProductId, 3);
        var stocks = new List<WarehouseStock>();
        var strategy = new ExportStockStrategy();

        // Act & Assert
        Assert.Throws<ConflictException>(() => strategy.Apply(voucher, stocks));
    }

    [Fact]
    public void Resolver_ShouldResolveCorrectStrategy_ViaDependencyInjection()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IStockAdjustmentStrategyResolver>();

        // Act
        var importStrategy = resolver.Resolve(VoucherType.Import);
        var exportStrategy = resolver.Resolve(VoucherType.Export);

        // Assert
        Assert.IsType<ImportStockStrategy>(importStrategy);
        Assert.IsType<ExportStockStrategy>(exportStrategy);
    }

    [Fact]
    public void Resolver_ShouldThrowBadRequest_WhenVoucherTypeIsNotRegistered()
    {
        // Arrange
        var resolver = new StockAdjustmentStrategyResolver([new ImportStockStrategy()]);

        // Act & Assert
        Assert.Throws<BadRequestException>(() => resolver.Resolve(VoucherType.Export));
    }
}
