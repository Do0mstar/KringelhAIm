"""Markiert gestörte Messläufe der P0c-Matrix (Auftrag 27.12.2026, Punkt 2).

Kriterium: je Karte und Threadlimit wird der Median der Tickzeit über die Wiederholungen gebildet;
Läufe mit mehr als dem Faktor (Standard 1.25) sind auffällig und werden als gestört markiert, weil
während des Serienlaufs LM Studio (llama-server) die Kerne belegte. Messläufe und Diagnoseläufe werden
getrennt betrachtet (Diagnoseläufe haben eigenen Messaufwand).

Aufruf:  py tools/leistung/markiere.py [--faktor 1.25] [--move]
"""
import argparse
import glob
import json
import os
import re
import statistics
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
P0C = os.path.join(ROOT, "messungen", "p0c")


def load_runs():
    runs = []
    for path in sorted(glob.glob(os.path.join(P0C, "runs", "*.json"))):
        with open(path, encoding="utf-8") as f:
            j = json.load(f)
        name = os.path.basename(path)[:-5]
        diag = name.endswith("-diag")
        base = name[:-5] if diag else name
        m = re.fullmatch(r"(\d+x\d+)-k(\d+)(?:-r(\d+))?", base)
        if not m:
            continue
        c, w, meas = j["config"], j["world"], j["measurement"]
        tick = meas.get("ms_per_tick") or 0
        if diag:
            tick = (meas.get("tick_ms") or {}).get("median", 0)
        runs.append({
            "name": name,
            "map": m.group(1),
            "limit": int(m.group(2)),
            "repeat": int(m.group(3)) if m.group(3) else 0,
            "diagnostic": diag,
            "tick_ms": tick,
            "elapsed_ms": meas.get("elapsed_ms", 0),
            "warmup_ms": w.get("warmup_ms", 0),
            "timestamp_utc": j.get("timestamp_utc", ""),
            "population_end": w.get("population_end", 0),
            "checksum_end": w.get("checksum_end", ""),
            "path": path,
        })
    return runs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--faktor", type=float, default=1.25)
    ap.add_argument("--move", action="store_true", help="markierte Läufe nach gestoert/ verschieben")
    args = ap.parse_args()

    runs = load_runs()
    mess = [r for r in runs if not r["diagnostic"]]
    diag = [r for r in runs if r["diagnostic"]]

    # Messläufe: Referenz ist der Median der unteren Hälfte (gestörte Läufe verzerren den vollen Median),
    # Begleitmarkierung für Läufe in derselben Störungszeit (gleiche Wiederholungsphase).
    groups = defaultdict(list)
    for r in mess:
        groups[(r["map"], r["limit"])].append(r)

    flagged = []
    for key, rs in sorted(groups.items()):
        values = sorted(r["tick_ms"] for r in rs if r["tick_ms"] > 0)
        if len(values) < 3:
            continue
        lower = values[: (len(values) + 1) // 2]
        reference = statistics.median(lower)
        for r in rs:
            factor = r["tick_ms"] / reference if reference > 0 else 0
            r["median_ms"] = reference
            r["faktor"] = factor
            r["begleit"] = False
            # Kurze Läufe (kleine Karten) sind rauschanfällig; erst ab 60 s Messdauer ist eine Abweichung
            # ein Beleg für äußere Last. Die kleinen Karten liefen vor dem Störungsfenster.
            if factor >= args.faktor and r["elapsed_ms"] >= 60000:
                flagged.append(r)

    # Begleitung: innerhalb 20 Minuten eines markierten Laufs und mindestens 1.15x Referenz
    from datetime import datetime

    def dt(s):
        return datetime.fromisoformat(s.replace("Z", ""))

    anchors = list(flagged)
    for r in mess:
        if r in flagged or r["faktor"] < 1.15:
            continue
        if any(a["map"] == r["map"] and abs((dt(r["timestamp_utc"]) - dt(a["timestamp_utc"])).total_seconds()) <= 1200 for a in anchors):
            r["begleit"] = True
            flagged.append(r)

    # Diagnoseläufe: es gibt je Karte und Limit nur einen, daher Vergleich der Diag-/Mess-Verhältnisse
    # über alle Karten: ein deutlich höheres Verhältnis als üblich ist ebenfalls gestört.
    ratios = []
    for r in diag:
        key = (r["map"], r["limit"])
        ref = [x["tick_ms"] for x in mess if (x["map"], x["limit"]) == key and x["tick_ms"] > 0]
        if not ref or r["tick_ms"] <= 0:
            continue
        lower = sorted(ref)[:(len(ref) + 1) // 2]
        ref_median = statistics.median(lower)
        ratio = r["tick_ms"] / ref_median
        r["median_ms"] = ref_median
        r["diag_ratio"] = ratio
        ratios.append(ratio)
    if ratios:
        typical = statistics.median(ratios)
        for r in diag:
            if r.get("diag_ratio", 0) > typical * 1.3:
                r["faktor"] = r["diag_ratio"] / typical
                r["begleit"] = False
                flagged.append(r)

    gestoert_dir = os.path.join(P0C, "gestoert")
    os.makedirs(gestoert_dir, exist_ok=True)
    for r in flagged:
        if args.move:
            for ext in (".json", ".md"):
                src = r["path"][:-5] + ext
                if os.path.exists(src):
                    os.replace(src, os.path.join(gestoert_dir, os.path.basename(src)))
            r["pfad_gestoert"] = os.path.join(gestoert_dir, os.path.basename(r["path"]))

    kriterium = (
        f"Referenz je Karte+Limit = Median der unteren Hälfte der Tickzeiten (gestörte Läufe verzerren den vollen Median). "
        f"Messläufe mit Messdauer >= 60 s und Tickzeit >= {args.faktor} x Referenz werden markiert (kurze Läufe sind rauschanfällig). "
        f"Begleitung: gleiche Karte, innerhalb 20 min eines markierten Laufs, >= 1.15 x Referenz. "
        f"Diagnoseläufe: Diag/Mess-Verhältnis > 1.3 x typisches Verhältnis über alle Karten."
    )
    data = {
        "kriterium": kriterium,
        "grund": "LM Studio (llama-server, PID 23756) belegte während des Serienlaufs Kerne; "
                 "Beweis: CPU-Zeit delta und langsamere Läufe auch bei Limit 1 (ohne Threadparallelismus).",
        "anzahl_markiert": len(flagged),
        "laeufe": flagged,
    }
    with open(os.path.join(P0C, "stoerungen.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)

    lines = ["# Gestörte Messläufe (P0c)", "", data["kriterium"], "", data["grund"], "",
             f"Markiert: {len(flagged)} von {len(runs)} Läufen.", "",
             "| Lauf | Karte | Limit | Wiederholung | Tick-ms | Referenz | Faktor | Zeit (UTC) | Bemerkung |",
             "|---|---|---|---|---|---|---|---|---|"]
    for r in sorted(flagged, key=lambda x: (x["map"], x["limit"], x["repeat"])):
        bemerkung = "Begleitung (gleiche Störungszeit)" if r.get("begleit") else (
            "Diag/Mess-Verhältnis auffällig" if r["diagnostic"] else "")
        lines.append(f"| {r['name']} | {r['map']} | {r['limit']} | {r['repeat']} | {r['tick_ms']:.4f} | "
                     f"{r['median_ms']:.4f} | {r['faktor']:.2f} | {r['timestamp_utc'][11:19]} | {bemerkung} |")
    with open(os.path.join(P0C, "stoerungen.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print(f"Markiert: {len(flagged)} von {len(runs)} Läufen")
    for r in sorted(flagged, key=lambda x: (x["map"], x["limit"], x["repeat"])):
        print(f"  {r['name']:24} tick={r['tick_ms']:8.4f} median={r['median_ms']:8.4f} x{r['faktor']:.2f}")
    if args.move:
        print(f"Rohdaten nach {gestoert_dir} verschoben.")


if __name__ == "__main__":
    main()
