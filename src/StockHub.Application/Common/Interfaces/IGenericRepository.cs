using System.Linq.Expressions;
using StockHub.Application.Common.Pagination;

namespace StockHub.Application.Common.Interfaces;

/// <summary>
/// Repository tổng quát cho các thao tác truy vấn và thay đổi dữ liệu theo entity T.
/// Không tự gọi SaveChangesAsync để UnitOfWork kiểm soát transaction và lưu 1 lần.
/// </summary>
public interface IGenericRepository<T> where T : class
{
    IQueryable<T> Query(bool asNoTracking = true);

    Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default);

    Task<T?> GetByIdAsync(CancellationToken cancellationToken, params object[] keyValues);

    Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        bool asNoTracking = true,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task<PagedResult<T>> GetPagedAsync(
        PaginationQuery query,
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);

    void Update(T entity);

    void Remove(T entity);

    void RemoveRange(IEnumerable<T> entities);
}
