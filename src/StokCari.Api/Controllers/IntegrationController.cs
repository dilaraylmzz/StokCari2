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
}
