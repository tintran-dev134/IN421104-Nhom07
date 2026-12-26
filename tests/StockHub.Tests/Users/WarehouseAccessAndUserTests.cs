using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.API.Services;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Users.DTOs;
using StockHub.Application.Users.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;
using StockHub.Infrastructure.Security;

namespace StockHub.Tests;

public class WarehouseAccessAndUserTests
{
    [Fact]
    public async Task EnsureCanAccessWarehouseAsync_StaffWithAssignedWarehouse_Succeeds()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var warehouseA = Guid.NewGuid();
        var uow = new InMemoryUserUnitOfWork();
        uow.UserWarehouses.Add(UserWarehouse.Create(staffId, warehouseA));

        var currentUser = new FakeCurrentUserService(staffId, UserRole.Staff);
        var service = new WarehouseAccessService(currentUser, uow);

        // Act & Assert
        await service.EnsureCanAccessWarehouseAsync(warehouseA);
    }

    [Fact]
    public async Task EnsureCanAccessWarehouseAsync_StaffAccessingUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var warehouseA = Guid.NewGuid();
        var warehouseB = Guid.NewGuid();
        var uow = new InMemoryUserUnitOfWork();
        uow.UserWarehouses.Add(UserWarehouse.Create(staffId, warehouseA));

        var currentUser = new FakeCurrentUserService(staffId, UserRole.Staff);
        var service = new WarehouseAccessService(currentUser, uow);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.EnsureCanAccessWarehouseAsync(warehouseB));
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Accountant)]
    public async Task EnsureCanAccessWarehouseAsync_ManagerOrAccountant_CanAccessAnyWarehouse(UserRole role)
    {
        // Arrange
        var uow = new InMemoryUserUnitOfWork();
        var currentUser = new FakeCurrentUserService(Guid.NewGuid(), role);
        var service = new WarehouseAccessService(currentUser, uow);

        // Act & Assert
        await service.EnsureCanAccessWarehouseAsync(Guid.NewGuid());
    }

    [Fact]
    public void CurrentUserService_ReadsSubAndRoleFromJwtClaims()
    {
        // Arrange
        var expectedUserId = Guid.NewGuid();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("sub", expectedUserId.ToString()),
                    new Claim("role", nameof(UserRole.Staff))
                ],
                "Bearer"))
        };
        var accessor = new HttpContextAccessor { HttpContext = context };
        var service = new CurrentUserService(accessor);

        // Act
        var userId = service.GetRequiredUserId();
        var role = service.GetRequiredRole();

        // Assert
        Assert.True(service.IsAuthenticated);
        Assert.Equal(expectedUserId, userId);
        Assert.Equal(UserRole.Staff, role);
    }

    [Fact]
    public void CurrentUserService_MissingClaims_ThrowsUnauthorized()
    {
        // Arrange
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var service = new CurrentUserService(accessor);

        // Act & Assert
        Assert.Throws<UnauthorizedException>(() => service.GetRequiredUserId());
        Assert.Throws<UnauthorizedException>(() => service.GetRequiredRole());
    }

    [Fact]
    public async Task AssignWarehousesAsync_ValidWarehouses_ReplacesUserAssignments()
    {
        // Arrange
        var hasher = new Argon2PasswordHasher();
        var uow = new InMemoryUserUnitOfWork();
        var user = User.Create("staff_hn", "hn@stockhub.local", "Thủ Kho HN", hasher.Hash("Pass@1234"), UserRole.Staff);
        var wh1 = Warehouse.Create("WH-01", "Kho 1", "Hà Nội");
        var wh2 = Warehouse.Create("WH-02", "Kho 2", "TP.HCM");

        uow.Users.Add(user);
        uow.Warehouses.AddRange([wh1, wh2]);
        uow.UserWarehouses.Add(UserWarehouse.Create(user.Id, wh1.Id));

        var service = new UserService(uow, hasher, NullLogger<UserService>.Instance);

        // Act
        var result = await service.AssignWarehousesAsync(user.Id, new AssignWarehousesRequest([wh2.Id]));

        // Assert
        Assert.Single(result.WarehouseIds);
        Assert.Contains(wh2.Id, result.WarehouseIds);
        Assert.Single(uow.UserWarehouses);
        Assert.Equal(wh2.Id, uow.UserWarehouses[0].WarehouseId);
        Assert.Equal(1, uow.SaveChangesCallCount);
    }

    [Fact]
    public async Task AssignWarehousesAsync_UnknownWarehouse_ThrowsNotFound()
    {
        // Arrange
        var hasher = new Argon2PasswordHasher();
        var uow = new InMemoryUserUnitOfWork();
        var user = User.Create("staff_hn", "hn@stockhub.local", "Thủ Kho HN", hasher.Hash("Pass@1234"), UserRole.Staff);
        uow.Users.Add(user);

        var service = new UserService(uow, hasher, NullLogger<UserService>.Instance);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AssignWarehousesAsync(user.Id, new AssignWarehousesRequest([Guid.NewGuid()])));
    }

    [Fact]
    public async Task EnsureCanAccessWarehouseAsync_EmptyWarehouseId_ThrowsBadRequest()
    {
        // Arrange
        var uow = new InMemoryUserUnitOfWork();
        var currentUser = new FakeCurrentUserService(Guid.NewGuid(), UserRole.Staff);
        var service = new WarehouseAccessService(currentUser, uow);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.EnsureCanAccessWarehouseAsync(Guid.Empty));
    }

    [Fact]
    public void CurrentUserService_ReadsFallbackStandardNameIdentifierAndRoleClaims()
    {
        // Arrange
        var expectedId = Guid.NewGuid();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, expectedId.ToString()),
                    new Claim(ClaimTypes.Role, nameof(UserRole.Accountant))
                ],
                "Bearer"))
        };
        var service = new CurrentUserService(new HttpContextAccessor { HttpContext = context });

        // Act
        var userId = service.GetRequiredUserId();
        var role = service.GetRequiredRole();

        // Assert
        Assert.Equal(expectedId, userId);
        Assert.Equal(UserRole.Accountant, role);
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

    private sealed class InMemoryUserUnitOfWork : IUnitOfWork
    {
        public List<User> Users { get; } = new();
        public List<Warehouse> Warehouses { get; } = new();
        public List<UserWarehouse> UserWarehouses { get; } = new();
        public int SaveChangesCallCount { get; private set; }

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(User))
                return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, u => u.Id);
            if (typeof(T) == typeof(Warehouse))
                return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, w => w.Id);
            if (typeof(T) == typeof(UserWarehouse))
                return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, _ => Guid.Empty);

            throw new NotSupportedException($"Repository for {typeof(T).Name} is not configured.");
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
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
            => keyValues.Length == 1 ? GetByIdAsync(keyValues[0], cancellationToken) : Task.FromResult<T?>(null);

        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, bool asNoTracking = true, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().FirstOrDefault(predicate));

        public Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<T>>(predicate is null ? _items.ToList() : _items.AsQueryable().Where(predicate).ToList());

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().Any(predicate));

        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => Task.FromResult(predicate is null ? _items.Count : _items.AsQueryable().Count(predicate));

        public Task<PagedResult<T>> GetPagedAsync(PaginationQuery query, Expression<Func<T, bool>>? predicate = null, Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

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
            foreach (var e in entities.ToList()) _items.Remove(e);
        }
    }
}
