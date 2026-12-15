import json, sys, numpy as np
sys.path.insert(0, '.'); from piperpy import Voice
rows = [json.loads(l) for l in open('knox.jsonl')] + [json.loads(l) for l in open('/tmp/sent.jsonl')][:120]
HISS = set('fθsʃhxçvðzʒ')
def fr(x, n):
    return [(np.sqrt((x[k:k+n]**2).mean()), (np.abs(np.diff(np.sign(x[k:k+n]))) > 0).mean()) for k in range(0, len(x)-n+1, n)]
for name, sid in (('jenny',0), ('aru',3), ('aru',0)):
    v = Voice(name, noise_scale=0.667*0.6); n = v.sr*5//1000
    went = fell = 0
    for r in rows:
        if len(r['parts']) < 2: continue
        a, sents = v.generate(r['onego'], sid, 1.0); allf = fr(a, n); loud = max(x for x,_ in allf)
        clean = True; burst = False
        for s in sents:
            ph = s['phonemes']
            for k, c in enumerate(ph[:-1]):
                if c not in ',;:' or k not in s['idx']: continue
                q = next((j for j in range(k+1, len(ph)) if ph[j] not in ',;: ' and j in s['idx']), None)
                if q is None: continue
                ra, rb = s['starts'][s['idx'].index(k)], s['starts'][s['idx'].index(q)]
                f = fr(a[ra:rb], n); m = [x <= loud/50 for x,_ in f]
                best=(0,0); st=None
                for i,b in enumerate(m+[False]):
                    if b and st is None: st=i
                    if not b and st is not None:
                        if i-st > best[1]-best[0]: best=(st,i)
                        st=None
                if (best[1]-best[0])*5 < 20: clean = False; continue
                if ph[q] in HISS: continue
                if any(rms > loud/30 and z > 0.35 for rms, z in f[best[1]:max(best[1], len(f)-3)]): burst = True
        if clean: went += 1; fell += burst
    print(name, sid, f'one go before: {went}; would now go in parts (a burst after the gap): {fell}')
