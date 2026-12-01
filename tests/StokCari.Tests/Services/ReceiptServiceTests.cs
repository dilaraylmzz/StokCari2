using Microsoft.EntityFrameworkCore;
using StokCari.Core.Dtos;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Tests.Infrastructure;

namespace StokCari.Tests.Services;

public class ReceiptServiceTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    // ---------------------------------------------------------------- Oluşturma

    [Fact]
    public async Task Create_DraftsHaveNoNumber_AndApprovalNumbersPerSeries()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var firstDraft = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        var secondDraft = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        var saleDraft = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 10);

        Assert.Null(firstDraft.Number);
        Assert.Null(firstDraft.DocNo);
        Assert.Equal(ReceiptStatus.Draft, firstDraft.Status);

        var first = await ApproveAsync(tenant, firstDraft.Id);
        var second = await ApproveAsync(tenant, secondDraft.Id);
        var sale = await ApproveAsync(tenant, saleDraft.Id);

        Assert.Equal(1, first.Number);
        Assert.Equal(2, second.Number);
        Assert.Equal($"{PurchaseSeries}-2", second.DocNo);
        Assert.Equal(1, sale.Number); // her seri kendi sayacını kullanır
        Assert.Equal(account.Name, first.AccountName);
        Assert.Equal(stock.Name, first.StockName);
    }

    [Fact]
    public async Task Create_RoundsTotalAmountToTwoDecimals()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 3, 0.335m);

        Assert.Equal(1.01m, receipt.TotalAmount); // 1.005 -> 1.01 (AwayFromZero)
    }

    [Fact]
    public async Task Create_DoesNotChangeBalances()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 5, 10);

        using var scope = Scope(tenant.User);
        Assert.Equal(0, (await scope.Stocks.GetAsync(stock.Id, Ct)).Balance);
        Assert.Equal(0, (await scope.Accounts.GetAsync(account.Id, Ct)).Balance);
    }

    [Fact]
    public async Task Create_WithoutReceiptDate_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(account.Id, stock.Id, ReceiptType.Sale, tenant.SaleSeriesId);
        request.ReceiptDate = default;

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
        Assert.Contains("tarih", ex.Message);
    }

    [Fact]
    public async Task Create_WithEmptyAccount_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(Guid.Empty, stock.Id, ReceiptType.Sale, tenant.SaleSeriesId);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Create_WithSeriesOfOtherType_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(account.Id, stock.Id, ReceiptType.Sale, tenant.PurchaseSeriesId);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Create_WithUndefinedSeries_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(account.Id, stock.Id, ReceiptType.Sale, Guid.NewGuid());

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Create_LinksSeriesById_AndApprovalBuildsDocNoFromSeriesName()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, purchase.Id);

        using var scope = Scope(tenant.User);
        var draft = await scope.Receipts.CreateAsync(NewRequest(account.Id, stock.Id, ReceiptType.Sale, tenant.SaleSeriesId), Ct);

        Assert.Equal(tenant.SaleSeriesId, draft.ReceiptSeriesId);
        Assert.Null(draft.Number);
        Assert.Null(draft.DocNo);

        var receipt = await ApproveAsync(tenant, draft.Id);
        Assert.Equal(1, receipt.Number);
        Assert.Equal($"{SaleSeries}-1", receipt.DocNo);
    }

    [Fact]
    public async Task Create_WithSeriesOfAnotherCompany_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(account.Id, stock.Id, ReceiptType.Sale, other.SaleSeriesId);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Create_WithStockOfAnotherCompany_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var foreignStock = await CreateStockAsync(other);
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = NewRequest(account.Id, foreignStock.Id, ReceiptType.Sale, tenant.SaleSeriesId);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Create_ConcurrentDrafts_DoNotConsumeSeriesNumbers()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var tasks = Enumerable.Range(0, 4).Select(async _ =>
        {
            using var scope = Scope(tenant.User);
            return await scope.Receipts.CreateAsync(NewRequest(account.Id, stock.Id, ReceiptType.Purchase, tenant.PurchaseSeriesId), Ct);
        });

        var drafts = await Task.WhenAll(tasks);

        Assert.Equal(4, drafts.Select(r => r.Id).Distinct().Count());
        Assert.All(drafts, draft =>
        {
            Assert.Null(draft.Number);
            Assert.Null(draft.DocNo);
        });

        using var scope = Scope(tenant.User);
        var series = await scope.Db.ReceiptSeries.SingleAsync(x => x.Id == tenant.PurchaseSeriesId, Ct);
        Assert.Equal(0, series.LastNumber);
    }

    // ---------------------------------------------------------------- Onay

    [Fact]
    public async Task Approve_Purchase_IncreasesStockAndCreditsAccount()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant, AccountType.Supplier);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 5);

        var approved = await ApproveAsync(tenant, receipt.Id);

        Assert.Equal(ReceiptStatus.Approved, approved.Status);
        Assert.Equal(tenant.UserId, approved.ApprovedBy);
        Assert.NotNull(approved.ApprovedAt);

        using var scope = Scope(tenant.User);
        Assert.Equal(10, (await scope.Stocks.GetAsync(stock.Id, Ct)).Balance);
        Assert.Equal(-50, (await scope.Accounts.GetAsync(account.Id, Ct)).Balance);

        var stockTrans = await scope.Db.StockTrans.SingleAsync(t => t.ReceiptId == receipt.Id);
        Assert.Equal(StockDirection.In, stockTrans.Direction);
        Assert.Equal(10, stockTrans.Quantity);

        var actTrans = await scope.Db.ActTrans.SingleAsync(t => t.ReceiptId == receipt.Id);
        Assert.Equal(TransDirection.Credit, actTrans.Direction);
        Assert.Equal(50, actTrans.Amount);
    }

    [Fact]
    public async Task Approve_Sale_DecreasesStockAndDebitsAccount()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var supplier = await CreateAccountAsync(tenant, AccountType.Supplier);
        var customer = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, supplier.Id, stock.Id, ReceiptType.Purchase, 10, 5);
        await ApproveAsync(tenant, purchase.Id);

        var sale = await CreateReceiptAsync(tenant, customer.Id, stock.Id, ReceiptType.Sale, 4, 8);
        await ApproveAsync(tenant, sale.Id);

        using var scope = Scope(tenant.User);
        Assert.Equal(6, (await scope.Stocks.GetAsync(stock.Id, Ct)).Balance);
        Assert.Equal(32, (await scope.Accounts.GetAsync(customer.Id, Ct)).Balance);

        var stockTrans = await scope.Db.StockTrans.SingleAsync(t => t.ReceiptId == sale.Id);
        Assert.Equal(StockDirection.Out, stockTrans.Direction);

        var actTrans = await scope.Db.ActTrans.SingleAsync(t => t.ReceiptId == sale.Id);
        Assert.Equal(TransDirection.Debit, actTrans.Direction);
    }

    [Fact]
    public async Task Approve_SaleWithInsufficientStock_ThrowsConflict_AndChangesNothing()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 10);

        await Assert.ThrowsAsync<ConflictException>(() => ApproveAsync(tenant, sale.Id));

        using var scope = Scope(tenant.User);
        var unchanged = await scope.Receipts.GetAsync(sale.Id, Ct);
        Assert.Equal(ReceiptStatus.Draft, unchanged.Status);
        Assert.Null(unchanged.Number);
        Assert.Null(unchanged.DocNo);
        Assert.Equal(0, (await scope.Db.ReceiptSeries.SingleAsync(x => x.Id == tenant.SaleSeriesId, Ct)).LastNumber);
        Assert.False(await scope.Db.StockTrans.AnyAsync(t => t.ReceiptId == sale.Id));
        Assert.False(await scope.Db.ActTrans.AnyAsync(t => t.ReceiptId == sale.Id));
    }

    [Fact]
    public async Task Approve_AlreadyApproved_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, receipt.Id);

        await Assert.ThrowsAsync<ConflictException>(() => ApproveAsync(tenant, receipt.Id));
    }

    [Fact]
    public async Task Approve_UnknownReceipt_ThrowsNotFound()
    {
        var tenant = await CreateTenantAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => ApproveAsync(tenant, Guid.NewGuid()));
    }

    // ---------------------------------------------------------------- İptal

    [Fact]
    public async Task Cancel_ReversesBalances_AndKeepsLedgerConsistent()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 5);
        await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 3, 7);
        await ApproveAsync(tenant, sale.Id);

        using (var scope = Scope(tenant.User))
        {
            var cancelled = await scope.Receipts.CancelAsync(sale.Id, Ct);
            Assert.Equal(ReceiptStatus.Cancelled, cancelled.Status);
            Assert.Equal(tenant.UserId, cancelled.CancelledBy);
        }

        using (var scope = Scope(tenant.User))
        {
            Assert.Equal(10, (await scope.Stocks.GetAsync(stock.Id, Ct)).Balance);
            Assert.Equal(-50, (await scope.Accounts.GetAsync(account.Id, Ct)).Balance);

            // Hareket satırları silinmez; iptalli fişin hareketleri hesaba katılmaz.
            Assert.True(await scope.Db.StockTrans.AnyAsync(t => t.ReceiptId == sale.Id));
            Assert.True((await scope.Stocks.CheckBalanceAsync(stock.Id, Ct)).IsConsistent);
            Assert.True((await scope.Accounts.CheckBalanceAsync(account.Id, Ct)).IsConsistent);
        }
    }

    [Fact]
    public async Task Cancel_PurchaseWhoseStockWasSold_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 5, 5);
        await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 4, 5);
        await ApproveAsync(tenant, sale.Id);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<ConflictException>(() => scope.Receipts.CancelAsync(purchase.Id, Ct));
    }

    [Fact]
    public async Task Cancel_DraftReceipt_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<ConflictException>(() => scope.Receipts.CancelAsync(receipt.Id, Ct));
    }

    // ---------------------------------------------------------------- Güncelleme / silme

    [Fact]
    public async Task Update_Draft_RecalculatesTotal()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(tenant.User);
        var updated = await scope.Receipts.UpdateAsync(receipt.Id, new UpdateReceiptRequest
        {
            AccountId = account.Id,
            StockId = stock.Id,
            ReceiptDate = new DateOnly(2026, 10, 2),
            Quantity = 4,
            UnitPrice = 2.5m,
            Description = "  güncellendi  "
        }, Ct);

        Assert.Equal(10m, updated.TotalAmount);
        Assert.Equal("güncellendi", updated.Description);
        Assert.Null(updated.Number);
        Assert.Null(updated.DocNo);
    }

    [Fact]
    public async Task Update_WithoutReceiptDate_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(tenant.User);
        var request = new UpdateReceiptRequest { AccountId = account.Id, StockId = stock.Id, Quantity = 1, UnitPrice = 10 };

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Receipts.UpdateAsync(receipt.Id, request, Ct));
    }

    [Fact]
    public async Task UpdateAndDelete_ApprovedReceipt_ThrowConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, receipt.Id);

        using var scope = Scope(tenant.User);
        var request = new UpdateReceiptRequest
        {
            AccountId = account.Id, StockId = stock.Id, ReceiptDate = new DateOnly(2026, 10, 1), Quantity = 2, UnitPrice = 10
        };

        await Assert.ThrowsAsync<ConflictException>(() => scope.Receipts.UpdateAsync(receipt.Id, request, Ct));
        await Assert.ThrowsAsync<ConflictException>(() => scope.Receipts.DeleteAsync(receipt.Id, Ct));
    }

    [Fact]
    public async Task Delete_Draft_SoftDeletesReceipt()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using (var scope = Scope(tenant.User))
            await scope.Receipts.DeleteAsync(receipt.Id, Ct);

        using (var scope = Scope(tenant.User))
        {
            await Assert.ThrowsAsync<NotFoundException>(() => scope.Receipts.GetAsync(receipt.Id, Ct));

            var row = await scope.Db.Receipts.IgnoreQueryFilters().SingleAsync(r => r.Id == receipt.Id);
            Assert.True(row.IsDeleted);
            Assert.Equal(tenant.UserId, row.DeletedBy);
        }
    }

    // ---------------------------------------------------------------- Listeleme / izolasyon

    [Fact]
    public async Task List_DefaultsToNewestFirst_AndAppliesFilters()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var older = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10, new DateOnly(2026, 1, 1));
        var newer = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10, new DateOnly(2026, 2, 1));
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 10, new DateOnly(2026, 3, 1));

        using var scope = Scope(tenant.User);

        var all = await scope.Receipts.ListAsync(new ReceiptListQuery(), Ct);
        Assert.Equal([sale.Id, newer.Id, older.Id], all.Items.Select(r => r.Id));

        var purchases = await scope.Receipts.ListAsync(new ReceiptListQuery { Type = ReceiptType.Purchase, SortBy = "date" }, Ct);
        Assert.Equal([older.Id, newer.Id], purchases.Items.Select(r => r.Id));

        var ranged = await scope.Receipts.ListAsync(new ReceiptListQuery { DateFrom = new DateOnly(2026, 1, 15), DateTo = new DateOnly(2026, 2, 15) }, Ct);
        Assert.Equal([newer.Id], ranged.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task List_PagesWithoutDuplicatesWhenSortKeysAreEqual()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        for (var i = 0; i < 5; i++)
            await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(tenant.User);
        var ids = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await scope.Receipts.ListAsync(new ReceiptListQuery { SortBy = "total", PageNumber = page, PageSize = 2 }, Ct);
            ids.AddRange(result.Items.Select(r => r.Id));
            Assert.Equal(5, result.TotalCount);
            Assert.Equal(3, result.TotalPages);
        }

        Assert.Equal(5, ids.Distinct().Count());
    }

    [Fact]
    public async Task Get_ReceiptOfAnotherCompany_ThrowsNotFound()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var receipt = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(other.User);
        await Assert.ThrowsAsync<NotFoundException>(() => scope.Receipts.GetAsync(receipt.Id, Ct));
    }

    [Fact]
    public async Task Get_KeepsCardNamesAfterCardIsSoftDeleted()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 2, 10);
        await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 2, 10);
        await ApproveAsync(tenant, sale.Id);

        using (var scope = Scope(tenant.User))
            await scope.Stocks.DeleteAsync(stock.Id, Ct); // bakiye 0 olduğu için silinebilir

        using (var scope = Scope(tenant.User))
            Assert.Equal(stock.Name, (await scope.Receipts.GetAsync(sale.Id, Ct)).StockName);
    }

    private static CreateReceiptRequest NewRequest(Guid accountId, Guid stockId, ReceiptType type, Guid seriesId) => new()
    {
        AccountId = accountId,
        StockId = stockId,
        Type = type,
        ReceiptSeriesId = seriesId,
        ReceiptDate = new DateOnly(2026, 10, 1),
        Quantity = 1,
        UnitPrice = 10
    };
}
