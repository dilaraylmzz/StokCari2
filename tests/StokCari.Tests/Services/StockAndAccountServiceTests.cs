using StokCari.Core.Dtos;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Tests.Infrastructure;

namespace StokCari.Tests.Services;

public class StockAndAccountServiceTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    // ---------------------------------------------------------------- Stok

    [Fact]
    public async Task Stock_Create_TrimsFields_AndStartsWithZeroBalance()
    {
        var tenant = await CreateTenantAsync();
        var code = UniqueCode("S");

        using var scope = Scope(tenant.User);
        var stock = await scope.Stocks.CreateAsync(new StockRequest { Code = $"  {code} ", Name = " Elma ", Unit = " kg ", UnitPrice = 20 }, Ct);

        Assert.Equal(code, stock.Code);
        Assert.Equal("Elma", stock.Name);
        Assert.Equal("kg", stock.Unit);
        Assert.Equal(0, stock.Balance);
        Assert.Equal(tenant.CompanyId, stock.CompanyId);
    }

    [Fact]
    public async Task Stock_CreateWithDuplicateCode_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var existing = await CreateStockAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = new StockRequest { Code = existing.Code, Name = "Diğer", Unit = "adet" };

        await Assert.ThrowsAsync<ConflictException>(() => scope.Stocks.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Stock_SameCodeInAnotherCompany_IsAllowed()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var existing = await CreateStockAsync(tenant);

        using var scope = Scope(other.User);
        var stock = await scope.Stocks.CreateAsync(new StockRequest { Code = existing.Code, Name = "Diğer", Unit = "adet" }, Ct);

        Assert.Equal(existing.Code, stock.Code);
    }

    [Fact]
    public async Task Stock_CodeOfDeletedStock_CanBeReused()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);

        using (var scope = Scope(tenant.User))
            await scope.Stocks.DeleteAsync(stock.Id, Ct);

        using (var scope = Scope(tenant.User))
        {
            var reused = await scope.Stocks.CreateAsync(new StockRequest { Code = stock.Code, Name = "Yeni", Unit = "adet" }, Ct);
            Assert.NotEqual(stock.Id, reused.Id);
        }
    }

    [Fact]
    public async Task Stock_DeleteWithBalance_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, purchase.Id);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<ConflictException>(() => scope.Stocks.DeleteAsync(stock.Id, Ct));
    }

    [Fact]
    public async Task Stock_DeleteUsedInDraftReceipt_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<ConflictException>(() => scope.Stocks.DeleteAsync(stock.Id, Ct));
    }

    [Fact]
    public async Task Stock_GetFromAnotherCompany_ThrowsNotFound()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);

        using var scope = Scope(other.User);
        await Assert.ThrowsAsync<NotFoundException>(() => scope.Stocks.GetAsync(stock.Id, Ct));
    }

    [Fact]
    public async Task Stock_List_SearchesByCodeOrName_AndIsolatesCompanies()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        await CreateStockAsync(other);

        using var scope = Scope(tenant.User);
        var all = await scope.Stocks.ListAsync(new PagedQuery(), Ct);
        Assert.Equal([stock.Id], all.Items.Select(s => s.Id));

        var byCode = await scope.Stocks.ListAsync(new PagedQuery { Search = stock.Code[3..8].ToLowerInvariant() }, Ct);
        Assert.Single(byCode.Items);

        // ILIKE joker karakterleri kaçırılır: "%" her şeyle eşleşmemeli.
        var wildcard = await scope.Stocks.ListAsync(new PagedQuery { Search = "%" }, Ct);
        Assert.Empty(wildcard.Items);
    }

    [Fact]
    public async Task Stock_CheckBalance_IsConsistentAfterApprovals()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 7, 10);
        await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 2, 10);
        await ApproveAsync(tenant, sale.Id);

        using var scope = Scope(tenant.User);
        var check = await scope.Stocks.CheckBalanceAsync(stock.Id, Ct);

        Assert.Equal(5, check.StoredBalance);
        Assert.Equal(5, check.CalculatedBalance);
        Assert.True(check.IsConsistent);
    }

    // ---------------------------------------------------------------- Stok hareket geçmişi

    [Fact]
    public async Task Stock_Transactions_ListsMovementsWithDocNo_NewestFirst()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 20, new DateOnly(2026, 10, 1));
        purchase = await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 2, 20, new DateOnly(2026, 10, 2));
        sale = await ApproveAsync(tenant, sale.Id);

        using var scope = Scope(tenant.User);
        var result = await scope.Stocks.ListTransactionsAsync(stock.Id, new StockTransactionQuery(), Ct);

        Assert.Equal(2, result.TotalCount);
        var latest = result.Items[0];
        Assert.Equal(sale.Id, latest.ReceiptId);
        Assert.Equal(sale.DocNo, latest.DocNo);
        Assert.Equal(ReceiptType.Sale, latest.ReceiptType);
        Assert.Equal(StockDirection.Out, latest.Direction);
        Assert.Equal(2, latest.Quantity);

        var first = result.Items[1];
        Assert.Equal(purchase.DocNo, first.DocNo);
        Assert.Equal(StockDirection.In, first.Direction);
        Assert.Equal(10, first.Quantity);
    }

    [Fact]
    public async Task Stock_Transactions_ExcludeDraftAndCancelledReceipts()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 20);
        purchase = await ApproveAsync(tenant, purchase.Id);
        var cancelled = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 3, 20);
        cancelled = await ApproveAsync(tenant, cancelled.Id);
        await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 20); // taslak: hareket üretmez

        using var scope = Scope(tenant.User);
        await scope.Receipts.CancelAsync(cancelled.Id, Ct);
        var result = await scope.Stocks.ListTransactionsAsync(stock.Id, new StockTransactionQuery(), Ct);

        var only = Assert.Single(result.Items);
        Assert.Equal(purchase.DocNo, only.DocNo);
    }

    [Fact]
    public async Task Stock_Transactions_FiltersByDirectionAndDate_AndPages()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        foreach (var day in new[] { 1, 2, 3 })
        {
            var p = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 5, 10, new DateOnly(2026, 10, day));
            await ApproveAsync(tenant, p.Id);
        }
        var s = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 10, new DateOnly(2026, 10, 3));
        await ApproveAsync(tenant, s.Id);

        using var scope = Scope(tenant.User);
        var ins = await scope.Stocks.ListTransactionsAsync(stock.Id, new StockTransactionQuery { Direction = StockDirection.In }, Ct);
        var fromDay2 = await scope.Stocks.ListTransactionsAsync(stock.Id, new StockTransactionQuery { DateFrom = new DateOnly(2026, 10, 2) }, Ct);
        var page2 = await scope.Stocks.ListTransactionsAsync(stock.Id, new StockTransactionQuery { PageNumber = 2, PageSize = 3 }, Ct);

        Assert.Equal(3, ins.TotalCount);
        Assert.All(ins.Items, t => Assert.Equal(StockDirection.In, t.Direction));
        Assert.Equal(3, fromDay2.TotalCount);
        Assert.Equal(4, page2.TotalCount);
        var oldest = Assert.Single(page2.Items);
        Assert.Equal(new DateOnly(2026, 10, 1), oldest.TransDate);
    }

    [Fact]
    public async Task Stock_TransactionsOfAnotherCompany_ThrowsNotFound()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();
        var foreignStock = await CreateStockAsync(other);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            scope.Stocks.ListTransactionsAsync(foreignStock.Id, new StockTransactionQuery(), Ct));
    }

    // ---------------------------------------------------------------- Cari

    [Fact]
    public async Task Account_CreateWithDuplicateCode_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var existing = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = new AccountRequest { Code = existing.Code, Name = "Diğer", Type = AccountType.Customer };

        await Assert.ThrowsAsync<ConflictException>(() => scope.Accounts.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task Account_UpdateToExistingCode_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var first = await CreateAccountAsync(tenant);
        var second = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var request = new AccountRequest { Code = first.Code, Name = second.Name, Type = AccountType.Customer };

        await Assert.ThrowsAsync<ConflictException>(() => scope.Accounts.UpdateAsync(second.Id, request, Ct));
    }

    [Fact]
    public async Task Account_Update_ChangesFields()
    {
        var tenant = await CreateTenantAsync();
        var account = await CreateAccountAsync(tenant);

        using var scope = Scope(tenant.User);
        var updated = await scope.Accounts.UpdateAsync(account.Id, new AccountRequest
        {
            Code = account.Code,
            Name = " Yeni Ad ",
            Type = AccountType.Supplier,
            Email = " a@b.com "
        }, Ct);

        Assert.Equal("Yeni Ad", updated.Name);
        Assert.Equal(AccountType.Supplier, updated.Type);
        Assert.Equal("a@b.com", updated.Email);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task Account_List_FiltersByType()
    {
        var tenant = await CreateTenantAsync();
        var customer = await CreateAccountAsync(tenant);
        await CreateAccountAsync(tenant, AccountType.Supplier);

        using var scope = Scope(tenant.User);
        var result = await scope.Accounts.ListAsync(new AccountListQuery { Type = AccountType.Customer }, Ct);

        Assert.Equal([customer.Id], result.Items.Select(a => a.Id));
    }

    [Fact]
    public async Task Account_DeleteWithBalance_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, purchase.Id);

        using var scope = Scope(tenant.User);
        await Assert.ThrowsAsync<ConflictException>(() => scope.Accounts.DeleteAsync(account.Id, Ct));
    }

    [Fact]
    public async Task Account_CheckBalance_CountsDebitsMinusCredits_AndIgnoresCancelled()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);

        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 10, 3); // alacak 30
        await ApproveAsync(tenant, purchase.Id);
        var sale = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 2, 50);        // borç 100
        await ApproveAsync(tenant, sale.Id);
        var cancelled = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 40);   // iptal edilecek
        await ApproveAsync(tenant, cancelled.Id);

        using (var scope = Scope(tenant.User))
            await scope.Receipts.CancelAsync(cancelled.Id, Ct);

        using (var scope = Scope(tenant.User))
        {
            var check = await scope.Accounts.CheckBalanceAsync(account.Id, Ct);

            Assert.Equal(70, check.CalculatedBalance);
            Assert.Equal(70, check.StoredBalance);
            Assert.True(check.IsConsistent);
        }
    }

    [Fact]
    public async Task Account_CreateAsAdminWithoutCompanyHeader_ThrowsBadRequest()
    {
        using var scope = AdminScope();
        var request = new AccountRequest { Code = UniqueCode("A"), Name = "Cari", Type = AccountType.Customer };

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Accounts.CreateAsync(request, Ct));
    }
}
