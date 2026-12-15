using System.Text.Json;

namespace eShop.AppHost;

/// <summary>
/// Versuchsaufbau Projektarbeit: Schaltbare Log-Granularitätsstufen L0–L5.
/// </summary>
/// <remarks>
/// Alle Dienste laden <c>logging-granularity/state/logging.json</c> mit <c>reloadOnChange: true</c>
/// (siehe <c>eShop.ServiceDefaults</c>). Beim Start des AppHost wird die Datei auf die per
/// <c>LOG_GRANULARITY</c> gewählte Stufe (Standard: <c>L3</c>) initialisiert.
/// Zur Laufzeit kann die Stufe ohne Neustart über <c>logging-granularity/log_level.py</c> gewechselt werden.
/// </remarks>
internal static class LoggingGranularity
{
    public const string DefaultLevel = "L3";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static IDistributedApplicationBuilder AddLoggingGranularity(this IDistributedApplicationBuilder builder)
    {
        var stateDir = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "logging-granularity", "state"));
        var loggingFile = Path.Combine(stateDir, "logging.json");
        var level = (Environment.GetEnvironmentVariable("LOG_GRANULARITY") ?? DefaultLevel).Trim().ToUpperInvariant();

        if (builder.ExecutionContext.IsRunMode)
        {
            Directory.CreateDirectory(stateDir);
            File.WriteAllText(loggingFile, BuildConfigJson(level));
        }

        builder.Eventing.Subscribe<BeforeStartEvent>((@event, ct) =>
        {
            foreach (var p in @event.Model.Resources.OfType<Aspire.Hosting.Dotnet.DotnetProjectResource>())
            {
                p.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
                {
                    context.EnvironmentVariables["LOGGING_FILE"] = loggingFile;
                }));
            }

            return Task.CompletedTask;
        });

        return builder;
    }

    private static string BuildConfigJson(string level)
    {
        var logLevels = level switch
        {
            "L0" => new Dictionary<string, string>
            {
                ["Default"] = "None",
                ["System"] = "None",
                ["Microsoft"] = "None",
                ["Microsoft.AspNetCore"] = "None",
                ["Microsoft.EntityFrameworkCore"] = "None",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "None",
                ["eShop"] = "None",
            },
            "L1" => new Dictionary<string, string>
            {
                ["Default"] = "Error",
                ["System"] = "Error",
                ["Microsoft"] = "Error",
                ["Microsoft.AspNetCore"] = "Error",
                ["Microsoft.EntityFrameworkCore"] = "Error",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "Error",
                ["eShop"] = "Error",
            },
            "L2" => new Dictionary<string, string>
            {
                ["Default"] = "Warning",
                ["System"] = "Warning",
                ["Microsoft"] = "Warning",
                ["Microsoft.AspNetCore"] = "Warning",
                ["Microsoft.EntityFrameworkCore"] = "Warning",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "Warning",
                ["eShop"] = "Warning",
            },
            "L4" => new Dictionary<string, string>
            {
                ["Default"] = "Debug",
                ["System"] = "Information",
                ["Microsoft"] = "Information",
                ["Microsoft.AspNetCore"] = "Information",
                ["Microsoft.EntityFrameworkCore"] = "Warning",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "Information",
                ["eShop"] = "Debug",
            },
            "L5" => new Dictionary<string, string>
            {
                ["Default"] = "Trace",
                ["System"] = "Debug",
                ["Microsoft"] = "Debug",
                ["Microsoft.AspNetCore"] = "Debug",
                ["Microsoft.EntityFrameworkCore"] = "Information",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "Debug",
                ["eShop"] = "Trace",
            },
            _ => new Dictionary<string, string> // L3 (Standard)
            {
                ["Default"] = "Information",
                ["System"] = "Warning",
                ["Microsoft"] = "Warning",
                ["Microsoft.AspNetCore"] = "Warning",
                ["Microsoft.EntityFrameworkCore"] = "Warning",
                ["Microsoft.EntityFrameworkCore.Database.Command"] = "Warning",
                ["eShop"] = "Information",
            },
        };

        var effectiveLevel = level is "L0" or "L1" or "L2" or "L3" or "L4" or "L5" ? level : DefaultLevel;
        var payload = new
        {
            Logging = new
            {
                Granularity = effectiveLevel,
                LogLevel = logLevels,
            }
        };

        return JsonSerializer.Serialize(payload, JsonOptions) + "\n";
    }
}
