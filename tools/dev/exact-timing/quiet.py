import sys, numpy as np
sys.path.insert(0, '.'); from piperpy import *
from regions import env, regions, rows
def quiet_run(e, a, b, loud):
    """longest run of 5 ms frames in [a, b) at or below loud/50; (start, end) frames or None"""
    best, cur = None, None
    for i in range(a, b):
        if e[i] <= loud / 50:
            cur = (cur[0], i + 1) if cur else (i, i + 1)
            if not best or cur[1] - cur[0] > best[1] - best[0]: best = cur
        else: cur = None
    return best
if __name__ == '__main__':
    for name, sid in (('jenny', 0), ('aru', 3), ('aru', 0), ('alba', 0)):
        v = Voice(name)
        for speed in (0.6, 1.0, 2.0):
            none = short = tot = 0
            for r in rows:
                audio, sents = v.generate(r['onego'], sid, speed)
                e, n = env(audio, v.sr); loud = e.max()
                for a, b in regions(sents, None):
                    tot += 1; q = quiet_run(e, a // n, max(a // n + 1, b // n), loud)
                    if not q: none += 1
                    elif (q[1] - q[0]) * 5 < 20: short += 1
            print(f'{name} sid {sid} speed {speed}: {tot} commas, no quiet part {none} ({none/tot*100:.0f}%), quiet part under 20 ms {short} ({short/tot*100:.0f}%)')
