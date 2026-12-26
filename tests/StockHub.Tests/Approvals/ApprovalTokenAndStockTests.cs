using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.API.Middlewares;
using StockHub.Application.Approvals.DTOs;
using StockHub.Application.Approvals.Services;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Patterns.Notification;
using StockHub.Application.Patterns.StockAdjustment;
using StockHub.Application.Users.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Approvals;

/// <summary>
/// T4.4 (TV4): Unit tests (xUnit AAA) cho one-time token (hết hạn / dùng lần 2 -> 409)
/// và bất biến xuất kho không âm + concurrency rollback.
/// </summary>
public sealed class ApprovalTokenAndStockTests
{
    #region One-Time Token: Expiration & Validation

    [Fact]
    public async Task ApproveAsync_ExpiredToken_ThrowsBadRequest400ProblemDetailsAndDoesNotCommit()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 15);
        uow.WarehouseStocks.Add(stock);

        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "expired-approve-token",
            [(product1.Id, 5)],
            isExpired: true);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/approve");

        // Assert
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.False(token.IsUsed);
        Assert.Null(token.UsedAt);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(15, stock.Quantity);
        Assert.Equal(0, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task RejectAsync_ExpiredToken_ThrowsBadRequest400ProblemDetailsAndKeepsVoucherPending()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Import,
            staffA.Id,
            accountant.Email,
            "expired-reject-token",
            [(product1.Id, 5)],
            isExpired: true);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.RejectAsync(new RejectVoucherRequest(rawToken, "Quá hạn duyệt")));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/reject");

        // Assert
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.False(token.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(0, uow.BeginTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ApproveAsync_BlankToken_ThrowsBadRequest400(string rawToken)
    {
        // Arrange
        var (uow, _, _, _, _, accountant) = SeedTestData();
        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));

        // Assert
        Assert.Contains("required", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RejectAsync_BlankReason_ThrowsBadRequestAndKeepsTokenUnused(string reason)
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Import,
            staffA.Id,
            accountant.Email,
            "valid-token-blank-reason",
            [(product1.Id, 5)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.RejectAsync(new RejectVoucherRequest(rawToken, reason)));

        // Assert
        Assert.False(token.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public void ApprovalToken_IsValidAndMarkAsUsed_EnforceExpiryBoundaryAndSingleUse()
    {
        // Arrange
        var expiresAt = DateTime.UtcNow.AddHours(24);
        var token = ApprovalToken.Create(Guid.NewGuid(), new string('a', 64), "ketoan@stockhub.local", expiresAt);

        // Act & Assert: valid before expiry, invalid at exact expiry boundary
        Assert.True(token.IsValid(expiresAt.AddTicks(-1)));
        Assert.False(token.IsValid(expiresAt));
        Assert.Throws<InvalidOperationException>(() => token.MarkAsUsed(expiresAt));

        // Act: mark used once
        var usedAt = expiresAt.AddHours(-1);
        token.MarkAsUsed(usedAt);

        // Assert: second MarkAsUsed fails and IsValid is false
        Assert.True(token.IsUsed);
        Assert.Equal(usedAt, token.UsedAt);
        Assert.False(token.IsValid(usedAt));
        Assert.Throws<InvalidOperationException>(() => token.MarkAsUsed(usedAt.AddSeconds(1)));
    }

    #endregion

    #region One-Time Token: Second-Use -> 409 Conflict

    [Fact]
    public async Task ApproveAsync_UsedTokenSecondTime_ThrowsConflict409ProblemDetailsAndKeepsStockUnchanged()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 20);
        uow.WarehouseStocks.Add(stock);

        var (_, _, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "one-time-approve-reuse",
            [(product1.Id, 6)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);
        await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/approve");

        // Assert
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal(14, stock.Quantity);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task RejectAsync_AfterApproveWithSameToken_ThrowsConflict409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product1.Id, 10));

        var (voucher, _, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "approve-then-reject-token",
            [(product1.Id, 3)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);
        await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RejectAsync(new RejectVoucherRequest(rawToken, "Thử từ chối sau khi đã duyệt")));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/reject");

        // Assert
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Equal(1, uow.CommitTransactionCount);
    }

    [Fact]
    public async Task RejectAsync_UsedTokenSecondTime_ThrowsConflict409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var (voucher, _, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Import,
            staffA.Id,
            accountant.Email,
            "reject-twice-token",
            [(product1.Id, 5)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);
        await service.RejectAsync(new RejectVoucherRequest(rawToken, "Sai thông tin"));

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RejectAsync(new RejectVoucherRequest(rawToken, "Từ chối lần 2")));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/reject");

        // Assert
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal(VoucherStatus.Rejected, voucher.Status);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_DifferentUnusedTokenForAlreadyProcessedVoucher_ThrowsConflict409()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product1.Id, 10));

        var (voucher, _, firstToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "first-valid-token",
            [(product1.Id, 2)]);

        const string secondRawToken = "second-unused-token";
        uow.ApprovalTokens.Add(ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(secondRawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24)));

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);
        await service.ApproveAsync(new ApproveVoucherRequest(firstToken));

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(secondRawToken)));

        // Assert
        Assert.Contains("Approved", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, uow.CommitTransactionCount);
    }

    #endregion

    #region Non-Negative Stock on Export & Concurrency

    [Fact]
    public async Task ApproveAsync_ExportExceedingAvailableStock_MapsTo409RollsBackAndKeepsStockNonNegative()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 7);
        uow.WarehouseStocks.Add(stock);

        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "export-exceed-stock-token",
            [(product1.Id, 10)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/approve");

        // Assert
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal(7, stock.Quantity);
        Assert.True(stock.Quantity >= 0);
        Assert.False(token.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_ExportWithZeroStockOrMissingStockRecord_ThrowsConflict409AndRollsBack()
    {
        // Arrange
        var (uow, warehouseA, product1, product2, staffA, accountant) = SeedTestData();
        var zeroStock = WarehouseStock.Create(warehouseA.Id, product1.Id, 0);
        uow.WarehouseStocks.Add(zeroStock);

        var (voucherZero, tokenZero, rawTokenZero) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "export-zero-stock-token",
            [(product1.Id, 1)]);

        var (voucherMissing, tokenMissing, rawTokenMissing) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "export-missing-stock-token",
            [(product2.Id, 1)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawTokenZero)));
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawTokenMissing)));

        // Assert
        Assert.Equal(0, zeroStock.Quantity);
        Assert.DoesNotContain(uow.WarehouseStocks, s => s.ProductId == product2.Id);
        Assert.False(tokenZero.IsUsed);
        Assert.False(tokenMissing.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucherZero.Status);
        Assert.Equal(VoucherStatus.PendingApproval, voucherMissing.Status);
        Assert.Equal(2, uow.RollbackTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_MultiItemExportWhereSecondItemExceedsStock_ThrowsConflict409AndRollsBackTransaction()
    {
        // Arrange
        var (uow, warehouseA, product1, product2, staffA, accountant) = SeedTestData();
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product1.Id, 10));
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product2.Id, 3));

        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "multi-item-over-export",
            [(product1.Id, 4), (product2.Id, 5)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));

        // Assert
        Assert.False(token.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_ExportExactAvailableStock_ReachesZeroAndCommits()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 12);
        uow.WarehouseStocks.Add(stock);

        var (voucher, token, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Export,
            staffA.Id,
            accountant.Email,
            "export-exact-stock",
            [(product1.Id, 12)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var result = await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Assert
        Assert.Equal(VoucherStatus.Approved, result.Status);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Equal(0, stock.Quantity);
        Assert.True(token.IsUsed);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(0, uow.RollbackTransactionCount);
    }

    [Fact]
    public async Task RejectAsync_ConcurrencyConflictOnSave_RollsBackAndMapsTo409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        uow.ThrowOnSaveChanges = () => new DbUpdateConcurrencyException("Simulated xmin conflict on reject");

        var (_, _, rawToken) = SeedPendingVoucherWithToken(
            uow,
            warehouseA.Id,
            VoucherType.Import,
            staffA.Id,
            accountant.Email,
            "reject-concurrency-token",
            [(product1.Id, 5)]);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            service.RejectAsync(new RejectVoucherRequest(rawToken, "Từ chối đồng thời")));
        var problem = await ExecuteGlobalExceptionHandlerAsync(ex, "/api/approvals/reject");

        // Assert
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);
    }

    [Fact]
    public void WarehouseStock_DomainInvariants_PreventNegativeStock()
    {
        // Arrange
        var warehouseId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        // Act & Assert: negative initial quantity rejected
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WarehouseStock.Create(warehouseId, productId, -1));

        // Arrange: valid stock
        var stock = WarehouseStock.Create(warehouseId, productId, 5);

        // Act & Assert: decreasing more than available throws and keeps stock unchanged
        Assert.Throws<InvalidOperationException>(() => stock.Decrease(6));
        Assert.Equal(5, stock.Quantity);

        // Act: decreasing exact quantity leaves 0
        stock.Decrease(5);
        Assert.Equal(0, stock.Quantity);
    }

    #endregion

    private static (StockVoucher Voucher, ApprovalToken Token, string RawToken) SeedPendingVoucherWithToken(
        InMemoryApprovalUnitOfWork uow,
        Guid warehouseId,
        VoucherType type,
        Guid staffId,
        string accountantEmail,
        string rawToken,
        IReadOnlyList<(Guid ProductId, int Quantity)> items,
        bool isExpired = false)
    {
        var voucher = StockVoucher.Create($"V-{Guid.NewGuid():N}"[..10], warehouseId, type, staffId);
        foreach (var (productId, quantity) in items)
        {
            voucher.AddItem(productId, quantity);
        }

        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountantEmail,
            DateTime.UtcNow.AddHours(24));

        if (isExpired)
        {
            typeof(ApprovalToken)
                .GetProperty(nameof(ApprovalToken.ExpiresAt))!
                .SetValue(token, DateTime.UtcNow.AddMinutes(-5));
        }

        uow.ApprovalTokens.Add(token);
        return (voucher, token, rawToken);
    }

    private static async Task<ProblemDetails> ExecuteGlobalExceptionHandlerAsync(Exception exception, string path)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        services.AddProblemDetails();
        using var provider = services.BuildServiceProvider();

        var handler = new GlobalExceptionHandler(
            provider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance,
            new FakeHostEnvironment());

        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = path;

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        httpContext.Response.Body.Position = 0;

        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(problem);
        return problem!;
    }

    private static string ComputeSha256Hex(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static ApprovalService CreateApprovalService(
        InMemoryApprovalUnitOfWork uow,
        Guid userId,
        UserRole role)
    {
        var currentUser = new FakeCurrentUserService(userId, role);
        var accessService = new WarehouseAccessService(currentUser, uow);
        var factory = new NotificationChannelFactory([new LogNotificationChannel(NullLogger<LogNotificationChannel>.Instance)]);
        var resolver = new StockAdjustmentStrategyResolver(
        [
            new ImportStockStrategy(),
            new ExportStockStrategy()
        ]);

        return new ApprovalService(
            uow,
            currentUser,
            accessService,
            factory,
            resolver,
            NullLogger<ApprovalService>.Instance);
    }

    private static (
        InMemoryApprovalUnitOfWork Uow,
        Warehouse WarehouseA,
        Product Product1,
        Product Product2,
        User StaffA,
        User Accountant) SeedTestData()
    {
        var uow = new InMemoryApprovalUnitOfWork();

        var warehouseA = Warehouse.Create("WH-A", "Kho A", "HCM");
        var product1 = Product.Create("SKU-01", "Sản phẩm 1", "Cái");
        var product2 = Product.Create("SKU-02", "Sản phẩm 2", "Hộp");
        var staffA = User.Create("staffa", "staffa@stockhub.local", "hash", "Staff A", UserRole.Staff);
        var accountant = User.Create("ketoan", "ketoan@stockhub.local", "hash", "Kế toán", UserRole.Accountant);

        uow.Warehouses.Add(warehouseA);
        uow.Products.AddRange([product1, product2]);
        uow.Users.AddRange([staffA, accountant]);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffA.Id, warehouseA.Id));

        return (uow, warehouseA, product1, product2, staffA, accountant);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "StockHub.API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public FakeCurrentUserService(Guid? userId, UserRole? role)
        {
            UserId = userId;
            Role = role;
        }

        public Guid? UserId { get; }
        public UserRole? Role { get; }
        public bool IsAuthenticated => UserId.HasValue;
        public Guid GetRequiredUserId() => UserId ?? throw new UnauthorizedException();
        public UserRole GetRequiredRole() => Role ?? throw new UnauthorizedException();
    }

    private sealed class InMemoryApprovalUnitOfWork : IUnitOfWork
    {
        public List<StockVoucher> Vouchers { get; } = [];
        public List<StockVoucherItem> VoucherItems { get; } = [];
        public List<ApprovalToken> ApprovalTokens { get; } = [];
        public List<WarehouseStock> WarehouseStocks { get; } = [];
        public List<UserWarehouse> UserWarehouses { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<Product> Products { get; } = [];
        public List<User> Users { get; } = [];

        public int SaveChangesCount { get; private set; }
        public int BeginTransactionCount { get; private set; }
        public int CommitTransactionCount { get; private set; }
        public int RollbackTransactionCount { get; private set; }
        public Func<Exception>? ThrowOnSaveChanges { get; set; }

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(StockVoucher)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucher>(Vouchers, x => x.Id);
            if (typeof(T) == typeof(StockVoucherItem)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucherItem>(VoucherItems, x => x.Id);
            if (typeof(T) == typeof(ApprovalToken)) return (IGenericRepository<T>)(object)new InMemoryRepo<ApprovalToken>(ApprovalTokens, x => x.Id);
            if (typeof(T) == typeof(WarehouseStock)) return (IGenericRepository<T>)(object)new InMemoryRepo<WarehouseStock>(WarehouseStocks, x => x.Id);
            if (typeof(T) == typeof(UserWarehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, x => x.WarehouseId);
            if (typeof(T) == typeof(Warehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, x => x.Id);
            if (typeof(T) == typeof(Product)) return (IGenericRepository<T>)(object)new InMemoryRepo<Product>(Products, x => x.Id);
            if (typeof(T) == typeof(User)) return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, x => x.Id);
            throw new NotSupportedException(typeof(T).Name);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (ThrowOnSaveChanges is not null)
            {
                throw ThrowOnSaveChanges();
            }

            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            BeginTransactionCount++;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitTransactionCount++;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackTransactionCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryRepo<T> : IGenericRepository<T> where T : class
    {
        private readonly List<T> _items;
        private readonly Func<T, Guid> _idSelector;

        public InMemoryRepo(List<T> items, Func<T, Guid> idSelector)
        {
            _items = items;
            _idSelector = idSelector;
        }

        public IQueryable<T> Query(bool asNoTracking = true) => _items.AsQueryable();

        public Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
            => Task.FromResult(id is Guid guid ? _items.FirstOrDefault(x => _idSelector(x) == guid) : null);

        public Task<T?> GetByIdAsync(CancellationToken cancellationToken, params object[] keyValues)
            => Task.FromResult<T?>(null);

        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, bool asNoTracking = true, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().FirstOrDefault(predicate));

        public Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
        {
            var query = _items.AsQueryable();
            if (predicate is not null) query = query.Where(predicate);
            return Task.FromResult<IReadOnlyList<T>>(query.ToList());
        }

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().Any(predicate));

        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => Task.FromResult(predicate is null ? _items.Count : _items.AsQueryable().Count(predicate));

        public Task<PagedResult<T>> GetPagedAsync(
            PaginationQuery query,
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken cancellationToken = default)
        {
            var source = _items.AsQueryable();
            if (predicate is not null) source = source.Where(predicate);
            var total = source.Count();
            if (total == 0) return Task.FromResult(PagedResult<T>.Empty(query.PageNumber, query.PageSize));
            if (orderBy is not null) source = orderBy(source);
            var pageItems = source.Skip(query.Skip).Take(query.PageSize).ToList();
            return Task.FromResult(PagedResult<T>.Create(pageItems, total, query.PageNumber, query.PageSize));
        }

        public Task AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
        {
            _items.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(T entity) { }

        public void Remove(T entity) => _items.Remove(entity);

        public void RemoveRange(IEnumerable<T> entities)
        {
            foreach (var entity in entities.ToList())
            {
                _items.Remove(entity);
            }
        }
    }
}
