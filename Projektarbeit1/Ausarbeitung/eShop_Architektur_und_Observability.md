# eShop: Architektur & Observability-Übersicht (Logs, Traces, Metriken)

Dieses Dokument beschreibt die tatsächliche Architektur des Testsystems **eShop (.NET Aspire)** in `Projektarbeit1/src/eShop` sowie die exakte Ausgestaltung von **Logs**, **Traces**, **Metriken** und **Fehlerinjektion** im aktuellen Stand.

---

## 1. Systemarchitektur

### 1.1 Komponenten & Datenfluss

```mermaid
flowchart LR
    subgraph Load["Last & Steuerung"]
        K6["k6 Lastgenerator<br/>(eshop.js, 80% Browse / 20% Order)"]
        FP["fault.py<br/>(F1–F7, Toxiproxy + faults.json)"]
        LP["log_level.py<br/>(L0–L5, logging.json)"]
    end

    subgraph Frontend["Frontend / BFF"]
        WEB["WebApp (Blazor)"]
        BFF["mobile-bff (YARP)"]
        WHC["WebhookClient"]
    end

    subgraph Services["Microservices (.NET)"]
        ID["Identity.API<br/>(OAuth / OIDC)"]
        CAT["Catalog.API<br/>(REST, Bestand)"]
        BAS["Basket.API<br/>(gRPC, Warenkorb)"]
        ORD["Ordering.API<br/>(REST, Bestellungen)"]
        OP["OrderProcessor<br/>(Background Worker)"]
        PAY["PaymentProcessor<br/>(Event Handler)"]
        WH["Webhooks.API<br/>(REST, Benachrichtigungen)"]
    end

    subgraph Proxy["Fehlerinjektion (Netzwerk)"]
        TOX["Toxiproxy<br/>API :8474<br/>PG :15432 | Redis :16379"]
    end

    subgraph Infra["Datenhaltung & Messaging"]
        PG[("PostgreSQL<br/>(catalogdb, orderingdb,<br/>identitydb, webhooksdb)")]
        RD[("Redis<br/>(Warenkorb)")]
        MQ[["RabbitMQ<br/>(EventBus)"]]
    end

    subgraph Obs["Observability-Stack"]
        LGTM["Grafana LGTM<br/>OTLP :4317/:4318<br/>Grafana :3000 | Loki :3100"]
        ASP["Aspire Dashboard<br/>(OTLP)"]
        EVAL["llm-eval<br/>(collect.py → evaluate.py → Ollama)"]
    end

    K6 --> WEB & CAT & BAS & ORD & ID
    WEB --> CAT & BAS & ORD & ID
    BFF --> CAT & ORD & ID
    WHC --> WH

    CAT & ORD & OP & ID & WH --> TOX --> PG
    BAS --> TOX --> RD

    CAT & BAS & ORD & OP & PAY & WH & WEB <--> MQ

    FP -.-> TOX
    FP -.-> Services
    LP -.-> Services

    Services -. "OTLP (Logs, Traces, Metrics)" .-> LGTM
    Services -. "OTLP" .-> ASP
    LGTM -. "Loki API :3100" .-> EVAL
```

### 1.2 Asynchroner Bestellablauf (Event-Kette über RabbitMQ)

```mermaid
sequenceDiagram
    participant K6 as Client / k6
    participant BAS as Basket.API (gRPC)
    participant ORD as Ordering.API
    participant OP as OrderProcessor
    participant CAT as Catalog.API
    participant PAY as PaymentProcessor

    K6->>BAS: UpdateBasket (Redis via Toxiproxy) [F2, F6]
    K6->>ORD: POST /api/orders (CreateOrderCommand) [F5, F1]
    ORD-->>BAS: OrderStartedIntegrationEvent (Warenkorb leeren)
    Note over OP: Polling GracePeriodManagerService [F3]
    OP-->>ORD: GracePeriodConfirmedIntegrationEvent
    ORD-->>CAT: OrderStatusChangedToAwaitingValidation
    Note over CAT: Bestandsprüfung [F4: verschluckte Exception]
    CAT-->>ORD: OrderStockConfirmed / OrderStockRejected
    ORD-->>PAY: OrderStatusChangedToStockConfirmed
    Note over PAY: Zahlung prüfen [F7: PaymentSucceeded=false]
    PAY-->>ORD: OrderPaymentSucceeded / OrderPaymentFailed
```

---

## 2. Wie fein sind die Logs angelegt?

### 2.1 Zentrale Steuerung (`L0`–`L5`)

- **Konfigurationsmechanismus:** `eShop.AppHost/LoggingGranularity.cs` erzeugt `logging-granularity/state/logging.json` (Standard `L3` oder per `LOG_GRANULARITY`) und übergibt den Pfad via `LOGGING_FILE` an alle .NET-Projekte.
- **Live-Umschaltung:** `eShop.ServiceDefaults/Extensions.cs` lädt `LOGGING_FILE` mit `reloadOnChange: true` **nach** `appsettings*.json`. Ein Wechsel über `./logging-granularity/log_level.py set <L0..L5>` greift sofort ohne Neustart.
- **OpenTelemetry-Export:** Alle Logs werden über `builder.Logging.AddOpenTelemetry` (`IncludeFormattedMessage = true`, `IncludeScopes = true`) per OTLP an das Aspire-Dashboard **und** an Grafana LGTM (**Loki**, Port `3100`) gesendet.

| Stufe | Name | `Default` / `eShop` | Framework / EF Core | Was ist enthalten? |
|---|---|---|---|---|
| **L0** | Baseline | `None` | `None` | Keine Anwendungs-Logs (Nullmessung für Overhead) |
| **L1** | Minimal | `Error` | `Error` | Nur Exceptions, HTTP 5xx, harte Ausfälle |
| **L2** | Warnungen | `Warning` | `Warning` | + HTTP 4xx/5xx, langsame Requests ($\ge 500\text{ ms}$), Retries |
| **L3** | Kontrollfluss | `Information` | `Warning` | + strukturierte HTTP-Request-Logs (Dauer, Status, `TraceId`), Events & Commands |
| **L4** | Feingranular | `Debug` | AspNetCore `Info`, EF Core SQL `Info` | + interne Schritt-Dauern (`prep`/`saveEvent`/`dbSave`), SQL-Queries, Heartbeats, `F4`-Exception |
| **L5** | Maximal | `Trace` | `Debug` / EF Core `Info` | + Request-Start-Logs, Einzelartikel-/Mapping-Details, vollständiges Framework-Debug |

### 2.2 Log-Aufrufe im Code pro Projekt (Ist-Bestand)

| Projekt | `Trace` | `Debug` | `Info` | `Warn` | `Error` | Schwerpunkte im Code |
|---|---:|---:|---:|---:|---:|---|
| **eShop.ServiceDefaults** | 1 | 0 | 1 | 1 | 2 | Zentrale `RequestLoggingMiddleware` für alle HTTP-Services (Status, Dauer, `TraceId`, Slow-Warning $\ge 500\text{ ms}$) |
| **Ordering.API** | 5 | 1 | 27 | 3 | 2 | Command-/Event-Handler, `CreateOrderCommandHandler` (Gesamtdauer `Info`, `prep`/`saveEvent`/`dbSave` `Debug`, Items `Trace`) |
| **Catalog.API** | 3 | 3 | 8 | 0 | 1 | Integration-Events, `OrderStatusChangedToAwaitingValidation`: Abschluss-Summary `Debug`, Einzelartikel `Trace`, **F4** (`Stock validation skipped`) nur auf `Debug` |
| **EventBusRabbitMQ** | 6 | 0 | 1 | 3 | 1 | Publish/Consume-Lifecycle (`Trace`), Retries (`Warn`), Verbindungsfehler (`Error`) |
| **OrderProcessor** | 0 | 5 | 1 | 0 | 1 | `GracePeriodManagerService`: Polling-Heartbeats auf `Debug`, Event-Publish auf `Info` |
| **Basket.API** | 0 | 2 | 4 | 0 | 0 | `BasketService` gRPC: `GetBasket`/`UpdateBasket`-Start auf `Debug`, Update-Dauer & Item-Anzahl auf `Info` |
| **PaymentProcessor** | 0 | 1 | 2 | 0 | 0 | Event-Handling & Publish (`Info`), `PaymentOptions:PaymentSucceeded`-Auswertung (`Debug` für **F7**) |
| **Identity.API** | 0 | 5 | 1 | 0 | 1 | Token-/Login-Flows (`Debug`), Fehler (`Error`) |
| **WebApp** | 0 | 1 | 6 | 0 | 2 | Frontend-Aufrufe & Fehlerbehandlung |
| **Webhooks.API / Client** | 0 | 1 | 8 | 2 | 0 | Webhook-Zustellung & Registrierung |

---

## 3. Wie fein sind Traces angelegt?

Konfiguriert zentral in `eShop.ServiceDefaults/Extensions.cs` (`ConfigureOpenTelemetry`):

- **Sampling:** Im Development-Modus `AlwaysOnSampler()` (**100 % aller Traces** werden aufgezeichnet).
- **Export:** Per OTLP an Aspire-Dashboard und **Grafana Tempo** (über `grafana/otel-lgtm`).
- **Automatische Instrumentierung (alle Dienste):**
  - `AspNetCoreInstrumentation` (eingehende HTTP-Requests)
  - `HttpClientInstrumentation` (ausgehende HTTP-Calls)
  - `GrpcClientInstrumentation` (gRPC-Aufrufe zu `Basket.API`)
  - Aspire-Client-Integrationen für **PostgreSQL / Npgsql / EF Core** und **Redis**
- **Manuelle (Custom) Traces:**
  - `EventBusRabbitMQ` (`ActivitySource("EventBusRabbitMQ")`): eigene Spans beim **Publish** und **Consume** inkl. W3C-Trace-Context-Propagation über RabbitMQ-Header (`RabbitMQEventBus.cs`).
  - `Shared` (`ActivitySource("DbMigrations")`): Spans für Datenbank-Migrationen beim Start (`MigrateDbContextExtensions.cs`).
  - `Experimental.Microsoft.Extensions.AI`: vorbereitet für optionale KI-Features.
- **Fazit zur Trace-Granularität:** Aktuell entspricht das Tracing der **automatischen Stufe + Messaging-Übergänge** (entspricht `S1` im ursprünglichen Konzept). Es gibt **keine** feingranularen fachlichen oder Methoden-Spans in den Domänen-Handlern (`Ordering.API`, `Catalog.API`, `PaymentProcessor`).

---

## 4. Wie fein sind Metriken angelegt?

Konfiguriert zentral in `eShop.ServiceDefaults/Extensions.cs` und exportiert an **Prometheus** (im `grafana/otel-lgtm`-Container):

- **Automatische Standard-Metriken (alle Dienste):**
  - `AspNetCoreInstrumentation`: Request-Dauer, aktive Requests, HTTP-Statuscodes
  - `HttpClientInstrumentation`: ausgehende Request-Dauer, offene Verbindungen
  - `RuntimeInstrumentation`: .NET GC, Heap/RAM, ThreadPool, Exceptions, CPU-Zeit
- **Benutzerdefinierte Fachmetriken:** Aktuell **keine** eigenen `Meter`/Counter für Geschäftsprozesse (nur `Experimental.Microsoft.Extensions.AI` registriert).
- **Externe Messgrößen der Pipeline (`llm-eval/collect.py`):**
  - **System-Ressourcen:** CPU (%) und RAM (RSS MiB) je eShop-.NET-Prozess via `/proc/<pid>/stat` & `/proc/<pid>/status` im 1-Sekunden-Takt.
  - **Last & Latenz:** k6 (`http_reqs`, `http_req_failed`, `p50`/`p95`/`p99`, `dropped_iterations`).
  - **Log-Speichervolumen:** Log-Zeilen, Bytes, Bytes/s, Bytes/Request (direkt aus dem Loki-Export).
  - **LLM-Analysekosten (`llm-eval/evaluate.py`):** Prompt-/Completion-Tokens, Inferenzzeit, Tokens/s, VRAM (via Ollama `/api/ps`).

---

## 5. Übersicht: Fehler F1–F7 und ihre Sichtbarkeit

| ID | Fehler | Ort / Auslöser | Ab welcher Log-Stufe klar erkennbar? |
|---|---|---|---|
| **NONE** | Kontrolllauf (fehlerfrei) | kein Fehler | Prüfung auf False Positives / Halluzinationen in allen Stufen |
| **F1** | Datenbank langsam (+300 ms) | Toxiproxy → `postgres` | **L2/L3** (langsame Requests), **L4** eindeutig als DB-Latenz (`dbSave` + EF Core SQL-Dauer) |
| **F2** | `Basket.API` ausgefallen | Service gestoppt | **L1** (Connection-Errors / HTTP 5xx in `WebApp`/gRPC) |
| **F3** | `OrderProcessor` hängt | `SIGSTOP` / `pause` | **L3** indirekt (fehlende `GracePeriodConfirmed`-Events), **L4** (ausbleibende `Debug`-Heartbeats) |
| **F4** | Geschäftslogik-Fehler verschluckt | `Catalog.API` Flag | **L4** (Exception wird nur auf `Debug` geloggt: `Stock validation skipped`) |
| **F5** | Hohe CPU-Last (+300 ms) | `Ordering.API` Flag | **L2/L3** (langsame `POST /api/orders`), **L4** eindeutig als CPU/Prep (`prep` hoch, `dbSave` normal) |
| **F6** | Redis nicht erreichbar | Toxiproxy `redis` aus | **L1** (Redis-Verbindungsfehler in `Basket.API`) |
| **F7** | Falsche Konfiguration | `PaymentProcessor` Flag | **L3** (`OrderPaymentFailedIntegrationEvent`), **L4** explizit (`PaymentSucceeded=False`) |
