using Microsoft.Extensions.Configuration;
using StockHub.Application.Inventory.DTOs;
using StockHub.Domain.Exceptions;
using StockHub.Infrastructure.Persistence.Reports;

namespace StockHub.Tests.Inventory;

public sealed class DapperInventoryReportTests
{
    [Theory]
    [InlineData("' OR 1=1 --", false, "w.\"Code\" ASC, w.\"Id\" ASC")]
    [InlineData("1; DROP TABLE \"Users\"; --", true, "w.\"Code\" DESC, w.\"Id\" ASC")]
    [InlineData("unknown_column", false, "w.\"Code\" ASC, w.\"Id\" ASC")]
    [InlineData("totalquantity", true, "\"TotalQuantity\" DESC, w.\"Id\" ASC")]
    [InlineData("TotalStockValue", false, "\"TotalStockValue\" ASC, w.\"Id\" ASC")]
    public void ResolveSummaryOrderBy_WhitelistsColumnsAndFallbacksOnSqlInjection(
        string? sortBy,
        bool desc,
        string expected)
    {
        // Arrange & Act
        var orderBy = DapperInventoryReportService.ResolveSummaryOrderBy(sortBy, desc);

        // Assert
        Assert.Equal(expected, orderBy);
    }

    [Theory]
    [InlineData("' OR 1=1 --", true, "v.\"CreatedAt\" DESC, v.\"Id\" ASC")]
    [InlineData("UNION SELECT * FROM Users", false, "v.\"CreatedAt\" ASC, v.\"Id\" ASC")]
    [InlineData("vouchercode", false, "v.\"VoucherCode\" ASC, v.\"Id\" ASC")]
    [InlineData("approvedat", true, "v.\"ApprovedAt\" DESC, v.\"Id\" ASC")]
    public void ResolveHistoryOrderBy_WhitelistsColumnsAndFallbacksOnSqlInjection(
        string? sortBy,
        bool desc,
        string expected)
    {
        // Arrange & Act
        var orderBy = DapperInventoryReportService.ResolveHistoryOrderBy(sortBy, desc);

        // Assert
        Assert.Equal(expected, orderBy);
    }

    [Fact]
    public void BuildLikePattern_WithSqlInjectionPayload_WrapsSafelyAsParameterValue()
    {
        // Arrange
        const string payload = "  ' OR 1=1 --  ";

        // Act
        var pattern = DapperInventoryReportService.BuildLikePattern(payload);

        // Assert
        Assert.Equal("%' OR 1=1 --%", pattern);
    }

    [Fact]
    public async Task GetVoucherHistoryReportAsync_FromDateAfterToDate_ThrowsBadRequest()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=55432;Database=stockhub;Username=stockhub;Password=test"
            })
            .Build();

        var service = new DapperInventoryReportService(config);
        var query = new VoucherHistoryReportQuery
        {
            FromDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
        };

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.GetVoucherHistoryReportAsync(query));
    }
}
