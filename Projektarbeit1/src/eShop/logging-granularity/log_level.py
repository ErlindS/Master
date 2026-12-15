#!/usr/bin/env python3
"""Steuerung der Log-Granularitätsstufen L0–L5 für den eShop-Versuchsaufbau.

Beispiele:
    ./log_level.py list       # Alle Granularitätsstufen L0–L5 anzeigen
    ./log_level.py status     # Aktive Stufe und logging.json anzeigen
    ./log_level.py set L4     # Stufe zur Laufzeit ohne Neustart umschalten
    ./log_level.py reset      # Auf Standardstufe L3 zurücksetzen

Schreibt `state/logging.json` in-place, sodass der FileSystemWatcher
(`reloadOnChange: true`) aller laufenden eShop-Dienste die neue Stufe
sofort übernimmt.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
STATE_DIR = HERE / "state"
LOGGING_FILE = STATE_DIR / "logging.json"
DEFAULT_LEVEL = "L3"

LEVELS: dict[str, dict] = {
    "L0": {
        "name": "None (Baseline)",
        "description": "Keine Anwendungs-Logs (Nullmessung für CPU/RAM/Speicher-Overhead)",
        "log_level": {
            "Default": "None",
            "System": "None",
            "Microsoft": "None",
            "Microsoft.AspNetCore": "None",
            "Microsoft.EntityFrameworkCore": "None",
            "Microsoft.EntityFrameworkCore.Database.Command": "None",
            "eShop": "None",
        },
    },
    "L1": {
        "name": "Minimal (Error)",
        "description": "Nur Fehler, HTTP 5xx und unbehandelte Exceptions",
        "log_level": {
            "Default": "Error",
            "System": "Error",
            "Microsoft": "Error",
            "Microsoft.AspNetCore": "Error",
            "Microsoft.EntityFrameworkCore": "Error",
            "Microsoft.EntityFrameworkCore.Database.Command": "Error",
            "eShop": "Error",
        },
    },
    "L2": {
        "name": "Warnungen (Warning)",
        "description": "Fehler + Warnungen, HTTP 4xx/5xx und langsame Requests (>= 500 ms)",
        "log_level": {
            "Default": "Warning",
            "System": "Warning",
            "Microsoft": "Warning",
            "Microsoft.AspNetCore": "Warning",
            "Microsoft.EntityFrameworkCore": "Warning",
            "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
            "eShop": "Warning",
        },
    },
    "L3": {
        "name": "Kontrollfluss (Information)",
        "description": "Strukturierte HTTP-Requests (Status, Dauer) + fachliche Events/Commands",
        "log_level": {
            "Default": "Information",
            "System": "Warning",
            "Microsoft": "Warning",
            "Microsoft.AspNetCore": "Warning",
            "Microsoft.EntityFrameworkCore": "Warning",
            "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
            "eShop": "Information",
        },
    },
    "L4": {
        "name": "Feingranular (Debug + SQL)",
        "description": "Interne Schritt-Dauern (prep vs. dbSave), EF Core SQL-Commands, Heartbeats, verschluckte Debug-Exceptions (F4)",
        "log_level": {
            "Default": "Debug",
            "System": "Information",
            "Microsoft": "Information",
            "Microsoft.AspNetCore": "Information",
            "Microsoft.EntityFrameworkCore": "Warning",
            "Microsoft.EntityFrameworkCore.Database.Command": "Information",
            "eShop": "Debug",
        },
    },
    "L5": {
        "name": "Maximal (Trace)",
        "description": "Vollständige Trace-Logs inkl. Item-Details und Framework-Debug (hohes Volumen / Rauschen)",
        "log_level": {
            "Default": "Trace",
            "System": "Debug",
            "Microsoft": "Debug",
            "Microsoft.AspNetCore": "Debug",
            "Microsoft.EntityFrameworkCore": "Information",
            "Microsoft.EntityFrameworkCore.Database.Command": "Debug",
            "eShop": "Trace",
        },
    },
}


def write_level(level: str) -> None:
    if level not in LEVELS:
        sys.exit(f"Unbekannte Stufe {level}. Erlaubt: {', '.join(LEVELS)}")
    STATE_DIR.mkdir(parents=True, exist_ok=True)
    payload = {
        "Logging": {
            "Granularity": level,
            "LogLevel": LEVELS[level]["log_level"],
        }
    }
    # In-place schreiben (kein rename), damit der FileSystemWatcher der Dienste anschlägt.
    with open(LOGGING_FILE, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)
        f.write("\n")


def show_status() -> None:
    if not LOGGING_FILE.exists():
        print(f"Keine Datei unter {LOGGING_FILE} gefunden (AppHost noch nicht gestartet?).")
        return
    try:
        data = json.loads(LOGGING_FILE.read_text(encoding="utf-8"))
    except json.JSONDecodeError as e:
        sys.exit(f"Ungültiges JSON in {LOGGING_FILE}: {e}")
    granularity = data.get("Logging", {}).get("Granularity", "unbekannt")
    meta = LEVELS.get(granularity)
    title = f"{granularity} ({meta['name']})" if meta else granularity
    print(f"Aktive Stufe: {title}")
    print(f"Datei:        {LOGGING_FILE}")
    print(json.dumps(data, indent=2))


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("list")
    sub.add_parser("status")
    p_set = sub.add_parser("set")
    p_set.add_argument("level", choices=list(LEVELS))
    sub.add_parser("reset")
    args = ap.parse_args()

    if args.cmd == "list":
        for key, info in LEVELS.items():
            print(f"{key}  {info['name']:28}  {info['description']}")
    elif args.cmd == "status":
        show_status()
    elif args.cmd == "set":
        write_level(args.level)
        print(f"Log-Granularität auf {args.level} ({LEVELS[args.level]['name']}) gesetzt.")
    elif args.cmd == "reset":
        write_level(DEFAULT_LEVEL)
        print(f"Log-Granularität auf Standard {DEFAULT_LEVEL} ({LEVELS[DEFAULT_LEVEL]['name']}) zurückgesetzt.")


if __name__ == "__main__":
    main()
