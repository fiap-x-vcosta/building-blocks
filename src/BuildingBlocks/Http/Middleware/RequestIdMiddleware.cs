using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Logging;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace BuildingBlocks.Http.Middleware;

public sealed class RequestIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Request-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.NewGuid().ToString("N");
        }

        context.TraceIdentifier = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (CorrelationContext.Begin(correlationId))
        using (LogContext.PushProperty(LogPropertyNames.CorrelationId, correlationId))
        {
            await next(context);
        }
    }
}
