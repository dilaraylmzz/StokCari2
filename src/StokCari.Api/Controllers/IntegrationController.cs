using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokCari.Api.Infrastructure;
using StokCari.Core.Constants;
using StokCari.Core.Dtos;
using StokCari.Core.Interfaces;

namespace StokCari.Api.Controllers;

/// <summary>Harici sistem entegrasyonları. Yalnızca Admin kullanabilir.</summary>
[ApiController]
[Route("api/integration")]
[Authorize(Roles = Roles.Admin)]
public sealed class IntegrationController(ISysmondIntegrationService sysmond, ILogger<IntegrationController> logger) : ControllerBase
{
    /// <summary>SysmondAX bağlantı testi: token alır, erişilebilir şirketleri ve aktif dönemleri listeler. Veri yazmaz.</summary>
    [HttpGet("sysmond/connection-test")]
    public async Task<ActionResult<SysmondConnectionTestDto>> SysmondConnectionTest(CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(SysmondConnectionTest));
        return Ok(await sysmond.TestConnectionAsync(ct));
    }

    /// <summary>Stok kartını SysmondAX'e gönderir. Aynı kodla orada varsa yeniden oluşturmaz, yalnızca eşleştirir.</summary>
    [HttpPost("sysmond/stocks/{id:guid}")]
    public async Task<ActionResult<SysmondSendResultDto>> SendStockToSysmond(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(SendStockToSysmond));
        return Ok(await sysmond.SendStockAsync(id, ct));
    }

    /// <summary>Cari kartını SysmondAX'e gönderir. Aynı cari koduyla orada varsa yeniden oluşturmaz, yalnızca eşleştirir.</summary>
    [HttpPost("sysmond/accounts/{id:guid}")]
    public async Task<ActionResult<SysmondSendResultDto>> SendAccountToSysmond(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(SendAccountToSysmond));
        return Ok(await sysmond.SendAccountAsync(id, ct));
    }

    /// <summary>
    /// Onaylı fişi SysmondAX'e stok fişi olarak gönderir ve işler (SysmondAX'te stok miktarı değişir).
    /// Fişin stoğu gönderilmemişse önce o gönderilir. Fişin carisi gönderilmez: SysmondAX stok fişinde cari alanı yoktur.
    /// </summary>
    [HttpPost("sysmond/receipts/{id:guid}")]
    public async Task<ActionResult<SysmondSendResultDto>> SendReceiptToSysmond(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(SendReceiptToSysmond));
        return Ok(await sysmond.SendReceiptAsync(id, ct));
    }
}
