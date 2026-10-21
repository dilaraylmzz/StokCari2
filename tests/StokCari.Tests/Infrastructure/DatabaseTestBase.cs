using StokCari.Core.Dtos;
using StokCari.Core.Enums;

namespace StokCari.Tests.Infrastructure;

/// <summary>
/// Testler aynı veritabanını paylaşır; birbirini etkilememeleri için her test kendi şirketini ve benzersiz kodlarını oluşturur.
/// </summary>
[Collection(DatabaseCollection.Name)]
public abstract class DatabaseTestBase(DatabaseFixture fixture)
{
    protected const string SaleSeries = "SAT";
    protected const string PurchaseSeries = "ALS";

    protected static readonly CancellationToken Ct = CancellationToken.None;

    protected DatabaseFixture Fixture { get; } = fixture;

    protected TestScope Scope(TestCurrentUser user) => new(Fixture, user);

    protected TestScope AdminScope(Guid? headerCompanyId = null) =>
        Scope(TestCurrentUser.Admin(Fixture.Admin.UserId!.Value, headerCompanyId));

    protected static string UniqueCode(string prefix = "T") => prefix + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    /// <summary>Şirket + şirkete bağlı User rolünde kullanıcı + satış (SAT) ve alış (ALS) serileri.</summary>
    protected async Task<Tenant> CreateTenantAsync()
    {
        CompanyDto company;
        UserDto user;

        using (var admin = AdminScope())
        {
            company = await admin.Companies.CreateAsync(new CompanyRequest { Code = UniqueCode("C"), Name = "Test Şirketi" }, Ct);
            user = await admin.Users.CreateAsync(new CreateUserRequest
            {
                Username = UniqueCode("u").ToLowerInvariant(),
                Email = "user@example.com",
                Password = "User12345!",
                Role = UserRole.User,
                CompanyId = company.Id
            }, Ct);
        }

        ReceiptSeriesDto saleSeries, purchaseSeries;
        using (var admin = AdminScope(company.Id))
        {
            saleSeries = await admin.ReceiptSeries.CreateAsync(new CreateReceiptSeriesRequest { Series = SaleSeries, Type = ReceiptType.Sale }, Ct);
            purchaseSeries = await admin.ReceiptSeries.CreateAsync(new CreateReceiptSeriesRequest { Series = PurchaseSeries, Type = ReceiptType.Purchase }, Ct);
        }

        return new Tenant(company.Id, user.Id, user.Username, TestCurrentUser.User(user.Id, company.Id), saleSeries.Id, purchaseSeries.Id);
    }

    protected async Task<StockDto> CreateStockAsync(Tenant tenant, decimal unitPrice = 10m)
    {
        using var scope = Scope(tenant.User);
        return await scope.Stocks.CreateAsync(new StockRequest { Code = UniqueCode("S"), Name = "Test Stok", Unit = "adet", UnitPrice = unitPrice }, Ct);
    }

    protected async Task<AccountDto> CreateAccountAsync(Tenant tenant, AccountType type = AccountType.Customer)
    {
        using var scope = Scope(tenant.User);
        return await scope.Accounts.CreateAsync(new AccountRequest { Code = UniqueCode("A"), Name = "Test Cari", Type = type }, Ct);
    }

    protected async Task<ReceiptDto> CreateReceiptAsync(
        Tenant tenant, Guid accountId, Guid stockId, ReceiptType type, decimal quantity, decimal unitPrice,
        DateOnly? date = null)
    {
        using var scope = Scope(tenant.User);
        return await scope.Receipts.CreateAsync(new CreateReceiptRequest
        {
            AccountId = accountId,
            StockId = stockId,
            Type = type,
            ReceiptSeriesId = tenant.SeriesIdFor(type),
            ReceiptDate = date ?? new DateOnly(2026, 10, 1),
            Quantity = quantity,
            UnitPrice = unitPrice
        }, Ct);
    }

    protected async Task<ReceiptDto> ApproveAsync(Tenant tenant, Guid receiptId)
    {
        using var scope = Scope(tenant.User);
        return await scope.Receipts.ApproveAsync(receiptId, Ct);
    }

    protected sealed record Tenant(
        Guid CompanyId, Guid UserId, string Username, TestCurrentUser User, Guid SaleSeriesId, Guid PurchaseSeriesId)
    {
        /// <summary>Fiş türüne uygun serinin Id'si (satış -> SAT, alış -> ALS).</summary>
        public Guid SeriesIdFor(ReceiptType type) => type == ReceiptType.Sale ? SaleSeriesId : PurchaseSeriesId;
    }
}
