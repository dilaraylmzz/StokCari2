using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StokCari.Core.Exceptions;

namespace StokCari.Services.Integrations.Sysmond;

/// <summary>
/// SysmondAX Integration API'ye Bearer token ile istek atar ve yanıtı ApiResult sarmalayıcısından çıkarır.
/// Başarı HTTP koduna ek olarak status.success alanından okunur (iş hatası HTTP 200 ile gelebilir).
/// GET istekleri yan etkisizdir; POST istekleri SysmondAX'te kayıt oluşturur veya işler.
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
        var body = await ExecuteAsync(HttpMethod.Get, operationId, pathAndQuery, null, ct);
        return UnwrapData<T>(operationId, body);
    }

    /// <summary>Sayfalı sorgular: yanıt {status, totalCount, items} biçimindedir (data sarmalayıcısı yoktur).</summary>
    internal async Task<List<T>> GetPagedAsync<T>(string operationId, string pathAndQuery, CancellationToken ct)
    {
        var body = await ExecuteAsync(HttpMethod.Get, operationId, pathAndQuery, null, ct);
        var result = TryDeserialize<SysmondPagedResult<T>>(body);
        EnsureSuccess(operationId, result?.Status);
        return result!.Items ?? [];
    }

    /// <summary>SysmondAX'te kayıt oluşturur veya işler. Yan etkilidir; yalnızca bilinçli gönderim akışlarından çağrılır.</summary>
    internal async Task<T> PostAsync<T>(string operationId, string pathAndQuery, object? payload, CancellationToken ct)
    {
        var body = await ExecuteAsync(HttpMethod.Post, operationId, pathAndQuery, payload, ct);
        return UnwrapData<T>(operationId, body);
    }

    /// <summary>İsteği atar, HTTP hatalarını ExternalServiceException'a çevirir ve yanıt gövdesini döner.</summary>
    private async Task<string> ExecuteAsync(HttpMethod method, string operationId, string pathAndQuery, object? payload, CancellationToken ct)
    {
        // Token süresi sunucu tarafında erken bitmiş olabilir: 401'de token bir kez yenilenip tekrar denenir, sonsuz döngü kurulmaz.
        // 401 isteğin işlenmediğini gösterdiği için POST'u tekrarlamak da güvenlidir.
        for (var attempt = 1; ; attempt++)
        {
            var token = await tokens.GetTokenAsync(ct);
            using var response = await SendAsync(method, operationId, pathAndQuery, payload, token, ct);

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
                var description = error?.Describe();
                throw new ExternalServiceException(
                    $"SysmondAX isteği başarısız: {operationId} (HTTP {(int)response.StatusCode}){(description is null ? "" : $" - {description}")}");
            }

            return body;
        }
    }

    private T UnwrapData<T>(string operationId, string body)
    {
        var result = TryDeserialize<SysmondApiResult<T>>(body);
        EnsureSuccess(operationId, result?.Status);

        if (result!.Data is null)
        {
            logger.LogWarning("SysmondAX {OperationId} yanıtında veri yok", operationId);
            throw new ExternalServiceException($"SysmondAX işlemi başarısız: {operationId} - yanıtta veri yok");
        }

        return result.Data;
    }

    private void EnsureSuccess(string operationId, SysmondApiStatus? status)
    {
        if (status is null)
        {
            logger.LogWarning("SysmondAX {OperationId} yanıtı okunamadı", operationId);
            throw new ExternalServiceException($"SysmondAX yanıtı okunamadı: {operationId}");
        }

        if (!status.Success)
        {
            logger.LogWarning("SysmondAX {OperationId} iş hatası: {Code} {Message}", operationId, status.Code, status.Message);
            throw new ExternalServiceException(
                $"SysmondAX işlemi başarısız: {operationId}{(status.Message is null ? "" : $" - {status.Message}")}");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string operationId, string pathAndQuery, object? payload, string token, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(SysmondTokenProvider.HttpClientName);
        using var request = new HttpRequestMessage(method, pathAndQuery);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload, payload.GetType(), options: JsonOptions);
        }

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
