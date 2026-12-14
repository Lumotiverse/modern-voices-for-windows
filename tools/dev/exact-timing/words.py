import json, sys, re
sys.path.insert(0, '.'); from piperpy import *
rows = [json.loads(l) for l in open('sent.jsonl')]
v = Voice('jenny')
whole = per_clause_ok = per_clause_tot = 0; bad = []
for r in rows:
    sents = phonemize(r['onego'], v.voice)
    flat = ''.join(''.join(s) for s in sents)
    pw = [w for w in re.split(r'\s+', flat) if re.search(r'\w', w)]
    tw = r['words']
    if len(pw) == len(tw): whole += 1
    else: bad.append((len(tw), len(pw), r['text'], flat))
    # per clause: phoneme clauses split at marks; own clauses from the helper
    pcl = [c for c in re.split(r'[,;:]\s', flat.replace(' / ', ' ')) if re.search(r'\w', c)]
    if len(pcl) == len(r['own_words']):
        for t, p in zip(r['own_words'], pcl):
            per_clause_tot += 1
            per_clause_ok += len(t) == len([w for w in p.split() if re.search(r'\w', w)])
print(f'whole sentence word counts match: {whole} of {len(rows)}; clauses whose counts match: {per_clause_ok} of {per_clause_tot}')
for b in bad[:40]: print(b[0], b[1], b[2], '|', b[3])
