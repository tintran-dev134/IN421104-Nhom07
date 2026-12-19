using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Products.DTOs;
using StockHub.Application.Products.Interfaces;
using StockHub.Domain.Entities;
using StockHub.Domain.Exceptions;

namespace StockHub.Application.Products.Services;

/// <summary>
/// Use Case quản lý danh mục sản phẩm với phân trang chuẩn và sort whitelist.
/// </summary>
public sealed class ProductService : IProductService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ProductService> _logger;

    public ProductService(IUnitOfWork unitOfWork, ILogger<ProductService> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResult<ProductResponse>> GetProductsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var keyword = query.Keyword?.Trim().ToLowerInvariant();
        Expression<Func<Product, bool>>? predicate = string.IsNullOrWhiteSpace(keyword)
            ? null
            : p => p.Sku.ToLower().Contains(keyword)
                   || p.Name.ToLower().Contains(keyword)
                   || p.Unit.ToLower().Contains(keyword);

        var orderBy = BuildOrderBy(query.SortBy, query.SortDescending);

        var paged = await _unitOfWork.Repository<Product>().GetPagedAsync(
            query,
            predicate,
            orderBy,
            cancellationToken);

        var items = paged.Items.Select(MapToResponse).ToList();
        return new PagedResult<ProductResponse>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<ProductResponse> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await _unitOfWork.Repository<Product>().GetByIdAsync(productId, cancellationToken)
            ?? throw new NotFoundException($"Product '{productId}' was not found.");

        return MapToResponse(product);
    }

    public async Task<ProductResponse> CreateAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Sku)
            || string.IsNullOrWhiteSpace(request.Name)
            || string.IsNullOrWhiteSpace(request.Unit))
        {
            throw new BadRequestException("Sku, Name, and Unit are required.");
        }

        if (request.UnitPrice < 0m)
        {
            throw new BadRequestException("UnitPrice cannot be negative.");
        }

        var normalizedSku = request.Sku.Trim().ToUpperInvariant();
        var exists = await _unitOfWork.Repository<Product>().AnyAsync(
            p => p.Sku == normalizedSku,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException($"Product SKU '{normalizedSku}' already exists.");
        }

        var product = Product.Create(normalizedSku, request.Name, request.Unit, request.UnitPrice);

        await _unitOfWork.Repository<Product>().AddAsync(product, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Product {ProductId} ({Sku}) created", product.Id, product.Sku);

        return MapToResponse(product);
    }

    public async Task<ProductResponse> UpdateAsync(
        Guid productId,
        UpdateProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Unit))
        {
            throw new BadRequestException("Name and Unit are required.");
        }

        if (request.UnitPrice < 0m)
        {
            throw new BadRequestException("UnitPrice cannot be negative.");
        }

        var product = await _unitOfWork.Repository<Product>().GetByIdAsync(productId, cancellationToken)
            ?? throw new NotFoundException($"Product '{productId}' was not found.");

        product.Update(request.Name, request.Unit, request.UnitPrice);
        _unitOfWork.Repository<Product>().Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Product {ProductId} updated", product.Id);

        return MapToResponse(product);
    }

    public async Task<ProductResponse> UpdateStatusAsync(
        Guid productId,
        UpdateProductStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var product = await _unitOfWork.Repository<Product>().GetByIdAsync(productId, cancellationToken)
            ?? throw new NotFoundException($"Product '{productId}' was not found.");

        product.SetActive(request.IsActive);
        _unitOfWork.Repository<Product>().Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Product {ProductId} status updated to {IsActive}", product.Id, request.IsActive);

        return MapToResponse(product);
    }

    internal static Func<IQueryable<Product>, IOrderedQueryable<Product>> BuildOrderBy(
        string? sortBy,
        bool sortDescending)
    {
        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "sku" => q => sortDescending
                ? q.OrderByDescending(x => x.Sku).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Sku).ThenBy(x => x.Id),
            "name" => q => sortDescending
                ? q.OrderByDescending(x => x.Name).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Name).ThenBy(x => x.Id),
            "unit" => q => sortDescending
                ? q.OrderByDescending(x => x.Unit).ThenBy(x => x.Id)
                : q.OrderBy(x => x.Unit).ThenBy(x => x.Id),
            "unitprice" => q => sortDescending
                ? q.OrderByDescending(x => x.UnitPrice).ThenBy(x => x.Id)
                : q.OrderBy(x => x.UnitPrice).ThenBy(x => x.Id),
            _ => q => sortDescending
                ? q.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : q.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
        };
    }

    private static ProductResponse MapToResponse(Product p)
        => new(p.Id, p.Sku, p.Name, p.Unit, p.UnitPrice, p.IsActive, p.CreatedAt, p.UpdatedAt);
}
