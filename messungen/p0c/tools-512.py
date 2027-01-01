import json, glob, re

rows = []
for p in sorted(glob.glob('messungen/p0c/runs/512x512-*.json')):
    if 'diag' in p:
        continue
    j = json.load(open(p, encoding='utf-8'))
    c, w, m = j['config'], j['world'], j['measurement']
    cr = [s['ms_per_tick'] for s in j['systems'] if s['name'] == 'CreatureSystem'][0]
    name = re.sub(r'.*/', '', p).replace('.json', '')
    rows.append((name, c['thread_limit_effective'], w['warmup_ms'], m['elapsed_ms'], m['ms_per_tick'],
                 cr, j['timestamp_utc'][11:19], w['population_end']))

print(f'{"run":22} {"k":>2} {"warm":>7} {"wall":>7} {"tick":>7} {"creat":>7} {"zeit":>8} {"pop":>6}')
for r in rows:
    print(f'{r[0]:22} {r[1]:2d} {r[2]:7.0f} {r[3]:7.1f} {r[4]:7.4f} {r[5]:7.4f} {r[6]:>8} {r[7]:6d}')
