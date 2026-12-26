using System.Linq.Expressions;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;
using StockHub.Application.Inventory.Services;
using StockHub.Application.Products.Services;
using StockHub.Application.Users.Services;
using StockHub.Application.Warehouses.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Application;

public sealed class PaginationAndSortWhitelistTests
{
    [Theory]
    [InlineData(-100, 10)]
    [InlineData(-1, 10)]
    [InlineData(0, 10)]
    [InlineData(1, 1)]
    [InlineData(25, 25)]
    [InlineData(50, 50)]
    [InlineData(51, 50)]
    [InlineData(100, 50)]
    [InlineData(int.MaxValue, 50)]
    public void PaginationQuery_PageSize_ShouldEnforceLowerAndMaxPageSize50Boundaries(
        int requestedPageSize,
        int expectedPageSize)
    {
        // Arrange & Act
        var query = new PaginationQuery { PageSize = requestedPageSize };

        // Assert
        Assert.Equal(expectedPageSize, query.PageSize);
    }

    [Theory]
    [InlineData(-5, 10, 10)]
    [InlineData(0, 10, 10)]
    [InlineData(51, 50, 50)]
    [InlineData(999, 50, 50)]
    public void PagedResult_Create_ShouldNormalizeOutOfRangePageSize(
        int requestedPageSize,
        int expectedPageSize,
        int expectedResultSize)
    {
        // Arrange & Act
        var result = PagedResult<string>.Create(["item"], totalCount: 100, pageNumber: 0, pageSize: requestedPageSize);

        // Assert
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(expectedPageSize, result.PageSize);
        Assert.Equal(expectedResultSize, result.PageSize);
    }

    [Theory]
    [InlineData("code", false, "WH-01", "WH-03")]
    [InlineData("CODE", true, "WH-03", "WH-01")]
    [InlineData("name", false, "WH-01", "WH-03")]
    [InlineData("address", true, "WH-03", "WH-01")]
    [InlineData("' OR 1=1 --", false, "WH-01", "WH-03")]
    [InlineData("NonExistentColumn", false, "WH-01", "WH-03")]
    public async Task WarehouseService_GetWarehousesAsync_SortWhitelistAndFallback_WorksSafely(
        string sortBy,
        bool desc,
        string expectedFirstCode,
        string expectedLastCode)
    {
        // Arrange
        var uow = new InMemoryPaginationUnitOfWork();
        uow.Warehouses.Add(Warehouse.Create("WH-02", "Kho B", "Địa chỉ B"));
        uow.Warehouses.Add(Warehouse.Create("WH-01", "Kho A", "Địa chỉ A"));
        uow.Warehouses.Add(Warehouse.Create("WH-03", "Kho C", "Địa chỉ C"));

        var service = new WarehouseService(uow, NullLogger<WarehouseService>.Instance);
        var query = new PaginationQuery
        {
            PageNumber = 1,
            PageSize = 50,
            SortBy = sortBy,
            SortDescending = desc
        };

        // Act
        var result = await service.GetWarehousesAsync(query);

        // Assert
        Assert.Equal(3, result.TotalCount);
        if (sortBy is "code" or "CODE" or "name" or "address")
        {
            Assert.Equal(expectedFirstCode, result.Items[0].Code);
            Assert.Equal(expectedLastCode, result.Items[^1].Code);
        }
        else
        {
            Assert.Equal(3, result.Items.Count);
        }
    }

    [Theory]
    [InlineData("sku", false, "SKU-01")]
    [InlineData("sku", true, "SKU-03")]
    [InlineData("unitprice", false, "SKU-01")]
    [InlineData("unitprice", true, "SKU-03")]
    [InlineData("'; DROP TABLE Products; --", false, null)]
    public async Task ProductService_GetProductsAsync_SortWhitelistAndFallback_WorksSafely(
        string sortBy,
        bool desc,
        string? expectedFirstSku)
    {
        // Arrange
        var uow = new InMemoryPaginationUnitOfWork();
        uow.Products.Add(Product.Create("SKU-02", "Sản phẩm B", "Cái", 200m));
        uow.Products.Add(Product.Create("SKU-01", "Sản phẩm A", "Cái", 100m));
        uow.Products.Add(Product.Create("SKU-03", "Sản phẩm C", "Cái", 300m));

        var service = new ProductService(uow, NullLogger<ProductService>.Instance);
        var query = new PaginationQuery
        {
            PageNumber = 1,
            PageSize = 50,
            SortBy = sortBy,
            SortDescending = desc
        };

        // Act
        var result = await service.GetProductsAsync(query);

        // Assert
        Assert.Equal(3, result.TotalCount);
        if (expectedFirstSku is not null)
        {
            Assert.Equal(expectedFirstSku, result.Items[0].Sku);
        }
    }

    [Theory]
    [InlineData("quantity", false, 5)]
    [InlineData("quantity", true, 30)]
    [InlineData("unknown_col; --", false, null)]
    public async Task InventoryService_GetStocksAsync_SortWhitelistAndFallback_WorksSafely(
        string sortBy,
        bool desc,
        int? expectedFirstQuantity)
    {
        // Arrange
        var wh = Warehouse.Create("WH-01", "Kho 1", "HN");
        var p1 = Product.Create("SKU-01", "SP 1", "Cái", 10m);
        var p2 = Product.Create("SKU-02", "SP 2", "Cái", 20m);
        var p3 = Product.Create("SKU-03", "SP 3", "Cái", 30m);

        var uow = new InMemoryPaginationUnitOfWork();
        uow.Warehouses.Add(wh);
        uow.Products.AddRange([p1, p2, p3]);
        uow.WarehouseStocks.AddRange([
            WarehouseStock.Create(wh.Id, p1.Id, 15),
            WarehouseStock.Create(wh.Id, p2.Id, 5),
            WarehouseStock.Create(wh.Id, p3.Id, 30)
        ]);

        var currentUser = new StubCurrentUserService(Guid.NewGuid(), UserRole.Manager);
        var accessService = new WarehouseAccessService(currentUser, uow);
        var service = new InventoryService(uow, currentUser, accessService);

        var query = new InventoryStockQuery
        {
            PageNumber = 1,
            PageSize = 100, // Clamps to 50
            SortBy = sortBy,
            SortDescending = desc
        };

        // Act
        var result = await service.GetStocksAsync(query);

        // Assert
        Assert.Equal(50, result.PageSize);
        Assert.Equal(3, result.TotalCount);
        if (expectedFirstQuantity.HasValue)
        {
            Assert.Equal(expectedFirstQuantity.Value, result.Items[0].Quantity);
        }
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

    private sealed class InMemoryPaginationUnitOfWork : IUnitOfWork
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
            if (predicate is not null) query = query.Where(predicate);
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
            if (predicate is not null) source = source.Where(predicate);
            var totalCount = source.Count();
            if (totalCount == 0) return Task.FromResult(PagedResult<T>.Empty(query.PageNumber, query.PageSize));
            if (orderBy is not null) source = orderBy(source);
            var items = source.Skip(query.Skip).Take(query.PageSize).ToList();
            return Task.FromResult(PagedResult<T>.Create(items, totalCount, query.PageNumber, query.PageSize));
        }
        public Task AddAsync(T entity, CancellationToken cancellationToken = default) { _store.Add(entity); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default) { _store.AddRange(entities); return Task.CompletedTask; }
        public void Update(T entity) { }
        public void Remove(T entity) => _store.Remove(entity);
        public void RemoveRange(IEnumerable<T> entities)
        {
            foreach (var e in entities.ToList()) _store.Remove(e);
        }
    }
}
