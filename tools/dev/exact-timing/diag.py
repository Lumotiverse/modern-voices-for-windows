import sys, numpy as np
sys.path.insert(0, '.'); from piperpy import *
from regions import regions
from quiet import quiet_run
v = Voice('aru')
def show(text, sid=3):
    audio, sents = v.generate(text, sid, 1.0)
    s = sents[0]; ph, idx, st = s['phonemes'], s['idx'], s['starts']
    n = v.sr // 200; loud = np.abs(audio).max()
    for a, b in regions(sents, None):
        # show from 2 ids before the mark to 2 after the next word's start
        j = st.index(a) if a in st else 0
        print(f'--- {text!r}: comma region {(b-a)/v.sr*1000:.0f} ms')
        lo, hi = max(a - 8 * n, 0), min(b + 8 * n, len(audio))
        for t in range(lo, hi, n):
            seg = audio[t:t + n]; rms = np.sqrt((seg ** 2).mean()) / loud
            zcr = (np.diff(np.sign(seg)) != 0).mean()
            k = max(i for i in range(len(st) - 1) if st[i] <= t)
            p = ph[idx[k]] if idx[k] is not None else '·'
            mark = '<' if a <= t < b else ' '
            print(f'{(t-a)/v.sr*1000:6.0f}ms {mark} {p!r:5} rms {rms:.3f} zcr {zcr:.2f} ' + '#' * int(rms * 120))
show('Well, I suppose we could try again tomorrow, if the weather holds.')
