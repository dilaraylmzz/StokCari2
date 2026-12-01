using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StokCari.Api.Infrastructure;
using StokCari.Core.Constants;
using StokCari.Core.Dtos;
using StokCari.Core.Interfaces;

namespace StokCari.Api.Controllers;

[ApiController]
[Route("api/companies")]
[Authorize(Roles = Roles.Admin)]
public class CompaniesController(ICompanyService service, ILogger<CompaniesController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CompanyDto>>> List([FromQuery] PagedQuery query, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(List));
        return Ok(await service.ListAsync(query, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CompanyDto>> Get(Guid id, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Get));
        return Ok(await service.GetAsync(id, ct));
    }

    [HttpPost]
    public async Task<ActionResult<CompanyDto>> Create([FromBody] CompanyRequest request, CancellationToken ct)
    {
        this.LogEndpoint(logger, nameof(Create));
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CompanyDto>> Update(Guid id, [FromBody] CompanyRequest request, CancellationToken ct)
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
}
