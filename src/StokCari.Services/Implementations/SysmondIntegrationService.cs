using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StokCari.Core.Dtos;
using StokCari.Core.Interfaces;
using StokCari.Services.Integrations.Sysmond;

namespace StokCari.Services.Implementations;

public class SysmondIntegrationService(
    SysmondApiClient api,
    IOptions<SysmondOptions> options,
    ILogger<SysmondIntegrationService> logger) : ISysmondIntegrationService
{
    /// <summary>
    /// Salt okunur bağlantı testi; SysmondAX'e hiçbir veri yazmaz. Sıra dokümandaki ilk bağlantı adımlarıdır:
    /// token → erişilebilir şirketler → aktif dönemler → ping.
    /// </summary>
    public async Task<SysmondConnectionTestDto> TestConnectionAsync(CancellationToken ct)
    {
        var companies = await api.GetAsync<List<SysmondCompanyWire>>(
            "UserProfileGetMyCompanies", "api/app/user-profile/my-companies", ct);

        // Bu çağrı companyId almaz; dönemler erişilebilen şirketlere göre istemcide süzülür.
        var periods = await api.GetAsync<List<SysmondPeriodWire>>(
            "UserProfileGetMyCompanyPeriods", "api/app/user-profile/my-company-periods?isActive=true", ct);

        var ping = await api.GetAsync<SysmondPingWire>("DefinitionsPing", "api/app/definitions/ping", ct);

        var companyIds = companies.Select(c => c.Id).ToHashSet();
        var activePeriods = periods
            .Where(p => p.IsActive && companyIds.Contains(p.CompanyId))
            .Select(p => new SysmondPeriodDto(p.Id, p.Name, p.CompanyId, p.IsActive))
            .ToList();

        logger.LogInformation("SysmondAX bağlantı testi başarılı: {CompanyCount} şirket, {PeriodCount} aktif dönem",
            companies.Count, activePeriods.Count);

        return new SysmondConnectionTestDto(
            options.Value.ApiOrigin,
            ping.ServerTimeUtc,
            companies.Select(c => new SysmondCompanyDto(c.Id, c.Name, c.VknTckn)).ToList(),
            activePeriods);
    }
}
