using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using StockHub.Application.Auth.Interfaces;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Users.DTOs;
using StockHub.Application.Users.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Users.Services;

/// <summary>
/// Use Case quản lý tài khoản người dùng và gán quyền kho (UserWarehouses).
/// </summary>
public sealed class UserService : IUserService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ILogger<UserService> logger)
    {
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    public async Task<PagedResult<UserResponse>> GetUsersAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var keyword = query.Keyword?.Trim().ToLowerInvariant();
        Expression<Func<User, bool>>? predicate = string.IsNullOrWhiteSpace(keyword)
            ? null
            : u => u.Username.ToLower().Contains(keyword)
                   || u.Email.ToLower().Contains(keyword)
                   || u.FullName.ToLower().Contains(keyword);

        Func<IQueryable<User>, IOrderedQueryable<User>> orderBy = query.SortBy?.ToLowerInvariant() switch
        {
            "username" => q => query.SortDescending
                ? q.OrderByDescending(x => x.Username).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Username).ThenBy(x => x.Id),
            "email" => q => query.SortDescending
                ? q.OrderByDescending(x => x.Email).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Email).ThenBy(x => x.Id),
            _ => q => query.SortDescending
                ? q.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : q.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
        };

        var pagedUsers = await _unitOfWork.Repository<User>().GetPagedAsync(
            query,
            predicate,
            orderBy,
            cancellationToken);

        var userIds = pagedUsers.Items.Select(u => u.Id).ToList();
        var userWarehouses = userIds.Count == 0
            ? Array.Empty<UserWarehouse>()
            : await _unitOfWork.Repository<UserWarehouse>().ListAsync(
                uw => userIds.Contains(uw.UserId),
                asNoTracking: true,
                cancellationToken: cancellationToken);

        var warehouseLookup = userWarehouses
            .GroupBy(uw => uw.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(x => x.WarehouseId).ToList());

        var items = pagedUsers.Items
            .Select(u => MapToResponse(u, warehouseLookup.GetValueOrDefault(u.Id, [])))
            .ToList();

        return new PagedResult<UserResponse>(
            items,
            pagedUsers.TotalCount,
            pagedUsers.PageNumber,
            pagedUsers.PageSize);
    }

    public async Task<UserResponse> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _unitOfWork.Repository<User>().GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var warehouseIds = await GetUserWarehouseIdsAsync(userId, cancellationToken);
        return MapToResponse(user, warehouseIds);
    }

    public async Task<UserResponse> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedUsername = request.Username.Trim();
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var userRepo = _unitOfWork.Repository<User>();

        if (await userRepo.AnyAsync(u => u.Username == normalizedUsername, cancellationToken))
        {
            throw new ConflictException($"Username '{normalizedUsername}' is already taken.");
        }

        if (await userRepo.AnyAsync(u => u.Email == normalizedEmail, cancellationToken))
        {
            throw new ConflictException($"Email '{normalizedEmail}' is already registered.");
        }

        var passwordHash = _passwordHasher.Hash(request.Password);
        var user = User.Create(
            normalizedUsername,
            normalizedEmail,
            request.FullName,
            passwordHash,
            request.Role);

        await userRepo.AddAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Manager created user {UserId} with role {Role}", user.Id, user.Role);
        return MapToResponse(user, []);
    }

    public async Task<UserResponse> UpdateRoleAsync(
        Guid userId,
        UpdateUserRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userRepo = _unitOfWork.Repository<User>();
        var user = await userRepo.FirstOrDefaultAsync(
            u => u.Id == userId,
            asNoTracking: false,
            cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        user.ChangeRole(request.Role);
        userRepo.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated role for user {UserId} to {Role}", user.Id, user.Role);
        var warehouseIds = await GetUserWarehouseIdsAsync(userId, cancellationToken);
        return MapToResponse(user, warehouseIds);
    }

    public async Task<UserResponse> UpdateStatusAsync(
        Guid userId,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userRepo = _unitOfWork.Repository<User>();
        var user = await userRepo.FirstOrDefaultAsync(
            u => u.Id == userId,
            asNoTracking: false,
            cancellationToken: cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        user.SetActive(request.IsActive);
        userRepo.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated active status for user {UserId} to {IsActive}", user.Id, user.IsActive);
        var warehouseIds = await GetUserWarehouseIdsAsync(userId, cancellationToken);
        return MapToResponse(user, warehouseIds);
    }

    public async Task<UserResponse> AssignWarehousesAsync(
        Guid userId,
        AssignWarehousesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _unitOfWork.Repository<User>().GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var distinctWarehouseIds = request.WarehouseIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinctWarehouseIds.Count > 0)
        {
            var existingWarehouses = await _unitOfWork.Repository<Warehouse>().ListAsync(
                w => distinctWarehouseIds.Contains(w.Id),
                asNoTracking: true,
                cancellationToken: cancellationToken);

            if (existingWarehouses.Count != distinctWarehouseIds.Count)
            {
                throw new NotFoundException("One or more specified warehouses do not exist.");
            }
        }

        var uwRepo = _unitOfWork.Repository<UserWarehouse>();
        var currentAssignments = await uwRepo.ListAsync(
            uw => uw.UserId == userId,
            asNoTracking: false,
            cancellationToken: cancellationToken);

        var currentSet = currentAssignments.Select(uw => uw.WarehouseId).ToHashSet();
        var targetSet = distinctWarehouseIds.ToHashSet();

        var toRemove = currentAssignments.Where(uw => !targetSet.Contains(uw.WarehouseId)).ToList();
        if (toRemove.Count > 0)
        {
            uwRepo.RemoveRange(toRemove);
        }

        var toAdd = distinctWarehouseIds
            .Where(id => !currentSet.Contains(id))
            .Select(id => UserWarehouse.Create(userId, id))
            .ToList();

        if (toAdd.Count > 0)
        {
            await uwRepo.AddRangeAsync(toAdd, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Assigned {Count} warehouses to user {UserId}", distinctWarehouseIds.Count, userId);
        return MapToResponse(user, distinctWarehouseIds);
    }

    private async Task<IReadOnlyList<Guid>> GetUserWarehouseIdsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var assignments = await _unitOfWork.Repository<UserWarehouse>().ListAsync(
            uw => uw.UserId == userId,
            asNoTracking: true,
            cancellationToken: cancellationToken);

        return assignments.Select(uw => uw.WarehouseId).ToList();
    }

    private static UserResponse MapToResponse(User user, IReadOnlyList<Guid> warehouseIds) =>
        new(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.Role,
            user.IsActive,
            user.CreatedAt,
            warehouseIds);
}
