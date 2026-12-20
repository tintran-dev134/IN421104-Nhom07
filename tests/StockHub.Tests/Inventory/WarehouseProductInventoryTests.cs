using System.Linq.Expressions;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;
using StockHub.Application.Inventory.Services;
using StockHub.Application.Products.DTOs;
using StockHub.Application.Products.Services;
using StockHub.Application.Users.Services;
using StockHub.Application.Warehouses.DTOs;
using StockHub.Application.Warehouses.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Inventory;

public sealed class WarehouseProductInventoryTests
{
    [Fact]
    public async Task WarehouseService_CreateAsync_DuplicateCode_ThrowsConflict()
    {
        // Arrange
        var uow = new InMemoryInventoryUnitOfWork();
        uow.Warehouses.Add(Warehouse.Create("WH-HN-01", "Kho Hà Nội", "Hà Nội"));
        var service = new WarehouseService(uow, NullLogger<WarehouseService>.Instance);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(new CreateWarehouseRequest("wh-hn-01", "Kho 2", "HCM")));
    }

    [Fact]
    public async Task WarehouseService_GetWarehousesAsync_UnknownSortColumn_FallbacksSafelyAndCapsPageSize()
    {
        // Arrange
        var uow = new InMemoryInventoryUnitOfWork();
        for (var i = 1; i <= 5; i++)
        {
            uow.Warehouses.Add(Warehouse.Create($"WH-{i:00}", $"Kho {i}", $"Địa chỉ {i}"));
        }

        var service = new WarehouseService(uow, NullLogger<WarehouseService>.Instance);
        var query = new PaginationQuery
        {
            PageNumber = 1,
            PageSize = 200, // Should clamp to MaxPageSize = 50
            SortBy = "'; DROP TABLE Warehouses; --",
            SortDescending = false
        };

        // Act
        var result = await service.GetWarehousesAsync(query);

        // Assert
        Assert.Equal(50, result.PageSize);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(5, result.Items.Count);
    }

    [Fact]
    public async Task ProductService_CreateAsync_DuplicateSku_ThrowsConflict()
    {
        // Arrange
        var uow = new InMemoryInventoryUnitOfWork();
        uow.Products.Add(Product.Create("SKU-001", "Laptop", "Chiếc", 10_000_000m));
        var service = new ProductService(uow, NullLogger<ProductService>.Instance);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(new CreateProductRequest("sku-001", "Laptop 2", "Chiếc", 12_000_000m)));
    }

    [Fact]
    public async Task ProductService_GetProductsAsync_FilterAndSortByUnitPriceDesc_ReturnsOrderedPage()
    {
        // Arrange
        var uow = new InMemoryInventoryUnitOfWork();
        uow.Products.Add(Product.Create("SKU-A", "Bàn phím A", "Cái", 500_000m));
        uow.Products.Add(Product.Create("SKU-B", "Bàn phím B", "Cái", 1_500_000m));
        uow.Products.Add(Product.Create("SKU-C", "Chuột C", "Cái", 900_000m));

        var service = new ProductService(uow, NullLogger<ProductService>.Instance);
        var query = new PaginationQuery
        {
            Keyword = "Bàn phím",
            SortBy = "unitprice",
            SortDescending = true,
            PageNumber = 1,
            PageSize = 10
        };

        // Act
        var result = await service.GetProductsAsync(query);

        // Assert
        Assert.Equal(2, result.TotalCount);
        Assert.Equal("SKU-B", result.Items[0].Sku);
        Assert.Equal("SKU-A", result.Items[1].Sku);
    }

    [Fact]
    public async Task InventoryService_GetStocksAsync_StaffWithoutWarehouseFilter_ReturnsOnlyAssignedWarehouses()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var whA = Warehouse.Create("WH-A", "Kho A", "HN");
        var whB = Warehouse.Create("WH-B", "Kho B", "HCM");
        var prod = Product.Create("SKU-1", "Sản phẩm 1", "Cái", 100m);

        var uow = new InMemoryInventoryUnitOfWork();
        uow.Warehouses.AddRange([whA, whB]);
        uow.Products.Add(prod);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffId, whA.Id));
        uow.WarehouseStocks.Add(WarehouseStock.Create(whA.Id, prod.Id, 20));
        uow.WarehouseStocks.Add(WarehouseStock.Create(whB.Id, prod.Id, 50));

        var currentUser = new StubCurrentUserService(staffId, UserRole.Staff);
        var accessService = new WarehouseAccessService(currentUser, uow);
        var service = new InventoryService(uow, currentUser, accessService);

        // Act
        var result = await service.GetStocksAsync(new InventoryStockQuery());

        // Assert
        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(whA.Id, result.Items[0].WarehouseId);
        Assert.Equal(20, result.Items[0].Quantity);
    }

    [Fact]
    public async Task InventoryService_GetStocksAsync_StaffRequestingUnassignedWarehouse_ThrowsForbidden()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var whA = Warehouse.Create("WH-A", "Kho A", "HN");
        var whB = Warehouse.Create("WH-B", "Kho B", "HCM");

        var uow = new InMemoryInventoryUnitOfWork();
        uow.Warehouses.AddRange([whA, whB]);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffId, whA.Id));

        var currentUser = new StubCurrentUserService(staffId, UserRole.Staff);
        var accessService = new WarehouseAccessService(currentUser, uow);
        var service = new InventoryService(uow, currentUser, accessService);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetStocksAsync(new InventoryStockQuery { WarehouseId = whB.Id }));
    }

    private sealed class StubCurrentUserService : ICurrentUserService
    {
        public StubCurrentUserService(Guid userId, UserRole role)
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

    private sealed class InMemoryInventoryUnitOfWork : IUnitOfWork
    {
        public List<Warehouse> Warehouses { get; } = [];
        public List<Product> Products { get; } = [];
        public List<UserWarehouse> UserWarehouses { get; } = [];
        public List<WarehouseStock> WarehouseStocks { get; } = [];

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(Warehouse))
                return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, w => w.Id);
            if (typeof(T) == typeof(Product))
                return (IGenericRepository<T>)(object)new InMemoryRepo<Product>(Products, p => p.Id);
            if (typeof(T) == typeof(UserWarehouse))
                return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, uw => uw.UserId);
            if (typeof(T) == typeof(WarehouseStock))
                return (IGenericRepository<T>)(object)new InMemoryRepo<WarehouseStock>(WarehouseStocks, ws => ws.Id);

            throw new NotSupportedException($"Unsupported entity type {typeof(T).Name}");
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryRepo<T> : IGenericRepository<T> where T : class
    {
        private readonly List<T> _store;
        private readonly Func<T, object> _idSelector;

        public InMemoryRepo(List<T> store, Func<T, object> idSelector)
        {
            _store = store;
            _idSelector = idSelector;
        }

        public IQueryable<T> Query(bool asNoTracking = true) => _store.AsQueryable();

        public Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
            => Task.FromResult(_store.FirstOrDefault(x => Equals(_idSelector(x), id)));

        public Task<T?> GetByIdAsync(CancellationToken cancellationToken, params object[] keyValues)
            => Task.FromResult(keyValues.Length == 1 ? _store.FirstOrDefault(x => Equals(_idSelector(x), keyValues[0])) : null);

        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, bool asNoTracking = true, CancellationToken cancellationToken = default)
            => Task.FromResult(_store.AsQueryable().FirstOrDefault(predicate));

        public Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
        {
            var query = _store.AsQueryable();
            if (predicate is not null)
                query = query.Where(predicate);
            return Task.FromResult<IReadOnlyList<T>>(query.ToList());
        }

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_store.AsQueryable().Any(predicate));

        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
        {
            var query = _store.AsQueryable();
            return Task.FromResult(predicate is null ? query.Count() : query.Count(predicate));
        }

        public Task<PagedResult<T>> GetPagedAsync(
            PaginationQuery query,
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken cancellationToken = default)
        {
            var source = _store.AsQueryable();
            if (predicate is not null)
                source = source.Where(predicate);

            var totalCount = source.Count();
            if (totalCount == 0)
                return Task.FromResult(PagedResult<T>.Empty(query.PageNumber, query.PageSize));

            if (orderBy is not null)
                source = orderBy(source);

            var items = source.Skip(query.Skip).Take(query.PageSize).ToList();
            return Task.FromResult(PagedResult<T>.Create(items, totalCount, query.PageNumber, query.PageSize));
        }

        public Task AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            _store.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
        {
            _store.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(T entity) { }
        public void Remove(T entity) => _store.Remove(entity);
        public void RemoveRange(IEnumerable<T> entities)
        {
            foreach (var e in entities.ToList())
                _store.Remove(e);
        }
    }
}
