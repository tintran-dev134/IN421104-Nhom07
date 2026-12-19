using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Inventory.DTOs;
using StockHub.Application.Inventory.Interfaces;

namespace StockHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;
    private readonly IInventoryReportService _reportService;

    public InventoryController(
        IInventoryService inventoryService,
        IInventoryReportService reportService)
    {
        _inventoryService = inventoryService;
        _reportService = reportService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<WarehouseStockResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<WarehouseStockResponse>>> GetStocks(
        [FromQuery] InventoryStockQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _inventoryService.GetStocksAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("reports/summary")]
    [Authorize(Policy = "RequireAccountant")]
    [ProducesResponseType(typeof(PagedResult<InventorySummaryReportItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<InventorySummaryReportItem>>> GetSummaryReport(
        [FromQuery] InventorySummaryReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _reportService.GetInventorySummaryReportAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("reports/history")]
    [Authorize(Policy = "RequireAccountant")]
    [ProducesResponseType(typeof(PagedResult<VoucherHistoryReportItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<VoucherHistoryReportItem>>> GetHistoryReport(
        [FromQuery] VoucherHistoryReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _reportService.GetVoucherHistoryReportAsync(query, cancellationToken);
        return Ok(result);
    }
}
