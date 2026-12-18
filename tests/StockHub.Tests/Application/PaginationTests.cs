using StockHub.Application.Common.Pagination;

namespace StockHub.Tests.Application;

public class PaginationTests
{
    [Fact]
    public void PaginationQuery_Defaults_AreExpected()
    {
        var query = new PaginationQuery();

        Assert.Equal(1, query.PageNumber);
        Assert.Equal(10, query.PageSize);
        Assert.Equal(50, PaginationQuery.MaxPageSize);
        Assert.Equal(0, query.Skip);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(3, 3)]
    public void PaginationQuery_PageNumber_ClampsValuesBelowOne(int input, int expected)
    {
        var query = new PaginationQuery { PageNumber = input };

        Assert.Equal(expected, query.PageNumber);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-10, 10)]
    [InlineData(25, 25)]
    [InlineData(50, 50)]
    [InlineData(51, 50)]
    [InlineData(500, 50)]
    public void PaginationQuery_PageSize_ClampsToMaxPageSize50(int input, int expected)
    {
        var query = new PaginationQuery { PageSize = input };

        Assert.Equal(expected, query.PageSize);
    }

    [Fact]
    public void PaginationQuery_Skip_ComputesCorrectOffset()
    {
        var query = new PaginationQuery
        {
            PageNumber = 3,
            PageSize = 20
        };

        Assert.Equal(40, query.Skip);
    }

    [Fact]
    public void PagedResult_ComputesMetadataCorrectly()
    {
        var result = PagedResult<string>.Create(["a", "b"], totalCount: 45, pageNumber: 2, pageSize: 20);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(45, result.TotalCount);
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(20, result.PageSize);
        Assert.Equal(3, result.TotalPages);
        Assert.True(result.HasPreviousPage);
        Assert.True(result.HasNextPage);
    }

    [Fact]
    public void PagedResult_ClampsPageSizeToMaxPageSize50()
    {
        var result = new PagedResult<int>([1, 2, 3], totalCount: 100, pageNumber: 1, pageSize: 200);

        Assert.Equal(50, result.PageSize);
        Assert.Equal(2, result.TotalPages);
        Assert.False(result.HasPreviousPage);
        Assert.True(result.HasNextPage);
    }

    [Fact]
    public void PagedResult_Empty_ReturnsZeroCountsAndNoNavigation()
    {
        var result = PagedResult<string>.Empty(pageNumber: 1, pageSize: 10);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
        Assert.False(result.HasPreviousPage);
        Assert.False(result.HasNextPage);
    }
}
