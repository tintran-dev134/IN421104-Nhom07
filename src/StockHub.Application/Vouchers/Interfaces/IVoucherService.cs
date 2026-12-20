using StockHub.Application.Common.Pagination;
using StockHub.Application.Vouchers.DTOs;

namespace StockHub.Application.Vouchers.Interfaces;

/// <summary>
/// Use Case quản lý phiếu nhập/xuất kho (CRUD Draft, phân trang, lọc theo kho và kiểm soát IDOR).
/// </summary>
public interface IVoucherService
{
    Task<PagedResult<VoucherResponse>> GetVouchersAsync(
        VoucherQuery query,
        CancellationToken cancellationToken = default);

    Task<VoucherResponse> GetByIdAsync(
        Guid voucherId,
        CancellationToken cancellationToken = default);

    Task<VoucherResponse> CreateAsync(
        CreateVoucherRequest request,
        CancellationToken cancellationToken = default);

    Task<VoucherResponse> UpdateAsync(
        Guid voucherId,
        UpdateVoucherRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid voucherId,
        CancellationToken cancellationToken = default);
}
