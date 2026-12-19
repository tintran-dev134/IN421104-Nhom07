namespace StockHub.Application.Products.DTOs;

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    string Unit,
    decimal UnitPrice,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    string Unit,
    decimal UnitPrice);

public sealed record UpdateProductRequest(
    string Name,
    string Unit,
    decimal UnitPrice);

public sealed record UpdateProductStatusRequest(bool IsActive);
