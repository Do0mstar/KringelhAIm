import json, glob, os, re, statistics
from collections import defaultdict

groups = defaultdict(list)
for p in sorted(glob.glob('messungen/p0c/runs/*.json')):
    name = os.path.basename(p)[:-5]
    if name.endswith('-diag'):
        continue
    j = json.load(open(p, encoding='utf-8'))
    m = re.fullmatch(r'(\d+x\d+)-k(\d+)-r(\d+)', name)
    if not m:
        continue
    tick = j['measurement']['ms_per_tick']
    groups[(m.group(1), int(m.group(2)))].append((int(m.group(3)), tick, j['measurement']['elapsed_ms']))

print(f'{"karte":10} {"k":>2} {"min":>8} {"max":>8} {"max/min":>8} {"median":>8} {"elapsed_s":>9}')
for key in sorted(groups, key=lambda x: (x[0], x[1])):
    vals = sorted(t for _, t, _ in groups[key])
    el = max(e for _, _, e in groups[key])
    print(f'{key[0]:10} {key[1]:2d} {vals[0]:8.4f} {vals[-1]:8.4f} {vals[-1]/vals[0]:8.2f} '
          f'{statistics.median(vals):8.4f} {el/1000:9.1f}')