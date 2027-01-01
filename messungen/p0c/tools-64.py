import json, glob, os

for pat in ('64x64-k1', '128x128-k1', '192x128-k1'):
    print(f'--- {pat}')
    for p in sorted(glob.glob(f'messungen/p0c/runs/{pat}-r*.json')):
        j = json.load(open(p, encoding='utf-8'))
        name = os.path.basename(p)[:-5]
        print(f'{name:20} tick={j["measurement"]["ms_per_tick"]:8.4f} warm={j["world"]["warmup_ms"]:7.0f} '
              f'zeit={j["timestamp_utc"][11:19]}')
