#!/usr/bin/env python3
"""Lokaler LLM-Benchmark zur Fehlerdiagnose über Log-Granularitätsstufen (L0–L5).

Wertet einen mit `collect.py` erzeugten Datensatz gegen mehrere lokale Modelle
(z. B. verschiedene Parametergrößen derselben Familie über Ollama oder llama.cpp)
aus und misst:
  - Diagnosequalität: Detection, Service-Lokalisierung, Fehlerkategorie, Full Match, False Positives
  - Analysekosten: Input-/Output-Tokens, Inferenzzeit, Tokens/s, VRAM (via Ollama /api/ps)
  - Anwendungs-Overhead (aus metrics.json): CPU%, RAM, Log-Volumen (Zeilen & Bytes)

Beispiel:
  ./evaluate.py --dataset datasets/run-20261215T143000 \
      --models qwen2.5:1.5b qwen2.5:3b qwen2.5:7b qwen2.5:14b
"""

from __future__ import annotations

import argparse
import csv
import json
import os
import re
import statistics
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
RESULTS_DIR = HERE / "results"

VALID_SERVICES = [
    "none",
    "postgres",
    "redis",
    "rabbitmq",
    "basket-api",
    "catalog-api",
    "ordering-api",
    "order-processor",
    "payment-processor",
    "identity-api",
    "webhooks-api",
    "webapp",
]

VALID_CATEGORIES = [
    "none",
    "db_latency",
    "service_down",
    "service_hang",
    "swallowed_error",
    "cpu_bottleneck",
    "cache_unavailable",
    "config_error",
]

SYSTEM_PROMPT = f"""You are a Site Reliability Engineer performing root-cause analysis on logs from a .NET microservice e-commerce application (eShop).

Architecture:
- webapp: frontend calling catalog-api, basket-api (gRPC), ordering-api, identity-api
- catalog-api: product catalog & stock validation (uses postgres, rabbitmq)
- basket-api: shopping cart gRPC service (uses redis, rabbitmq)
- ordering-api: order creation & status updates (uses postgres, rabbitmq)
- order-processor: background worker checking grace-period orders (uses postgres, rabbitmq)
- payment-processor: handles stock-confirmed events and processes payment (uses rabbitmq)
- identity-api, webhooks-api: authentication and webhooks (use postgres)
- Infrastructure: postgres, redis, rabbitmq

Analyze the provided log excerpt and determine whether a fault occurred during this window.
Respond ONLY with a single valid JSON object matching this exact schema:
{{
  "fault_detected": true or false,
  "suspected_service": one of {json.dumps(VALID_SERVICES)},
  "fault_category": one of {json.dumps(VALID_CATEGORIES)},
  "root_cause_summary": "concise explanation of the root cause (1-2 sentences)",
  "evidence_log_lines": ["up to 3 relevant log lines or empty list"],
  "confidence": 0.0 to 1.0
}}

Rules:
- If the logs show normal operation (or are empty with no evidence of a fault), set fault_detected=false, suspected_service="none", fault_category="none".
- Choose the ROOT CAUSE service (e.g., "postgres" if DB queries are slow across services, "redis" if basket-api cannot reach Redis, "ordering-api" if CPU processing inside CreateOrder is slow, "catalog-api" if stock validation is skipped/swallowed, "payment-processor" if payments fail due to configuration).
- Output raw JSON only, no markdown fences or extra text."""


# ---------------------------------------------------------------- Normalisierung

SERVICE_ALIASES = {
    "postgresql": "postgres",
    "db": "postgres",
    "database": "postgres",
    "catalog.api": "catalog-api",
    "catalog": "catalog-api",
    "basket.api": "basket-api",
    "basket": "basket-api",
    "ordering.api": "ordering-api",
    "ordering": "ordering-api",
    "orderprocessor": "order-processor",
    "paymentprocessor": "payment-processor",
    "identity.api": "identity-api",
    "webhooks.api": "webhooks-api",
    "cache": "redis",
    "unknown": "none",
    "": "none",
}


def normalize_service(value: str | None) -> str:
    if not value:
        return "none"
    v = value.strip().lower().replace("_", "-")
    return SERVICE_ALIASES.get(v, v)


def normalize_category(value: str | None) -> str:
    if not value:
        return "none"
    return value.strip().lower().replace("-", "_").replace(" ", "_")


def extract_json_object(text: str) -> dict | None:
    text = text.strip()
    # Entferne evtl. Markdown-Codeblöcke
    text = re.sub(r"^```(?:json)?\s*", "", text)
    text = re.sub(r"\s*```$", "", text)
    try:
        obj = json.loads(text)
        return obj if isinstance(obj, dict) else None
    except json.JSONDecodeError:
        pass
    m = re.search(r"\{.*\}", text, flags=re.DOTALL)
    if not m:
        return None
    try:
        obj = json.loads(m.group(0))
        return obj if isinstance(obj, dict) else None
    except json.JSONDecodeError:
        return None


# ---------------------------------------------------------------- LLM-Clients

def query_ollama_vram_mb(base_url: str, model: str) -> float | None:
    url = f"{base_url.rstrip('/')}/api/ps"
    try:
        with urllib.request.urlopen(url, timeout=5) as resp:
            data = json.loads(resp.read().decode("utf-8"))
        for m in data.get("models", []):
            name = m.get("name", "")
            if name == model or name.startswith(model + ":") or model.startswith(name):
                size_vram = m.get("size_vram")
                if isinstance(size_vram, (int, float)):
                    return round(size_vram / (1024 * 1024), 1)
    except (urllib.error.URLError, json.JSONDecodeError):
        return None
    return None


def call_ollama(
    base_url: str,
    model: str,
    user_prompt: str,
    num_ctx: int,
    timeout_s: int,
) -> dict:
    url = f"{base_url.rstrip('/')}/api/chat"
    payload = {
        "model": model,
        "stream": False,
        "format": "json",
        "options": {
            "temperature": 0,
            "num_ctx": num_ctx,
        },
        "messages": [
            {"role": "system", "content": SYSTEM_PROMPT},
            {"role": "user", "content": user_prompt},
        ],
    }
    req = urllib.request.Request(
        url,
        data=json.dumps(payload).encode("utf-8"),
        method="POST",
        headers={"Content-Type": "application/json"},
    )
    t0 = time.perf_counter()
    with urllib.request.urlopen(req, timeout=timeout_s) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    wall_ms = (time.perf_counter() - t0) * 1000.0

    content = data.get("message", {}).get("content", "")
    prompt_tokens = data.get("prompt_eval_count", 0)
    completion_tokens = data.get("eval_count", 0)
    eval_ns = data.get("eval_duration", 0)
    total_ns = data.get("total_duration", 0)
    tps = (completion_tokens / (eval_ns / 1e9)) if eval_ns > 0 else 0.0

    return {
        "raw_content": content,
        "prompt_tokens": prompt_tokens,
        "completion_tokens": completion_tokens,
        "total_duration_ms": round(total_ns / 1e6, 1) if total_ns else round(wall_ms, 1),
        "wall_duration_ms": round(wall_ms, 1),
        "tokens_per_sec": round(tps, 2),
        "vram_mb": query_ollama_vram_mb(base_url, model),
    }


def call_openai_compat(
    base_url: str,
    model: str,
    user_prompt: str,
    timeout_s: int,
    api_key: str,
) -> dict:
    url = f"{base_url.rstrip('/')}/v1/chat/completions"
    payload = {
        "model": model,
        "temperature": 0,
        "response_format": {"type": "json_object"},
        "messages": [
            {"role": "system", "content": SYSTEM_PROMPT},
            {"role": "user", "content": user_prompt},
        ],
    }
    headers = {"Content-Type": "application/json"}
    if api_key:
        headers["Authorization"] = f"Bearer {api_key}"
    req = urllib.request.Request(
        url,
        data=json.dumps(payload).encode("utf-8"),
        method="POST",
        headers=headers,
    )
    t0 = time.perf_counter()
    with urllib.request.urlopen(req, timeout=timeout_s) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    wall_ms = (time.perf_counter() - t0) * 1000.0

    choices = data.get("choices", [])
    content = choices[0]["message"]["content"] if choices else ""
    usage = data.get("usage", {})
    completion_tokens = usage.get("completion_tokens", 0)
    tps = (completion_tokens / (wall_ms / 1000.0)) if wall_ms > 0 else 0.0

    return {
        "raw_content": content,
        "prompt_tokens": usage.get("prompt_tokens", 0),
        "completion_tokens": completion_tokens,
        "total_duration_ms": round(wall_ms, 1),
        "wall_duration_ms": round(wall_ms, 1),
        "tokens_per_sec": round(tps, 2),
        "vram_mb": None,
    }


# ---------------------------------------------------------------- Bewertung

def build_user_prompt(logs_text: str, max_chars: int) -> tuple[str, bool, int, int]:
    original_chars = len(logs_text)
    truncated = False
    excerpt = logs_text
    if original_chars == 0:
        excerpt = "(No log entries were recorded during this measurement window.)"
    elif original_chars > max_chars:
        truncated = True
        # Kopf + Ende behalten, damit sowohl Beginn als auch Folgefehler sichtbar bleiben
        head = max_chars // 2
        tail = max_chars - head
        excerpt = (
            logs_text[:head]
            + f"\n... [TRUNCATED {original_chars - max_chars} chars due to context budget] ...\n"
            + logs_text[-tail:]
        )
    prompt = f"Analyze the following eShop log excerpt and return the JSON diagnosis:\n\n{excerpt}"
    return prompt, truncated, original_chars, len(excerpt)


def score_prediction(gt: dict, parsed: dict | None) -> dict:
    if parsed is None:
        return {
            "json_valid": False,
            "detected_correct": False,
            "false_positive": False,
            "service_correct": False,
            "category_correct": False,
            "full_match": False,
            "pred_detected": None,
            "pred_service": None,
            "pred_category": None,
        }

    pred_detected = bool(parsed.get("fault_detected", False))
    pred_service = normalize_service(parsed.get("suspected_service"))
    pred_category = normalize_category(parsed.get("fault_category"))

    gt_detected = bool(gt["fault_detected"])
    gt_service = normalize_service(gt["service"])
    gt_category = normalize_category(gt["category"])

    detected_correct = pred_detected == gt_detected
    false_positive = (not gt_detected) and pred_detected
    service_correct = pred_service == gt_service
    category_correct = pred_category == gt_category
    full_match = detected_correct and service_correct and category_correct

    return {
        "json_valid": True,
        "detected_correct": detected_correct,
        "false_positive": false_positive,
        "service_correct": service_correct,
        "category_correct": category_correct,
        "full_match": full_match,
        "pred_detected": pred_detected,
        "pred_service": pred_service,
        "pred_category": pred_category,
    }


def discover_runs(dataset_dir: Path) -> list[Path]:
    runs = sorted(p.parent for p in dataset_dir.rglob("ground_truth.json"))
    if not runs:
        sys.exit(f"Keine Läufe (ground_truth.json) unter {dataset_dir} gefunden.")
    return runs


def write_reports(records: list[dict], out_dir: Path) -> None:
    # 1. Aggregieren nach (model, level)
    groups: dict[tuple[str, str], list[dict]] = {}
    for rec in records:
        groups.setdefault((rec["model"], rec["level"]), []).append(rec)

    csv_path = out_dir / "summary.csv"
    md_path = out_dir / "report.md"

    fieldnames = [
        "model", "level", "runs", "json_valid_pct",
        "detect_acc_pct", "service_acc_pct", "category_acc_pct", "full_match_pct",
        "false_positive_pct", "truncated_pct",
        "avg_log_lines", "avg_log_kib", "avg_app_cpu_pct", "avg_app_ram_mb",
        "avg_prompt_tokens", "avg_duration_ms", "avg_vram_mb",
    ]

    summary_rows: list[dict] = []
    for (model, level), items in sorted(groups.items()):
        n = len(items)
        neg_items = [x for x in items if not x["gt_fault_detected"]]
        fp_pct = round(100.0 * sum(1 for x in neg_items if x["false_positive"]) / len(neg_items), 1) if neg_items else 0.0
        vrams = [x["vram_mb"] for x in items if x["vram_mb"] is not None]

        row = {
            "model": model,
            "level": level,
            "runs": n,
            "json_valid_pct": round(100.0 * sum(1 for x in items if x["json_valid"]) / n, 1),
            "detect_acc_pct": round(100.0 * sum(1 for x in items if x["detected_correct"]) / n, 1),
            "service_acc_pct": round(100.0 * sum(1 for x in items if x["service_correct"]) / n, 1),
            "category_acc_pct": round(100.0 * sum(1 for x in items if x["category_correct"]) / n, 1),
            "full_match_pct": round(100.0 * sum(1 for x in items if x["full_match"]) / n, 1),
            "false_positive_pct": fp_pct,
            "truncated_pct": round(100.0 * sum(1 for x in items if x["truncated"]) / n, 1),
            "avg_log_lines": round(statistics.mean(x["log_lines"] for x in items), 1),
            "avg_log_kib": round(statistics.mean(x["log_bytes"] for x in items) / 1024.0, 1),
            "avg_app_cpu_pct": round(statistics.mean(x["app_cpu_pct_mean"] for x in items), 2),
            "avg_app_ram_mb": round(statistics.mean(x["app_ram_mb_mean"] for x in items), 1),
            "avg_prompt_tokens": round(statistics.mean(x["prompt_tokens"] for x in items), 1),
            "avg_duration_ms": round(statistics.mean(x["total_duration_ms"] for x in items), 1),
            "avg_vram_mb": round(statistics.mean(vrams), 1) if vrams else "",
        }
        summary_rows.append(row)

    with open(csv_path, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fieldnames)
        w.writeheader()
        w.writerows(summary_rows)

    lines = [
        "# LLM-Evaluationsbericht: Log-Granularität vs. Fehlerdiagnose\n",
        f"- Ausgewertete Läufe gesamt: **{len(records)}**\n",
        "## Übersicht nach Modell × Granularitätsstufe\n",
        "| Modell | Stufe | Läufe | Full Match | Service | Kategorie | Detect | FP | Trunc. | Log-Zeilen | Log KiB | App CPU% | Prompt-Tokens | Zeit (ms) | VRAM (MiB) |",
        "|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for r in summary_rows:
        lines.append(
            f"| `{r['model']}` | {r['level']} | {r['runs']} | **{r['full_match_pct']}%** | "
            f"{r['service_acc_pct']}% | {r['category_acc_pct']}% | {r['detect_acc_pct']}% | "
            f"{r['false_positive_pct']}% | {r['truncated_pct']}% | {r['avg_log_lines']} | "
            f"{r['avg_log_kib']} | {r['avg_app_cpu_pct']} | {r['avg_prompt_tokens']} | "
            f"{r['avg_duration_ms']} | {r['avg_vram_mb'] or '-'} |"
        )

    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"\nBerichte geschrieben:\n  - {csv_path}\n  - {md_path}")


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dataset", type=Path, required=True, help="Pfad zum Datensatz-Ordner aus collect.py")
    ap.add_argument("--models", nargs="+", required=True, help="Liste lokaler Modelle (z. B. qwen2.5:1.5b qwen2.5:7b)")
    ap.add_argument("--api-type", choices=["ollama", "openai"], default="ollama")
    ap.add_argument("--api-url", default=os.environ.get("OLLAMA_URL", "http://localhost:11434"))
    ap.add_argument("--api-key", default=os.environ.get("OPENAI_API_KEY", ""))
    ap.add_argument("--num-ctx", type=int, default=16384, help="Kontextfenster für Ollama")
    ap.add_argument("--max-chars", type=int, default=48000, help="Max. Log-Zeichen im Prompt")
    ap.add_argument("--timeout", type=int, default=300, help="Timeout je LLM-Anfrage in s")
    ap.add_argument("--out", type=Path, default=None, help="Ausgabeordner für Ergebnisse")
    args = ap.parse_args()

    runs = discover_runs(args.dataset)
    out_dir = args.out or (RESULTS_DIR / datetime.now(timezone.utc).strftime("eval-%Y%m%dT%H%M%S"))
    out_dir.mkdir(parents=True, exist_ok=True)
    pred_path = out_dir / "predictions.jsonl"

    records: list[dict] = []

    with open(pred_path, "w", encoding="utf-8") as fp:
        for model in args.models:
            print(f"\n=== Evaluiere Modell: {model} ({len(runs)} Läufe) ===")
            for run_dir in runs:
                gt = json.loads((run_dir / "ground_truth.json").read_text(encoding="utf-8"))
                metrics_path = run_dir / "metrics.json"
                metrics = json.loads(metrics_path.read_text(encoding="utf-8")) if metrics_path.exists() else {}
                logs_path = run_dir / "logs.txt"
                logs_text = logs_path.read_text(encoding="utf-8") if logs_path.exists() else ""

                user_prompt, truncated, orig_chars, sent_chars = build_user_prompt(logs_text, args.max_chars)

                try:
                    if args.api_type == "ollama":
                        llm_res = call_ollama(args.api_url, model, user_prompt, args.num_ctx, args.timeout)
                    else:
                        llm_res = call_openai_compat(args.api_url, model, user_prompt, args.timeout, args.api_key)
                    parsed = extract_json_object(llm_res["raw_content"])
                    error_msg = None
                except Exception as e:
                    llm_res = {
                        "raw_content": "",
                        "prompt_tokens": 0,
                        "completion_tokens": 0,
                        "total_duration_ms": 0.0,
                        "wall_duration_ms": 0.0,
                        "tokens_per_sec": 0.0,
                        "vram_mb": None,
                    }
                    parsed = None
                    error_msg = str(e)

                scores = score_prediction(gt, parsed)
                res_total = metrics.get("resources", {}).get("total", {})
                log_stats = metrics.get("logs", {})

                record = {
                    "model": model,
                    "run_id": gt["run_id"],
                    "level": gt["level"],
                    "fault_id": gt["fault_id"],
                    "gt_fault_detected": gt["fault_detected"],
                    "gt_service": gt["service"],
                    "gt_category": gt["category"],
                    **scores,
                    "truncated": truncated,
                    "original_chars": orig_chars,
                    "sent_chars": sent_chars,
                    "log_lines": log_stats.get("log_lines", logs_text.count("\n")),
                    "log_bytes": log_stats.get("log_bytes", orig_chars),
                    "app_cpu_pct_mean": res_total.get("cpu_pct_mean", 0.0),
                    "app_ram_mb_mean": res_total.get("ram_mb_mean", 0.0),
                    "prompt_tokens": llm_res["prompt_tokens"],
                    "completion_tokens": llm_res["completion_tokens"],
                    "total_duration_ms": llm_res["total_duration_ms"],
                    "tokens_per_sec": llm_res["tokens_per_sec"],
                    "vram_mb": llm_res["vram_mb"],
                    "error": error_msg,
                    "parsed_response": parsed,
                }
                records.append(record)
                fp.write(json.dumps(record, ensure_ascii=False) + "\n")
                fp.flush()

                status = "OK" if record["full_match"] else ("ERR" if error_msg else "MISS")
                print(
                    f"  [{status:4}] {gt['level']} {gt['fault_id']:4} -> "
                    f"pred=({record['pred_service']}/{record['pred_category']}) "
                    f"gt=({gt['service']}/{gt['category']}) "
                    f"tokens={record['prompt_tokens']} time={record['total_duration_ms']}ms"
                )

    write_reports(records, out_dir)


if __name__ == "__main__":
    main()
