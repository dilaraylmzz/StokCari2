using Microsoft.EntityFrameworkCore;
using StokCari.Core.Dtos;
using StokCari.Core.Entities;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Tests.Infrastructure;

namespace StokCari.Tests.Services;

/// <summary>
/// Tek bir servise ait olmayan, veri bütünlüğünü koruyan kurallar: hareket tablolarının salt eklenmesi,
/// şirketin otomatik atanması, fişsiz hareketlerin bakiyeye katılması ve eşzamanlı onaylar.
/// </summary>
public class DataIntegrityTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    // ---------------------------------------------------------------- Hareket tabloları salt eklenir

    [Fact]
    public async Task Ledger_UpdatingStockTrans_Throws()
    {
        var tenant = await CreateTenantAsync();
        var receipt = await CreateApprovedPurchaseAsync(tenant, quantity: 10);

        using var scope = Scope(tenant.User);
        var trans = await scope.Db.StockTrans.SingleAsync(t => t.ReceiptId == receipt.Id);
        trans.Quantity = 99;

        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.Db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Ledger_DeletingActTrans_Throws()
    {
        var tenant = await CreateTenantAsync();
        var receipt = await CreateApprovedPurchaseAsync(tenant, quantity: 10);

        using var scope = Scope(tenant.User);
        var trans = await scope.Db.ActTrans.SingleAsync(t => t.ReceiptId == receipt.Id);
        scope.Db.ActTrans.Remove(trans);

        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.Db.SaveChangesAsync(Ct));
    }

    // ---------------------------------------------------------------- Şirketin otomatik atanması (interceptor)

    [Fact]
    public async Task Tenant_AdminWithCompanyHeader_CreatesRecordInThatCompany()
    {
        var tenant = await CreateTenantAsync();

        using (var admin = AdminScope(tenant.CompanyId))
        {
            var stock = await admin.Stocks.CreateAsync(new StockRequest { Code = UniqueCode("S"), Name = "Admin Stok", Unit = "adet" }, Ct);
            Assert.Equal(tenant.CompanyId, stock.CompanyId);
        }

        // Şirketin kendi kullanıcısı da kaydı görebilmeli.
        using var user = Scope(tenant.User);
        var list = await user.Stocks.ListAsync(new PagedQuery { Search = "Admin Stok" }, Ct);
        Assert.Single(list.Items);
    }

    // ---------------------------------------------------------------- Fişsiz hareketler (açılış, düzeltme)

    [Fact]
    public async Task ReceiptlessMovements_AreCountedInBalanceChecks_AndHistory()
    {
        var tenant = await CreateTenantAsync();
        var stockDto = await CreateStockAsync(tenant);
        var accountDto = await CreateAccountAsync(tenant);

        // Fişe bağlı olmayan açılış hareketleri; kart bakiyeleri aynı kayıtta güncellenir.
        using (var scope = Scope(tenant.User))
        {
            var stock = await scope.Db.Stocks.SingleAsync(s => s.Id == stockDto.Id);
            var account = await scope.Db.Accounts.SingleAsync(a => a.Id == accountDto.Id);

            scope.Db.StockTrans.Add(new StockTrans
            {
                StockId = stock.Id, ReceiptId = null, Quantity = 5, Direction = StockDirection.In, TransDate = new DateOnly(2026, 10, 1)
            });
            scope.Db.ActTrans.Add(new ActTrans
            {
                AccountId = account.Id, ReceiptId = null, Amount = 100, Direction = TransDirection.Debit, TransDate = new DateOnly(2026, 10, 1)
            });
            stock.Balance += 5;
            account.Balance += 100;

            await scope.Db.SaveChangesAsync(Ct);
        }

        using (var scope = Scope(tenant.User))
        {
            var stockCheck = await scope.Stocks.CheckBalanceAsync(stockDto.Id, Ct);
            Assert.Equal(5, stockCheck.CalculatedBalance);
            Assert.True(stockCheck.IsConsistent);

            var accountCheck = await scope.Accounts.CheckBalanceAsync(accountDto.Id, Ct);
            Assert.Equal(100, accountCheck.CalculatedBalance);
            Assert.True(accountCheck.IsConsistent);

            var history = await scope.Stocks.ListTransactionsAsync(stockDto.Id, new StockTransactionQuery(), Ct);
            var only = Assert.Single(history.Items);
            Assert.Null(only.ReceiptId);
            Assert.Null(only.DocNo);

            // CompanyId verilmeden eklendi; interceptor istek sahibinin şirketini yazdı.
            Assert.Equal(tenant.CompanyId, (await scope.Db.StockTrans.SingleAsync(t => t.StockId == stockDto.Id)).CompanyId);
        }
    }

    // ---------------------------------------------------------------- Eşzamanlı onay

    [Fact]
    public async Task Approve_TwoConcurrentSalesExceedingStock_OnlyOneSucceeds()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 5);
        await ApproveAsync(tenant, purchase.Id);

        // Stokta 10 var; iki ayrı 6'lık satış aynı anda onaylanırsa ikisi birden geçmemeli (aksi halde stok -2 olurdu).
        var saleA = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 6, 5);
        var saleB = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 6, 5);

        var results = await Task.WhenAll(TryApproveAsync(tenant, saleA.Id), TryApproveAsync(tenant, saleB.Id));

        Assert.Equal(1, results.Count(ok => ok));

        using var scope = Scope(tenant.User);
        Assert.Equal(4, (await scope.Stocks.GetAsync(stock.Id, Ct)).Balance);
        Assert.True((await scope.Stocks.CheckBalanceAsync(stock.Id, Ct)).IsConsistent);
        Assert.True((await scope.Accounts.CheckBalanceAsync(account.Id, Ct)).IsConsistent);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private async Task<ReceiptDto> CreateApprovedPurchaseAsync(Tenant tenant, decimal quantity)
    {
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, quantity, 10);
        return await ApproveAsync(tenant, receipt.Id);
    }

    /// <summary>Onay başarılıysa true; iş kuralı veya eşzamanlılık nedeniyle reddedilirse (409) false.</summary>
    private async Task<bool> TryApproveAsync(Tenant tenant, Guid receiptId)
    {
        try
        {
            await ApproveAsync(tenant, receiptId);
            return true;
        }
        catch (ConflictException)
        {
            return false;
        }
    }

    // ---------------------------------------------------------------- SysmondAX eşleşmeleri

    [Fact]
    public async Task SysmondLink_SameRecordLinkedTwice_IsRejected()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);

        using var scope = Scope(tenant.User);
        scope.Db.SysmondLinks.Add(new SysmondLink { EntityType = SysmondEntityType.Stock, LocalId = stock.Id, SysmondId = Guid.NewGuid() });
        await scope.Db.SaveChangesAsync(Ct);

        // Aynı stok ikinci kez eşlenemez: aynı kaydın SysmondAX'e iki kez gönderilmesi veritabanında da engellenir.
        scope.Db.SysmondLinks.Add(new SysmondLink { EntityType = SysmondEntityType.Stock, LocalId = stock.Id, SysmondId = Guid.NewGuid() });
        await Assert.ThrowsAsync<DbUpdateException>(() => scope.Db.SaveChangesAsync(Ct));
    }
}
