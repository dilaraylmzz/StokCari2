using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokCari.Api.Infrastructure;
using StokCari.Core.Constants;
using StokCari.Core.Dtos;
using StokCari.Core.Interfaces;

namespace StokCari.Api.Controllers;

[ApiController]
[Route("api/stocks")]
[Authorize(Roles = Roles.AdminOrUser)]
public class StocksController(IStockService service, ILogger<StocksController> logger) : ControllerBase
{
    /// <summary>Sayfalı liste. Arama: stok kodu veya adı. SortBy: code, name, balance, unitPrice, createdAt.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StockDto>>> List([FromQuery] PagedQuery query, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(List));
        return Ok(await service.ListAsync(query, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StockDto>> Get(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Get));
        return Ok(await service.GetAsync(id, ct));
    }

    [HttpPost]
    public async Task<ActionResult<StockDto>> Create([FromBody] StockRequest request, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Create));
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StockDto>> Update(Guid id, [FromBody] StockRequest request, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Update));
        return Ok(await service.UpdateAsync(id, request, ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Delete));
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Saklanan bakiye ile geçerli (Approved) hareket toplamını karşılaştırır.</summary>
    [HttpGet("{id:guid}/balance-check")]
    public async Task<ActionResult<BalanceCheckDto>> CheckBalance(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(CheckBalance));
        return Ok(await service.CheckBalanceAsync(id, ct));
    }

    /// <summary>
    /// Stoğun hareket geçmişi (en yeni önce): her giriş/çıkışın tarihi, yönü, miktarı ve hareketi üreten fiş (DocNo).
    /// Yalnızca geçerli hareketler listelenir; iptal edilen fişlerin hareketleri görünmez. Filtre: direction, dateFrom, dateTo.
    /// </summary>
    [HttpGet("{id:guid}/transactions")]
    public async Task<ActionResult<PagedResult<StockTransactionDto>>> Transactions(
        Guid id, [FromQuery] StockTransactionQuery query, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Transactions));
        return Ok(await service.ListTransactionsAsync(id, query, ct));
    }
}
