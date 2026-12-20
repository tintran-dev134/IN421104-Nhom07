using StockHub.Application.Common.Pagination;
using StockHub.Domain.Enums;

namespace StockHub.Application.Vouchers.DTOs;

public sealed class VoucherQuery : PaginationQuery
{
    public Guid? WarehouseId { get; set; }
    public VoucherType? Type { get; set; }
    public VoucherStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public sealed record VoucherItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record CreateVoucherRequest(
    Guid WarehouseId,
    VoucherType Type,
    string? Note,
    IReadOnlyList<VoucherItemRequest> Items,
    string? VoucherCode = null);

public sealed record UpdateVoucherRequest(
    string? Note,
    IReadOnlyList<VoucherItemRequest> Items);

public sealed record VoucherItemResponse(
    Guid Id,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    string Unit,
    int Quantity);

public sealed record VoucherResponse(
    Guid Id,
    string VoucherCode,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    VoucherType Type,
    VoucherStatus Status,
    string? Note,
    string? RejectionReason,
    Guid CreatedBy,
    string CreatorUsername,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    Guid? ApprovedBy,
    DateTime? ApprovedAt,
    IReadOnlyList<VoucherItemResponse> Items);
