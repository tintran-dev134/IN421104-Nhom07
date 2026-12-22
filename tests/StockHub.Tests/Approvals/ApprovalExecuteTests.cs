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

public sealed class ApprovalExecuteTests
{
    [Fact]
    public async Task ApproveAsync_ImportVoucher_IncreasesAndCreatesStockAndMarksTokenUsed()
    {
        // Arrange
        var (uow, warehouseA, product1, product2, staffA, accountant) = SeedTestData();
        var existingStock = WarehouseStock.Create(warehouseA.Id, product1.Id, 10);
        uow.WarehouseStocks.Add(existingStock);

        var voucher = StockVoucher.Create("PN-001", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher.AddItem(product1.Id, 5);
        voucher.AddItem(product2.Id, 12);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "valid-import-token-123";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var result = await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Assert
        Assert.Equal(VoucherStatus.Approved, result.Status);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Equal(accountant.Id, voucher.ApprovedBy);
        Assert.True(token.IsUsed);
        Assert.NotNull(token.UsedAt);

        Assert.Equal(15, existingStock.Quantity);
        var createdStock = Assert.Single(uow.WarehouseStocks, s => s.ProductId == product2.Id);
        Assert.Equal(12, createdStock.Quantity);

        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(0, uow.RollbackTransactionCount);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_ExportVoucherWithinStock_DecreasesStockAndMarksTokenUsed()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 20);
        uow.WarehouseStocks.Add(stock);

        var voucher = StockVoucher.Create("PX-001", warehouseA.Id, VoucherType.Export, staffA.Id);
        voucher.AddItem(product1.Id, 20);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "valid-export-token-123";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var result = await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Assert
        Assert.Equal(VoucherStatus.Approved, result.Status);
        Assert.Equal(0, stock.Quantity);
        Assert.True(token.IsUsed);
        Assert.Equal(1, uow.CommitTransactionCount);
    }

    [Fact]
    public async Task ApproveAsync_ExportExceedingStock_RollsBackAndKeepsStockNonNegative()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 5);
        uow.WarehouseStocks.Add(stock);

        var voucher = StockVoucher.Create("PX-OVER", warehouseA.Id, VoucherType.Export, staffA.Id);
        voucher.AddItem(product1.Id, 8);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "export-over-token";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));

        Assert.Equal(5, stock.Quantity);
        Assert.False(token.IsUsed);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task ApproveAsync_ReusingTokenSecondTime_ThrowsConflict409()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product1.Id, 10));

        var voucher = StockVoucher.Create("PX-REUSE", warehouseA.Id, VoucherType.Export, staffA.Id);
        voucher.AddItem(product1.Id, 3);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "one-time-token";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);
        await service.ApproveAsync(new ApproveVoucherRequest(rawToken));

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
    }

    [Fact]
    public async Task RejectAsync_ValidToken_RejectsVoucherDoesNotChangeStockAndBlocksReuse()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var stock = WarehouseStock.Create(warehouseA.Id, product1.Id, 10);
        uow.WarehouseStocks.Add(stock);

        var voucher = StockVoucher.Create("PX-REJECT", warehouseA.Id, VoucherType.Export, staffA.Id);
        voucher.AddItem(product1.Id, 4);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "reject-token-123";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var result = await service.RejectAsync(new RejectVoucherRequest(rawToken, "  Sai số lượng  "));

        // Assert
        Assert.Equal(VoucherStatus.Rejected, result.Status);
        Assert.Equal(VoucherStatus.Rejected, voucher.Status);
        Assert.Equal("Sai số lượng", result.RejectionReason);
        Assert.Equal(10, stock.Quantity);
        Assert.True(token.IsUsed);
        Assert.Equal(1, uow.CommitTransactionCount);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
    }

    [Fact]
    public async Task ApproveAsync_ExpiredToken_ThrowsBadRequest400()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        var voucher = StockVoucher.Create("PN-EXP", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher.AddItem(product1.Id, 5);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "expired-token";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddMinutes(5));
        typeof(ApprovalToken)
            .GetProperty(nameof(ApprovalToken.ExpiresAt))!
            .SetValue(token, DateTime.UtcNow.AddMinutes(-1));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));
    }

    [Fact]
    public async Task ApproveAsync_UnknownToken_ThrowsNotFound404()
    {
        // Arrange
        var (uow, _, _, _, _, accountant) = SeedTestData();
        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest("non-existent-token")));
    }

    [Fact]
    public async Task ApproveAsync_ConcurrencyConflictOnSave_RollsBackAndMapsTo409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, product1, _, staffA, accountant) = SeedTestData();
        uow.WarehouseStocks.Add(WarehouseStock.Create(warehouseA.Id, product1.Id, 10));
        uow.ThrowOnSaveChanges = () => new DbUpdateConcurrencyException("Simulated xmin conflict");

        var voucher = StockVoucher.Create("PX-CONC", warehouseA.Id, VoucherType.Export, staffA.Id);
        voucher.AddItem(product1.Id, 2);
        voucher.SubmitForApproval();
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        const string rawToken = "concurrency-token";
        var token = ApprovalToken.Create(
            voucher.Id,
            ComputeSha256Hex(rawToken),
            accountant.Email,
            DateTime.UtcNow.AddHours(24));
        uow.ApprovalTokens.Add(token);

        var service = CreateApprovalService(uow, accountant.Id, UserRole.Accountant);

        // Act
        var ex = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            service.ApproveAsync(new ApproveVoucherRequest(rawToken)));

        // Assert
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);

        var problem = await ExecuteGlobalExceptionHandlerAsync(ex);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    private static async Task<ProblemDetails> ExecuteGlobalExceptionHandlerAsync(Exception exception)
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
        httpContext.Request.Path = "/api/approvals/approve";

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
