import json, sys, re, numpy as np
sys.path.insert(0, '.'); from piperpy import Voice
rows = [json.loads(l) for l in open('passage.jsonl')] + [json.loads(l) for l in open('/tmp/sent.jsonl')][:80]
def tail_burst(a, sr):
    loud = np.abs(a).max(); idx = np.nonzero(np.abs(a) > loud / 50)[0]
    if not len(idx): return False
    end = idx[-1] + 1; n = sr * 5 // 1000
    seg = a[max(end - sr * 60 // 1000, 0):end]
    for k in range(0, len(seg) - n + 1, n):
        f = seg[k:k + n]; rms = np.sqrt((f * f).mean()); zcr = (np.abs(np.diff(np.sign(f))) > 0).mean()
        if rms > loud / 30 and zcr > 0.35: return True
    return False
for name, sid in (('aru', 3), ('aru', 0), ('jenny', 0)):
    v = Voice(name); res = {}
    for label, end in (('comma', None), ('full stop', '.'), ('semicolon', ';')):
        hits = tot = 0
        for r in rows:
            for p in r['parts'][:-1]:
                mm = re.match(r'^(.*\w),$', p, re.S)
                if not mm: continue
                last = re.findall(r'\w+', mm.group(1))[-1].lower()
                if last[-1] in 'tdkpsxzf' or last.endswith(('ch','sh')): continue  # ends in a burst/hiss anyway
                a, _ = v.generate(mm.group(1) + (end or ','), sid, 1.0)
                tot += 1; hits += tail_burst(a, v.sr)
        res[label] = f'{hits}/{tot}'
    print(name, sid, res, flush=True)
