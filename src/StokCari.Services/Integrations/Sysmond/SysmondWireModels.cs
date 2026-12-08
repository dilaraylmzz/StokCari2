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

    /// <summary>Doğrulama hatalarında alan bazlı ayrıntı (ör. "Cari VKN veya TCKN zorunlu"). Message genel kalır ("İşleminiz geçerli değil!").</summary>
    public List<SysmondValidationError>? ValidationErrors { get; set; }

    /// <summary>Kullanıcıya gösterilecek metin: genel mesaj ve varsa doğrulama ayrıntıları.</summary>
    public string? Describe()
    {
        var details = ValidationErrors?.Select(v => v.Message).Where(m => !string.IsNullOrWhiteSpace(m)).ToList() ?? [];
        return details.Count == 0 ? Message : $"{Message} {string.Join("; ", details)}".Trim();
    }
}

internal sealed class SysmondValidationError
{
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

// ---------------------------------------------------------------- İstek modelleri (StokCari → SysmondAX)
// Alan adları openapi.json şemalarıyla aynıdır; JSON'a camelCase yazılır. Enum alanları SysmondAX'in sayısal kodlarıdır.

/// <summary>StockCreateDto (POST /api/app/stock). Miktar bu istekle verilmez; stok fişleriyle oluşur.</summary>
internal sealed class SysmondStockCreateRequest
{
    public Guid CompanyId { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public int Type { get; set; }
    public double? VatPercent { get; set; }
    public bool IsActive { get; set; }
    public Guid? MeasureUnitId { get; set; }
    public bool StockTrackingEnabled { get; set; }
    public bool StockQuantityControlEnabled { get; set; }
    public SysmondStockPriceRequest? Price { get; set; }
}

/// <summary>DefaultStockPriceCreateDto: varsayılan satış ve alış fiyatı.</summary>
internal sealed class SysmondStockPriceRequest
{
    public int SaleCurrencyId { get; set; }
    public double SaleUnitPrice { get; set; }
    public int PurchaseCurrencyId { get; set; }
    public double PurchaseUnitPrice { get; set; }
    public int CurrencyId { get; set; }
    public double UnitPrice { get; set; }
    public Guid MeasureUnitId { get; set; }
}

/// <summary>ActCreateDto (POST /api/app/act/act): cari kartı.</summary>
internal sealed class SysmondActCreateRequest
{
    public Guid CompanyId { get; set; }
    public int Type { get; set; }
    public string? ActCode { get; set; }
    public string? Title { get; set; }
    public string? Name { get; set; }
    public string? Surname { get; set; }
    public string? VknTckn { get; set; }
    public string? ActFullAddress { get; set; }
    public int? CountryId { get; set; }
    public int? CityId { get; set; }
    public int Scenario { get; set; }
    public int? MainCurrencyId { get; set; }
    public SysmondContactRequest? ActContact { get; set; }
}

/// <summary>ContactInfoBaseCreateDto: carinin iletişim bilgisi.</summary>
internal sealed class SysmondContactRequest
{
    public bool IsPrimaryContact { get; set; }
    public string? Email { get; set; }
    public string? MainPhone { get; set; }
}

/// <summary>StockReceiptCreateDto (POST /api/app/stock-receipt/stock-receipt): fiş başlığı.</summary>
internal sealed class SysmondStockReceiptCreateRequest
{
    public string? DocNo { get; set; }
    public Guid CompanyPeriodId { get; set; }
    public string? Description { get; set; }
    public int Type { get; set; }
    public DateTime? TransactionDate { get; set; }
    public Guid WarehouseId { get; set; }
}

/// <summary>StockReceiptItemCreateDto (POST /api/app/stock-receipt/stock-receipt-item): fiş satırı.</summary>
internal sealed class SysmondStockReceiptItemCreateRequest
{
    public Guid StockReceiptId { get; set; }
    public Guid StockId { get; set; }
    public Guid WarehouseId { get; set; }
    public double Quantity { get; set; }
    public double UnitPrice { get; set; }
    public Guid StockPriceId { get; set; }
    public double CurrencyExchangeRate { get; set; }
}

// ---------------------------------------------------------------- Gönderim akışında okunan yanıtlar

/// <summary>Sayfalı sorgu yanıtı (ApiResultPaged*): items üst seviyededir, data sarmalayıcısı yoktur.</summary>
internal sealed class SysmondPagedResult<T>
{
    public SysmondApiStatus? Status { get; set; }
    public int TotalCount { get; set; }
    public List<T>? Items { get; set; }
}

/// <summary>IdModel / IdNameModel: oluşturma ve işleme çağrılarının yanıtı.</summary>
internal sealed class SysmondIdWire
{
    public Guid Id { get; set; }
}

/// <summary>StockDto (StockQueryGet): kodla eşleştirme ve fiş satırı için fiyat ID'si.</summary>
internal sealed class SysmondStockWire
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public List<SysmondStockPriceWire>? Prices { get; set; }
}

/// <summary>StockPriceDto (IncludePrice=true): "Varsayılan Satış" / "Varsayılan Alış" gibi fiyat tipleri.</summary>
internal sealed class SysmondStockPriceWire
{
    public Guid Id { get; set; }
    public string? StockPriceTypeName { get; set; }
    public bool IsDefault { get; set; }
}

/// <summary>ActDto (ActQueryGet): cari koduyla eşleştirme.</summary>
internal sealed class SysmondActWire
{
    public Guid Id { get; set; }
    public string? ActCode { get; set; }
}

/// <summary>StockReceiptDto (StockReceiptGetStockReceiptById): fişin SysmondAX'teki durumu.</summary>
internal sealed class SysmondStockReceiptWire
{
    public Guid Id { get; set; }
    public bool IsDraft { get; set; }
}