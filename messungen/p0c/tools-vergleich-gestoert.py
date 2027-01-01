"""Vergleich der 11 gestörten 512x512-Läufe mit den sauberen Läufen derselben Limits.

Prüft: (1) Gleiche Weltzustände (Prüfsummen, Population) wie bei den ungestörten Läufen?
(2) Bleibt die Systemzusammensetzung erhalten (Creature-Anteil an der Tickzeit)?
(3) Wie stark ist jeder Lauf gestört (Faktor gegen sauberen Median)?
"""
import json, glob, os, re, statistics
from collections import defaultdict

P0C = os.path.join("messungen", "p0c")
stoerungen = json.load(open(os.path.join(P0C, "stoerungen.json"), encoding="utf-8"))
flagged = {r["name"] for r in stoerungen["laeufe"]}

runs = {}
for p in sorted(glob.glob(os.path.join(P0C, "runs", "512x512-*.json"))):
    name = os.path.basename(p)[:-5]
    if name.endswith("-diag"):
        continue
    runs[name] = json.load(open(p, encoding="utf-8"))

# Saubere Referenz je Limit: Median der nicht markierten Läufe
ref = defaultdict(list)
for name, j in runs.items():
    if name in flagged:
        continue
    limit = int(re.match(r"512x512-k(\d+)", name).group(1))
    ref[limit].append(j)

print(f'{"lauf":16} {"k":>2} {"tick":>7} {"xRef":>5} {"warm_x":>6} {"Prüfsumme":>10} {"Pop":>5} {"Creat%":>6} {"Creat%ref":>8}')
for name in sorted(flagged, key=lambda n: (int(re.match(r".*-k(\d+)", n).group(1)), n)):
    j = runs[name]
    limit = int(re.match(r".*-k(\d+)", name).group(1))
    refs = ref[limit]
    tick = j["measurement"]["ms_per_tick"]
    ref_tick = statistics.median([r["measurement"]["ms_per_tick"] for r in refs])
    ref_warm = statistics.median([r["world"]["warmup_ms"] for r in refs])
    warm = j["world"]["warmup_ms"]
    ck_ok = all(r["world"]["checksum_end"] == j["world"]["checksum_end"] for r in refs)
    ck_warm_ok = all(r["world"]["checksum_after_warmup"] == j["world"]["checksum_after_warmup"] for r in refs)
    pop_ok = all(r["world"]["population_end"] == j["world"]["population_end"] for r in refs)
    cr = [s for s in j["systems"] if s["name"] == "CreatureSystem"][0]["share_of_tick_time"]
    cr_ref = statistics.median(
        [s for s in r["systems"] if s["name"] == "CreatureSystem"][0]["share_of_tick_time"] for r in refs)
    ck = "ok" if (ck_ok and ck_warm_ok and pop_ok) else "UNTERSCHIEDLICH"
    print(f'{name:16} {limit:2d} {tick:7.2f} {tick/ref_tick:5.2f} {warm/ref_warm:6.2f} {ck:>10} '
          f'{j["world"]["population_end"]:5d} {cr*100:6.1f} {cr_ref*100:8.1f}')

# Zusatztipp: sind die Störungsfaktoren je Wiederholung konsistent über die Limits?
print()
for rep in ("r2", "r3", "r5"):
    factors = []
    for name in flagged:
        if name.endswith("-" + rep):
            limit = int(re.match(r".*-k(\d+)", name).group(1))
            ref_tick = statistics.median([r["measurement"]["ms_per_tick"] for r in ref[limit]])
            factors.append(runs[name]["measurement"]["ms_per_tick"] / ref_tick)
    if factors:
        print(f'{rep}: Faktoren über Limits ' + ", ".join(f'{f:.2f}' for f in sorted(factors)) +
              f'  (Spanne {max(factors)/min(factors):.2f})')