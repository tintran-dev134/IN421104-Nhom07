using StockHub.Application.Common.Pagination;
using StockHub.Application.Products.DTOs;

namespace StockHub.Application.Products.Interfaces;

public interface IProductService
{
    Task<PagedResult<ProductResponse>> GetProductsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default);

    Task<ProductResponse> GetByIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(
        Guid productId,
        UpdateProductRequest request,
        CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateStatusAsync(
        Guid productId,
        UpdateProductStatusRequest request,
        CancellationToken cancellationToken = default);
}
