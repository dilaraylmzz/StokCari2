using StokCari.Core.Entities;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Services.Integrations.Sysmond;

namespace StokCari.Tests.Mapping;

/// <summary>Veritabanı ve ağ gerektirmez: StokCari → SysmondAX istek dönüşümlerini doğrular.</summary>
public class SysmondMapperTests
{
    private static readonly Guid CompanyId = Guid.NewGuid();
    private static readonly Guid WarehouseId = Guid.NewGuid();
    private static readonly Guid KilogramId = Guid.NewGuid();

    private static SysmondOptions Options() => new()
    {
        CompanyId = CompanyId,
        WarehouseId = WarehouseId,
        VatPercent = 0.2,
        CountryId = 1,
        CityId = 34,
        InvoiceScenario = 10,
        MeasureUnits = new() { ["kg"] = KilogramId }
    };

    [Fact]
    public void Stock_MapsCodeNameUnitAndSinglePriceToBothPrices()
    {
        var stock = new Stock { Code = "ELMA", Name = "Elma", Unit = " KG ", UnitPrice = 12.5m, Balance = 100 };

        var request = SysmondMapper.ToStockCreate(stock, Options());

        Assert.Equal(CompanyId, request.CompanyId);
        Assert.Equal("ELMA", request.Code);
        Assert.Equal("Elma", request.Name);
        Assert.Equal(SysmondMapper.StockTypeGoods, request.Type);
        Assert.Equal(0.2, request.VatPercent);
        Assert.Equal(KilogramId, request.MeasureUnitId); // birim büyük/küçük harf ve boşluk duyarsız
        Assert.NotNull(request.Price);
        Assert.Equal(12.5, request.Price.SaleUnitPrice);
        Assert.Equal(12.5, request.Price.PurchaseUnitPrice);
        Assert.Equal(949, request.Price.SaleCurrencyId);
        Assert.Equal(KilogramId, request.Price.MeasureUnitId);
    }

    [Fact]
    public void Stock_UnknownUnit_ThrowsWithSettingName()
    {
        var stock = new Stock { Code = "S1", Name = "Su", Unit = "litre", UnitPrice = 1 };

        var ex = Assert.Throws<ServiceUnavailableException>(() => SysmondMapper.ToStockCreate(stock, Options()));

        Assert.Contains("MeasureUnits:litre", ex.Message);
    }

    [Fact]
    public void Stock_MissingVatPercent_IsRejectedBeforeSending()
    {
        // SysmondAX stok kartında "KDV Oranı *" zorunlu alandır.
        var options = Options();
        options.VatPercent = null;
        var stock = new Stock { Code = "ELMA", Name = "Elma", Unit = "kg", UnitPrice = 1 };

        var ex = Assert.Throws<ServiceUnavailableException>(() => SysmondMapper.ToStockCreate(stock, options));

        Assert.Contains("VatPercent", ex.Message);
    }

    [Fact]
    public void Stock_MissingCompany_Throws()
    {
        var options = Options();
        options.CompanyId = Guid.Empty;
        var stock = new Stock { Code = "ELMA", Name = "Elma", Unit = "kg", UnitPrice = 1 };

        Assert.Throws<ServiceUnavailableException>(() => SysmondMapper.ToStockCreate(stock, options));
    }

    [Theory]
    [InlineData(AccountType.Customer, SysmondMapper.ActTypeCustomer)]
    [InlineData(AccountType.Supplier, SysmondMapper.ActTypeSupplier)]
    public void Account_MapsTypeAndFields(AccountType type, int expectedType)
    {
        var account = new Account
        {
            Code = "C001", Name = "Deneme Ltd.", Type = type, TaxNumber = "1234567890",
            Phone = "05550000000", Email = "a@b.com", Address = "İstanbul"
        };

        var request = SysmondMapper.ToActCreate(account, Options());

        Assert.Equal(expectedType, request.Type);
        Assert.Equal("C001", request.ActCode);
        Assert.Equal("Deneme Ltd.", request.Title);
        Assert.Equal("1234567890", request.VknTckn);
        Assert.Equal("İstanbul", request.ActFullAddress);
        Assert.Equal(1, request.CountryId);
        Assert.Equal(34, request.CityId);
        Assert.Equal(10, request.Scenario);
        Assert.NotNull(request.ActContact);
        Assert.Equal("a@b.com", request.ActContact.Email);
        Assert.Equal("05550000000", request.ActContact.MainPhone);
    }

    [Fact]
    public void Account_WithoutPhoneAndEmail_SendsNoContact()
    {
        var account = new Account { Code = "C002", Name = "Boş İletişim", Type = AccountType.Customer, TaxNumber = "1234567890" };

        Assert.Null(SysmondMapper.ToActCreate(account, Options()).ActContact);
    }

    [Theory]
    [InlineData(nameof(SysmondOptions.CountryId))]
    [InlineData(nameof(SysmondOptions.CityId))]
    [InlineData(nameof(SysmondOptions.InvoiceScenario))]
    public void Account_MissingRequiredSetting_IsRejectedBeforeSending(string setting)
    {
        // SysmondAX cari formunda Ülke, Şehir ve Fatura Senaryosu zorunludur.
        var options = Options();
        if (setting == nameof(SysmondOptions.CountryId)) options.CountryId = null;
        if (setting == nameof(SysmondOptions.CityId)) options.CityId = null;
        if (setting == nameof(SysmondOptions.InvoiceScenario)) options.InvoiceScenario = null;
        var account = new Account { Code = "C003", Name = "Ayarsız", Type = AccountType.Customer, TaxNumber = "1234567890" };

        var ex = Assert.Throws<ServiceUnavailableException>(() => SysmondMapper.ToActCreate(account, options));

        Assert.Contains(setting, ex.Message);
    }
    [Fact]
    public void Account_WithTckn_SendsNameAndSurnameInsteadOfTitle()
    {
        // SysmondAX sandbox'ında doğrulandı: TCKN'li (şahıs) caride "Cari adı zorunlu; Cari soyadı zorunlu".
        var account = new Account { Code = "C004", Name = "Ahmet Can Yılmaz", Type = AccountType.Customer, TaxNumber = "11111111110" };

        var request = SysmondMapper.ToActCreate(account, Options());

        Assert.Null(request.Title);
        Assert.Equal("Ahmet Can", request.Name);
        Assert.Equal("Yılmaz", request.Surname);
    }

    [Fact]
    public void Account_WithTcknAndSingleWordName_IsRejectedBeforeSending()
    {
        var account = new Account { Code = "C005", Name = "Ahmet", Type = AccountType.Customer, TaxNumber = "11111111110" };

        Assert.Throws<BadRequestException>(() => SysmondMapper.ToActCreate(account, Options()));
    }

    [Fact]
    public void Account_WithoutTaxNumber_IsRejectedBeforeSending()
    {
        // SysmondAX sandbox'ında doğrulandı: "Cari VKN veya TCKN zorunlu".
        var account = new Account { Code = "AHMET", Name = "Ahmet", Type = AccountType.Customer };

        var ex = Assert.Throws<BadRequestException>(() => SysmondMapper.ToActCreate(account, Options()));

        Assert.Contains("VKN/TCKN", ex.Message);
    }

    [Theory]
    [InlineData(ReceiptType.Purchase, SysmondMapper.ReceiptTypeEntry)]
    [InlineData(ReceiptType.Sale, SysmondMapper.ReceiptTypeExit)]
    public void Receipt_MapsHeaderAndItem(ReceiptType type, int expectedType)
    {
        var periodId = Guid.NewGuid();
        var sysmondReceiptId = Guid.NewGuid();
        var sysmondStockId = Guid.NewGuid();
        var priceId = Guid.NewGuid();
        var receipt = new Receipt
        {
            Type = type, DocNo = "ALS-7", Description = "test", ReceiptDate = new DateOnly(2026, 12, 2),
            Quantity = 3.5m, UnitPrice = 20m, TotalAmount = 70m
        };

        var header = SysmondMapper.ToReceiptCreate(receipt, periodId, Options());
        var item = SysmondMapper.ToReceiptItemCreate(receipt, sysmondReceiptId, sysmondStockId, priceId, Options());

        Assert.Equal(expectedType, header.Type);
        Assert.Equal("ALS-7", header.DocNo);
        Assert.Equal(periodId, header.CompanyPeriodId);
        Assert.Equal(new DateTime(2026, 12, 2), header.TransactionDate);
        Assert.Equal(WarehouseId, header.WarehouseId);

        Assert.Equal(sysmondReceiptId, item.StockReceiptId);
        Assert.Equal(sysmondStockId, item.StockId);
        Assert.Equal(priceId, item.StockPriceId);
        Assert.Equal(WarehouseId, item.WarehouseId);
        Assert.Equal(3.5, item.Quantity);
        Assert.Equal(20, item.UnitPrice);
        Assert.Equal(1, item.CurrencyExchangeRate);
    }

    [Fact]
    public void Receipt_MissingWarehouse_Throws()
    {
        var options = Options();
        options.WarehouseId = Guid.Empty;
        var receipt = new Receipt { Type = ReceiptType.Purchase, ReceiptDate = new DateOnly(2026, 12, 2) };

        Assert.Throws<ServiceUnavailableException>(() => SysmondMapper.ToReceiptCreate(receipt, Guid.NewGuid(), options));
    }

    [Fact]
    public void ReceiptStatus_MapsToAction()
    {
        Assert.Equal(SysmondReceiptAction.KeepDraft, SysmondMapper.ToReceiptAction(ReceiptStatus.Draft));
        Assert.Equal(SysmondReceiptAction.Process, SysmondMapper.ToReceiptAction(ReceiptStatus.Approved));
        Assert.Equal(SysmondReceiptAction.UndoProcess, SysmondMapper.ToReceiptAction(ReceiptStatus.Cancelled));
    }
}
