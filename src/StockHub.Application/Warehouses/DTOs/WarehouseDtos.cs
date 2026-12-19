namespace StockHub.Application.Warehouses.DTOs;

public sealed record WarehouseResponse(
    Guid Id,
    string Code,
    string Name,
    string Address,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateWarehouseRequest(
    string Code,
    string Name,
    string Address);

public sealed record UpdateWarehouseRequest(
    string Name,
    string Address);

public sealed record UpdateWarehouseStatusRequest(bool IsActive);
