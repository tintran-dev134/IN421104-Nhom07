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

    public InventoryController(IInventoryService inventoryService)
    {
        _inventoryService = inventoryService;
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
}
