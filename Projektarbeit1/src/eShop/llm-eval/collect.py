#!/usr/bin/env python3
"""Automatisierter Mess- und Log-Export-Runner für eShop (L0–L5 × F0–F7).

Steuert:
  1. Log-Granularitätsstufe (`logging-granularity/log_level.py`)
  2. Fehlerinjektion (`fault-injection/fault.py`)
  3. Lastlauf (`k6 run loadtest/eshop.js`)
  4. Ressourcen-Sampling (CPU & RAM der eShop-Prozesse via /proc + Docker-Container)
  5. Log-Export & Volumenmessung über die Loki-API (`http://localhost:3100`)

Beispiele:
  ./collect.py run --levels L1 L3 L4 --faults NONE F1 F4 F5 --warmup 20s --duration 60s --cooldown 15s --rate 5
  ./collect.py export-loki --minutes 5 --out datasets/manual-check
"""

from __future__ import annotations

import argparse
import json
import os
import re
import statistics
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
ESHOP_ROOT = HERE.parent
FAULT_SCRIPT = ESHOP_ROOT / "fault-injection" / "fault.py"
LOG_LEVEL_SCRIPT = ESHOP_ROOT / "logging-granularity" / "log_level.py"
K6_SCRIPT = ESHOP_ROOT / "loadtest" / "eshop.js"
DATASETS_DIR = HERE / "datasets"

ESHOP_SERVICES = [
    "Catalog.API",
    "Basket.API",
    "Ordering.API",
    "OrderProcessor",
    "PaymentProcessor",
    "Identity.API",
    "Webhooks.API",
    "WebApp",
    "WebhookClient",
]

# Kanonische Ground-Truth-Zuordnung für die automatische LLM-Evaluation.
GROUND_TRUTH: dict[str, dict] = {
    "NONE": {
        "fault_detected": False,
        "service": "none",
        "category": "none",
        "description": "Kontrolllauf ohne Fehler",
    },
    "F1": {
        "fault_detected": True,
        "service": "postgres",
        "category": "db_latency",
        "description": "Datenbank langsam (300 ms Latenz auf PostgreSQL via Toxiproxy)",
    },
    "F2": {
        "fault_detected": True,
        "service": "basket-api",
        "category": "service_down",
        "description": "Basket.API ausgefallen (gestoppt)",
    },
    "F3": {
        "fault_detected": True,
        "service": "order-processor",
        "category": "service_hang",
        "description": "OrderProcessor hängt (SIGSTOP / pausiert)",
    },
    "F4": {
        "fault_detected": True,
        "service": "catalog-api",
        "category": "swallowed_error",
        "description": "Fehler in Geschäftslogik verschluckt (Catalog.API Bestandsprüfung)",
    },
    "F5": {
        "fault_detected": True,
        "service": "ordering-api",
        "category": "cpu_bottleneck",
        "description": "Dienst rechnet zu lange (300 ms CPU-Last in Ordering.API CreateOrder)",
    },
    "F6": {
        "fault_detected": True,
        "service": "redis",
        "category": "cache_unavailable",
        "description": "Redis nicht erreichbar (Toxiproxy-Proxy deaktiviert)",
    },
    "F7": {
        "fault_detected": True,
        "service": "payment-processor",
        "category": "config_error",
        "description": "Falsche Konfiguration (PaymentOptions:PaymentSucceeded=false)",
    },
}


# ---------------------------------------------------------------- Dauer-Helfer

def parse_duration_seconds(text: str) -> float:
    """Parst k6-Dauern wie '30s', '2m', '1m30s' in Sekunden."""
    total = 0.0
    for val, unit in re.findall(r"(\d+(?:\.\d+)?)\s*([smh])", text.strip().lower()):
        n = float(val)
        if unit == "s":
            total += n
        elif unit == "m":
            total += n * 60.0
        elif unit == "h":
            total += n * 3600.0
    if total == 0.0:
        try:
            return float(text)
        except ValueError as e:
            raise argparse.ArgumentTypeError(f"Ungültige Dauer: {text}") from e
    return total


# ---------------------------------------------------------------- Ressourcen-Sampler

def _find_service_pids() -> dict[str, list[int]]:
    result: dict[str, list[int]] = {svc: [] for svc in ESHOP_SERVICES}
    proc_root = Path("/proc")
    if not proc_root.exists():
        return result
    for proc in proc_root.iterdir():
        if not proc.name.isdigit():
            continue
        try:
            raw = (proc / "cmdline").read_bytes().split(b"\0")
        except OSError:
            continue
        args = [a.decode(errors="ignore") for a in raw if a]
        if not args:
            continue
        exe = Path(args[0]).name
        dll = next((Path(a).name for a in args[1:3] if a.endswith(".dll")), "")
        for svc in ESHOP_SERVICES:
            if exe == svc or dll == f"{svc}.dll":
                result[svc].append(int(proc.name))
                break
    return result


def _read_proc_cpu_ticks(pid: int) -> int | None:
    try:
        stat = Path(f"/proc/{pid}/stat").read_text()
        # comm kann Leerzeichen enthalten und steht in Klammern (...)
        rparen = stat.rfind(")")
        fields = stat[rparen + 2:].split()
        utime = int(fields[11])
        stime = int(fields[12])
        return utime + stime
    except (OSError, IndexError, ValueError):
        return None


def _read_proc_rss_mb(pid: int) -> float | None:
    try:
        for line in Path(f"/proc/{pid}/status").read_text().splitlines():
            if line.startswith("VmRSS:"):
                kb = int(line.split()[1])
                return kb / 1024.0
    except (OSError, IndexError, ValueError):
        return None
    return None


class ResourceSampler:
    """Misst CPU (%) und RAM (RSS MB) aller eShop-.NET-Prozesse im Sekundentakt."""

    def __init__(self, interval_s: float = 1.0):
        self.interval_s = interval_s
        self._stop = threading.Event()
        self._thread: threading.Thread | None = None
        self.samples: list[dict] = []
        self._clk_tck = os.sysconf(os.sysconf_names["SC_CLK_TCK"]) if hasattr(os, "sysconf") else 100

    def start(self) -> None:
        self._stop.clear()
        self._thread = threading.Thread(target=self._run, daemon=True)
        self._thread.start()

    def stop(self) -> dict:
        self._stop.set()
        if self._thread:
            self._thread.join(timeout=5)
        return self.summarize()

    def _run(self) -> None:
        prev_ticks: dict[int, int] = {}
        prev_time = time.monotonic()

        while not self._stop.is_set():
            now = time.monotonic()
            dt = max(now - prev_time, 1e-6)
            pids_by_svc = _find_service_pids()
            snapshot: dict[str, dict] = {}
            new_ticks: dict[int, int] = {}

            for svc, pids in pids_by_svc.items():
                cpu_pct = 0.0
                rss_mb = 0.0
                for pid in pids:
                    ticks = _read_proc_cpu_ticks(pid)
                    rss = _read_proc_rss_mb(pid)
                    if ticks is not None:
                        new_ticks[pid] = ticks
                        if pid in prev_ticks:
                            delta_ticks = max(ticks - prev_ticks[pid], 0)
                            cpu_pct += (delta_ticks / self._clk_tck) / dt * 100.0
                    if rss is not None:
                        rss_mb += rss
                if pids:
                    snapshot[svc] = {"cpu_pct": round(cpu_pct, 2), "ram_mb": round(rss_mb, 2)}

            if prev_ticks:
                self.samples.append({
                    "ts_unix": time.time(),
                    "services": snapshot,
                    "total_cpu_pct": round(sum(v["cpu_pct"] for v in snapshot.values()), 2),
                    "total_ram_mb": round(sum(v["ram_mb"] for v in snapshot.values()), 2),
                })

            prev_ticks = new_ticks
            prev_time = now
            self._stop.wait(self.interval_s)

    def summarize(self) -> dict:
        if not self.samples:
            return {"sample_count": 0, "total": {}, "per_service": {}}

        total_cpu = [s["total_cpu_pct"] for s in self.samples]
        total_ram = [s["total_ram_mb"] for s in self.samples]
        per_svc: dict[str, dict] = {}

        for svc in ESHOP_SERVICES:
            cpus = [s["services"][svc]["cpu_pct"] for s in self.samples if svc in s["services"]]
            rams = [s["services"][svc]["ram_mb"] for s in self.samples if svc in s["services"]]
            if cpus:
                per_svc[svc] = {
                    "cpu_pct_mean": round(statistics.mean(cpus), 2),
                    "cpu_pct_max": round(max(cpus), 2),
                    "ram_mb_mean": round(statistics.mean(rams), 2),
                    "ram_mb_max": round(max(rams), 2),
                }

        return {
            "sample_count": len(self.samples),
            "total": {
                "cpu_pct_mean": round(statistics.mean(total_cpu), 2),
                "cpu_pct_max": round(max(total_cpu), 2),
                "ram_mb_mean": round(statistics.mean(total_ram), 2),
                "ram_mb_max": round(max(total_ram), 2),
            },
            "per_service": per_svc,
        }


# ---------------------------------------------------------------- Loki-Export

def fetch_loki_logs(
    loki_url: str,
    start_ns: int,
    end_ns: int,
    query: str = '{service_name=~".+"}',
    page_limit: int = 5000,
    max_pages: int = 100,
) -> list[dict]:
    """Lädt alle Log-Einträge im Zeitfenster [start_ns, end_ns] paginiert aus Loki."""
    entries: list[dict] = []
    seen: set[tuple[int, str, str]] = set()
    cursor_ns = start_ns

    for _ in range(max_pages):
        if cursor_ns >= end_ns:
            break
        params = urllib.parse.urlencode({
            "query": query,
            "start": str(cursor_ns),
            "end": str(end_ns),
            "limit": str(page_limit),
            "direction": "forward",
        })
        url = f"{loki_url.rstrip('/')}/loki/api/v1/query_range?{params}"
        try:
            with urllib.request.urlopen(url, timeout=30) as resp:
                data = json.loads(resp.read().decode("utf-8"))
        except urllib.error.URLError as e:
            print(f"[WARN] Loki-Abfrage fehlgeschlagen ({url}): {e}", file=sys.stderr)
            break

        results = data.get("data", {}).get("result", [])
        batch_count = 0
        max_ts = cursor_ns

        for stream in results:
            labels = stream.get("stream", {})
            service = labels.get("service_name") or labels.get("app") or labels.get("job") or "unknown"
            level = labels.get("detected_level") or labels.get("severity_text") or labels.get("level") or ""
            for ts_str, line in stream.get("values", []):
                ts_ns = int(ts_str)
                batch_count += 1
                if ts_ns > max_ts:
                    max_ts = ts_ns
                key = (ts_ns, service, line)
                if key in seen:
                    continue
                seen.add(key)
                entries.append({
                    "ts_ns": ts_ns,
                    "ts_iso": datetime.fromtimestamp(ts_ns / 1e9, tz=timezone.utc).isoformat(),
                    "service": service,
                    "level": level,
                    "line": line,
                })

        if batch_count < page_limit:
            break
        cursor_ns = max_ts + 1

    entries.sort(key=lambda e: e["ts_ns"])
    return entries


def save_loki_export(entries: list[dict], out_dir: Path, duration_s: float) -> dict:
    """Speichert logs.jsonl + kompaktes logs.txt und berechnet Speicher-/Volumenmetriken."""
    out_dir.mkdir(parents=True, exist_ok=True)
    jsonl_path = out_dir / "logs.jsonl"
    txt_path = out_dir / "logs.txt"

    total_bytes = 0
    by_service: dict[str, dict[str, int]] = {}
    by_level: dict[str, int] = {}

    with open(jsonl_path, "w", encoding="utf-8") as fj, open(txt_path, "w", encoding="utf-8") as ft:
        for e in entries:
            fj.write(json.dumps(e, ensure_ascii=False) + "\n")
            lvl = (e["level"] or "INFO").upper()
            ts_short = e["ts_iso"][11:23]  # HH:MM:SS.mmm
            compact = f"{ts_short} [{e['service']}] [{lvl}] {e['line']}\n"
            ft.write(compact)

            line_bytes = len(e["line"].encode("utf-8"))
            total_bytes += line_bytes
            svc_stat = by_service.setdefault(e["service"], {"lines": 0, "bytes": 0})
            svc_stat["lines"] += 1
            svc_stat["bytes"] += line_bytes
            by_level[lvl] = by_level.get(lvl, 0) + 1

    return {
        "log_lines": len(entries),
        "log_bytes": total_bytes,
        "jsonl_file_bytes": jsonl_path.stat().st_size,
        "txt_file_bytes": txt_path.stat().st_size,
        "log_lines_per_sec": round(len(entries) / max(duration_s, 1e-6), 2),
        "log_bytes_per_sec": round(total_bytes / max(duration_s, 1e-6), 2),
        "by_level": by_level,
        "by_service": by_service,
    }


# ---------------------------------------------------------------- Lauf-Steuerung

def run_cmd(cmd: list[str], cwd: Path | None = None, check: bool = True) -> subprocess.CompletedProcess:
    return subprocess.run(cmd, cwd=str(cwd) if cwd else None, check=check)


def parse_k6_summary(path: Path) -> dict:
    if not path.exists():
        return {}
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError:
        return {}
    metrics = data.get("metrics", {})
    dur = metrics.get("http_req_duration", {}).get("values", {})
    failed = metrics.get("http_req_failed", {}).get("values", {})
    reqs = metrics.get("http_reqs", {}).get("values", {})
    dropped = metrics.get("dropped_iterations", {}).get("values", {})
    return {
        "http_reqs": reqs.get("count", 0),
        "http_reqs_per_sec": round(reqs.get("rate", 0.0), 2),
        "http_req_failed_rate": round(failed.get("rate", 0.0), 4),
        "latency_p50_ms": round(dur.get("med", 0.0), 2),
        "latency_p95_ms": round(dur.get("p(95)", 0.0), 2),
        "latency_p99_ms": round(dur.get("p(99)", 0.0), 2),
        "dropped_iterations": dropped.get("count", 0),
    }


def run_single_trial(
    dataset_dir: Path,
    level: str,
    fault: str,
    repeat_idx: int,
    rate: float,
    warmup: str,
    duration: str,
    cooldown: str,
    loki_url: str,
    settle_s: float,
) -> Path:
    run_id = f"{level}-{fault}-r{repeat_idx:02d}-{datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S')}"
    out_dir = dataset_dir / run_id
    out_dir.mkdir(parents=True, exist_ok=True)
    print(f"\n=== Starte Lauf {run_id} (Stufe={level}, Fehler={fault}, Rate={rate}/s) ===")

    # 1. Stufe setzen & alte Fehler entfernen
    run_cmd([sys.executable, str(LOG_LEVEL_SCRIPT), "set", level])
    run_cmd([sys.executable, str(FAULT_SCRIPT), "clear"])
    time.sleep(settle_s)

    warmup_s = parse_duration_seconds(warmup)
    duration_s = parse_duration_seconds(duration)
    k6_results_dir = out_dir / "k6"
    k6_results_dir.mkdir(exist_ok=True)

    # 2. k6 starten
    k6_cmd = [
        "k6", "run",
        "-e", f"RATE={rate}",
        "-e", f"WARMUP={warmup}",
        "-e", f"DURATION={duration}",
        "-e", f"COOLDOWN={cooldown}",
        "-e", f"RUN_ID={run_id}",
        "-e", f"RESULTS_DIR={k6_results_dir}",
        str(K6_SCRIPT),
    ]
    k6_proc = subprocess.Popen(k6_cmd, cwd=str(ESHOP_ROOT))

    sampler = ResourceSampler(interval_s=1.0)
    t_measure_start = 0.0
    t_measure_end = 0.0

    try:
        # Aufwärmphase abwarten
        time.sleep(warmup_s)

        # 3. Messphase: Ressourcen-Sampler + optional Fehler aktivieren
        t_measure_start = time.time()
        sampler.start()
        if fault != "NONE":
            run_cmd([sys.executable, str(FAULT_SCRIPT), "inject", fault])

        time.sleep(duration_s)

        # 4. Fehler zurücknehmen & Sampler stoppen
        t_measure_end = time.time()
        if fault != "NONE":
            run_cmd([sys.executable, str(FAULT_SCRIPT), "clear"])
        resource_summary = sampler.stop()

        # Auf k6-Cooldown warten
        k6_exit = k6_proc.wait()
    except BaseException:
        sampler.stop()
        k6_proc.terminate()
        run_cmd([sys.executable, str(FAULT_SCRIPT), "clear"], check=False)
        raise

    # Kurz warten, bis OTel-Batch-Exporter die letzten Logs in Loki geflusht hat
    time.sleep(3.0)

    # 5. Logs aus Loki exportieren (exakt das Messfenster)
    entries = fetch_loki_logs(
        loki_url=loki_url,
        start_ns=int(t_measure_start * 1e9),
        end_ns=int(t_measure_end * 1e9),
    )
    log_stats = save_loki_export(entries, out_dir, duration_s)

    # 6. k6-Summary einlesen & alles zusammenfassen
    k6_summary = parse_k6_summary(k6_results_dir / f"{run_id}-summary.json")
    http_reqs = k6_summary.get("http_reqs", 0)
    if http_reqs > 0:
        log_stats["log_bytes_per_request"] = round(log_stats["log_bytes"] / http_reqs, 2)
        log_stats["log_lines_per_request"] = round(log_stats["log_lines"] / http_reqs, 4)

    ground_truth = {
        "run_id": run_id,
        "level": level,
        "fault_id": fault,
        "repeat": repeat_idx,
        "measure_start_unix": t_measure_start,
        "measure_end_unix": t_measure_end,
        "measure_duration_s": round(t_measure_end - t_measure_start, 2),
        **GROUND_TRUTH[fault],
    }
    metrics = {
        "run_id": run_id,
        "level": level,
        "fault_id": fault,
        "k6_exit_code": k6_exit,
        "k6": k6_summary,
        "resources": resource_summary,
        "logs": log_stats,
    }

    (out_dir / "ground_truth.json").write_text(json.dumps(ground_truth, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    (out_dir / "metrics.json").write_text(json.dumps(metrics, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    print(
        f"-> Fertig {run_id}: {log_stats['log_lines']} Log-Zeilen "
        f"({log_stats['log_bytes'] / 1024:.1f} KiB), "
        f"CPU={resource_summary['total'].get('cpu_pct_mean', 0)}%, "
        f"RAM={resource_summary['total'].get('ram_mb_mean', 0)} MiB"
    )
    return out_dir


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)

    p_run = sub.add_parser("run", help="Matrix (Stufen × Fehler) automatisiert durchlaufen")
    p_run.add_argument("--levels", nargs="+", default=["L0", "L1", "L2", "L3", "L4", "L5"],
                       choices=["L0", "L1", "L2", "L3", "L4", "L5"])
    p_run.add_argument("--faults", nargs="+", default=list(GROUND_TRUTH.keys()),
                       choices=list(GROUND_TRUTH.keys()))
    p_run.add_argument("--repeats", type=int, default=1, help="Wiederholungen je (Stufe, Fehler)")
    p_run.add_argument("--rate", type=float, default=5.0, help="k6 Sessions pro Sekunde")
    p_run.add_argument("--warmup", default="20s", help="k6 Aufwärmphase")
    p_run.add_argument("--duration", default="60s", help="k6 Messphase (= Fehlerdauer)")
    p_run.add_argument("--cooldown", default="15s", help="k6 Cooldown")
    p_run.add_argument("--settle", type=float, default=3.0, help="Wartezeit nach Level-Wechsel in s")
    p_run.add_argument("--loki-url", default=os.environ.get("LOKI_URL", "http://localhost:3100"))
    p_run.add_argument("--out", type=Path, default=None, help="Zielverzeichnis für den Datensatz")

    p_exp = sub.add_parser("export-loki", help="Einzelnes Zeitfenster manuell aus Loki exportieren")
    p_exp.add_argument("--minutes", type=float, default=5.0, help="Letzte N Minuten exportieren")
    p_exp.add_argument("--loki-url", default=os.environ.get("LOKI_URL", "http://localhost:3100"))
    p_exp.add_argument("--out", type=Path, required=True, help="Zielverzeichnis")

    args = ap.parse_args()

    if args.cmd == "export-loki":
        end_s = time.time()
        start_s = end_s - args.minutes * 60.0
        entries = fetch_loki_logs(args.loki_url, int(start_s * 1e9), int(end_s * 1e9))
        stats = save_loki_export(entries, args.out, args.minutes * 60.0)
        print(json.dumps(stats, indent=2, ensure_ascii=False))
        return

    dataset_dir = args.out or (DATASETS_DIR / datetime.now(timezone.utc).strftime("run-%Y%m%dT%H%M%S"))
    dataset_dir.mkdir(parents=True, exist_ok=True)
    print(f"Datensatz-Verzeichnis: {dataset_dir}")

    for level in args.levels:
        for fault in args.faults:
            for r in range(1, args.repeats + 1):
                run_single_trial(
                    dataset_dir=dataset_dir,
                    level=level,
                    fault=fault,
                    repeat_idx=r,
                    rate=args.rate,
                    warmup=args.warmup,
                    duration=args.duration,
                    cooldown=args.cooldown,
                    loki_url=args.loki_url,
                    settle_s=args.settle,
                )

    print(f"\nAlle Läufe abgeschlossen. Ergebnisse unter: {dataset_dir}")


if __name__ == "__main__":
    main()
