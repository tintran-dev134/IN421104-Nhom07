using StockHub.Domain.Entities;
using StockHub.Domain.Enums;

namespace StockHub.Tests.Domain;

public sealed class DomainCreateValidationTests
{
    [Theory]
    [InlineData("", "user@stockhub.local", "Full Name", "hash")]
    [InlineData("   ", "user@stockhub.local", "Full Name", "hash")]
    [InlineData("user1", "", "Full Name", "hash")]
    [InlineData("user1", "user@stockhub.local", "  ", "hash")]
    [InlineData("user1", "user@stockhub.local", "Full Name", "")]
    public void User_Create_WithInvalidRequiredStrings_ShouldThrowArgumentException(
        string username,
        string email,
        string fullName,
        string passwordHash)
    {
        // Arrange & Act & Assert
        Assert.ThrowsAny<ArgumentException>(() =>
            User.Create(username, email, fullName, passwordHash, UserRole.Staff));
    }

    [Fact]
    public void User_Create_WithUndefinedRole_ShouldThrowArgumentOutOfRangeException()
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            User.Create("user1", "user1@stockhub.local", "User One", "hash", (UserRole)99));
    }

    [Fact]
    public void RefreshToken_Create_WithEmptyUserIdOrPastExpiry_ShouldThrow()
    {
        // Arrange
        var future = DateTime.UtcNow.AddHours(1);
        var past = DateTime.UtcNow.AddMinutes(-1);

        // Act & Assert
        Assert.Throws<ArgumentException>(() => RefreshToken.Create(Guid.Empty, "hash", future));
        Assert.ThrowsAny<ArgumentException>(() => RefreshToken.Create(Guid.NewGuid(), " ", future));
        Assert.Throws<ArgumentOutOfRangeException>(() => RefreshToken.Create(Guid.NewGuid(), "hash", past));
    }

    [Fact]
    public void UserWarehouse_Create_WithEmptyIds_ShouldThrowArgumentException()
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentException>(() => UserWarehouse.Create(Guid.Empty, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => UserWarehouse.Create(Guid.NewGuid(), Guid.Empty));
    }

    [Theory]
    [InlineData("", "Kho Hà Nội", "Hà Nội")]
    [InlineData("WH-01", " ", "Hà Nội")]
    [InlineData("WH-01", "Kho Hà Nội", "")]
    public void Warehouse_Create_WithBlankFields_ShouldThrowArgumentException(
        string code,
        string name,
        string address)
    {
        // Arrange & Act & Assert
        Assert.ThrowsAny<ArgumentException>(() => Warehouse.Create(code, name, address));
    }

    [Fact]
    public void Warehouse_Create_WithValidInput_ShouldNormalizeCodeToUpper()
    {
        // Arrange & Act
        var warehouse = Warehouse.Create(" wh-hn-01 ", " Kho Hà Nội ", " Đông Anh ");

        // Assert
        Assert.NotEqual(Guid.Empty, warehouse.Id);
        Assert.Equal("WH-HN-01", warehouse.Code);
        Assert.Equal("Kho Hà Nội", warehouse.Name);
        Assert.Equal("Đông Anh", warehouse.Address);
        Assert.True(warehouse.IsActive);
    }

    [Theory]
    [InlineData("", "Laptop", "Chiếc")]
    [InlineData("SKU-01", " ", "Chiếc")]
    [InlineData("SKU-01", "Laptop", "")]
    public void Product_Create_WithBlankFields_ShouldThrowArgumentException(
        string sku,
        string name,
        string unit)
    {
        // Arrange & Act & Assert
        Assert.ThrowsAny<ArgumentException>(() => Product.Create(sku, name, unit, 1000m));
    }

    [Fact]
    public void Product_Create_WithValidInput_ShouldNormalizeSkuToUpper()
    {
        // Arrange & Act
        var product = Product.Create(" sku-lap-01 ", " Laptop Dell ", " Chiếc ", 15_000_000m);

        // Assert
        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal("SKU-LAP-01", product.Sku);
        Assert.Equal("Laptop Dell", product.Name);
        Assert.Equal("Chiếc", product.Unit);
        Assert.Equal(15_000_000m, product.UnitPrice);
    }

    [Fact]
    public void WarehouseStock_Create_WithEmptyIds_ShouldThrowArgumentException()
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentException>(() => WarehouseStock.Create(Guid.Empty, Guid.NewGuid(), 0));
        Assert.Throws<ArgumentException>(() => WarehouseStock.Create(Guid.NewGuid(), Guid.Empty, 0));
    }

    [Fact]
    public void StockVoucher_Create_WithInvalidInputs_ShouldThrow()
    {
        // Arrange
        var whId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Act & Assert
        Assert.ThrowsAny<ArgumentException>(() => StockVoucher.Create(" ", whId, VoucherType.Import, userId));
        Assert.Throws<ArgumentException>(() => StockVoucher.Create("PN-01", Guid.Empty, VoucherType.Import, userId));
        Assert.Throws<ArgumentOutOfRangeException>(() => StockVoucher.Create("PN-01", whId, (VoucherType)99, userId));
        Assert.Throws<ArgumentException>(() => StockVoucher.Create("PN-01", whId, VoucherType.Import, Guid.Empty));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void StockVoucherItem_Create_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockVoucherItem.Create(Guid.NewGuid(), Guid.NewGuid(), quantity));
    }

    [Fact]
    public void ApprovalToken_Create_WithInvalidInputs_ShouldThrowAndValidInputShouldNormalizeEmail()
    {
        // Arrange
        var voucherId = Guid.NewGuid();
        var future = DateTime.UtcNow.AddHours(24);
        var past = DateTime.UtcNow.AddSeconds(-5);

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            ApprovalToken.Create(Guid.Empty, "hash", "acc@stockhub.local", future));
        Assert.ThrowsAny<ArgumentException>(() =>
            ApprovalToken.Create(voucherId, " ", "acc@stockhub.local", future));
        Assert.ThrowsAny<ArgumentException>(() =>
            ApprovalToken.Create(voucherId, "hash", " ", future));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ApprovalToken.Create(voucherId, "hash", "acc@stockhub.local", past));

        var token = ApprovalToken.Create(voucherId, " sha256hash ", " Acc@StockHub.Local ", future);
        Assert.Equal("sha256hash", token.TokenHash);
        Assert.Equal("acc@stockhub.local", token.AccountantEmail);
        Assert.False(token.IsUsed);
    }
}
