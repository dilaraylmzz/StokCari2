using Microsoft.Extensions.Logging.Abstractions;
using StokCari.Core.Interfaces;
using StokCari.Data;
using StokCari.Services.Implementations;

namespace StokCari.Tests.Infrastructure;

/// <summary>Bir HTTP isteğine karşılık gelir: tek DbContext ve o isteğin kimliğiyle oluşturulmuş servisler.</summary>
public sealed class TestScope : IDisposable
{
    private readonly DatabaseFixture _fixture;
    private readonly ICacheService _cache = new NoOpCacheService();

    public TestScope(DatabaseFixture fixture, TestCurrentUser user)
    {
        _fixture = fixture;
        User = user;
        Db = fixture.CreateDbContext(user);
    }

    public TestCurrentUser User { get; }
    public AppDbContext Db { get; }

    public CompanyService Companies => new(Db, _fixture.Mapper);
    public UserService Users => new(Db, _fixture.Mapper, User);
    public StockService Stocks => new(Db, _fixture.Mapper, User, _cache, NullLogger<StockService>.Instance);
    public AccountService Accounts => new(Db, _fixture.Mapper, User, _cache, NullLogger<AccountService>.Instance);
    public ReceiptSeriesService ReceiptSeries => new(Db, _fixture.Mapper, User);
    public ReceiptService Receipts => new(Db, _fixture.Mapper, User, _cache, NullLogger<ReceiptService>.Instance);
    public AuthService Auth => new(Db, new FakeTokenService(), NullLogger<AuthService>.Instance);

    public void Dispose() => Db.Dispose();
}
