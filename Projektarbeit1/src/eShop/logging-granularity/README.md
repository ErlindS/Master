# Log-Granularitätsstufen L0–L5

Schaltbare Log-Granularität für den eShop-Versuchsaufbau (analog zu `fault-injection/`).

## Verwendung

```bash
# Optional beim Start des AppHost setzen (Standard: L3)
LOG_GRANULARITY=L1 aspire run --apphost src/eShop.AppHost/eShop.AppHost.csproj

# Zur Laufzeit ohne Neustart umschalten
./logging-granularity/log_level.py list
./logging-granularity/log_level.py status
./logging-granularity/log_level.py set L4
./logging-granularity/log_level.py reset
```

## Stufenübersicht

| Stufe | Name | `Default` / `eShop` | Framework / EF Core | Erwartete Sichtbarkeit (F1–F7) |
|-------|------|---------------------|---------------------|--------------------------------|
| **L0** | None (Baseline) | `None` | `None` | Keine Logs (Nullmessung für CPU, RAM, Latenz, Volumen) |
| **L1** | Minimal (`Error`) | `Error` | `Error` | Nur Abstürze / 5xx / Connection-Errors (F2, F6) |
| **L2** | Warnungen (`Warning`) | `Warning` | `Warning` | + HTTP 4xx/5xx und langsame Requests `>= 500 ms` (Symptome von F1/F5) |
| **L3** | Kontrollfluss (`Information`) | `Information` | `Warning` | + strukturierte Request-Dauern, Events & Commands (F1, F2, F5, F6, F7; F3 indirekt; F4 unsichtbar) |
| **L4** | Feingranular (`Debug` + SQL) | `Debug` | AspNetCore `Info`, EF Core SQL `Info` | + Schritt-Dauern (`prep` vs. `dbSave`), SQL-Queries, Heartbeats, `F4` (`Stock validation skipped`) |
| **L5** | Maximal (`Trace`) | `Trace` | `Debug` / EF Core `Info` | Maximales Volumen inkl. Item-Details (Test auf Rauschen / Context-Window-Grenzen bei LLMs) |

## Aufbau

- `eShop.AppHost/LoggingGranularity.cs` initialisiert `logging-granularity/state/logging.json` beim Start und übergibt den Pfad via `LOGGING_FILE` an alle .NET-Dienste.
- `eShop.ServiceDefaults/Extensions.cs` lädt `LOGGING_FILE` mit `reloadOnChange: true` zuletzt in die Konfiguration, sodass alle `appsettings*.json`-Regeln überschrieben werden und Änderungen sofort greifen.
- `eShop.ServiceDefaults/RequestLoggingMiddleware.cs` protokolliert strukturierte HTTP-Requests (Methode, Pfad, Statuscode, Dauer in ms, `TraceId`) abhängig vom aktiven `LogLevel`.
