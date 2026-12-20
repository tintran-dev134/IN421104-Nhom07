using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.API.Controllers;
using StockHub.API.Middlewares;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Users.Services;
using StockHub.Application.Vouchers.DTOs;
using StockHub.Application.Vouchers.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Vouchers;

public sealed class VoucherServiceTests
{
    [Fact]
    public async Task CreateAsync_StaffWithAssignedWarehouse_CreatesDraftVoucherWithItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            "  Nhập hàng đầu tuần  ",
            [
                new VoucherItemRequest(product1.Id, 10),
                new VoucherItemRequest(product2.Id, 5)
            ]);

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        Assert.Equal(VoucherStatus.Draft, result.Status);
        Assert.Equal(VoucherType.Import, result.Type);
        Assert.Equal(warehouseA.Id, result.WarehouseId);
        Assert.Equal(staffA.Id, result.CreatedBy);
        Assert.Equal("Nhập hàng đầu tuần", result.Note);
        Assert.Equal(2, result.Items.Count);
        Assert.Single(uow.Vouchers);
        Assert.Equal(2, uow.VoucherItems.Count);
    }

    [Fact]
    public async Task CreateAsync_StaffUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var request = new CreateVoucherRequest(
            warehouseB.Id,
            VoucherType.Import,
            "IDOR attempt",
            [new VoucherItemRequest(product1.Id, 3)]);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(request));
        Assert.Empty(uow.Vouchers);
    }

    [Fact]
    public async Task GetByIdAsync_StaffAccessingVoucherInUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id, "Kho B");
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucherInB.Id, product1.Id, 4));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByIdAsync(voucherInB.Id));
    }

    [Fact]
    public async Task GetVouchersAsync_StaffWithoutWarehouseFilter_ReturnsOnlyAssignedWarehousesAndPaginates()
    {
        // Arrange
        var (uow, warehouseA, warehouseB, product1, _, staffA, staffB) = SeedTestData();

        var vA1 = StockVoucher.Create("PN-A-001", warehouseA.Id, VoucherType.Import, staffA.Id);
        var vA2 = StockVoucher.Create("PX-A-002", warehouseA.Id, VoucherType.Export, staffA.Id);
        var vB1 = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.AddRange([vA1, vA2, vB1]);
        uow.VoucherItems.Add(StockVoucherItem.Create(vA1.Id, product1.Id, 2));
        uow.VoucherItems.Add(StockVoucherItem.Create(vA2.Id, product1.Id, 1));
        uow.VoucherItems.Add(StockVoucherItem.Create(vB1.Id, product1.Id, 5));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var query = new VoucherQuery { PageNumber = 1, PageSize = 1, SortBy = "vouchercode" };

        // Act
        var page = await service.GetVouchersAsync(query);

        // Assert
        Assert.Equal(2, page.TotalCount);
        Assert.Single(page.Items);
        Assert.All(page.Items, item => Assert.Equal(warehouseA.Id, item.WarehouseId));
    }

    [Fact]
    public async Task GetVouchersAsync_StaffFilteringUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, _, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetVouchersAsync(new VoucherQuery { WarehouseId = warehouseB.Id }));
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Accountant)]
    public async Task GetVouchersAsync_ManagerOrAccountant_CanViewAllWarehouses(UserRole role)
    {
        // Arrange
        var (uow, warehouseA, warehouseB, _, _, staffA, staffB) = SeedTestData();
        uow.Vouchers.Add(StockVoucher.Create("PN-A-001", warehouseA.Id, VoucherType.Import, staffA.Id));
        uow.Vouchers.Add(StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id));

        var service = CreateVoucherService(uow, Guid.NewGuid(), role);

        // Act
        var page = await service.GetVouchersAsync(new VoucherQuery());

        // Assert
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task UpdateAsync_DraftVoucher_UpdatesNoteAndItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-DRAFT-01", warehouseA.Id, VoucherType.Import, staffA.Id, "Old note");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 2));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var updateRequest = new UpdateVoucherRequest(
            "Updated note",
            [new VoucherItemRequest(product2.Id, 9)]);

        // Act
        var updated = await service.UpdateAsync(voucher.Id, updateRequest);

        // Assert
        Assert.Equal("Updated note", updated.Note);
        Assert.Single(updated.Items);
        Assert.Equal(product2.Id, updated.Items[0].ProductId);
        Assert.Equal(9, updated.Items[0].Quantity);
        Assert.Single(uow.VoucherItems);
    }

    [Fact]
    public async Task UpdateAsync_StaffModifyingUnassignedWarehouseVoucher_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.Add(voucherInB);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.UpdateAsync(voucherInB.Id, new UpdateVoucherRequest("Hack", [new VoucherItemRequest(product1.Id, 1)])));
    }

    [Fact]
    public async Task DeleteAsync_DraftVoucher_RemovesVoucherAndItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-DRAFT-DEL", warehouseA.Id, VoucherType.Import, staffA.Id);
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 3));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act
        await service.DeleteAsync(voucher.Id);

        // Assert
        Assert.Empty(uow.Vouchers);
        Assert.Empty(uow.VoucherItems);
    }

    [Fact]
    public async Task UpdateAsync_ApprovedVoucher_ThrowsConflictAndPreservesData()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Original note");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(
                voucher.Id,
                new UpdateVoucherRequest("Tampered note", [new VoucherItemRequest(product2.Id, 99)])));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("Original note", voucher.Note);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Single(uow.VoucherItems);
        Assert.Equal(product1.Id, uow.VoucherItems[0].ProductId);
    }

    [Fact]
    public async Task DeleteAsync_ApprovedVoucher_ThrowsConflictAndPreservesData()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Locked");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(voucher.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Single(uow.Vouchers);
        Assert.Single(uow.VoucherItems);
    }

    [Fact]
    public async Task VouchersController_PutAndDeleteApprovedVoucher_MappedTo409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Approved");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var controller = new VouchersController(service);
        var exceptionHandler = CreateExceptionHandler();

        // Act 1: PUT Approved -> ConflictException -> 409 ProblemDetails
        var putException = await Assert.ThrowsAsync<ConflictException>(() =>
            controller.Update(
                voucher.Id,
                new UpdateVoucherRequest("New", [new VoucherItemRequest(product1.Id, 5)]),
                CancellationToken.None));

        var putProblem = await ExecuteExceptionHandlerAsync(exceptionHandler, "PUT", $"/api/vouchers/{voucher.Id}", putException);

        // Assert 1
        Assert.Equal(409, putProblem.Status);
        Assert.Equal("Conflict", putProblem.Title);

        // Act 2: DELETE Approved -> ConflictException -> 409 ProblemDetails
        var deleteException = await Assert.ThrowsAsync<ConflictException>(() =>
            controller.Delete(voucher.Id, CancellationToken.None));

        var deleteProblem = await ExecuteExceptionHandlerAsync(exceptionHandler, "DELETE", $"/api/vouchers/{voucher.Id}", deleteException);

        // Assert 2
        Assert.Equal(409, deleteProblem.Status);
        Assert.Equal("Conflict", deleteProblem.Title);
    }

    private static StockVoucher CreateApprovedVoucher(Guid warehouseId, Guid createdBy, Guid productId, string note)
    {
        var voucher = StockVoucher.Create("PN-APP-001", warehouseId, VoucherType.Import, createdBy, note);
        voucher.AddItem(productId, 5);
        voucher.SubmitForApproval();
        voucher.Approve(Guid.NewGuid(), DateTime.UtcNow);
        return voucher;
    }

    private static VoucherService CreateVoucherService(InMemoryVoucherUnitOfWork uow, Guid userId, UserRole role)
    {
        var currentUser = new FakeCurrentUserService(userId, role);
        var accessService = new WarehouseAccessService(currentUser, uow);
        return new VoucherService(uow, currentUser, accessService, NullLogger<VoucherService>.Instance);
    }

    private static (
        InMemoryVoucherUnitOfWork Uow,
        Warehouse WarehouseA,
        Warehouse WarehouseB,
        Product Product1,
        Product Product2,
        User StaffA,
        User StaffB) SeedTestData()
    {
        var uow = new InMemoryVoucherUnitOfWork();
        var warehouseA = Warehouse.Create("WH-A", "Kho A", "Hà Nội");
        var warehouseB = Warehouse.Create("WH-B", "Kho B", "TP.HCM");
        var product1 = Product.Create("SKU-01", "Sản phẩm 1", "Cái", 100_000m);
        var product2 = Product.Create("SKU-02", "Sản phẩm 2", "Hộp", 200_000m);
        var staffA = User.Create("staff_a", "hash", "Staff A", "staffa@stockhub.local", UserRole.Staff);
        var staffB = User.Create("staff_b", "hash", "Staff B", "staffb@stockhub.local", UserRole.Staff);

        uow.Warehouses.AddRange([warehouseA, warehouseB]);
        uow.Products.AddRange([product1, product2]);
        uow.Users.AddRange([staffA, staffB]);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffA.Id, warehouseA.Id));
        uow.UserWarehouses.Add(UserWarehouse.Create(staffB.Id, warehouseB.Id));

        return (uow, warehouseA, warehouseB, product1, product2, staffA, staffB);
    }

    private static GlobalExceptionHandler CreateExceptionHandler()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddProblemDetails();
        var provider = services.BuildServiceProvider();
        return new GlobalExceptionHandler(
            provider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance,
            new FakeHostEnvironment { EnvironmentName = Environments.Production });
    }

    private static async Task<ProblemDetails> ExecuteExceptionHandlerAsync(
        GlobalExceptionHandler handler,
        string method,
        string path,
        Exception exception)
    {
        var httpContext = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };
        httpContext.Request.Method = method;
        httpContext.Request.Path = path;

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        httpContext.Response.Body.Position = 0;

        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(problem);
        return problem!;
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

    private sealed class InMemoryVoucherUnitOfWork : IUnitOfWork
    {
        public List<StockVoucher> Vouchers { get; } = [];
        public List<StockVoucherItem> VoucherItems { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<Product> Products { get; } = [];
        public List<User> Users { get; } = [];
        public List<UserWarehouse> UserWarehouses { get; } = [];

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(StockVoucher)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucher>(Vouchers, x => x.Id);
            if (typeof(T) == typeof(StockVoucherItem)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucherItem>(VoucherItems, x => x.Id);
            if (typeof(T) == typeof(Warehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, x => x.Id);
            if (typeof(T) == typeof(Product)) return (IGenericRepository<T>)(object)new InMemoryRepo<Product>(Products, x => x.Id);
            if (typeof(T) == typeof(User)) return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, x => x.Id);
            if (typeof(T) == typeof(UserWarehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, x => x.WarehouseId);
            throw new NotSupportedException(typeof(T).Name);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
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
