using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StokCari.Core.Exceptions;

namespace StokCari.Services.Integrations.Sysmond;

/// <summary>
/// SysmondAX Integration API'ye Bearer token ile istek atar ve yanıtı ApiResult sarmalayıcısından çıkarır.
/// Başarı HTTP koduna ek olarak status.success alanından okunur (iş hatası HTTP 200 ile gelebilir).
/// Şimdilik yalnızca yan etkisiz GET istekleri vardır.
/// </summary>
public sealed class SysmondApiClient(
    IHttpClientFactory httpClientFactory,
    SysmondTokenProvider tokens,
    ILogger<SysmondApiClient> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <param name="operationId">OpenAPI operationId; log ve hata mesajlarında hangi çağrının başarısız olduğunu gösterir.</param>
    /// <param name="pathAndQuery">ApiOrigin'e göre göreli yol (ör. "api/app/definitions/ping").</param>
    internal async Task<T> GetAsync<T>(string operationId, string pathAndQuery, CancellationToken ct)
    {
        // Token süresi sunucu tarafında erken bitmiş olabilir: 401'de token bir kez yenilenip tekrar denenir, sonsuz döngü kurulmaz.
        for (var attempt = 1; ; attempt++)
        {
            var token = await tokens.GetTokenAsync(ct);
            using var response = await SendAsync(operationId, pathAndQuery, token, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 1)
            {
                logger.LogWarning("SysmondAX {OperationId} 401 döndü, token yenileniyor", operationId);
                tokens.Invalidate();
                continue;
            }

            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var error = TryDeserialize<SysmondErrorResponse>(body)?.Error;
                logger.LogWarning("SysmondAX {OperationId} başarısız: HTTP {Status} {ErrorCode}", operationId, (int)response.StatusCode, error?.Code);
                throw new ExternalServiceException(
                    $"SysmondAX isteği başarısız: {operationId} (HTTP {(int)response.StatusCode}){(error?.Message is null ? "" : $" - {error.Message}")}");
            }

            var result = TryDeserialize<SysmondApiResult<T>>(body);
            if (result?.Status is null)
            {
                logger.LogWarning("SysmondAX {OperationId} yanıtı okunamadı (HTTP {Status})", operationId, (int)response.StatusCode);
                throw new ExternalServiceException($"SysmondAX yanıtı okunamadı: {operationId}");
            }

            if (!result.Status.Success || result.Data is null)
            {
                logger.LogWarning("SysmondAX {OperationId} iş hatası: {Code} {Message}", operationId, result.Status.Code, result.Status.Message);
                throw new ExternalServiceException(
                    $"SysmondAX işlemi başarısız: {operationId}{(result.Status.Message is null ? "" : $" - {result.Status.Message}")}");
            }

            return result.Data;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string operationId, string pathAndQuery, string token, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(SysmondTokenProvider.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, pathAndQuery);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            return await client.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning("SysmondAX {OperationId} isteği başarısız: sunucuya ulaşılamadı veya zaman aşımı ({Error})", operationId, ex.GetType().Name);
            throw new ExternalServiceException($"SysmondAX'e ulaşılamadı: {operationId}");
        }
    }

    // Proxy HTML veya boş gövde dönebilir; parse hatası istisna yerine null döner, çağıran anlamlı hata üretir.
    private static T? TryDeserialize<T>(string body) where T : class
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
