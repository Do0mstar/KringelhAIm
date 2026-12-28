#!/usr/bin/env python3
"""Auswertung der P0d-Lebewesen-Analyse (Rohdaten aus tools/leistung/creaturen.ps1).

Liest die JSON-Rohdaten je Lauf, prueft sie auf Vollstaendigkeit und gleiche Weltzustaende,
und schreibt:
  - zusammenfassung.md (Tabellen: Laufuebersicht, Probe-Aufwand, Populationsskalierung,
    Teilfunktionen, Feldparallel, Zaehler)
  - summary.json (maschinenlesbare Auswertung)

Die Spiellogik bleibt unverändert; gemessen wird nur (Prüfsummen wie im unbeeinflussten Lauf).
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

SCHEMA = "kringelheim.creaturen/1"


def de(value, digits: int = 3) -> str:
    """Deutsche Zahl mit Dezimalkomma."""
    if value is None or (isinstance(value, float) and (math.isnan(value) or math.isinf(value))):
        return "–"
    return f"{value:.{digits}f}".replace(".", ",")


def de_percent(fraction: float, digits: int = 1) -> str:
    return de(fraction * 100, digits) + " %"


def parse_args() -> argparse.Namespace:
    here = Path(__file__).resolve().parent
    root = here.parent.parent
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--runs", type=Path, default=root / "messungen" / "p0d" / "runs")
    p.add_argument("--out", type=Path, default=root / "messungen" / "p0d" / "auswertung")
    return p.parse_args()


def load_runs(runs_dir: Path) -> dict[str, dict]:
    runs: dict[str, dict] = {}
    for path in sorted(runs_dir.glob("*.json")):
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except Exception as exc:  # ungueltige Datei nicht stillschweigend mitzaehlen
            print(f"WARNUNG: {path.name} nicht lesbar: {exc}", file=sys.stderr)
            continue
        if data.get("schema") != SCHEMA:
            continue
        data["_file"] = path.name
        data["_tag"] = path.stem
        runs[path.stem] = data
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

    problems: list[str] = []

    # --- Grundprüfung: Weltzustand, Population, Prüfsummen ------------------------------
    for tag, r in sorted(runs.items()):
        w = r["world"]
        if not w.get("checksum_end"):
            problems.append(f"{tag}: keine Endprüfsumme")
        if not w.get("checksum_after_warmup"):
            problems.append(f"{tag}: keine Prüfsumme nach Vorlauf")
        if r["measurement"]["ms_per_tick"] <= 0:
            problems.append(f"{tag}: ms_per_tick nicht positiv")

    def get(tag: str) -> dict | None:
        return runs.get(tag)

    def msp(tag: str) -> float:
        r = get(tag)
        return r["measurement"]["ms_per_tick"] if r else float("nan")

    def crms(tag: str) -> float:
        r = get(tag)
        return r["measurement"]["creature_system_ms_per_tick"] if r else float("nan")

    # --- Probe-Aufwand: mit vs. ohne Probe (gleiche Konfiguration) ----------------------
    probe_checks = []
    for kerne in (1, 8):
        mit = get(f"192x128-p1-k{kerne}")
        ohne = get(f"192x128-p1-k{kerne}-ohne-probe")
        if mit and ohne:
            ms_mit, ms_ohne = mit["measurement"]["ms_per_tick"], ohne["measurement"]["ms_per_tick"]
            cs_mit, cs_ohne = mit["world"]["checksum_end"], ohne["world"]["checksum_end"]
            probe_checks.append({
                "kerne": kerne,
                "ms_per_tick_probe": ms_mit,
                "ms_per_tick_ohne": ms_ohne,
                "overhead": (ms_mit / ms_ohne - 1.0) if ms_ohne > 0 else None,
                "checksum_probe": cs_mit,
                "checksum_ohne": cs_ohne,
                "checksum_gleich": cs_mit == cs_ohne,
            })
            if cs_mit != cs_ohne:
                problems.append(f"p1-k{kerne}: Prüfsumme mit/ohne Probe unterschiedlich ({cs_mit} vs {cs_ohne})")

    # --- Populationsskalierung (Probe an): ms/Tick und Creature-Anteil je Population ----
    pops = ["0.25", "0.5", "1", "2"]
    scaling = {}
    for kerne in (1, 8):
        scaling[kerne] = {}
        base = msp(f"192x128-p1-k{kerne}")
        for pop in pops:
            tag = f"192x128-p{pop}-k{kerne}"
            r = get(tag)
            if not r:
                continue
            ms = r["measurement"]["ms_per_tick"]
            cr = r["measurement"]["creature_system_ms_per_tick"]
            scaling[kerne][pop] = {
                "ms_per_tick": ms,
                "creature_ms_per_tick": cr,
                "creature_share": (cr / ms) if ms > 0 else None,
                "alloc_bytes_per_tick": r["measurement"]["allocated_bytes_per_tick"],
                "population_start": r["world"]["population_start"],
                "population_end": r["world"]["population_end"],
                "skaliert_gegen_p1": (ms / base) if base > 0 else None,
            }

    # --- Teilfunktionen (Parts) je Konfiguration ---------------------------------------
    def part_table(tag: str, limit: int = 14) -> list[dict]:
        r = get(tag)
        if not r:
            return []
        parts = sorted(r["parts"], key=lambda p: -p["ms_per_tick"])[:limit]
        return parts

    # --- Feldparallel-Schleifen (nur für Kerne=8, wo Parallelität wirkt) ---------------
    def fp_table(tag: str) -> list[dict]:
        r = get(tag)
        if not r or not r.get("field_parallel"):
            return []
        return sorted(r["field_parallel"]["loops"], key=lambda l: -l["wall_ms_total"])

    # --- summary.json ------------------------------------------------------------------
    summary = {
        "schema": "kringelheim.creaturen-auswertung/1",
        "runs": len(runs),
        "tags": sorted(runs),
        "probe_checks": probe_checks,
        "scaling": scaling,
        "problems": problems,
    }
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    # --- zusammenfassung.md ------------------------------------------------------------
    md: list[str] = []
    md.append("# P0d Lebewesen-Analyse — Auswertung der Rohdaten\n")
    md.append(f"Datenstand: **{len(runs)} Läufe** aus `{args.runs.as_posix()}` "
              "(Standardwelt 192×128, Seed 1337, 4 Messtage, 1 Vorlauftag).\n")
    md.append("Jeder Lauf ein frischer Prozess. Die Lebewesen-Schleifen-Diagnose (`CreatureProbe`) misst nur; "
              "die Spiellogik bleibt unverändert — Prüfsummen müssen wie im unbeeinflussten Lauf übereinstimmen.\n")

    md.append("\n## Laufübersicht\n")
    md.append("| Lauf | Population | Kerne | Probe | ms/Tick | Creature ms/Tick | Creature-Anteil | Allok. Bytes/Tick | Population Start→Ende | Prüfsumme Ende |")
    md.append("|---|---:|---:|---|---:|---:|---:|---:|---|---|")
    for tag in sorted(runs):
        r = runs[tag]
        cfg = r["config"]
        ms = r["measurement"]["ms_per_tick"]
        cr = r["measurement"]["creature_system_ms_per_tick"]
        md.append(f"| {tag.replace('192x128-', '')} | {de(cfg['population_scale'], 2)} | {cfg['thread_limit_effective']} | "
                  f"{'an' if cfg['probe_enabled'] else 'aus'} | {de(ms, 3)} | {de(cr, 3)} | "
                  f"{de_percent(cr / ms if ms else 0)} | {de(r['measurement']['allocated_bytes_per_tick'] / 1e6, 2)} M | "
                  f"{r['world']['population_start']}→{r['world']['population_end']} | `{r['world']['checksum_end']}` |")

    md.append("\n## Messaufwand der Diagnose gegen den unbeeinflussten Lauf\n")
    md.append("Vergleich je Kernezahl: Lebewesen-Schleifen-Diagnose **an** vs. **aus** (Population 1). "
              "Gleiche Prüfsumme bedeutet: die Diagnose verändert den Weltzustand nicht. "
              "Der Tickzeit-Unterschied ist der reine Messaufwand der Probe.\n")
    md.append("| Kerne | ms/Tick (Probe an) | ms/Tick (Probe aus) | Messaufwand | Prüfsummen gleich |")
    md.append("|---:|---:|---:|---:|---|")
    for c in probe_checks:
        md.append(f"| {c['kerne']} | {de(c['ms_per_tick_probe'], 3)} | {de(c['ms_per_tick_ohne'], 3)} | "
                  f"{('+' + de_percent(c['overhead'])) if c['overhead'] is not None else '–'} | "
                  f"{'ja' if c['checksum_gleich'] else 'NEIN'} |")

    md.append("\n## Skalierung über die Startmenge (Population 0,25–2, Probe an)\n")
    md.append("ms/Tick und Creature-Anteil je Population; die Spalte Skalierung zeigt den Faktor gegen Population 1. "
              "Zeigt, wie stark die Lebewesen-Kosten mit der Population wachsen und ob 8 Kerne gegen 1 Kern tragen.\n")
    for kerne in (1, 8):
        md.append(f"\n### {kerne} Kerne\n")
        md.append("| Population | ms/Tick | Creature ms/Tick | Creature-Anteil | Allok. Bytes/Tick | Skalierung ggü. p1 | Population Start→Ende |")
        md.append("|---:|---:|---:|---:|---:|---:|---|")
        for pop in pops:
            s = scaling[kerne].get(pop)
            if not s:
                continue
            md.append(f"| {de(float(pop), 2)} | {de(s['ms_per_tick'], 3)} | {de(s['creature_ms_per_tick'], 3)} | "
                      f"{de_percent(s['creature_share'] or 0)} | {de(s['alloc_bytes_per_tick'] / 1e6, 2)} M | "
                      f"{de(s['skaliert_gegen_p1'], 2)}× | {s['population_start']}→{s['population_end']} |")

    md.append("\n## Teilfunktionen der Lebewesen-Schleife (Probe an)\n")
    md.append("Innere Abschnitte von `CreatureSystem` (Median/Aggregat über die 4 Messtage). "
              "Zeiten ineinander geschachtelter Abschnitte enthalten sich (z. B. Decide enthält Perceive). "
              "Anteile bezogen auf die CreatureSystem-Zeit.\n")
    for tag, titel in (("192x128-p1-k1", "1 Kern (seriell)"), ("192x128-p1-k8", "8 Kerne")):
        parts = part_table(tag)
        if not parts:
            continue
        r = get(tag)
        cr = r["measurement"]["creature_system_ms_per_tick"]
        md.append(f"\n### {titel} — `{tag.replace('192x128-', '')}`, Creature {de(cr, 3)} ms/Tick\n")
        md.append("| Abschnitt | Aufrufe | ms/Tick | ms/Aufruf | Anteil Creature | p95 ms | Allok. MB |")
        md.append("|---|---:|---:|---:|---:|---:|---:|")
        for p in parts:
            md.append(f"| {p['key']} | {p['calls']:,}".replace(",", ".") + f" | {de(p['ms_per_tick'], 4)} | "
                      f"{de(p['ms_per_call'], 4)} | {de_percent(p['share_of_creature_ms'])} | "
                      f"{de(p['p95_ms_approx'], 3)} | {de(p['alloc_bytes_total'] / 1e6, 1)} |")

    md.append("\n## Feldparallel-Abschnitte im Lebewesen-System (8 Kerne)\n")
    md.append("Wandzeit inkl. Wartezeit des Aufrufers, Rechenzeit getrennt nach Aufrufer und Helfern. "
              "Helfer-Anteil zeigt, wie viel der Arbeit tatsächlich auf Helfer-Threads wandert.\n")
    for tag, titel in (("192x128-p1-k8", "Population 1"), ("192x128-p2-k8", "Population 2")):
        loops = fp_table(tag)
        if not loops:
            continue
        md.append(f"\n### {titel} — `{tag.replace('192x128-', '')}`\n")
        md.append("Helfer-ms ist die **Aggregat-Rechenzeit** über alle Helfer-Threads; sie darf die Wandzeit überragen, weil Helfer parallel rechnen. "
                  "Helfer-Anteil = Anteil der gesamten Rechenzeit (Aufrufer + Helfer), den die Helfer leisten. "
                  "Parallelität = (Aufrufer + Helfer) ÷ Wandzeit, also Thread-Äquivalente Arbeit je Wandzeit.\n")
        md.append("| System/Operation | Runden | Wand-ms | Aufrufer-ms | Helfer-ms (Aggregat) | Helfer-Anteil der Arbeit | Parallelität | threads |")
        md.append("|---|---:|---:|---:|---:|---:|---:|---:|")
        for l in loops:
            wall = l["wall_ms_total"]
            caller = l["caller_work_ms_total"]
            helper = l["helper_work_ms_total"]
            total_work = caller + helper
            helper_share = (helper / total_work) if total_work > 0 else 0.0
            parallelism = (total_work / wall) if wall > 0 else 0.0
            md.append(f"| {l['system']}.{l['operation']} | {l['rounds']:,}".replace(",", ".") +
                      f" | {de(wall, 3)} | {de(caller, 3)} | {de(helper, 3)} | "
                      f"{de_percent(helper_share)} | {de(parallelism, 2)}× | {l['distinct_threads']} |")

    md.append("\n## Zähler (Beispiel Population 1, 1 Kern)\n")
    r = get("192x128-p1-k1")
    if r:
        md.append("| Zähler | Wert |")
        md.append("|---|---:|")
        for key, value in r["counters"].items():
            md.append(f"| {key} | {value:,}".replace(",", "."))

    md.append("\n## Prüfungen\n")
    if problems:
        for p in problems:
            md.append(f"- **Auffällig:** {p}")
    else:
        md.append("- Je Lauf vorhanden: Endprüfsumme, Prüfsumme nach Vorlauf, positive Tickzeit.")
        md.append("- Probe an/aus liefert gleiche Prüfsummen (Diagnose verändert den Weltzustand nicht).")
    (args.out / "zusammenfassung.md").write_text("\n".join(md) + "\n", encoding="utf-8")

    # --- kurze Konsolenausgabe ---------------------------------------------------------
    print(f"Rohdaten: {len(runs)} Läufe aus {args.runs}")
    for c in probe_checks:
        print(f"  Probe-Check k{c['kerne']}: an {de(c['ms_per_tick_probe'], 3)} vs. aus {de(c['ms_per_tick_ohne'], 3)} ms/Tick "
              f"({('+' + de_percent(c['overhead'])) if c['overhead'] is not None else '–'}), checksummen gleich: {'ja' if c['checksum_gleich'] else 'NEIN'}")
    for kerne in (1, 8):
        cells = ", ".join(f"p{pop}: {de(scaling[kerne][pop]['ms_per_tick'], 3)}" for pop in pops if pop in scaling[kerne])
        print(f"  k{kerne}: {cells}")
    print(f"Auffälligkeiten: {len(problems)}")
    for p in problems[:8]:
        print("  - " + p)
    print(f"Geschrieben: {args.out / 'zusammenfassung.md'} und summary.json")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())