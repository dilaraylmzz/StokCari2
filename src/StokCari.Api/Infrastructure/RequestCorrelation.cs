using Microsoft.AspNetCore.Mvc;

namespace StokCari.Api.Infrastructure;

public static class RequestCorrelation
{
    public const string HeaderName = "X-Correlation-ID";

    public static string GetId(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();

        return !string.IsNullOrWhiteSpace(incoming) && incoming.Length <= 64
            ? incoming
            : context.TraceIdentifier;
    }

    public static void AddResponseHeader(HttpContext context, string correlationId) =>
        context.Response.Headers[HeaderName] = correlationId;

    public static void LogEndpoint<TController>(
        this TController controller,
        ILogger<TController> logger,
        string actionName)
        where TController : ControllerBase
    {
        var correlationId = GetId(controller.HttpContext);
        AddResponseHeader(controller.HttpContext, correlationId);

        logger.LogInformation(
            "API isteği başladı {Controller} {Action}. CorrelationId: {CorrelationId}",
            typeof(TController).Name,
            actionName,
            correlationId);
    }
}
