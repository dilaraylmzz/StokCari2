using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StokCari.Core.Dtos;
using StokCari.Core.Entities;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Core.Interfaces;
using StokCari.Data;
using StokCari.Services.Integrations.Sysmond;

namespace StokCari.Services.Implementations;

public class SysmondIntegrationService(
    AppDbContext db,
    SysmondApiClient api,
    IOptions<SysmondOptions> options,
    ILogger<SysmondIntegrationService> logger) : ISysmondIntegrationService
{
    private SysmondOptions Options => options.Value;

    /// <summary>
    /// Salt okunur bağlantı testi; SysmondAX'e hiçbir veri yazmaz. Sıra dokümandaki ilk bağlantı adımlarıdır:
    /// token → erişilebilir şirketler → aktif dönemler → ping.
    /// </summary>
    public async Task<SysmondConnectionTestDto> TestConnectionAsync(CancellationToken ct)
    {
        var companies = await api.GetAsync<List<SysmondCompanyWire>>(
            "UserProfileGetMyCompanies", "api/app/user-profile/my-companies", ct);

        // Bu çağrı companyId almaz; dönemler erişilebilen şirketlere göre istemcide süzülür.
        var periods = await GetActivePeriodsAsync(ct);

        var ping = await api.GetAsync<SysmondPingWire>("DefinitionsPing", "api/app/definitions/ping", ct);

        var companyIds = companies.Select(c => c.Id).ToHashSet();
        var activePeriods = periods
            .Where(p => companyIds.Contains(p.CompanyId))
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

    // ---------------------------------------------------------------- Gönderim (elle tetiklenir)

    public async Task<SysmondSendResultDto> SendStockAsync(Guid stockId, CancellationToken ct)
    {
        var stock = await db.Stocks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == stockId, ct)
            ?? throw new NotFoundException("Stok bulunamadı.");

        var (sysmondId, outcome) = await EnsureStockAsync(stock, ct);
        return new SysmondSendResultDto(SysmondEntityType.Stock, stock.Id, sysmondId, outcome);
    }

    public async Task<SysmondSendResultDto> SendAccountAsync(Guid accountId, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == accountId, ct)
            ?? throw new NotFoundException("Cari bulunamadı.");

        var linked = await FindLinkAsync(SysmondEntityType.Account, account.Id, ct);
        if (linked is not null)
            return new SysmondSendResultDto(SysmondEntityType.Account, account.Id, linked.Value, SysmondSendOutcome.AlreadyLinked);

        // act-query'de cari kodu filtresi yok: genel arama yapılıp kod birebir eşleştirilir.
        var matches = await api.GetPagedAsync<SysmondActWire>("ActQueryGet",
            $"api/app/act-query?CompanyId={SysmondMapper.RequireCompany(Options)}&CriteriaStr={Uri.EscapeDataString(account.Code)}&MaxResultCount=100", ct);
        var existing = matches.FirstOrDefault(a => string.Equals(a.ActCode, account.Code, StringComparison.OrdinalIgnoreCase));

        Guid sysmondId;
        SysmondSendOutcome outcome;
        if (existing is not null)
        {
            (sysmondId, outcome) = (existing.Id, SysmondSendOutcome.Matched);
        }
        else
        {
            var created = await api.PostAsync<SysmondIdWire>("ActCreateAct", "api/app/act/act",
                SysmondMapper.ToActCreate(account, Options), ct);
            (sysmondId, outcome) = (created.Id, SysmondSendOutcome.Created);
        }

        await SaveLinkAsync(account.CompanyId, SysmondEntityType.Account, account.Id, sysmondId, ct);
        logger.LogInformation("Cari SysmondAX'e gönderildi: {AccountId} → {SysmondId} ({Outcome})", account.Id, sysmondId, outcome);
        return new SysmondSendResultDto(SysmondEntityType.Account, account.Id, sysmondId, outcome);
    }

    public async Task<SysmondSendResultDto> SendReceiptAsync(Guid receiptId, CancellationToken ct)
    {
        var receipt = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == receiptId, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        // İptal edilmiş fiş: SysmondAX'teki işleme geri alınır (stok miktarı eski haline döner).
        if (receipt.Status == ReceiptStatus.Cancelled)
            return await UndoReceiptAsync(receipt, ct);

        if (receipt.Status != ReceiptStatus.Approved)
            throw new BadRequestException("Taslak fiş SysmondAX'e gönderilemez; önce onaylanmalıdır.");

        var linked = await FindLinkAsync(SysmondEntityType.Receipt, receipt.Id, ct);
        if (linked is not null)
            return new SysmondSendResultDto(SysmondEntityType.Receipt, receipt.Id, linked.Value, SysmondSendOutcome.AlreadyLinked);

        // Fiş onaylandıktan sonra stok kartı silinmiş olabilir; fişin stoğu yine de gönderilebilmelidir.
        var stock = await db.Stocks.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == receipt.StockId && x.CompanyId == receipt.CompanyId, ct)
            ?? throw new NotFoundException("Fişin stoğu bulunamadı.");

        // Bağımlılıklar: stok SysmondAX'te yoksa önce o gönderilir, sonra dönem ve fiyat ID'si okunur.
        var (sysmondStockId, _) = await EnsureStockAsync(stock, ct);
        var stockPriceId = await ResolveStockPriceIdAsync(sysmondStockId, stock.Code, receipt.Type, ct);
        var periodId = await ResolvePeriodIdAsync(ct);

        var header = await api.PostAsync<SysmondIdWire>("StockReceiptCreateStockReceipt", "api/app/stock-receipt/stock-receipt",
            SysmondMapper.ToReceiptCreate(receipt, periodId, Options), ct);

        try
        {
            await api.PostAsync<SysmondIdWire>("StockReceiptCreateStockReceiptItem", "api/app/stock-receipt/stock-receipt-item",
                SysmondMapper.ToReceiptItemCreate(receipt, header.Id, sysmondStockId, stockPriceId, Options), ct);

            await api.PostAsync<SysmondIdWire>("StockReceiptProcessStockReceipt",
                $"api/app/stock-receipt/{header.Id}/process-stock-receipt", null, ct);
        }
        catch (ExternalServiceException ex)
        {
            // Başlık oluştu ama satır/işleme başarısız: SysmondAX'te taslak fiş kalır. Eşleşme kaydedilmez, ID mesajda verilir.
            logger.LogWarning("SysmondAX fişi yarım kaldı: {ReceiptId} için taslak {SysmondReceiptId} oluştu", receipt.Id, header.Id);
            throw new ExternalServiceException(
                $"{ex.Message} SysmondAX'te {header.Id} ID'li taslak fiş oluştu; tekrar göndermeden önce kontrol edilip silinmelidir.");
        }

        await SaveLinkAsync(receipt.CompanyId, SysmondEntityType.Receipt, receipt.Id, header.Id, ct);
        logger.LogInformation("Fiş SysmondAX'e gönderildi ve işlendi: {ReceiptId} → {SysmondId}", receipt.Id, header.Id);
        return new SysmondSendResultDto(SysmondEntityType.Receipt, receipt.Id, header.Id, SysmondSendOutcome.Created);
    }
    /// <summary>İptal edilen fişin SysmondAX'teki işlemesini geri alır. Fiş SysmondAX'te taslağa döner; silinmez.</summary>
    private async Task<SysmondSendResultDto> UndoReceiptAsync(Receipt receipt, CancellationToken ct)
    {
        var linked = await FindLinkAsync(SysmondEntityType.Receipt, receipt.Id, ct)
            ?? throw new BadRequestException("Fiş SysmondAX'e hiç gönderilmemiş; geri alınacak bir işlem yok.");

        var remote = await api.GetAsync<SysmondStockReceiptWire>("StockReceiptGetStockReceiptById",
            $"api/app/stock-receipt/{linked}/stock-receipt-by-id", ct);

        // Daha önce geri alınmışsa (fiş SysmondAX'te taslak) ikinci kez istek atılmaz.
        if (remote.IsDraft)
            return new SysmondSendResultDto(SysmondEntityType.Receipt, receipt.Id, linked, SysmondSendOutcome.AlreadyUndone);

        await api.PostAsync<SysmondIdWire>("StockReceiptUndoProcessStockReceipt",
            $"api/app/stock-receipt/{linked}/undo-process-stock-receipt", null, ct);

        logger.LogInformation("İptal edilen fişin SysmondAX işlemesi geri alındı: {ReceiptId} → {SysmondId}", receipt.Id, linked);
        return new SysmondSendResultDto(SysmondEntityType.Receipt, receipt.Id, linked, SysmondSendOutcome.Undone);
    }

    // ---------------------------------------------------------------- Yardımcılar

    /// <summary>Stok daha önce eşlenmişse ID'sini, SysmondAX'te aynı kodla varsa onu, yoksa yeni oluşturduğu kartı döner.</summary>
    private async Task<(Guid SysmondId, SysmondSendOutcome Outcome)> EnsureStockAsync(Stock stock, CancellationToken ct)
    {
        var linked = await FindLinkAsync(SysmondEntityType.Stock, stock.Id, ct);
        if (linked is not null) return (linked.Value, SysmondSendOutcome.AlreadyLinked);

        var existing = await FindStockByCodeAsync(stock.Code, ct);

        Guid sysmondId;
        SysmondSendOutcome outcome;
        if (existing is not null)
        {
            (sysmondId, outcome) = (existing.Id, SysmondSendOutcome.Matched);
        }
        else
        {
            var created = await api.PostAsync<SysmondIdWire>("StockCreate", "api/app/stock",
                SysmondMapper.ToStockCreate(stock, Options), ct);
            (sysmondId, outcome) = (created.Id, SysmondSendOutcome.Created);
        }

        await SaveLinkAsync(stock.CompanyId, SysmondEntityType.Stock, stock.Id, sysmondId, ct);
        logger.LogInformation("Stok SysmondAX'e gönderildi: {StockId} → {SysmondId} ({Outcome})", stock.Id, sysmondId, outcome);
        return (sysmondId, outcome);
    }

    private async Task<SysmondStockWire?> FindStockByCodeAsync(string code, CancellationToken ct)
    {
        var matches = await api.GetPagedAsync<SysmondStockWire>("StockQueryGet",
            $"api/app/stock-query?CompanyId={SysmondMapper.RequireCompany(Options)}&Code={Uri.EscapeDataString(code)}&IncludePrice=true", ct);
        return matches.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Alış fişinde "Alış", satış fişinde "Satış" fiyat tipi; bulunamazsa varsayılan fiyat seçilir.</summary>
    /// <remarks>Stok SysmondAX ID'siyle aranır: elle eşlenmiş stokta iki sistemdeki kodlar farklı olabilir.</remarks>
    private async Task<Guid> ResolveStockPriceIdAsync(Guid sysmondStockId, string stockCode, ReceiptType type, CancellationToken ct)
    {
        var matches = await api.GetPagedAsync<SysmondStockWire>("StockQueryGet",
            $"api/app/stock-query?CompanyId={SysmondMapper.RequireCompany(Options)}&Id={sysmondStockId}&IncludePrice=true", ct);
        var stock = matches.FirstOrDefault(s => s.Id == sysmondStockId)
            ?? throw new ExternalServiceException($"'{stockCode}' stoğunun SysmondAX karşılığı ({sysmondStockId}) bulunamadı.");
        var prices = stock.Prices ?? [];
        var wanted = type == ReceiptType.Purchase ? "Alış" : "Satış";

        var price = prices.FirstOrDefault(p => p.StockPriceTypeName?.Contains(wanted, StringComparison.OrdinalIgnoreCase) == true)
            ?? prices.FirstOrDefault(p => p.IsDefault)
            ?? prices.FirstOrDefault();

        return price?.Id ?? throw new ExternalServiceException($"'{stockCode}' kodlu stoğun SysmondAX'te fiyatı yok.");
    }

    /// <summary>Ayarda dönem verilmişse o; yoksa şirketin tek aktif dönemi. Dönemlerde tarih aralığı olmadığı için birden fazlası belirsizdir.</summary>
    private async Task<Guid> ResolvePeriodIdAsync(CancellationToken ct)
    {
        if (Options.CompanyPeriodId is { } configured && configured != Guid.Empty) return configured;

        var companyId = SysmondMapper.RequireCompany(Options);
        var periods = (await GetActivePeriodsAsync(ct)).Where(p => p.CompanyId == companyId).ToList();

        return periods.Count switch
        {
            1 => periods[0].Id,
            0 => throw new ExternalServiceException("SysmondAX şirketinin aktif dönemi yok."),
            _ => throw new ServiceUnavailableException(
                $"SysmondAX şirketinin birden fazla aktif dönemi var. Eksik ayar: {SysmondOptions.SectionName}:CompanyPeriodId.")
        };
    }

    private async Task<List<SysmondPeriodWire>> GetActivePeriodsAsync(CancellationToken ct)
    {
        var periods = await api.GetAsync<List<SysmondPeriodWire>>(
            "UserProfileGetMyCompanyPeriods", "api/app/user-profile/my-company-periods?isActive=true", ct);
        return periods.Where(p => p.IsActive).ToList();
    }

    private async Task<Guid?> FindLinkAsync(SysmondEntityType type, Guid localId, CancellationToken ct) =>
        await db.SysmondLinks.AsNoTracking()
            .Where(x => x.EntityType == type && x.LocalId == localId)
            .Select(x => (Guid?)x.SysmondId)
            .FirstOrDefaultAsync(ct);

    private async Task SaveLinkAsync(Guid companyId, SysmondEntityType type, Guid localId, Guid sysmondId, CancellationToken ct)
    {
        db.SysmondLinks.Add(new SysmondLink { CompanyId = companyId, EntityType = type, LocalId = localId, SysmondId = sysmondId });
        await db.SaveChangesAsync(ct);
    }
}
