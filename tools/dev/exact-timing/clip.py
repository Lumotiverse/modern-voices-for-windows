import json, sys, numpy as np
sys.path.insert(0, '.'); from piperpy import *
from samples import frames
rows = [json.loads(l) for l in open('sent.jsonl')]; rows = [r for r in rows if r['kinds']]
UNVOICED = set('ptkfsθʃh')
SKIP = set(',;: _ˈˌ')
for name, sid in (('jenny', 0), ('alba', 0), ('aru', 3), ('aru', 0)):
    v = Voice(name); tot = unv = risky = 0; worst = []
    for r in rows:
        audio, sents = v.generate(r['onego'], sid, 1.0)
        rms, zcr, n = frames(audio, v.sr); loud = rms.max()
        for s in sents:
            ph, idx, st = s['phonemes'], s['idx'], s['starts']
            for j, i in enumerate(idx):
                if i is None or ph[i] not in ',;:' or (j and idx[j - 1] == i): continue
                k = j + 1
                while k < len(idx) and (idx[k] is None or ph[idx[k]] in SKIP): k += 1
                if k >= len(idx) - 1: continue
                tot += 1; first = ph[idx[k]]
                if first not in UNVOICED: continue
                unv += 1
                b = st[k] // n
                # unvoiced audible frames straight before the word's own start (would be cut)
                c = 0
                while b - c - 1 >= 0 and rms[b - c - 1] > loud / 50 and zcr[b - c - 1] >= 0.15 and c < 12: c += 1
                if c * 5 >= 15: risky += 1; worst.append((c * 5, first, r['onego'][:50]))
    worst.sort(reverse=True)
    print(f'{name} sid {sid}: {tot} commas, {unv} before an unvoiced start, {risky} with >= 15 ms of it inside the comma; worst {worst[:3]}')
