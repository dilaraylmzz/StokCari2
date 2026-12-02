using StokCari.Core.Entities;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;

namespace StokCari.Services.Integrations.Sysmond;

/// <summary>Bir StokCari fişinin durumuna göre SysmondAX'te yapılacak işlem.</summary>
internal enum SysmondReceiptAction
{
    /// <summary>Taslak: fiş SysmondAX'te de taslak kalır, işlenmez.</summary>
    KeepDraft,
    /// <summary>Onaylandı: process-stock-receipt ile işlenir (stok miktarı değişir).</summary>
    Process,
    /// <summary>İptal: undo-process-stock-receipt ile işleme geri alınır.</summary>
    UndoProcess
}

/// <summary>
/// StokCari varlıklarını SysmondAX istek modellerine çevirir. İstek atmaz, veritabanına dokunmaz.
/// StokCari'de karşılığı olmayan değerler (şirket, depo, para birimi, KDV, birim ID'leri) <see cref="SysmondOptions"/>'tan,
/// SysmondAX'in kendi ürettiği ID'ler (dönem, stok, fiyat, fiş) ise parametre olarak gelir.
/// </summary>
/// <remarks>
/// Bilinçli olarak eşlenmeyenler: fişin carisi (SysmondAX stok fişinde cari alanı yoktur) ve bakiyeler
/// (miktar fişlerle oluşur; stock.Balance / account.Balance gönderilmez).
/// </remarks>
internal static class SysmondMapper
{
    // SysmondAX enum kodları (openapi.json: StockTypes, ActTypes, StockReceiptTypes).
    internal const int StockTypeGoods = 10;
    internal const int ActTypeCustomer = 10;
    internal const int ActTypeSupplier = 20;
    internal const int ReceiptTypeEntry = 10;
    internal const int ReceiptTypeExit = 20;

    public static SysmondStockCreateRequest ToStockCreate(Stock stock, SysmondOptions options)
    {
        var unitId = ResolveMeasureUnit(stock.Unit, options);
        var price = (double)stock.UnitPrice;

        return new SysmondStockCreateRequest
        {
            CompanyId = RequireCompany(options),
            Code = stock.Code,
            Name = stock.Name,
            Type = StockTypeGoods,
            // SysmondAX stok kartında KDV Oranı zorunludur; boş gönderilmez.
            VatPercent = options.VatPercent
                ?? throw new ServiceUnavailableException($"KDV oranı ayarı eksik. Eksik ayar: {SysmondOptions.SectionName}:VatPercent."),
            IsActive = true,
            MeasureUnitId = unitId,
            StockTrackingEnabled = true,
            // StokCari çıkışta stok yeterliliğini kendisi denetler; SysmondAX'te ayrıca engellenmez.
            StockQuantityControlEnabled = false,
            // StokCari'de tek fiyat var: hem satış hem alış fiyatı olarak yazılır.
            Price = new SysmondStockPriceRequest
            {
                SaleCurrencyId = options.CurrencyId,
                SaleUnitPrice = price,
                PurchaseCurrencyId = options.CurrencyId,
                PurchaseUnitPrice = price,
                CurrencyId = options.CurrencyId,
                UnitPrice = price,
                MeasureUnitId = unitId
            }
        };
    }

    public static SysmondActCreateRequest ToActCreate(Account account, SysmondOptions options) => new()
    {
        // SysmondAX cari oluştururken VKN/TCKN ister ("Cari VKN veya TCKN zorunlu"); StokCari'de bu alan isteğe bağlıdır.
        VknTckn = string.IsNullOrWhiteSpace(account.TaxNumber)
            ? throw new BadRequestException($"'{account.Code}' carisi SysmondAX'e gönderilemez: SysmondAX'te VKN/TCKN zorunludur, carinin vergi numarası boş.")
            : account.TaxNumber,
        CompanyId = RequireCompany(options),
        Type = account.Type switch
        {
            AccountType.Customer => ActTypeCustomer,
            AccountType.Supplier => ActTypeSupplier,
            _ => throw new BadRequestException($"Cari tipi SysmondAX'e eşlenemiyor: {account.Type}.")
        },
        ActCode = account.Code,
        // VKN (10 hane) şirkettir: ünvan gönderilir. TCKN (11 hane) şahıstır: ad ve soyad zorunludur.
        Title = IsPerson(account) ? null : account.Name,
        Name = IsPerson(account) ? SplitPersonName(account).Name : null,
        Surname = IsPerson(account) ? SplitPersonName(account).Surname : null,
        ActFullAddress = account.Address,
        // Cari formunda zorunlu alanlar (Ülke *, Şehir *, Fatura Senaryosu *): StokCari'de yok, ayardan gelir; boşsa gönderilmez.
        CountryId = Require(options.CountryId, nameof(SysmondOptions.CountryId)),
        CityId = Require(options.CityId, nameof(SysmondOptions.CityId)),
        Scenario = Require(options.InvoiceScenario, nameof(SysmondOptions.InvoiceScenario)),
        MainCurrencyId = options.CurrencyId,
        ActContact = account.Email is null && account.Phone is null
            ? null
            : new SysmondContactRequest { IsPrimaryContact = true, Email = account.Email, MainPhone = account.Phone }
    };

    /// <param name="companyPeriodId">Fiş tarihini kapsayan SysmondAX dönemi (my-company-periods).</param>
    public static SysmondStockReceiptCreateRequest ToReceiptCreate(Receipt receipt, Guid companyPeriodId, SysmondOptions options) => new()
    {
        // DocNo onayda "SERİ-NUMARA" olarak verilir; taslakta boştur.
        DocNo = receipt.DocNo,
        CompanyPeriodId = companyPeriodId,
        Description = receipt.Description,
        Type = ToReceiptType(receipt.Type),
        TransactionDate = receipt.ReceiptDate.ToDateTime(TimeOnly.MinValue),
        WarehouseId = RequireWarehouse(options)
    };

    /// <param name="sysmondReceiptId">SysmondAX'te oluşturulan fiş başlığının ID'si.</param>
    /// <param name="sysmondStockId">Fişteki stoğun SysmondAX ID'si.</param>
    /// <param name="stockPriceId">Stoğun SysmondAX fiyat ID'si (stock-query, IncludePrice=true).</param>
    public static SysmondStockReceiptItemCreateRequest ToReceiptItemCreate(
        Receipt receipt, Guid sysmondReceiptId, Guid sysmondStockId, Guid stockPriceId, SysmondOptions options) => new()
    {
        StockReceiptId = sysmondReceiptId,
        StockId = sysmondStockId,
        WarehouseId = RequireWarehouse(options),
        Quantity = (double)receipt.Quantity,
        UnitPrice = (double)receipt.UnitPrice,
        StockPriceId = stockPriceId,
        CurrencyExchangeRate = 1
    };

    public static int ToReceiptType(ReceiptType type) => type switch
    {
        ReceiptType.Purchase => ReceiptTypeEntry, // alış: stok girişi
        ReceiptType.Sale => ReceiptTypeExit,      // satış: stok çıkışı
        _ => throw new BadRequestException($"Fiş tipi SysmondAX'e eşlenemiyor: {type}.")
    };

    public static SysmondReceiptAction ToReceiptAction(ReceiptStatus status) => status switch
    {
        ReceiptStatus.Draft => SysmondReceiptAction.KeepDraft,
        ReceiptStatus.Approved => SysmondReceiptAction.Process,
        ReceiptStatus.Cancelled => SysmondReceiptAction.UndoProcess,
        _ => throw new BadRequestException($"Fiş durumu SysmondAX'e eşlenemiyor: {status}.")
    };

    private static Guid ResolveMeasureUnit(string unit, SysmondOptions options)
    {
        var key = unit.Trim();
        foreach (var (name, id) in options.MeasureUnits)
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                return id;

        throw new ServiceUnavailableException(
            $"'{key}' birimi için SysmondAX eşlemesi yok. Eksik ayar: {SysmondOptions.SectionName}:MeasureUnits:{key}.");
    }
    private static bool IsPerson(Account account) => account.TaxNumber?.Trim().Length == 11;

    private static (string Name, string Surname) SplitPersonName(Account account)
    {
        var fullName = account.Name.Trim();
        var lastSpace = fullName.LastIndexOf(' ');
        if (lastSpace <= 0)
            throw new BadRequestException(
                $"'{account.Code}' carisi SysmondAX'e gönderilemez: TCKN'li (şahıs) caride ad ve soyad gerekir, cari adı tek kelime.");

        return (fullName[..lastSpace].Trim(), fullName[(lastSpace + 1)..]);
    }

    private static int Require(int? value, string settingName) =>
        value ?? throw new ServiceUnavailableException($"Eksik ayar: {SysmondOptions.SectionName}:{settingName}.");

    internal static Guid RequireCompany(SysmondOptions options) =>
        options.CompanyId != Guid.Empty
            ? options.CompanyId
            : throw new ServiceUnavailableException($"Eksik ayar: {SysmondOptions.SectionName}:CompanyId.");

    private static Guid RequireWarehouse(SysmondOptions options) =>
        options.WarehouseId != Guid.Empty
            ? options.WarehouseId
            : throw new ServiceUnavailableException($"Eksik ayar: {SysmondOptions.SectionName}:WarehouseId.");
}
