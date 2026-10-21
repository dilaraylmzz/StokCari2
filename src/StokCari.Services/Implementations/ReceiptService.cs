using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StokCari.Core.Enums;
using StokCari.Core.Dtos;
using StokCari.Core.Entities;
using StokCari.Core.Exceptions;
using StokCari.Core.Interfaces;
using StokCari.Data;
using StokCari.Services.Caching;

namespace StokCari.Services.Implementations;

public class ReceiptService(AppDbContext db, IMapper mapper, ICurrentUser user, ICacheService cache, ILogger<ReceiptService> logger) : IReceiptService
{
    // ---------------------------------------------------------------- Listeleme / okuma

    public async Task<PagedResult<ReceiptDto>> ListAsync(ReceiptListQuery q, CancellationToken ct)
    {
        var query = db.Receipts.AsNoTracking();

        if (q.Status.HasValue) query = query.Where(x => x.Status == q.Status.Value);
        if (q.Type.HasValue) query = query.Where(x => x.Type == q.Type.Value);
        if (q.AccountId.HasValue) query = query.Where(x => x.AccountId == q.AccountId.Value);
        if (q.StockId.HasValue) query = query.Where(x => x.StockId == q.StockId.Value);
        if (q.ReceiptSeriesId.HasValue) query = query.Where(x => x.ReceiptSeriesId == q.ReceiptSeriesId.Value);
        if (q.DateFrom.HasValue) query = query.Where(x => x.ReceiptDate >= q.DateFrom.Value);
        if (q.DateTo.HasValue) query = query.Where(x => x.ReceiptDate <= q.DateTo.Value);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var p = SearchHelper.Pattern(q.Search.Trim());
            query = query.Where(x => EF.Functions.ILike(x.DocNo, p) || (x.Description != null && EF.Functions.ILike(x.Description, p)));
        }

        query = (q.SortBy?.ToLowerInvariant(), q.Desc) switch
        {
            ("number", false) => query.OrderBy(x => x.ReceiptSeriesId).ThenBy(x => x.Number).ThenBy(x => x.Id),
            ("number", true) => query.OrderByDescending(x => x.ReceiptSeriesId).ThenByDescending(x => x.Number).ThenBy(x => x.Id),
            ("total", false) => query.OrderBy(x => x.TotalAmount).ThenBy(x => x.Id),
            ("total", true) => query.OrderByDescending(x => x.TotalAmount).ThenBy(x => x.Id),
            ("date", false) => query.OrderBy(x => x.ReceiptDate).ThenBy(x => x.Number).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.ReceiptDate).ThenByDescending(x => x.Number).ThenBy(x => x.Id) // varsayılan: en yeni önce
        };

        var total = await query.CountAsync(ct);
        var rows = await query.Page(q).ToListAsync(ct);
        var items = await ToDtosAsync(rows, ct);

        return new PagedResult<ReceiptDto>(items, total, q.PageNumber, q.PageSize);
    }

    public async Task<ReceiptDto> GetAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        return await ToDtoAsync(entity, ct);
    }

    // ---------------------------------------------------------------- Oluşturma / düzenleme / silme (yalnızca Draft)

    public async Task<ReceiptDto> CreateAsync(CreateReceiptRequest request, CancellationToken ct)
    {
        var companyId = user.RequireCompanyId();
        user.RequireUserId();

        await ValidateReferencesAsync(request.AccountId, request.StockId, request.ReceiptDate, ct);

        var seriesId = request.ReceiptSeriesId!.Value; // [Required] doğrulamasından geçtiği için null olamaz

        // Numara sayacı ile fiş aynı SaveChanges'te (tek transaction) kaydedilir: fiş kaydedilemezse numara da harcanmaz.
        // Aynı seriye eşzamanlı istek gelirse sayaç çakışır; değişiklikler bırakılıp birkaç kez yeniden denenir.
        const int maxAttempts = 5;
        Receipt entity;

        for (var attempt = 1; ; attempt++)
        {
            var (series, number) = await NextNumberAsync(companyId, seriesId, request.Type, ct);

            // İstekteki alanlar (cari, stok, tür, seri, tarih, miktar, fiyat, açıklama) eşlenir; gerisi iş kuralıdır.
            entity = mapper.Map<Receipt>(request);
            entity.Status = ReceiptStatus.Draft;
            entity.Number = number;
            entity.DocNo = $"{series}-{number}";
            entity.TotalAmount = CalculateTotal(entity.Quantity, entity.UnitPrice);

            db.Receipts.Add(entity);

            try
            {
                await db.SaveChangesAsync(ct);
                break;
            }
            catch (DbUpdateException ex) when (IsSeriesConflict(ex) && attempt < maxAttempts)
            {
                logger.LogWarning("Fiş numarası çakışması, yeniden deneniyor {ReceiptSeriesId} (deneme {Attempt})", seriesId, attempt);
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsSeriesConflict(ex))
            {
                throw new ConflictException("Fiş numarası üretilemedi, lütfen tekrar deneyin.");
            }
        }

        logger.LogInformation("Taslak fiş oluşturuldu {ReceiptId} {DocNo}", entity.Id, entity.DocNo);
        return await ToDtoAsync(entity, ct);
    }

    public async Task<ReceiptDto> UpdateAsync(Guid id, UpdateReceiptRequest request, CancellationToken ct)
    {
        var entity = await db.Receipts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        if (entity.Status != ReceiptStatus.Draft)
            throw new ConflictException("Yalnızca taslak fiş düzenlenebilir.");

        await ValidateReferencesAsync(request.AccountId, request.StockId, request.ReceiptDate, ct);

        // Tür, seri ve numara istekte yoktur, bu yüzden eşleme onlara dokunmaz (seri ve numara türe bağlıdır).
        mapper.Map(request, entity);
        entity.TotalAmount = CalculateTotal(entity.Quantity, entity.UnitPrice);

        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.Receipts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        if (entity.Status != ReceiptStatus.Draft)
        {
            throw new ConflictException(
                entity.Status == ReceiptStatus.Approved
                    ? "Onaylı fiş silinemez, iptal edilmelidir."
                    : "İptal edilmiş fiş kapanmış kayıttır, silinemez.");
        }

        db.Receipts.Remove(entity); // soft delete
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Taslak fiş silindi (soft) {ReceiptId}", id);
    }

    // ---------------------------------------------------------------- Onay

    public async Task<ReceiptDto> ApproveAsync(Guid id, CancellationToken ct)
    {
        var userId = user.RequireUserId();
        logger.LogInformation("Fiş onayı başladı {ReceiptId}", id);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var receipt = await db.Receipts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        if (receipt.Status != ReceiptStatus.Draft)
            throw new ConflictException("Yalnızca taslak fiş onaylanabilir.");

        // Onay kararı cache'ten değil veritabanından okunan güncel bakiyeye göre verilir.
        var stock = await db.Stocks.FirstOrDefaultAsync(x => x.Id == receipt.StockId, ct)
            ?? throw new ConflictException("Fişteki stok kartı bulunamadı (silinmiş olabilir).");
        var account = await db.Accounts.FirstOrDefaultAsync(x => x.Id == receipt.AccountId, ct)
            ?? throw new ConflictException("Fişteki cari kartı bulunamadı (silinmiş olabilir).");

        var isSale = receipt.Type == ReceiptType.Sale;
        var signedQuantity = isSale ? -receipt.Quantity : receipt.Quantity;

        if (isSale && stock.Balance < receipt.Quantity)
            throw new ConflictException($"Stok yetersiz. Mevcut: {stock.Balance}, istenen: {receipt.Quantity}.");

        var stockDirection = isSale ? StockDirection.Out : StockDirection.In;
        db.StockTrans.Add(new StockTrans
        {
            CompanyId = receipt.CompanyId,
            StockId = stock.Id,
            ReceiptId = receipt.Id,
            Quantity = receipt.Quantity,
            Direction = stockDirection,
            TransDate = receipt.ReceiptDate
        });
        logger.LogInformation("Stok hareketi üretildi {ReceiptId} {Direction} {Quantity}", receipt.Id, stockDirection, receipt.Quantity);

        db.ActTrans.Add(new ActTrans
        {
            CompanyId = receipt.CompanyId,
            AccountId = account.Id,
            ReceiptId = receipt.Id,
            Amount = receipt.TotalAmount,
            Direction = isSale ? TransDirection.Debit : TransDirection.Credit,
            TransDate = receipt.ReceiptDate
        });
        logger.LogInformation("Cari hareketi üretildi {ReceiptId} {Amount}", receipt.Id, receipt.TotalAmount);

        stock.Balance += signedQuantity;
        account.Balance += isSale ? receipt.TotalAmount : -receipt.TotalAmount;

        receipt.Status = ReceiptStatus.Approved;
        receipt.ApprovedAt = DateTime.UtcNow;
        receipt.ApprovedBy = userId;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning("Fiş onayı eşzamanlılık çakışması nedeniyle geri alındı {ReceiptId}", id);
            throw new ConflictException("Stok veya cari bakiyesi başka bir işlem tarafından değiştirildi, lütfen tekrar deneyin.");
        }

        logger.LogInformation("Fiş onayı tamamlandı (commit) {ReceiptId}", id);

        // Cache, commit'ten SONRA geçersiz kılınır.
        await InvalidateCardsAsync(receipt);

        return await ToDtoAsync(receipt, ct);
    }

    // ---------------------------------------------------------------- İptal

    public async Task<ReceiptDto> CancelAsync(Guid id, CancellationToken ct)
    {
        var userId = user.RequireUserId();
        logger.LogInformation("Fiş iptali başladı {ReceiptId}", id);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var receipt = await db.Receipts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fiş bulunamadı.");

        if (receipt.Status != ReceiptStatus.Approved)
            throw new ConflictException("Yalnızca onaylı fiş iptal edilebilir.");

        // Onaydan sonra kart silinmiş olabilir (bakiyesi sıfırken); bu yüzden filtreler kapatılıp şirket kontrolü elle yapılır.
        var stock = await db.Stocks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == receipt.StockId && x.CompanyId == receipt.CompanyId, ct)
            ?? throw new ConflictException("Fişteki stok kartı bulunamadı.");
        var account = await db.Accounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == receipt.AccountId && x.CompanyId == receipt.CompanyId, ct)
            ?? throw new ConflictException("Fişteki cari kartı bulunamadı.");

        if (stock.IsDeleted || account.IsDeleted)
            throw new ConflictException("Fişte kullanılan stok veya cari kartı silinmiş olduğu için fiş iptal edilemez.");

        var isSale = receipt.Type == ReceiptType.Sale;
        var originalQuantityEffect = isSale ? -receipt.Quantity : receipt.Quantity;
        var originalAmountEffect = isSale ? receipt.TotalAmount : -receipt.TotalAmount;

        // Onaydaki etkinin tersi uygulanır. Hareket satırlarına dokunulmaz; fiş Cancelled olunca geçersiz sayılırlar.
        stock.Balance -= originalQuantityEffect;
        account.Balance -= originalAmountEffect;

        if (stock.Balance < 0)
            throw new ConflictException("İptal, stok bakiyesini negatife düşüreceği için yapılamaz.");

        receipt.Status = ReceiptStatus.Cancelled;
        receipt.CancelledAt = DateTime.UtcNow;
        receipt.CancelledBy = userId;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning("Fiş iptali eşzamanlılık çakışması nedeniyle geri alındı {ReceiptId}", id);
            throw new ConflictException("Stok veya cari bakiyesi başka bir işlem tarafından değiştirildi, lütfen tekrar deneyin.");
        }

        logger.LogInformation("Fiş iptali tamamlandı (commit) {ReceiptId}", id);

        await InvalidateCardsAsync(receipt);

        return await ToDtoAsync(receipt, ct);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static decimal CalculateTotal(decimal quantity, decimal unitPrice) =>
        Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    private async Task ValidateReferencesAsync(Guid accountId, Guid stockId, DateOnly receiptDate, CancellationToken ct)
    {
        // [Required] değer tiplerinde boş değeri yakalamaz; gönderilmeyen alanlar Guid.Empty / 0001-01-01 olarak gelir.
        if (accountId == Guid.Empty || stockId == Guid.Empty)
            throw new BadRequestException("Cari ve stok seçimi zorunludur.");

        if (receiptDate == default)
            throw new BadRequestException("Fiş tarihi zorunludur.");

        // Global query filter: yalnızca aynı şirketin, silinmemiş kartları görünür.
        if (!await db.Accounts.AnyAsync(a => a.Id == accountId, ct))
            throw new BadRequestException("Seçilen cari bulunamadı.");

        if (!await db.Stocks.AnyAsync(s => s.Id == stockId, ct))
            throw new BadRequestException("Seçilen stok bulunamadı.");
    }

    /// <summary>
    /// Seçilen serinin sayacını bir artırır (henüz kaydetmez; fişle aynı SaveChanges'te kaydedilir) ve
    /// belge numarası üretmek için seri adını ve yeni numarayı döndürür.
    /// Seri şirkete ait olmalı ve fişin türüyle aynı türde olmalıdır (satış fişi yalnızca satış serisiyle kesilir).
    /// Eşzamanlılık: sayaç xmin ile korunur; çakışmada CreateAsync işlemi baştan dener.
    /// </summary>
    private async Task<(string Series, int Number)> NextNumberAsync(Guid companyId, Guid seriesId, ReceiptType type, CancellationToken ct)
    {
        var counter = await db.ReceiptSeries
            .FirstOrDefaultAsync(x => x.Id == seriesId && x.CompanyId == companyId, ct);

        if (counter is null)
            throw new BadRequestException("Seçilen fiş serisi bulunamadı. Şirket için tanımlı serilerden biri seçilmelidir.");

        if (counter.Type != type)
            throw new BadRequestException($"'{counter.Series}' serisi {counter.Type} fişleri için tanımlı; {type} fişinde kullanılamaz.");

        counter.LastNumber++;
        return (counter.Series, counter.LastNumber);
    }

    /// <summary>Bakiyesi değişen stok ve cari kartlarının cache kayıtlarını siler. Commit'ten SONRA çağrılmalıdır.</summary>
    private async Task InvalidateCardsAsync(Receipt receipt)
    {
        await cache.InvalidateEntityAsync(CacheEntities.Stock, receipt.CompanyId, receipt.StockId);
        await cache.InvalidateEntityAsync(CacheEntities.Account, receipt.CompanyId, receipt.AccountId);
    }

    private static bool IsSeriesConflict(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException ||
        ex.InnerException is Npgsql.PostgresException
        {
            SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_receipts_company_series_number" or "ux_receipt_series_company_series"
        };

    private async Task<ReceiptDto> ToDtoAsync(Receipt receipt, CancellationToken ct) =>
        (await ToDtosAsync([receipt], ct)).Single();

    /// <summary>
    /// Geçmiş fişlerde stok/cari adının görünmeye devam etmesi için kartlar IgnoreQueryFilters ile okunur
    /// (kart sonradan soft delete edilmiş olabilir). Şirket kontrolü fişlerin kendisinden gelir, fişler zaten izole edilmiştir.
    /// </summary>
    private async Task<List<ReceiptDto>> ToDtosAsync(List<Receipt> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];

        var stockIds = rows.Select(r => r.StockId).Distinct().ToList();
        var accountIds = rows.Select(r => r.AccountId).Distinct().ToList();

        var stockNames = await db.Stocks.IgnoreQueryFilters().AsNoTracking()
            .Where(s => stockIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name })
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var accountNames = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .Select(a => new { a.Id, a.Name })
            .ToDictionaryAsync(a => a.Id, a => a.Name, ct);

        var dtos = mapper.Map<List<ReceiptDto>>(rows);
        foreach (var dto in dtos)
        {
            dto.AccountName = accountNames.GetValueOrDefault(dto.AccountId, "-");
            dto.StockName = stockNames.GetValueOrDefault(dto.StockId, "-");
        }

        return dtos;
    }
}
