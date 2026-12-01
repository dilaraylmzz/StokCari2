namespace StokCari.Services.Integrations.Sysmond;

// SysmondAX yanıtlarının yalnızca kullanılan alanları (sysmondax-integration paketi, openapi.json şemaları).
// Bu sınıflar Services katmanının dışına çıkmaz; API'ye Core'daki Sysmond*Dto kayıtları döner.

/// <summary>Tekil/sayfasız yanıt sarmalayıcısı (ApiResult*). İş hatası HTTP 200 ile status.success=false olarak gelebilir.</summary>
internal sealed class SysmondApiResult<T>
{
    public SysmondApiStatus? Status { get; set; }
    public T? Data { get; set; }
}

internal sealed class SysmondApiStatus
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? Code { get; set; }
}

/// <summary>4xx/5xx yanıtlarındaki ABP hata biçimi: {"error": {"code": ..., "message": ...}}.</summary>
internal sealed class SysmondErrorResponse
{
    public SysmondError? Error { get; set; }
}

internal sealed class SysmondError
{
    public string? Code { get; set; }
    public string? Message { get; set; }
}

/// <summary>CompanyWithRolesDto (UserProfileGetMyCompanies).</summary>
internal sealed class SysmondCompanyWire
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? VknTckn { get; set; }
}

/// <summary>CompanyPeriodDto (UserProfileGetMyCompanyPeriods).</summary>
internal sealed class SysmondPeriodWire
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public Guid CompanyId { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>PingResultDto (DefinitionsPing).</summary>
internal sealed class SysmondPingWire
{
    public DateTime ServerTimeUtc { get; set; }
}
