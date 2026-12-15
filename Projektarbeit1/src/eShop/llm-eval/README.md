# Automatisierte Datenerfassung & lokaler LLM-Benchmark (`llm-eval`)

Zweistufige Pipeline zur Untersuchung des Trade-offs zwischen **Log-Granularität (`L0`–`L5`)**, **Speicher-/Rechenkapazität** und **Fehlerdiagnose durch lokale LLMs unterschiedlicher Parametergrößen**.

## Voraussetzungen

1. **eShop + Grafana/Loki** laufen (Loki ist fest auf `http://localhost:3100` freigegeben):
   ```bash
   aspire run --apphost src/eShop.AppHost/eShop.AppHost.csproj
   ```
2. **k6** ist installiert (für `collect.py`).
3. **Ollama** (oder ein OpenAI-kompatibler Server wie `llama-server`) läuft lokal mit den gewünschten Modellen derselben Familie (für `evaluate.py`), z. B.:
   ```bash
   ollama pull qwen2.5:1.5b
   ollama pull qwen2.5:3b
   ollama pull qwen2.5:7b
   ollama pull qwen2.5:14b
   ```

## Schritt 1: Datensatz & Ressourcen-Overhead erheben (`collect.py`)

Fährt die Matrix `(Granularitätsstufe × Fehler F1–F7 + Kontrolllauf NONE)`, misst CPU, RAM, k6-Latenz und Log-Volumen und exportiert für jeden Lauf das exakte Log-Zeitfenster aus Loki:

```bash
# Kurzer Pilotlauf über ausgewählte Stufen & Fehler
./llm-eval/collect.py run \
  --levels L1 L3 L4 L5 \
  --faults NONE F1 F4 F5 F7 \
  --rate 5 --warmup 20s --duration 60s --cooldown 15s

# Vollständige Matrix (alle 6 Stufen × 8 Fälle)
./llm-eval/collect.py run \
  --levels L0 L1 L2 L3 L4 L5 \
  --faults NONE F1 F2 F3 F4 F5 F6 F7 \
  --repeats 3 --rate 10 --warmup 30s --duration 60s --cooldown 15s
```

Je Lauf entsteht unter `llm-eval/datasets/<run>/<run_id>/`:
- `logs.txt` & `logs.jsonl` – exportierte Logs des Messfensters
- `metrics.json` – CPU% & RAM (je Dienst und gesamt), Log-Zeilen/-Bytes/s und Bytes/Request, k6-Latenz (p50/p95/p99)
- `ground_truth.json` – tatsächlicher Fehler, Ziel-Service und Fehlerkategorie

Manueller Loki-Export der letzten 5 Minuten (z. B. zum Testen):
```bash
./llm-eval/collect.py export-loki --minutes 5 --out llm-eval/datasets/manual-check
```

## Schritt 2: Lokale LLMs vergleichen (`evaluate.py`)

Wertet **denselben** Datensatz mit verschiedenen Modellgrößen bei `temperature=0` und einheitlichem JSON-Schema aus:

```bash
./llm-eval/evaluate.py \
  --dataset llm-eval/datasets/run-<timestamp> \
  --models qwen2.5:1.5b qwen2.5:3b qwen2.5:7b qwen2.5:14b \
  --num-ctx 16384 --max-chars 48000
```

Für `llama-server` / vLLM (OpenAI-kompatible API):
```bash
./llm-eval/evaluate.py \
  --dataset llm-eval/datasets/run-<timestamp> \
  --api-type openai --api-url http://localhost:8080 \
  --models my-local-model
```

Ausgaben unter `llm-eval/results/eval-<timestamp>/`:
- `predictions.jsonl` – jede Einzeldiagnose inkl. Tokens, Inferenzdauer, VRAM, Truncation-Flag und Scores
- `summary.csv` – aggregiert nach `(Modell × Stufe)` für Plots/Statistik (pandas, LaTeX/pgfplots)
- `report.md` – übersichtliche Markdown-Tabelle (Full Match, Service, Kategorie, Detection, False Positives, Log-Volumen, App-CPU, Tokens, Inferenzzeit, VRAM)
