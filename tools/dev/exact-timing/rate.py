import json, sys, re, numpy as np
sys.path.insert(0, '.'); from piperpy import *
from regions import env, regions
from quiet import quiet_run
rows = [json.loads(l) for l in open('sent.jsonl')]; rows = [r for r in rows if r['kinds']]
for name, sid in (('jenny', 0), ('alba', 0), ('aru', 3), ('aru', 0)):
    v = Voice(name)
    for speed in (1.0,):
        ok = 0
        for r in rows:
            audio, sents = v.generate(r['onego'], sid, speed)
            e, n = env(audio, v.sr); loud = e.max()
            ok += all((q := quiet_run(e, a // n, max(a // n + 1, b // n), loud)) and (q[1] - q[0]) * 5 >= 20 for a, b in regions(sents, None))
        print(f'{name} sid {sid} speed {speed}: {ok} of {len(rows)} sentences with commas said in one go ({ok/len(rows)*100:.0f}%)', flush=True)
