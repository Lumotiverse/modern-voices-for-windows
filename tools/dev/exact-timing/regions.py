import json, sys, numpy as np
sys.path.insert(0, '.'); from piperpy import *
rows = [json.loads(l) for l in open('sent.jsonl')]
rows = [r for r in rows if r['kinds']]
SKIP = set(',;: _')
def env(x, sr, ms=5):
    n = sr * ms // 1000; k = len(x) // n
    return np.sqrt((x[:k * n].reshape(k, n) ** 2).mean(1)), n

def regions(sents, tokens_inv):
    """(mark id start, next word's first id start, prev phoneme's start) per mark inside a sentence."""
    out = []
    for s in sents:
        ph, ids, idx, st = s['phonemes'], s['ids'], s['idx'], s['starts']
        for j, i in enumerate(idx):
            if i is None or ph[i] not in ',;:' or (j > 0 and idx[j - 1] == i): continue
            k = j + 1
            while k < len(ids) and (idx[k] is None or ph[idx[k]] in SKIP): k += 1
            if k >= len(ids) - 1: continue  # final mark
            out.append((st[j], st[k]))
    return out

if __name__ == "__main__":
    for name, sid in (('jenny', 0), ('aru', 3), ('alba', 0)):
      v = Voice(name)
      for speed in (0.6, 1.0, 2.0):
          own, tail, early, silent_mid = [], [], [], []
          for r in rows:
              audio, sents = v.generate(r['onego'], sid, speed)
              e, n = env(audio, v.sr)
              loud = e.max(); q = loud / 50
              for a, b in regions(sents, None):
                  own.append((b - a) / v.sr * 1000)
                  ea, eb = a // n, b // n
                  seg = e[ea:eb]
                  # tail: from the mark's start, how long until it is first quiet
                  t = next((i for i, x in enumerate(seg) if x <= q), len(seg))
                  tail.append(t * 5)
                  # early onset: before the next word's start, how long it is already above quiet
                  o = next((i for i, x in enumerate(seg[::-1]) if x <= q), len(seg))
                  early.append(o * 5)
                  silent_mid.append(t < len(seg) - o)
          own, tail, early = map(np.array, (own, tail, early))
          pc = lambda x: '/'.join(f'{np.percentile(x, p):.0f}' for p in (10, 50, 90, 99))
          print(f'{name:5} speed {speed}: n={len(own)} own pause ms p10/50/90/99 {pc(own)} | tail into it {pc(tail)} | next word early {pc(early)} | has a quiet middle {np.mean(silent_mid)*100:.0f}%')
