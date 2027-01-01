#!/usr/bin/env python3
"""Auswertung der P0c-Leistungsmatrix (Rohdaten aus tools/leistung/benchmark.ps1).

Liest die JSON-Rohdaten je Lauf, prueft sie auf Vollstaendigkeit und gleiche Weltzustaende,
aggregiert Median und Spannweite je Karte und Threadlimit und schreibt:
  - zusammenfassung.md (Tabellen)
  - summary.json (maschinenlesbare Auswertung)
  - tickzeit_threadlimit.png, beschleunigung_threadlimit.png, systemanteile.png
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.ticker import FuncFormatter

SCHEMA = "kringelheim.leistung/1"


def de(value: float, digits: int = 3) -> str:
    """Deutsche Zahl mit Dezimalkomma."""
    if value is None or (isinstance(value, float) and (math.isnan(value) or math.isinf(value))):
        return "–"
    return f"{value:.{digits}f}".replace(".", ",")


def de_sci(value: float) -> str:
    if value is None:
        return "–"
    if abs(value) >= 1_000_000:
        return de(value / 1_000_000, 2) + " M"
    if abs(value) >= 1_000:
        return de(value / 1_000, 1) + " k"
    return de(value, 0)


def de_percent(fraction: float, digits: int = 1) -> str:
    return de(fraction * 100, digits) + " %"


def median(values: list[float]) -> float:
    s = sorted(values)
    n = len(s)
    if n == 0:
        return float("nan")
    if n % 2 == 1:
        return s[n // 2]
    return (s[n // 2 - 1] + s[n // 2]) / 2.0


def parse_args() -> argparse.Namespace:
    here = Path(__file__).resolve().parent
    root = here.parent.parent
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--runs", type=Path, default=root / "messungen" / "p0c" / "runs")
    p.add_argument("--out", type=Path, default=root / "messungen" / "p0c" / "auswertung")
    p.add_argument("--standard", default="192x128")
    p.add_argument("--gross", default="512x512")
    p.add_argument("--ref-limit", type=int, default=4)
    p.add_argument("--repeats", type=int, default=5)
    p.add_argument("--expected-maps", default="64x64,128x128,192x128,256x256,512x512")
    p.add_argument("--expected-limits", default="1,2,4,8,16")
    p.add_argument("--require-diagnose", action="store_true",
                   help="fehlende Diagnoseläufe als Lücke melden (für den vollständigen Lauf)")
    return p.parse_args()


def load_runs(runs_dir: Path) -> list[dict]:
    runs = []
    for path in sorted(runs_dir.glob("*.json")):
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except Exception as exc:  # ungueltige Datei nicht stillschweigend mitzaehlen
            print(f"WARNUNG: {path.name} nicht lesbar: {exc}", file=sys.stderr)
            continue
        if data.get("schema") != SCHEMA:
            continue
        cfg = data["config"]
        data["_file"] = path.name
        data["_map"] = f"{cfg['width']}x{cfg['depth']}"
        data["_limit"] = int(cfg["thread_limit_effective"])
        data["_diag"] = bool(cfg["diagnostic"])
        stem = path.stem
        data["_tag"] = stem.rsplit("-", 1)[-1]
        runs.append(data)
    return runs


def main() -> int:
    args = parse_args()
    if not args.runs.is_dir():
        print(f"Rohdatenordner fehlt: {args.runs}", file=sys.stderr)
        return 1
    runs = load_runs(args.runs)
    if not runs:
        print(f"Keine gueltigen Rohdaten in {args.runs}", file=sys.stderr)
        return 1
    args.out.mkdir(parents=True, exist_ok=True)

    expected_maps = [m.strip() for m in args.expected_maps.split(",") if m.strip()]
    expected_limits = sorted(int(x) for x in args.expected_limits.split(",") if x.strip())
    maps = sorted({r["_map"] for r in runs} | set(expected_maps), key=lambda m: tuple(int(x) for x in m.split("x")))
    limits = sorted({r["_limit"] for r in runs} | set(expected_limits))

    normal: dict[tuple[str, int], list[dict]] = defaultdict(list)
    diag: dict[tuple[str, int], dict] = {}
    problems: list[str] = []
    for r in runs:
        if r["_diag"]:
            if r["_tag"] != "diag":
                problems.append(f"{r['_file']}: Diagnoselauf ohne Tag diag")
            diag[(r["_map"], r["_limit"])] = r
        else:
            if not r["_tag"].startswith("r"):
                problems.append(f"{r['_file']}: unerwarteter Tag {r['_tag']}")
            normal[(r["_map"], r["_limit"])].append(r)

    # --- Kennzahlen je Karte und Limit -------------------------------------------------
    stats: dict[str, dict] = {}
    for map_name in maps:
        limits_for_map = sorted({lim for (m, lim) in normal if m == map_name})
        base_vals = [r["measurement"]["ms_per_tick"] for r in normal.get((map_name, 1), [])]
        base_med = median(base_vals) if base_vals else float("nan")
        per_limit = {}
        for lim in limits_for_map:
            rs = sorted(normal[(map_name, lim)], key=lambda r: r["_tag"])
            vals = [r["measurement"]["ms_per_tick"] for r in rs]
            med = median(vals)
            speedup = (base_med / med) if (base_med == base_med and med > 0) else float("nan")
            entry = {
                "limit": lim,
                "runs": len(rs),
                "tags": [r["_tag"] for r in rs],
                "median_ms_per_tick": med,
                "min_ms_per_tick": min(vals),
                "max_ms_per_tick": max(vals),
                "values": vals,
                "speedup": speedup,
                "efficiency": (speedup / lim) if speedup == speedup else float("nan"),
                "ticks_per_second": (1000.0 / med) if med > 0 else float("nan"),
                "max_smooth_speed_median": median([r["measurement"]["max_smooth_speed"] for r in rs]),
                "systems_ms_per_tick": {},
                "system_shares_of_tick_time": {},
                "system_shares_of_system_sum": {},
                "population_start": sorted({r["world"]["population_start"] for r in rs}),
                "population_end": sorted({r["world"]["population_end"] for r in rs}),
                "checksum_after_warmup": sorted({r["world"]["checksum_after_warmup"] for r in rs}),
                "checksum_end": sorted({r["world"]["checksum_end"] for r in rs}),
                "allocated_bytes_per_tick_median": median([r["memory"]["allocated_bytes_per_tick"] for r in rs]),
                "peak_working_set_bytes_max": max(r["memory"]["peak_working_set_bytes"] for r in rs),
            }
            # Systemzeiten: Median ueber die Laeufe je System
            by_system: dict[str, list[float]] = defaultdict(list)
            share_by_system: dict[str, list[float]] = defaultdict(list)
            sum_share_by_system: dict[str, list[float]] = defaultdict(list)
            for r in rs:
                for s in r["systems"]:
                    by_system[s["name"]].append(s["ms_per_tick"])
                    share_by_system[s["name"]].append(s["share_of_tick_time"])
                    sum_share_by_system[s["name"]].append(s["share_of_system_sum"])
            entry["systems_ms_per_tick"] = {k: median(v) for k, v in by_system.items()}
            entry["system_shares_of_tick_time"] = {k: median(v) for k, v in share_by_system.items()}
            entry["system_shares_of_system_sum"] = {k: median(v) for k, v in sum_share_by_system.items()}
            entry["sum_system_share"] = (sum(entry["systems_ms_per_tick"].values()) / med) if med > 0 else float("nan")
            per_limit[lim] = entry
        best_limit = min(per_limit, key=lambda l: per_limit[l]["median_ms_per_tick"]) if per_limit else None
        stats[map_name] = {
            "limits": per_limit,
            "base_median_ms_per_tick": base_med,
            "best_limit": best_limit,
        }

    # Pruefsummen und Populationen ueber alle Laeufe je Karte (auch Diagnose)
    world_checks: dict[str, dict] = {}
    checksum_problems = 0
    for map_name in maps:
        rs = [r for r in runs if r["_map"] == map_name]
        world_checks[map_name] = {
            "runs": len(rs),
            "population_start": sorted({r["world"]["population_start"] for r in rs}),
            "population_end": sorted({r["world"]["population_end"] for r in rs}),
            "checksum_after_warmup": sorted({r["world"]["checksum_after_warmup"] for r in rs}),
            "checksum_end": sorted({r["world"]["checksum_end"] for r in rs}),
        }
        if len(world_checks[map_name]["checksum_end"]) > 1:
            checksum_problems += 1
            problems.append(f"{map_name}: {len(world_checks[map_name]['checksum_end'])} verschiedene Endprüfsummen")
        for key, label in (("population_start", "Startpopulationen"), ("population_end", "Endpopulationen"),
                           ("checksum_after_warmup", "Prüfsummen nach Vorlauf")):
            if len(world_checks[map_name][key]) > 1:
                problems.append(f"{map_name}: {len(world_checks[map_name][key])} verschiedene {label}")
        for lim, e in sorted(stats[map_name]["limits"].items()):
            if len(e["checksum_end"]) > 1:
                problems.append(f"{map_name} k{lim}: verschiedene Endprüfsummen innerhalb der Wiederholungen")
            spread = (e["max_ms_per_tick"] - e["min_ms_per_tick"]) / e["median_ms_per_tick"] if e["median_ms_per_tick"] > 0 else float("inf")
            e["spread_fraction"] = spread
            if spread > 0.05:
                problems.append(f"Streuung {map_name} k{lim}: {de_percent(spread)} um den Median")
        present_limits = sorted(stats[map_name]["limits"])
        for lo, hi in zip(present_limits, present_limits[1:]):
            mlo = stats[map_name]["limits"][lo]["median_ms_per_tick"]
            mhi = stats[map_name]["limits"][hi]["median_ms_per_tick"]
            if mhi > mlo * 1.02:
                problems.append(
                    f"Rückschritt {map_name}: Limit {hi} ({de(mhi, 4)} ms/Tick) langsamer als Limit {lo} ({de(mlo, 4)} ms/Tick)")

    # Vollstaendigkeit der Matrix
    incomplete: list[str] = []
    diag_present = sum(1 for (m, l) in diag if m in maps and l in expected_limits)
    diag_expected = len(maps) * len(expected_limits)
    for map_name in maps:
        missing_runs = []
        for lim in expected_limits:
            have = len(normal.get((map_name, lim), []))
            if have != args.repeats:
                missing_runs.append(f"k{lim} {have}/{args.repeats}")
        missing_diag = [f"k{lim}" for lim in expected_limits if (map_name, lim) not in diag]
        if missing_runs:
            incomplete.append(f"Messläufe {map_name}: " + ", ".join(missing_runs))
        if missing_diag and (args.require_diagnose or diag_present > 0):
            incomplete.append(f"Diagnoseläufe {map_name}: fehlt " + ", ".join(missing_diag))
    is_complete = not incomplete and not any("Läufe" in p for p in problems)

    # System-Beschleunigung k1 -> bestes Limit
    system_speedups: dict[str, dict[str, float]] = {}
    for map_name in maps:
        e = stats[map_name]["limits"]
        best = stats[map_name]["best_limit"]
        system_speedups[map_name] = {}
        if best is not None and 1 in e and e[best]["median_ms_per_tick"] > 0:
            base_sys = e[1]["systems_ms_per_tick"]
            for name, ms in e[best]["systems_ms_per_tick"].items():
                if name in base_sys and ms > 0:
                    system_speedups[map_name][name] = base_sys[name] / ms

    # --- Diagnoselaeufe ----------------------------------------------------------------
    diag_stats: dict[str, dict] = {}
    for map_name in maps:
        per_limit = {}
        for lim in sorted({l for (m, l) in diag if m == map_name}):
            d = diag[(map_name, lim)]
            tick = d["measurement"].get("tick_ms") or {}
            part = d.get("participation") or {}
            n = stats.get(map_name, {}).get("limits", {}).get(lim)
            normal_med = n["median_ms_per_tick"] if n else None
            overhead = (d["measurement"]["ms_per_tick"] / normal_med - 1.0) if normal_med else None
            per_limit[lim] = {
                "elapsed_ms": d["measurement"]["elapsed_ms"],
                "ms_per_tick": d["measurement"]["ms_per_tick"],
                "overhead_vs_normal": overhead,
                "tick_ms": tick,
                "participation": part,
                "memory": d["memory"],
                "world": d["world"],
                "config": d["config"],
                "systems": d["systems"],
            }
        diag_stats[map_name] = per_limit

    # --- summary.json -----------------------------------------------------------------
    n_normal = sum(1 for r in runs if not r["_diag"])
    n_diag = sum(1 for r in runs if r["_diag"])
    expected_normal = len(maps) * len(expected_limits) * args.repeats
    expected_diag = len(maps) * len(expected_limits)
    summary = {
        "maps": maps,
        "limits": limits,
        "repeats_expected": args.repeats,
        "standard_map": args.standard,
        "big_map": args.gross,
        "reference_limit": args.ref_limit,
        "complete": is_complete,
        "runs_present": {"normal": n_normal, "diagnostic": n_diag},
        "runs_expected": {"normal": expected_normal, "diagnostic": expected_diag},
        "incomplete": incomplete,
        "stats": stats,
        "system_speedups": system_speedups,
        "world_checks": world_checks,
        "diagnostic": diag_stats,
        "problems": problems,
    }
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    # --- zusammenfassung.md ------------------------------------------------------------
    md: list[str] = []
    status = "vollständige" if is_complete else "VORLÄUFIGE"
    md.append(f"# P0c Leistungsmatrix — {status} Auswertung der Rohdaten\n")
    md.append(f"Datenstand: **{len(runs)} Läufe** ({n_normal} von {expected_normal} Messläufen, {n_diag} von {expected_diag} Diagnoseläufen); "
              f"Rohdaten `{args.runs.as_posix()}`.\n")
    if not is_complete:
        md.append("> **Unvollständig:** Es fehlen noch Messläufe oder Diagnoseläufe (Liste unter „Unvollständige Messreihen“). "
                  "Alle Angaben zu diesen Karten beruhen auf dem aktuellen Zwischenstand und sind vorläufig.\n")
    md.append("Beschleunigung = Median der Laufmittel bei Limit 1 ÷ Median bei Limit N. "
              "Spannweite = Minimum und Maximum der Laufmittel über die Wiederholungen. "
              "Effizienz = Beschleunigung ÷ Threadlimit (100 % = lineare Skalierung mit allen angeforderten Threads; "
              "tatsächlich tätige Threads können darunterliegen). "
              "Max. Ticks/s = 1000 ÷ Median ms/Tick. Flüssiges Tempo = Median der Runner-Angabe `max_smooth_speed` "
              "(Tempo, dessen Tickzeit im Budget von 0,600 ms bei x100 bleibt).\n")

    md.append("\n## Kennzahlen je Karte\n")
    md.append("| Karte | Messläufe | Diagnoseläufe | Stand | schnellstes Limit | Median ms/Tick | Beschleunigung | Effizienz ggü. Limit | max. Ticks/s | flüssiges Tempo |")
    md.append("|---|---:|---:|---|---:|---:|---:|---:|---:|---:|")
    for map_name in maps:
        e = stats[map_name]["limits"]
        best = stats[map_name]["best_limit"]
        have = sum(x["runs"] for x in e.values())
        have_diag = len(diag_stats.get(map_name, {}))
        exp = len(expected_limits) * args.repeats
        complete_map = have == exp and (have_diag == len(expected_limits) if (args.require_diagnose or diag_present > 0) else True)
        state = "vollständig" if complete_map else "unvollständig"
        if best is None:
            md.append(f"| {map_name} | {have}/{exp} | {have_diag}/{len(expected_limits)} | {state} | – | – | – | – | – | – |")
            continue
        b = e[best]
        md.append(f"| {map_name} | {have}/{exp} | {have_diag}/{len(expected_limits)} | {state} | {best} | "
                  f"{de(b['median_ms_per_tick'], 4)} | {de(b['speedup'], 2)}× | {de_percent(b['efficiency'])} | "
                  f"{de(b['ticks_per_second'], 0)} | x{de(b['max_smooth_speed_median'], 1)} |")
    md.append("\n„Schnellstes Limit“ ist das Limit mit der kleinsten mittleren Tickzeit; bei vorläufigen Karten kann sich das noch ändern.\n")

    md.append("\n## Mittlere Tickzeit, Beschleunigung und Effizienz (Messläufe)\n")
    md.append("| Karte | Limit | Läufe | Median ms/Tick | Spannweite ms/Tick | Beschleunigung | Effizienz | max. Ticks/s | flüssiges Tempo |")
    md.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for map_name in maps:
        for lim, e in sorted(stats[map_name]["limits"].items()):
            md.append(f"| {map_name} | {lim} | {e['runs']} | {de(e['median_ms_per_tick'], 4)} | "
                      f"{de(e['min_ms_per_tick'], 4)}–{de(e['max_ms_per_tick'], 4)} | {de(e['speedup'], 2)}× | "
                      f"{de_percent(e['efficiency'])} | {de(e['ticks_per_second'], 0)} | x{de(e['max_smooth_speed_median'], 1)} |")

    md.append("\n## Die fünf teuersten Subsysteme je Karte\n")
    md.append("Jeweils beim schnellsten gemessenen Limit (Median über die Wiederholungen): Anteil an der gesamten Tickzeit "
              "(`share_of_tick_time`), Anteil an der Systemsumme und Beschleunigung des Systems von Limit 1 auf das schnellste Limit "
              "(nur aussagekräftig, wenn Limit 1 vorhanden ist).\n")
    for map_name in maps:
        best = stats[map_name]["best_limit"]
        if best is None:
            md.append(f"\n### {map_name}\n\nKeine Messläufe vorhanden.\n")
            continue
        e = stats[map_name]["limits"][best]
        ranked = sorted(e["system_shares_of_tick_time"].items(), key=lambda kv: -kv[1])[:5]
        top5_share = sum(v for _, v in ranked)
        md.append(f"\n### {map_name} (Limit {best}, {e['runs']} Läufe, Tickzeit {de(e['median_ms_per_tick'], 4)} ms)\n")
        md.append(f"| Rang | System | ms/Tick | Anteil Tickzeit | Anteil Systemsumme | Beschl. k1 → k{best} |")
        md.append("|---:|---|---:|---:|---:|---:|")
        for i, (name, share) in enumerate(ranked, 1):
            sp = system_speedups[map_name].get(name)
            md.append(f"| {i} | {name} | {de(e['systems_ms_per_tick'].get(name), 4)} | {de_percent(share)} | "
                      f"{de_percent(e['system_shares_of_system_sum'].get(name, 0.0))} | {de(sp, 2) + '×' if sp is not None else '–'} |")
        md.append(f"\nSumme der fünf: **{de_percent(top5_share)}** der Tickzeit.\n")

    md.append("\n## Skalierung der teuersten Systeme über die Limits\n")
    md.append("ms/Tick je System (Median über die Wiederholungen) für die sechs teuersten Systeme der Karte beim schnellsten Limit; "
              "letzte Zeile die gesamte Tickzeit. Zeigt, welche Systeme mit mehr Threads schneller werden und welche nicht.\n")
    for map_name in maps:
        e = stats[map_name]["limits"]
        best = stats[map_name]["best_limit"]
        if best is None:
            continue
        ranked = sorted(e[best]["system_shares_of_tick_time"].items(), key=lambda kv: -kv[1])[:6]
        avail = sorted(e)
        md.append(f"\n### {map_name}\n")
        md.append("| System | " + " | ".join(f"k{l}" for l in avail) + " |")
        md.append("|---|" + "---:|" * len(avail))
        for name, _ in ranked:
            md.append(f"| {name} | " + " | ".join(de(e[l]["systems_ms_per_tick"].get(name), 4) for l in avail) + " |")
        md.append("| **Tick gesamt** | " + " | ".join(f"**{de(e[l]['median_ms_per_tick'], 4)}**" for l in avail) + " |")

    md.append("\n## Diagnoseläufe: Tickzeiten, Aufwand und Beteiligung\n")
    md.append("| Karte | Limit | ms/Tick (diag) | Median Tick | p95 Tick | max Tick | Aufwand ggü. normal | Threads beteiligt | Aufrufer-Pakete | Helfer-Pakete | Allok. Bytes/Tick | Spitzenspeicher |")
    md.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for map_name in maps:
        for lim, d in diag_stats.get(map_name, {}).items():
            tick = d["tick_ms"]
            part = d["participation"]
            mem = d["memory"]
            overhead = d["overhead_vs_normal"]
            md.append(
                f"| {map_name} | {lim} | {de(d['ms_per_tick'], 4)} | {de(tick.get('median'), 4)} | "
                f"{de(tick.get('p95'), 4)} | {de(tick.get('max'), 4)} | "
                f"{('+' + de_percent(overhead)) if overhead is not None else '–'} | "
                f"{part.get('distinct_threads_total', '–')} | {part.get('caller_packages_total', '–')} | "
                f"{part.get('helper_packages_total', '–')} | {de_sci(mem['allocated_bytes_per_tick'])} | "
                f"{de(mem['peak_working_set_bytes'] / (1024 * 1024), 1)} MB |"
            )
    md.append("\nDer Spitzenspeicher ist prozessweit (`PeakWorkingSet64`) und enthält Weltaufbau und Vorlauf. "
              "Die Allokationen im Diagnoselauf enthalten die Diagnoseaufzeichnung. "
              "p95 nach Nearest-Rank. Thread-IDs belegen Beteiligung, nicht gleichzeitige Auslastung.\n")

    md.append("\n## Weltzustand und Prüfsummen je Karte\n")
    md.append("| Karte | Läufe | Population Start → Ende | Prüfsumme nach Vorlauf | Prüfsumme Ende |")
    md.append("|---|---:|---|---|---|")
    for map_name in maps:
        w = world_checks[map_name]
        md.append(f"| {map_name} | {w['runs']} | {', '.join(map(str, w['population_start']))} → {', '.join(map(str, w['population_end']))} | "
                  f"{', '.join(w['checksum_after_warmup'])} | {', '.join(w['checksum_end'])} |")

    md.append("\n## Systemanteile an der Tickzeit\n")
    md.append(f"Anteile am gesamten Tick (`share_of_tick_time`) bei Limit {args.ref_limit}; davor je System die ms/Tick "
              "bei Limit 1, 4 und 16 (falls vorhanden).\n")
    for map_name in [m for m in (args.standard, args.gross) if m in stats and stats[m]["limits"]]:
        md.append(f"\n### {map_name}\n")
        avail = sorted(stats[map_name]["limits"])
        show = [l for l in (1, args.ref_limit, 16) if l in stats[map_name]["limits"]]
        # Systeme nach Anteil bei ref-limit (oder hoechstem verfuegbaren) sortieren
        sort_limit = args.ref_limit if args.ref_limit in stats[map_name]["limits"] else avail[-1]
        ranked = sorted(stats[map_name]["limits"][sort_limit]["system_shares_of_tick_time"].items(), key=lambda kv: -kv[1])
        cols = " | ".join(f"ms/Tick k{l} | Anteil k{l}" for l in show)
        md.append(f"| System | {cols} |")
        md.append("|---|" + "---:|---:|" * len(show))
        for name, share in ranked:
            if share < 0.005 and name not in ("übrige",):
                continue
            cells = []
            for l in show:
                e = stats[map_name]["limits"][l]
                cells.append(de(e["systems_ms_per_tick"].get(name), 4))
                cells.append(de_percent(e["system_shares_of_tick_time"].get(name, 0.0)))
            md.append(f"| {name} | " + " | ".join(cells) + " |")

    md.append("\n## Beteiligung je Schleife (Auszug)\n")
    if not any(diag_stats.get(m) for m in (args.standard, args.gross)):
        md.append("\nNoch keine Diagnoseläufe vorhanden (Beteiligung je Schleife folgt mit den Diagnoseläufen).\n")
    for map_name in [m for m in (args.standard, args.gross) if diag_stats.get(m)]:
        for lim in sorted(diag_stats[map_name]):
            if lim not in (1, args.ref_limit):
                continue
            d = diag_stats[map_name][lim]
            part = d["participation"]
            md.append(f"\n### {map_name}, Limit {lim} (Diagnoselauf)\n")
            md.append(f"Runden gesamt: {part.get('rounds_total')}, Arbeitspakete gesamt: {part.get('packages_total')}, "
                      f"davon Aufrufer {part.get('caller_packages_total')}, Helfer {part.get('helper_packages_total')}, "
                      f"beteiligte Thread-IDs gesamt: {part.get('distinct_threads_total')}.\n")
            md.append("| System | Aufrufer (Methode) | Runden | Threads angefordert | Pakete/Runde (Median) | Teilnehmer/Runde (Median / max) | Aufrufer-Pakete | Helfer-Pakete | Thread-IDs |")
            md.append("|---|---|---:|---|---:|---|---:|---:|---:|")
            for loop in part.get("loops", []):
                md.append(
                    f"| {loop['system']} | {loop['operation']} | {loop['rounds']} | "
                    f"{loop['requested_threads_min']}–{loop['requested_threads_max']} | "
                    f"{de(loop['packages_per_round']['median'], 1)} | "
                    f"{de(loop['participants_per_round']['median'], 1)} / {loop['participants_per_round']['max']} | "
                    f"{loop['caller_packages']} | {loop['helper_packages']} | {loop['distinct_threads']} |"
                )

    md.append("\n## Unvollständige Messreihen\n")
    if incomplete:
        for x in incomplete:
            md.append(f"- {x}")
    else:
        md.append("- keine; die Matrix ist vollständig.\n")
    if problems:
        md.append("\n## Auffälligkeiten\n")
        for p in problems:
            md.append(f"- {p}")
    else:
        md.append("\n## Prüfungen\n\n- Je Karte genau eine Prüfsumme nach Vorlauf und am Ende, gleiche Populationen; "
                  "keine Streuung über 5 % und kein Rückschritt mit mehr Threads.\n")
    (args.out / "zusammenfassung.md").write_text("\n".join(md) + "\n", encoding="utf-8")

    # --- Grafiken ----------------------------------------------------------------------
    plt.rcParams.update({"font.size": 10, "axes.grid": True, "grid.alpha": 0.3, "figure.dpi": 150})
    colors = {args.standard: "#1f77b4", args.gross: "#d62728"}
    others = ["#7f7f7f", "#9467bd", "#2ca02c", "#8c564b", "#e377c2"]
    de_fmt = FuncFormatter(lambda x, pos: f"{x:g}".replace(".", ","))

    # 1. Tickzeit gegen Threadlimit
    fig, ax = plt.subplots(figsize=(9, 5.6))
    oi = 0
    for map_name in maps:
        e = stats[map_name]["limits"]
        xs = sorted(e)
        ys = [e[l]["median_ms_per_tick"] for l in xs]
        lo = [e[l]["median_ms_per_tick"] - e[l]["min_ms_per_tick"] for l in xs]
        hi = [e[l]["max_ms_per_tick"] - e[l]["median_ms_per_tick"] for l in xs]
        highlighted = map_name in (args.standard, args.gross)
        color = colors.get(map_name, others[oi % len(others)])
        if not highlighted:
            oi += 1
        ax.errorbar(xs, ys, yerr=[lo, hi], marker="o", capsize=3, linewidth=2.6 if highlighted else 1.3,
                    markersize=6 if highlighted else 4, color=color, alpha=1.0 if highlighted else 0.75,
                    label=map_name + (" (Standard)" if map_name == args.standard else " (Großkarte)" if map_name == args.gross else ""))
    ax.axhline(0.6, color="black", linestyle="--", linewidth=1.2, label="Budget 0,600 ms (x100)")
    ax.set_yscale("log")
    ax.set_xticks(limits)
    ax.set_xticklabels([str(l) for l in limits])
    ax.yaxis.set_major_formatter(de_fmt)
    ax.set_xlabel("Threadlimit")
    ax.set_ylabel("ms je Tick (Median der 5 Läufe, Spannweite; log)")
    ax.set_title("P0c: Tickzeit gegen Threadlimit (Seed 1337, 4 Messtage)")
    ax.legend(loc="best", fontsize=8.5)
    fig.tight_layout()
    fig.savefig(args.out / "tickzeit_threadlimit.png")
    plt.close(fig)

    # 2. Beschleunigung gegen Threadlimit
    fig, ax = plt.subplots(figsize=(9, 5.6))
    oi = 0
    for map_name in maps:
        e = stats[map_name]["limits"]
        xs = sorted(e)
        ys = [e[l]["speedup"] for l in xs]
        highlighted = map_name in (args.standard, args.gross)
        color = colors.get(map_name, others[oi % len(others)])
        if not highlighted:
            oi += 1
        ax.plot(xs, ys, marker="o", linewidth=2.6 if highlighted else 1.3, markersize=6 if highlighted else 4,
                color=color, alpha=1.0 if highlighted else 0.75,
                label=map_name + (" (Standard)" if map_name == args.standard else " (Großkarte)" if map_name == args.gross else ""))
        if highlighted:
            for x, y in zip(xs, ys):
                if y == y:
                    ax.annotate(f"{y:.2f}×".replace(".", ","), (x, y), textcoords="offset points", xytext=(0, 7),
                                ha="center", fontsize=8.5, color=color)
    ax.axhline(1.0, color="black", linestyle=":", linewidth=1.0)
    ax.set_xticks(limits)
    ax.set_xticklabels([str(l) for l in limits])
    ax.yaxis.set_major_formatter(de_fmt)
    ax.set_xlabel("Threadlimit")
    ax.set_ylabel("Beschleunigung gegen Limit 1 (Median der Laufmittel)")
    ax.set_title("P0c: Skalierung gegen Threadlimit (Seed 1337, 4 Messtage)")
    ax.legend(loc="best", fontsize=8.5)
    fig.tight_layout()
    fig.savefig(args.out / "beschleunigung_threadlimit.png")
    plt.close(fig)

    # 3. Zeitanteile der teuersten Systeme (Standardwelt und Grosskarte bei Referenzlimit)
    present = [m for m in (args.standard, args.gross) if m in stats and args.ref_limit in stats[m]["limits"]]
    fig, ax = plt.subplots(figsize=(9, 5.6))
    if present:
        top_each = []
        for m in present:
            ranked = sorted(stats[m]["limits"][args.ref_limit]["system_shares_of_tick_time"].items(), key=lambda kv: -kv[1])
            top_each.append([name for name, share in ranked[:7] if share >= 0.01])
        names: list[str] = []
        for m, tops in zip(present, top_each):
            for name in tops:
                if name not in names:
                    names.append(name)
        # nach Anteil auf der ersten Karte sortieren
        names.sort(key=lambda n: -stats[present[0]]["limits"][args.ref_limit]["system_shares_of_tick_time"].get(n, 0.0))
        y = list(range(len(names)))
        bar_h = 0.8 / len(present)
        for i, m in enumerate(present):
            shares = [stats[m]["limits"][args.ref_limit]["system_shares_of_tick_time"].get(n, 0.0) * 100 for n in names]
            offsets = [yy - 0.4 + bar_h * (i + 0.5) for yy in y]
            label = m + (" (Standard)" if m == args.standard else " (Großkarte)" if m == args.gross else "")
            bars = ax.barh(offsets, shares, height=bar_h, color=colors.get(m, "#555555"), label=label)
            for b, v in zip(bars, shares):
                if v >= 0.5:
                    ax.text(b.get_width() + 0.5, b.get_y() + b.get_height() / 2, de(v, 1) + " %", va="center", fontsize=8)
        ax.set_yticks(y)
        ax.set_yticklabels(names)
        ax.invert_yaxis()
        ax.set_xlabel("Anteil an der gesamten Tickzeit in % (Median der Läufe)")
        ax.set_title(f"P0c: Zeitanteile der teuersten Systeme bei Limit {args.ref_limit}")
        ax.legend(loc="lower right", fontsize=8.5)
    else:
        ax.text(0.5, 0.5, "Keine Daten für Standardwelt/Großkarte", ha="center", va="center")
    fig.tight_layout()
    fig.savefig(args.out / "systemanteile.png")
    plt.close(fig)

    # --- kurze Konsolenausgabe ---------------------------------------------------------
    print(f"Rohdaten: {len(runs)} Laeufe aus {args.runs}")
    for map_name in maps:
        e = stats[map_name]["limits"]
        cells = ", ".join(f"k{l}: {de(e[l]['median_ms_per_tick'], 3)} ms ({de(e[l]['speedup'], 2)}x)" for l in sorted(e))
        print(f"  {map_name:8s} {cells}")
    print(f"Stand: {'VOLLSTÄNDIG' if is_complete else 'VORLÄUFIG'} ({n_normal}/{expected_normal} Messläufe, {n_diag}/{expected_diag} Diagnoseläufe)")
    print(f"Prüfsummen je Karte eindeutig: {'ja' if checksum_problems == 0 else 'NEIN'}")
    print(f"Unvollständige Reihen: {len(incomplete)}; offene Auffälligkeiten: {len(problems)}")
    for p in (incomplete + problems)[:12]:
        print("  - " + p)
    print(f"Geschrieben: {args.out / 'zusammenfassung.md'}, summary.json und 3 PNG-Grafiken")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
