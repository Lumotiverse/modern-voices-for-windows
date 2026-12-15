"""0.23.8 follow-up: where can Aru's comma "t" survive? (1) one go: a burst between the quiet run (where the gap goes)
and the next word; (2) in parts: hiss already audible before the comma mark (the cut starts at the mark)."""
import json, sys, numpy as np
sys.path.insert(0, '.'); from piperpy import Voice
rows = [json.loads(l) for l in open('knox.jsonl')]
def frames(x, n):
    out = []
    for k in range(0, len(x) - n + 1, n):
        f = x[k:k+n]; out.append((np.sqrt((f*f).mean()), (np.abs(np.diff(np.sign(f))) > 0).mean()))
    return out
for sid in (3, 0):
    v = Voice('aru', noise_scale=0.667*0.6); n = v.sr*5//1000
    onego = onego_left = 0; parts_before = parts = 0; examples = []
    for take in range(3):
        for r in rows:
            if len(r['parts']) < 2: continue
            text = r['onego']
            a, sents = v.generate(text, sid, 1.0); loud_f = max(x for x,_ in frames(a, n))
            clean = True; left = []
            for s in sents:
                ph = s['phonemes']
                for k, c in enumerate(ph[:-1]):
                    if c not in ',;:': continue
                    q = next((j for j in range(k+1, len(ph)) if ph[j] not in ',;: ' and j in s['idx']), None)
                    if q is None or k not in s['idx']: continue
                    ra, rb = s['starts'][s['idx'].index(k)], s['starts'][s['idx'].index(q)]
                    fr = frames(a[ra:rb], n); qmask = [x <= loud_f/50 for x,_ in fr]
                    # longest quiet run
                    best=(0,0); st=None
                    for i,m in enumerate(qmask+[False]):
                        if m and st is None: st=i
                        if not m and st is not None:
                            if i-st > best[1]-best[0]: best=(st,i)
                            st=None
                    if (best[1]-best[0])*5 < 20: clean = False; continue
                    after = fr[best[1]:]
                    burst = [i for i,(rms,z) in enumerate(after) if rms > loud_f/30 and z > 0.35]
                    # only before the next word's own sound starts: the last 15 ms are the word's onset
                    burst = [i for i in burst if i < len(after) - 3]
                    left.append((ph[max(0,k-6):k], bool(burst)))
            if clean:
                onego += len(left); onego_left += sum(b for _,b in left)
                examples += [''.join(w) for w,b in left if b]
        # (2) parts: hiss audible in the 20 ms before the mark after a voiced ending
        for r in rows:
            for p in r['parts'][:-1]:
                if not p.endswith(','): continue
                a, sents = v.generate(p, sid, 1.0); s = sents[-1]; ph = s['phonemes']
                k = max(i for i,c in enumerate(ph) if c == ',')
                j = k-1
                while ph[j] in 'ˈˌ ː': j -= 1
                if ph[j] in 'ptkbdgfθsʃhxçvðzʒ': continue
                mark = s['starts'][s['idx'].index(k)]; loud = np.abs(a).max()
                fr = frames(a[mark - 4*n:mark], n)
                parts += 1; parts_before += any(rms*1 > loud/150 and z > 0.3 for rms, z in fr)
    print(f'Aru {sid}: one go: {onego_left} of {onego} commas keep a burst after the gap {sorted(set(examples))[:6]}; '
          f'in parts: {parts_before} of {parts} voiced endings already hiss in the 20 ms before the mark')
