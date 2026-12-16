using StockHub.Domain.Entities;
using StockHub.Domain.Enums;

namespace StockHub.Tests.Domain;

public sealed class DomainEntitiesTests
{
    [Fact]
    public void User_Create_ShouldNormalizeEmailAndSetActive()
    {
        // Arrange
        const string username = "staff_hn";
        const string email = "Staff.HN@StockHub.Local ";
        const string fullName = "Trần Thủ Kho";
        const string passwordHash = "argon2id-hash";

        // Act
        var user = User.Create(username, email, fullName, passwordHash, UserRole.Staff);

        // Assert
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("staff_hn", user.Username);
        Assert.Equal("staff.hn@stockhub.local", user.Email);
        Assert.Equal(UserRole.Staff, user.Role);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Product_Create_WithNegativeUnitPrice_ShouldThrow()
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Product.Create("SKU-001", "Laptop", "Chiếc", -100m));
    }

    [Fact]
    public void WarehouseStock_Create_WithNegativeInitialQuantity_ShouldThrow()
    {
        // Arrange
        var warehouseId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WarehouseStock.Create(warehouseId, productId, -1));
    }

    [Fact]
    public void WarehouseStock_Decrease_WhenQuantityInsufficient_ShouldThrowAndKeepStockUnchanged()
    {
        // Arrange
        var stock = WarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), 10);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => stock.Decrease(15));
        Assert.Equal(10, stock.Quantity);
    }

    [Fact]
    public void WarehouseStock_IncreaseAndDecrease_ShouldUpdateQuantityCorrectly()
    {
        // Arrange
        var stock = WarehouseStock.Create(Guid.NewGuid(), Guid.NewGuid(), 10);

        // Act
        stock.Increase(5);
        stock.Decrease(3);

        // Assert
        Assert.Equal(12, stock.Quantity);
    }

    [Fact]
    public void StockVoucher_Lifecycle_DraftToApproved_ShouldSucceedAndBlockLaterModifications()
    {
        // Arrange
        var warehouseId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var accountantId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var voucher = StockVoucher.Create("pn-001", warehouseId, VoucherType.Import, staffId, "Test");

        // Act
        voucher.AddItem(productId, 5);
        voucher.AddItem(productId, 3);
        voucher.SubmitForApproval();
        voucher.Approve(accountantId, DateTime.UtcNow);

        // Assert
        Assert.Equal("PN-001", voucher.VoucherCode);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Single(voucher.Items);
        Assert.Equal(8, voucher.Items.First().Quantity);
        Assert.Throws<InvalidOperationException>(() => voucher.AddItem(Guid.NewGuid(), 1));
    }

    [Fact]
    public void StockVoucher_SubmitForApproval_WhenEmpty_ShouldThrow()
    {
        // Arrange
        var voucher = StockVoucher.Create("PX-001", Guid.NewGuid(), VoucherType.Export, Guid.NewGuid());

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => voucher.SubmitForApproval());
    }

    [Fact]
    public void ApprovalToken_MarkAsUsed_Twice_ShouldThrowOnSecondUse()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var token = ApprovalToken.Create(
            Guid.NewGuid(),
            "sha256-hash-value",
            "accountant@stockhub.local",
            now.AddHours(24));

        // Act
        token.MarkAsUsed(now);

        // Assert
        Assert.True(token.IsUsed);
        Assert.False(token.IsValid(now));
        Assert.Throws<InvalidOperationException>(() => token.MarkAsUsed(now.AddMinutes(1)));
    }

    [Fact]
    public void RefreshToken_Revoke_ShouldMarkAsInactive()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var token = RefreshToken.Create(Guid.NewGuid(), "token-hash-1", now.AddDays(7));

        // Act
        token.Revoke(now, "token-hash-2");

        // Assert
        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(now));
        Assert.Equal("token-hash-2", token.ReplacedByTokenHash);
    }
}
