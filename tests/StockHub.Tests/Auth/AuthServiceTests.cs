using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockHub.Application.Auth.DTOs;
using StockHub.Application.Auth.Services;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;
using StockHub.Infrastructure.Security;

namespace StockHub.Tests;

public class AuthServiceTests
{
    private readonly Argon2PasswordHasher _passwordHasher = new();
    private readonly JwtTokenService _jwtTokenService = new(Options.Create(new JwtOptions
    {
        Issuer = "StockHub.API",
        Audience = "StockHub.Client",
        SecretKey = "StockHub-UnitTest-SecretKey-AtLeast32Chars!",
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    }));

    [Fact]
    public void Argon2PasswordHasher_HashAndVerify_WorksWithPhcFormat()
    {
        // Arrange
        const string password = "StockHub@123";

        // Act
        var hash = _passwordHasher.Hash(password);

        // Assert
        Assert.StartsWith("$argon2id$v=19$m=65536,t=4,p=2$", hash);
        Assert.True(_passwordHasher.Verify(password, hash));
        Assert.False(_passwordHasher.Verify("WrongPass@123", hash));
    }

    [Fact]
    public void JwtTokenService_GenerateAccessToken_ContainsSubAndRoleClaims()
    {
        // Arrange
        var user = User.Create("staff1", "staff1@stockhub.local", "Nhân viên 1", "hash", UserRole.Staff);

        // Act
        var token = _jwtTokenService.GenerateAccessToken(user);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        // Assert
        Assert.Equal(user.Id.ToString(), parsed.Subject);
        Assert.Contains(parsed.Claims, c => c.Type == "role" && c.Value == nameof(UserRole.Staff));
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_CreatesStaffUserAndIssuesTokens()
    {
        // Arrange
        var uow = new InMemoryUnitOfWork();
        var service = new AuthService(uow, _passwordHasher, _jwtTokenService, NullLogger<AuthService>.Instance);
        var request = new RegisterRequest("staff_new", "staff.new@stockhub.local", "Nguyễn Thủ Kho", "Pass@1234");

        // Act
        var response = await service.RegisterAsync(request);

        // Assert
        Assert.Equal(UserRole.Staff, response.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(response.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(response.RefreshToken));
        Assert.Equal(1, uow.SaveChangesCallCount);
        Assert.Single(uow.Users);
        Assert.Single(uow.RefreshTokens);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateUsername_ThrowsConflictException()
    {
        // Arrange
        var uow = new InMemoryUnitOfWork();
        uow.Users.Add(User.Create("staff1", "a@stockhub.local", "Staff 1", _passwordHasher.Hash("Pass@1234"), UserRole.Staff));
        var service = new AuthService(uow, _passwordHasher, _jwtTokenService, NullLogger<AuthService>.Instance);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.RegisterAsync(new RegisterRequest("staff1", "b@stockhub.local", "Staff 2", "Pass@1234")));
    }

    [Fact]
    public async Task LoginAsync_InvalidPassword_ThrowsUnauthorizedException()
    {
        // Arrange
        var uow = new InMemoryUnitOfWork();
        uow.Users.Add(User.Create("manager", "m@stockhub.local", "Manager", _passwordHasher.Hash("Correct@123"), UserRole.Manager));
        var service = new AuthService(uow, _passwordHasher, _jwtTokenService, NullLogger<AuthService>.Instance);

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LoginAsync(new LoginRequest("manager", "Wrong@123")));
    }

    [Fact]
    public async Task RefreshAsync_ValidToken_RotatesAndRevokesOldToken()
    {
        // Arrange
        var uow = new InMemoryUnitOfWork();
        var service = new AuthService(uow, _passwordHasher, _jwtTokenService, NullLogger<AuthService>.Instance);
        var registered = await service.RegisterAsync(
            new RegisterRequest("acc1", "acc1@stockhub.local", "Kế Toán", "Pass@1234"));

        // Act
        var refreshed = await service.RefreshAsync(new RefreshTokenRequest(registered.RefreshToken));

        // Assert
        Assert.NotEqual(registered.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(2, uow.RefreshTokens.Count);
        Assert.True(uow.RefreshTokens[0].IsRevoked);
        Assert.False(uow.RefreshTokens[1].IsRevoked);

        // Re-using revoked token must fail with 401
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.RefreshAsync(new RefreshTokenRequest(registered.RefreshToken)));
    }

    [Fact]
    public async Task LogoutAsync_ValidToken_RevokesRefreshToken()
    {
        // Arrange
        var uow = new InMemoryUnitOfWork();
        var service = new AuthService(uow, _passwordHasher, _jwtTokenService, NullLogger<AuthService>.Instance);
        var registered = await service.RegisterAsync(
            new RegisterRequest("staff_out", "out@stockhub.local", "Staff Out", "Pass@1234"));

        // Act
        await service.LogoutAsync(new LogoutRequest(registered.RefreshToken));

        // Assert
        Assert.True(uow.RefreshTokens[0].IsRevoked);
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.RefreshAsync(new RefreshTokenRequest(registered.RefreshToken)));
    }

    private sealed class InMemoryUnitOfWork : IUnitOfWork
    {
        public List<User> Users { get; } = new();
        public List<RefreshToken> RefreshTokens { get; } = new();
        public int SaveChangesCallCount { get; private set; }

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(User))
                return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, u => u.Id);
            if (typeof(T) == typeof(RefreshToken))
                return (IGenericRepository<T>)(object)new InMemoryRepo<RefreshToken>(RefreshTokens, r => r.Id);

            throw new NotSupportedException($"Repository for {typeof(T).Name} is not configured in test.");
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
