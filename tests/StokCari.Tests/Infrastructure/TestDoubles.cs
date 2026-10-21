using StokCari.Core.Entities;
using StokCari.Core.Interfaces;

namespace StokCari.Tests.Infrastructure;

/// <summary>Redis kapalıymış gibi davranır: hiçbir şey saklamaz, servisler her zaman veritabanından okur.</summary>
public sealed class NoOpCacheService : ICacheService
{
    public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);
    public Task SetAsync<T>(string key, T value, TimeSpan? ttl = null) => Task.CompletedTask;
    public Task RemoveAsync(string key) => Task.CompletedTask;
    public Task<long> GetVersionAsync(string scope) => Task.FromResult(0L);
    public Task BumpVersionAsync(string scope) => Task.CompletedTask;
}

public sealed class FakeTokenService : ITokenService
{
    public (string Token, DateTime ExpiresAt) CreateToken(User user) =>
        ($"token-{user.Id:N}", DateTime.UtcNow.AddHours(1));
}
