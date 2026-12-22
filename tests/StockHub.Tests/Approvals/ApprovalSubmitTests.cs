using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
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

public sealed class ApprovalSubmitTests
{
    [Fact]
    public async Task SubmitForApprovalAsync_DraftVoucherWithItems_TransitionsToPendingApprovalAndStoresSha256Token()
    {
        // Arrange
        var (uow, warehouseA, _, product1, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-001", warehouseA.Id, VoucherType.Import, staffA.Id, "Test");
        voucher.AddItem(product1.Id, 10);
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);
        var request = new SubmitApprovalRequest(
            "Accountant@StockHub.Local",
            NotificationChannelType.Email,
            "https://app.stockhub.local/approvals");

        var beforeSubmit = DateTime.UtcNow;

        // Act
        var result = await service.SubmitForApprovalAsync(voucher.Id, request);

        // Assert
        Assert.Equal(voucher.Id, result.VoucherId);
        Assert.Equal("PN-001", result.VoucherCode);
        Assert.Equal(VoucherStatus.PendingApproval, result.Status);
        Assert.Equal(VoucherStatus.PendingApproval, voucher.Status);
        Assert.Equal("accountant@stockhub.local", result.AccountantEmail);
        Assert.Equal(NotificationChannelType.Email, result.Channel);
        Assert.Equal(1, uow.SaveChangesCount);

        var storedToken = Assert.Single(uow.ApprovalTokens);
        Assert.False(storedToken.IsUsed);
        Assert.Null(storedToken.UsedAt);
        Assert.Equal(voucher.Id, storedToken.StockVoucherId);
        Assert.Equal("accountant@stockhub.local", storedToken.AccountantEmail);
        Assert.InRange(storedToken.ExpiresAt, beforeSubmit.AddHours(23.9), DateTime.UtcNow.AddHours(24.1));

        var rawToken = ExtractRawToken(result.ApprovalLink);
        Assert.NotEqual(rawToken, storedToken.TokenHash);
        Assert.Equal(64, storedToken.TokenHash.Length);
        Assert.Equal(ComputeSha256Hex(rawToken), storedToken.TokenHash);

        var sentMessage = Assert.Single(spyChannel.SentMessages);
        Assert.Equal(voucher.Id, sentMessage.VoucherId);
        Assert.Equal(result.ApprovalLink, sentMessage.ApprovalLink);
        Assert.Equal("accountant@stockhub.local", sentMessage.AccountantEmail);
    }

    [Fact]
    public async Task SubmitForApprovalAsync_MultipleSubmits_GeneratesUniqueTokenHashPerSubmission()
    {
        // Arrange
        var (uow, warehouseA, _, product1, staffA, _) = SeedTestData();

        var voucher1 = StockVoucher.Create("PN-101", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher1.AddItem(product1.Id, 5);
        var voucher2 = StockVoucher.Create("PN-102", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher2.AddItem(product1.Id, 8);
        uow.Vouchers.AddRange([voucher1, voucher2]);
        uow.VoucherItems.AddRange(voucher1.Items);
        uow.VoucherItems.AddRange(voucher2.Items);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.InApp);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act
        var res1 = await service.SubmitForApprovalAsync(
            voucher1.Id,
            new SubmitApprovalRequest("ketoan@stockhub.local", NotificationChannelType.InApp));
        var res2 = await service.SubmitForApprovalAsync(
            voucher2.Id,
            new SubmitApprovalRequest("ketoan@stockhub.local", NotificationChannelType.InApp));

        // Assert
        Assert.Equal(2, uow.ApprovalTokens.Count);
        Assert.NotEqual(uow.ApprovalTokens[0].TokenHash, uow.ApprovalTokens[1].TokenHash);
        Assert.NotEqual(ExtractRawToken(res1.ApprovalLink), ExtractRawToken(res2.ApprovalLink));
    }

    [Fact]
    public async Task SubmitForApprovalAsync_StaffUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id);
        voucherInB.AddItem(product1.Id, 3);
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.AddRange(voucherInB.Items);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SubmitForApprovalAsync(
                voucherInB.Id,
                new SubmitApprovalRequest("ketoan@stockhub.local")));

        Assert.Equal(VoucherStatus.Draft, voucherInB.Status);
        Assert.Empty(uow.ApprovalTokens);
        Assert.Empty(spyChannel.SentMessages);
    }

    [Theory]
    [InlineData(VoucherStatus.PendingApproval)]
    [InlineData(VoucherStatus.Approved)]
    [InlineData(VoucherStatus.Rejected)]
    public async Task SubmitForApprovalAsync_NonDraftVoucher_ThrowsConflict(VoucherStatus nonDraftStatus)
    {
        // Arrange
        var (uow, warehouseA, _, product1, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-200", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher.AddItem(product1.Id, 4);

        if (nonDraftStatus == VoucherStatus.PendingApproval)
        {
            voucher.SubmitForApproval();
        }
        else if (nonDraftStatus == VoucherStatus.Approved)
        {
            voucher.SubmitForApproval();
            voucher.Approve(Guid.NewGuid(), DateTime.UtcNow);
        }
        else if (nonDraftStatus == VoucherStatus.Rejected)
        {
            voucher.SubmitForApproval();
            voucher.Reject(Guid.NewGuid(), "Invalid", DateTime.UtcNow);
        }

        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.SubmitForApprovalAsync(
                voucher.Id,
                new SubmitApprovalRequest("ketoan@stockhub.local")));

        Assert.Empty(uow.ApprovalTokens);
        Assert.Empty(spyChannel.SentMessages);
    }

    [Fact]
    public async Task SubmitForApprovalAsync_EmptyVoucher_ThrowsBadRequest()
    {
        // Arrange
        var (uow, warehouseA, _, _, staffA, _) = SeedTestData();
        var emptyVoucher = StockVoucher.Create("PN-EMPTY", warehouseA.Id, VoucherType.Import, staffA.Id);
        uow.Vouchers.Add(emptyVoucher);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SubmitForApprovalAsync(
                emptyVoucher.Id,
                new SubmitApprovalRequest("ketoan@stockhub.local")));

        Assert.Equal(VoucherStatus.Draft, emptyVoucher.Status);
        Assert.Empty(uow.ApprovalTokens);
    }

    [Fact]
    public async Task SubmitForApprovalAsync_MissingVoucher_ThrowsNotFound()
    {
        // Arrange
        var (uow, _, _, _, staffA, _) = SeedTestData();
        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.SubmitForApprovalAsync(
                Guid.NewGuid(),
                new SubmitApprovalRequest("ketoan@stockhub.local")));
    }

    [Fact]
    public async Task SubmitForApprovalAsync_InvalidEmail_ThrowsBadRequest()
    {
        // Arrange
        var (uow, warehouseA, _, product1, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-300", warehouseA.Id, VoucherType.Import, staffA.Id);
        voucher.AddItem(product1.Id, 2);
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var spyChannel = new SpyNotificationChannel(NotificationChannelType.Email);
        var service = CreateApprovalService(uow, staffA.Id, UserRole.Staff, spyChannel);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SubmitForApprovalAsync(
                voucher.Id,
                new SubmitApprovalRequest("not-an-email")));
    }

    private static string ExtractRawToken(string approvalLink)
    {
        var uri = new Uri(approvalLink);
        var query = uri.Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0] == "token")
            {
                return Uri.UnescapeDataString(kv[1]);
            }
        }

        throw new InvalidOperationException($"Token query parameter not found in '{approvalLink}'.");
    }

    private static string ComputeSha256Hex(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static ApprovalService CreateApprovalService(
        InMemoryApprovalUnitOfWork uow,
        Guid userId,
        UserRole role,
        SpyNotificationChannel channel)
    {
        var currentUser = new FakeCurrentUserService(userId, role);
        var accessService = new WarehouseAccessService(currentUser, uow);
        var factory = new NotificationChannelFactory([channel]);
        var strategyResolver = new StockAdjustmentStrategyResolver(
        [
            new ImportStockStrategy(),
            new ExportStockStrategy()
        ]);

        return new ApprovalService(
            uow,
            currentUser,
            accessService,
            factory,
            strategyResolver,
            NullLogger<ApprovalService>.Instance);
    }

    private static (
        InMemoryApprovalUnitOfWork Uow,
        Warehouse WarehouseA,
        Warehouse WarehouseB,
        Product Product1,
        User StaffA,
        User StaffB) SeedTestData()
    {
        var uow = new InMemoryApprovalUnitOfWork();

        var warehouseA = Warehouse.Create("WH-A", "Kho A", "HCM");
        var warehouseB = Warehouse.Create("WH-B", "Kho B", "HN");
        var product1 = Product.Create("SKU-01", "Sản phẩm 1", "Cái");
        var staffA = User.Create("staffa", "staffa@stockhub.local", "hash", "Staff A", UserRole.Staff);
        var staffB = User.Create("staffb", "staffb@stockhub.local", "hash", "Staff B", UserRole.Staff);

        uow.Warehouses.AddRange([warehouseA, warehouseB]);
        uow.Products.Add(product1);
        uow.Users.AddRange([staffA, staffB]);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffA.Id, warehouseA.Id));
        uow.UserWarehouses.Add(UserWarehouse.Create(staffB.Id, warehouseB.Id));

        return (uow, warehouseA, warehouseB, product1, staffA, staffB);
    }

    private sealed class SpyNotificationChannel : INotificationChannel
    {
        public SpyNotificationChannel(NotificationChannelType channelType)
        {
            ChannelType = channelType;
        }

        public NotificationChannelType ChannelType { get; }
        public List<ApprovalNotificationMessage> SentMessages { get; } = [];

        public Task SendApprovalLinkAsync(
            ApprovalNotificationMessage message,
            CancellationToken cancellationToken = default)
        {
            SentMessages.Add(message);
            return Task.CompletedTask;
        }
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
        public List<UserWarehouse> UserWarehouses { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<Product> Products { get; } = [];
        public List<User> Users { get; } = [];
        public int SaveChangesCount { get; private set; }

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(StockVoucher)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucher>(Vouchers, x => x.Id);
            if (typeof(T) == typeof(StockVoucherItem)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucherItem>(VoucherItems, x => x.Id);
            if (typeof(T) == typeof(ApprovalToken)) return (IGenericRepository<T>)(object)new InMemoryRepo<ApprovalToken>(ApprovalTokens, x => x.Id);
            if (typeof(T) == typeof(UserWarehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, x => x.WarehouseId);
            if (typeof(T) == typeof(Warehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, x => x.Id);
            if (typeof(T) == typeof(Product)) return (IGenericRepository<T>)(object)new InMemoryRepo<Product>(Products, x => x.Id);
            if (typeof(T) == typeof(User)) return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, x => x.Id);
            throw new NotSupportedException(typeof(T).Name);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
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
