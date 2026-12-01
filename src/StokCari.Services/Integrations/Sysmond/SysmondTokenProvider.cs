using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StokCari.Core.Exceptions;

namespace StokCari.Services.Integrations.Sysmond;

/// <summary>
/// SysmondAX erişim token'ını alır ve süresi dolana kadar bellekte tutar (singleton).
/// Token: POST /connect/token, form-urlencoded, grant_type=integration_api_grant. Refresh token yoktur; süre dolunca aynı istekle yenisi alınır.
/// Secret ve token değerleri hiçbir zaman loglanmaz.
/// </summary>
public sealed class SysmondTokenProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<SysmondOptions> options,
    ILogger<SysmondTokenProvider> logger)
{
    public const string HttpClientName = "Sysmond";

    // Süre dolmadan biraz önce yenilenir; istek yoldayken token'ın geçersiz olması önlenir.
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);

    // Aynı anda gelen istekler tek bir token isteği yapar.
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (TryGetCached(out var cached)) return cached;

        await _lock.WaitAsync(ct);
        try
        {
            if (TryGetCached(out cached)) return cached;

            var o = options.Value;
            o.EnsureConfigured();

            var client = httpClientFactory.CreateClient(HttpClientName);
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "integration_api_grant",
                ["partner_secret"] = o.PartnerSecret,
                ["client_id"] = o.ClientId,
                ["client_secret"] = o.ClientSecret,
                ["scope"] = "Sysmond"
            });

            HttpResponseMessage response;
            try
            {
                response = await client.PostAsync("connect/token", form, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning("SysmondAX token isteği başarısız: sunucuya ulaşılamadı veya zaman aşımı ({Error})", ex.GetType().Name);
                throw new ExternalServiceException("SysmondAX'e ulaşılamadı (token alınamadı).");
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                var (token, expiresIn, error) = ParseTokenResponse(body);

                if (!response.IsSuccessStatusCode || token is null)
                {
                    // OAuth hata kodu (invalid_client, invalid_grant ...) güvenlidir; secret içermez.
                    logger.LogWarning("SysmondAX token alınamadı: HTTP {Status} {Error}", (int)response.StatusCode, error);
                    throw new ExternalServiceException(
                        $"SysmondAX token alınamadı (HTTP {(int)response.StatusCode}{(error is null ? "" : $", {error}")}). Partner/Client bilgilerini kontrol edin.");
                }

                _accessToken = token;
                _expiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn) - RefreshMargin;
                logger.LogInformation("SysmondAX token alındı, geçerlilik {ExpiresIn} sn", expiresIn);
                return token;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>API 401 döndürdüğünde çağrılır; sonraki istek yeni token alır.</summary>
    public void Invalidate()
    {
        _accessToken = null;
        _expiresAt = default;
    }

    private bool TryGetCached(out string token)
    {
        token = _accessToken ?? "";
        return _accessToken is not null && DateTimeOffset.UtcNow < _expiresAt;
    }

    private static (string? Token, int ExpiresIn, string? Error) ParseTokenResponse(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return (null, 0, null);

            var token = root.TryGetProperty("access_token", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            var expiresIn = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var seconds) ? seconds : 0;
            var error = root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String ? err.GetString() : null;

            // Süre bilgisi gelmezse token kısa süre kullanılır; sabit 3600 varsayılmaz.
            return (token, expiresIn > 0 ? expiresIn : (int)RefreshMargin.TotalSeconds * 2, error);
        }
        catch (JsonException)
        {
            return (null, 0, null);
        }
    }
}
