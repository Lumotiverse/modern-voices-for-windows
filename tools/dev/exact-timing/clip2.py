import json, sys, numpy as np
sys.path.insert(0, '.'); from piperpy import *
from samples import frames
rows = [json.loads(l) for l in open('sent.jsonl')]; rows = [r for r in rows if r['kinds']]
UNVOICED = set('ptkfsθʃh'); SKIP = set(',;: _ˈˌ')
for name, sid in (('jenny', 0), ('alba', 0), ('aru', 3), ('aru', 0)):
    v = Voice(name); unv = clipped = noise_left = 0; ex = []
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
                fa, fb = st[j] // n, st[k] // n; keep = min(8, (fb - fa) // 2); cut_end = fb - keep
                if ph[idx[k]] in UNVOICED:
                    unv += 1; c = 0
                    while fb - c - 1 >= 0 and rms[fb - c - 1] > loud / 50 and zcr[fb - c - 1] >= 0.15 and c < 12: c += 1
                    if c > keep: clipped += 1; ex.append(((c - keep) * 5, r['onego'][:40]))
                else:
                    # comma hiss left in the kept part: unvoiced audible frames there, before a voiced start
                    noise_left += any(rms[t] > loud / 15 and zcr[t] > 0.35 for t in range(cut_end, fb))
    ex.sort(reverse=True)
    print(f'{name} sid {sid}: unvoiced starts {unv}, of them clipped {clipped} {ex[:3]}; loud hiss left before a voiced start: {noise_left}')
