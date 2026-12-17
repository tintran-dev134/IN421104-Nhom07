using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;

namespace StockHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// Triển khai GenericRepository&lt;T&gt; trên EF Core cho mọi entity trong hệ thống.
/// Không gọi SaveChangesAsync bên trong repository; mọi thay đổi được lưu qua EfUnitOfWork.
/// </summary>
public class GenericRepository<T> : IGenericRepository<T> where T : class
{
    private readonly StockHubDbContext _dbContext;
    private readonly DbSet<T> _dbSet;

    public GenericRepository(StockHubDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _dbSet = _dbContext.Set<T>();
    }

    public IQueryable<T> Query(bool asNoTracking = true)
        => asNoTracking ? _dbSet.AsNoTracking() : _dbSet;

    public Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _dbSet.FindAsync([id], cancellationToken).AsTask();
    }

    public Task<T?> GetByIdAsync(CancellationToken cancellationToken, params object[] keyValues)
    {
        ArgumentNullException.ThrowIfNull(keyValues);
        return _dbSet.FindAsync(keyValues, cancellationToken).AsTask();
    }

    public Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Query(asNoTracking).FirstOrDefaultAsync(predicate, cancellationToken);
    }

    public async Task<IReadOnlyList<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default)
    {
        IQueryable<T> source = Query(asNoTracking);
        if (predicate is not null)
        {
            source = source.Where(predicate);
        }

        return await source.ToListAsync(cancellationToken);
    }

    public Task<bool> AnyAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _dbSet.AsNoTracking().AnyAsync(predicate, cancellationToken);
    }

    public Task<int> CountAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<T> source = _dbSet.AsNoTracking();
        return predicate is null
            ? source.CountAsync(cancellationToken)
            : source.CountAsync(predicate, cancellationToken);
    }

    public async Task<PagedResult<T>> GetPagedAsync(
        PaginationQuery query,
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        IQueryable<T> source = _dbSet.AsNoTracking();
        if (predicate is not null)
        {
            source = source.Where(predicate);
        }

        var totalCount = await source.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResult<T>.Empty(query.PageNumber, query.PageSize);
        }

        if (orderBy is not null)
        {
            source = orderBy(source);
        }

        var items = await source
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return PagedResult<T>.Create(items, totalCount, query.PageNumber, query.PageSize);
    }

    public Task AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return _dbSet.AddAsync(entity, cancellationToken).AsTask();
    }

    public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        return _dbSet.AddRangeAsync(entities, cancellationToken);
    }

    public void Update(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _dbSet.Update(entity);
    }

    public void Remove(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _dbSet.Remove(entity);
    }

    public void RemoveRange(IEnumerable<T> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        _dbSet.RemoveRange(entities);
    }
}
