using StokCari.Core.Exceptions;

namespace StokCari.Services.Integrations.Sysmond;

/// <summary>
/// "Sysmond" yapılandırma bölümü. ApiOrigin ve TimeoutSeconds appsettings'te; PartnerSecret, ClientId ve ClientSecret
/// yalnızca user-secrets veya ortam değişkeninde (Sysmond__ClientSecret gibi) tutulur, repoya konmaz.
/// </summary>
public sealed class SysmondOptions
{
    public const string SectionName = "Sysmond";

    /// <summary>API kök adresi (ör. https://sandbox.sysmondax.com). Dokümantasyonun /integration/ yolu API kökü değildir.</summary>
    public string ApiOrigin { get; set; } = "";

    /// <summary>Teknik partner kimliği.</summary>
    public string PartnerSecret { get; set; } = "";

    /// <summary>Partnerin eklendiği müşteri şirketine ait istemci kimliği.</summary>
    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 15;

    // ---- Eşleme ayarları (SysmondMapper). StokCari'de karşılığı olmayan alanlar burada tutulur, koda sabitlenmez.

    /// <summary>Kayıtların gönderileceği SysmondAX şirketi.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Fişlerin yazılacağı SysmondAX dönemi. Boşsa şirketin aktif dönemi kullanılır; birden fazla aktif dönem varsa
    /// hangisinin seçileceği belirsiz olduğundan bu ayar zorunlu olur (dönemlerde tarih aralığı bilgisi yoktur).
    /// </summary>
    public Guid? CompanyPeriodId { get; set; }

    /// <summary>Fişlerin işleneceği depo. StokCari'de depo olmadığı için tek bir varsayılan depo kullanılır.</summary>
    public Guid WarehouseId { get; set; }

    /// <summary>Para birimi kodu. StokCari'de para birimi yok; varsayılan 949 = TRY.</summary>
    public int CurrencyId { get; set; } = 949;

    /// <summary>
    /// Stok kartına yazılacak KDV oranı, kesir olarak (0.2 = %20). SysmondAX'te zorunludur: boşsa stok gönderilmez.
    /// Kesin oran mentor kararına bağlıdır; geliştirme ortamında geçici olarak 0.2 kullanılır.
    /// </summary>
    public double? VatPercent { get; set; }

    // ---- Cari kartı için zorunlu alanlar. StokCari'de karşılıkları yok; kesin değerler mentor kararına bağlı.

    /// <summary>Carilere yazılacak ülke (SysmondAX ülke ID'si; 1 = Türkiye). SysmondAX'te zorunlu.</summary>
    public int? CountryId { get; set; }

    /// <summary>
    /// Carilere yazılacak şehir (SysmondAX şehir ID'si = plaka kodu, ör. 34 = İstanbul). SysmondAX'te zorunlu.
    /// StokCari'de carinin şehri tutulmadığı için bütün carilere aynı değer yazılır; geçici çözümdür.
    /// </summary>
    public int? CityId { get; set; }

    /// <summary>Carinin varsayılan fatura senaryosu (InvoiceScenarios; 10 = Temel Fatura). SysmondAX'te zorunlu.</summary>
    public int? InvoiceScenario { get; set; }

    /// <summary>StokCari birim metni → SysmondAX ölçü birimi ID'si (ör. "kg" → Kilogram). Büyük/küçük harf duyarsız.</summary>
    public Dictionary<string, Guid> MeasureUnits { get; set; } = [];

    /// <summary>Eksik ayar varsa istek atılmadan hata verir. Mesajda yalnızca eksik ayarın adı geçer, değeri geçmez.</summary>
    public void EnsureConfigured()
    {
        var missing = new List<string>();
        if (!Uri.TryCreate(ApiOrigin, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps)
            missing.Add($"{SectionName}:ApiOrigin (https)");
        if (string.IsNullOrWhiteSpace(PartnerSecret)) missing.Add($"{SectionName}:PartnerSecret");
        if (string.IsNullOrWhiteSpace(ClientId)) missing.Add($"{SectionName}:ClientId");
        if (string.IsNullOrWhiteSpace(ClientSecret)) missing.Add($"{SectionName}:ClientSecret");

        if (missing.Count > 0)
            throw new ServiceUnavailableException($"SysmondAX entegrasyonu yapılandırılmamış. Eksik ayar: {string.Join(", ", missing)}.");
    }
}
