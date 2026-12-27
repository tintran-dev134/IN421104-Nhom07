using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;
using StockHub.Application.Inventory.Interfaces;
using StockHub.Domain.Exceptions;

namespace StockHub.Infrastructure.Persistence.Reports;

/// <summary>
/// Triển khai báo cáo tồn kho và lịch sử nhập/xuất bằng Dapper (PostgreSQL).
/// Toàn bộ tham số lọc được bind qua @Parameter và cột sắp xếp qua Whitelist chống SQL Injection.
/// </summary>
public sealed class DapperInventoryReportService : IInventoryReportService
{
    private static readonly IReadOnlyDictionary<string, string> SummarySortWhitelist =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["warehousecode"] = "w.\"Code\"",
            ["warehousename"] = "w.\"Name\"",
            ["productcount"] = "\"ProductCount\"",
            ["totalquantity"] = "\"TotalQuantity\"",
            ["totalstockvalue"] = "\"TotalStockValue\""
        };

    private static readonly IReadOnlyDictionary<string, string> HistorySortWhitelist =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["vouchercode"] = "v.\"VoucherCode\"",
            ["warehousecode"] = "w.\"Code\"",
            ["type"] = "v.\"Type\"",
            ["status"] = "v.\"Status\"",
            ["totalitems"] = "\"TotalItems\"",
            ["totalquantity"] = "\"TotalQuantity\"",
            ["createdat"] = "v.\"CreatedAt\"",
            ["approvedat"] = "v.\"ApprovedAt\""
        };

    private readonly string _connectionString;

    public DapperInventoryReportService(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    public async Task<PagedResult<InventorySummaryReportItem>> GetInventorySummaryReportAsync(
        InventorySummaryReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var keywordPattern = BuildLikePattern(query.Keyword);
        var orderByClause = ResolveSummaryOrderBy(query.SortBy, query.SortDescending);

        const string countSql = """
            SELECT COUNT(*)
            FROM "Warehouses" w
            WHERE (@WarehouseId::uuid IS NULL OR w."Id" = @WarehouseId::uuid)
              AND (@Keyword::text IS NULL OR w."Code" ILIKE @Keyword::text OR w."Name" ILIKE @Keyword::text);
            """;

        var dataSql = $"""
            SELECT
                w."Id" AS "WarehouseId",
                w."Code" AS "WarehouseCode",
                w."Name" AS "WarehouseName",
                COUNT(ws."Id")::int AS "ProductCount",
                COALESCE(SUM(ws."Quantity"), 0)::bigint AS "TotalQuantity",
                COALESCE(SUM(ws."Quantity" * p."UnitPrice"), 0)::numeric(18,2) AS "TotalStockValue"
            FROM "Warehouses" w
            LEFT JOIN "WarehouseStocks" ws ON ws."WarehouseId" = w."Id"
            LEFT JOIN "Products" p ON p."Id" = ws."ProductId"
            WHERE (@WarehouseId::uuid IS NULL OR w."Id" = @WarehouseId::uuid)
              AND (@Keyword::text IS NULL OR w."Code" ILIKE @Keyword::text OR w."Name" ILIKE @Keyword::text)
            GROUP BY w."Id", w."Code", w."Name"
            ORDER BY {orderByClause}
            LIMIT @Limit OFFSET @Offset;
            """;

        var parameters = new
        {
            query.WarehouseId,
            Keyword = keywordPattern,
            Limit = query.PageSize,
            Offset = query.Skip
        };

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var totalCount = await connection.QueryFirstOrDefaultAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));

        if (totalCount == 0)
        {
            return PagedResult<InventorySummaryReportItem>.Empty(query.PageNumber, query.PageSize);
        }

        var items = (await connection.QueryAsync<InventorySummaryReportItem>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).ToList();

        return PagedResult<InventorySummaryReportItem>.Create(
            items,
            totalCount,
            query.PageNumber,
            query.PageSize);
    }

    public async Task<PagedResult<VoucherHistoryReportItem>> GetVoucherHistoryReportAsync(
        VoucherHistoryReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.FromDate.HasValue && query.ToDate.HasValue && query.FromDate > query.ToDate)
        {
            throw new BadRequestException("FromDate cannot be greater than ToDate.");
        }

        var keywordPattern = BuildLikePattern(query.Keyword);
        var orderByClause = ResolveHistoryOrderBy(query.SortBy, query.SortDescending);
        var typeValue = query.Type?.ToString();
        var statusValue = query.Status?.ToString();

        const string countSql = """
            SELECT COUNT(*)
            FROM "StockVouchers" v
            INNER JOIN "Warehouses" w ON w."Id" = v."WarehouseId"
            WHERE (@WarehouseId::uuid IS NULL OR v."WarehouseId" = @WarehouseId::uuid)
              AND (@Type::text IS NULL OR v."Type" = @Type::text)
              AND (@Status::text IS NULL OR v."Status" = @Status::text)
              AND (@FromDate::timestamptz IS NULL OR v."CreatedAt" >= @FromDate::timestamptz)
              AND (@ToDate::timestamptz IS NULL OR v."CreatedAt" <= @ToDate::timestamptz)
              AND (@Keyword::text IS NULL OR v."VoucherCode" ILIKE @Keyword::text OR w."Code" ILIKE @Keyword::text OR w."Name" ILIKE @Keyword::text);
            """;

        var dataSql = $"""
            SELECT
                v."Id" AS "VoucherId",
                v."VoucherCode" AS "VoucherCode",
                w."Code" AS "WarehouseCode",
                w."Name" AS "WarehouseName",
                v."Type" AS "Type",
                v."Status" AS "Status",
                COUNT(vi."Id")::int AS "TotalItems",
                COALESCE(SUM(vi."Quantity"), 0)::bigint AS "TotalQuantity",
                v."CreatedAt" AS "CreatedAt",
                v."ApprovedAt" AS "ApprovedAt"
            FROM "StockVouchers" v
            INNER JOIN "Warehouses" w ON w."Id" = v."WarehouseId"
            LEFT JOIN "StockVoucherItems" vi ON vi."StockVoucherId" = v."Id"
            WHERE (@WarehouseId::uuid IS NULL OR v."WarehouseId" = @WarehouseId::uuid)
              AND (@Type::text IS NULL OR v."Type" = @Type::text)
              AND (@Status::text IS NULL OR v."Status" = @Status::text)
              AND (@FromDate::timestamptz IS NULL OR v."CreatedAt" >= @FromDate::timestamptz)
              AND (@ToDate::timestamptz IS NULL OR v."CreatedAt" <= @ToDate::timestamptz)
              AND (@Keyword::text IS NULL OR v."VoucherCode" ILIKE @Keyword::text OR w."Code" ILIKE @Keyword::text OR w."Name" ILIKE @Keyword::text)
            GROUP BY v."Id", v."VoucherCode", w."Code", w."Name", v."Type", v."Status", v."CreatedAt", v."ApprovedAt"
            ORDER BY {orderByClause}
            LIMIT @Limit OFFSET @Offset;
            """;

        var parameters = new
        {
            query.WarehouseId,
            Type = typeValue,
            Status = statusValue,
            query.FromDate,
            query.ToDate,
            Keyword = keywordPattern,
            Limit = query.PageSize,
            Offset = query.Skip
        };

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var totalCount = await connection.QueryFirstOrDefaultAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));

        if (totalCount == 0)
        {
            return PagedResult<VoucherHistoryReportItem>.Empty(query.PageNumber, query.PageSize);
        }

        var items = (await connection.QueryAsync<VoucherHistoryReportItem>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).ToList();

        return PagedResult<VoucherHistoryReportItem>.Create(
            items,
            totalCount,
            query.PageNumber,
            query.PageSize);
    }

    public static string ResolveSummaryOrderBy(string? sortBy, bool sortDescending)
    {
        var column = !string.IsNullOrWhiteSpace(sortBy)
                     && SummarySortWhitelist.TryGetValue(sortBy.Trim(), out var whitelisted)
            ? whitelisted
            : "w.\"Code\"";

        var direction = sortDescending ? "DESC" : "ASC";
        return $"{column} {direction}, w.\"Id\" ASC";
    }

    public static string ResolveHistoryOrderBy(string? sortBy, bool sortDescending)
    {
        var column = !string.IsNullOrWhiteSpace(sortBy)
                     && HistorySortWhitelist.TryGetValue(sortBy.Trim(), out var whitelisted)
            ? whitelisted
            : "v.\"CreatedAt\"";

        var direction = sortDescending ? "DESC" : "ASC";
        return $"{column} {direction}, v.\"Id\" ASC";
    }

    public static string? BuildLikePattern(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return null;
        }

        return $"%{keyword.Trim()}%";
    }
}
