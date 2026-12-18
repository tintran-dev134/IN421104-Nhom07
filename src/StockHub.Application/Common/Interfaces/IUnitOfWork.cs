namespace StockHub.Application.Common.Interfaces;

/// <summary>
/// Điều phối các repository và cam kết thay đổi dữ liệu trong 1 lần SaveChangesAsync.
/// </summary>
public interface IUnitOfWork
{
    IGenericRepository<T> Repository<T>() where T : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}
