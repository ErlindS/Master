using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace eShop.ServiceDefaults;

/// <summary>
/// Strukturierte Request-Logging-Middleware für die Granularitätsstufen L0–L5.
/// Nutzt Standard-LogLevel (<c>Trace</c>, <c>Information</c>, <c>Warning</c>, <c>Error</c>),
/// sodass die Ausgabe ohne Neustart über <c>logging.json</c> gesteuert wird.
/// </summary>
public static class RequestLoggingMiddlewareExtensions
{
    private const double SlowRequestThresholdMs = 500.0;

    public static WebApplication UseGranularRequestLogging(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
                path.Equals("/alive", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("eShop.Http.Request");

            // Bei L0 (None) entsteht kein Mess- oder Formatierungsaufwand.
            if (!logger.IsEnabled(LogLevel.Error))
            {
                await next();
                return;
            }

            if (logger.IsEnabled(LogLevel.Trace))
            {
                logger.LogTrace(
                    "HTTP {Method} {Path}{QueryString} started (TraceId={TraceId}, ContentType={ContentType})",
                    context.Request.Method,
                    path,
                    context.Request.QueryString.Value ?? string.Empty,
                    Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier,
                    context.Request.ContentType ?? "-");
            }

            var start = Stopwatch.GetTimestamp();
            try
            {
                await next();
            }
            catch (Exception ex)
            {
                var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                logger.LogError(
                    ex,
                    "HTTP {Method} {Path} failed with unhandled exception after {ElapsedMs:F1} ms (TraceId={TraceId})",
                    context.Request.Method,
                    path,
                    elapsedMs,
                    Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
                throw;
            }

            var durationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var statusCode = context.Response.StatusCode;

            if (statusCode >= 500)
            {
                logger.LogError(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:F1} ms (TraceId={TraceId})",
                    context.Request.Method,
                    path,
                    statusCode,
                    durationMs,
                    Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            }
            else if (statusCode >= 400 || durationMs >= SlowRequestThresholdMs)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:F1} ms (slow={IsSlow}, TraceId={TraceId})",
                        context.Request.Method,
                        path,
                        statusCode,
                        durationMs,
                        durationMs >= SlowRequestThresholdMs,
                        Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
                }
            }
            else if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:F1} ms (TraceId={TraceId})",
                    context.Request.Method,
                    path,
                    statusCode,
                    durationMs,
                    Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            }
        });

        return app;
    }
}
