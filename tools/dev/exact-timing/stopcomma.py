import json, os, sys, re, shutil, numpy as np, soundfile as sf
sys.path.insert(0, '.'); from piperpy import Voice
rows = [json.loads(l) for l in open('passage.jsonl')]
OUT = '/tmp/Comma as full stop samples'; shutil.rmtree(OUT, ignore_errors=True); os.makedirs(OUT)
gap = lambda ms, pace, sr: int(round(ms / 1000 * sr / pace)) if ms > 0 else 0
def trim(a, head, tail, margin):
    loud = np.abs(a).max()
    if loud <= 0: return a
    idx = np.nonzero(np.abs(a) > loud / 50)[0]
    f, l = (idx[0], idx[-1] + 1) if len(idx) else (0, len(a))
    return a[(max(f - margin, 0) if head else 0):(min(l + margin, len(a)) if tail else len(a))]
def split_way(v, r, sid, comma, end):
    parts, out = r['parts'], []
    m = v.sr * 40 // 1000
    for k, p in enumerate(parts):
        if k: out.append(np.zeros(gap(comma * (3 if r['kinds'][k - 1] == 'ellipsis' else 1), 1.0, v.sr), np.float32))
        mm = re.match(r'^(.*),(["\'”’)\]]*)$', p, re.S)
        if mm and end: p = mm.group(1) + end + mm.group(2)
        a, _ = v.generate(p, sid, 1.0)
        out.append(trim(a, k > 0, k + 1 < len(parts), m))
    return np.concatenate(out)
def passage(v, sid, comma, end):
    pieces = [np.zeros(v.sr // 10, np.float32)]
    for i, r in enumerate(rows):
        if i: pieces.append(np.zeros(gap(500, 1.0, v.sr), np.float32))
        pieces.append(split_way(v, r, sid, comma, end))
    return np.concatenate(pieces + [np.zeros(v.sr * 15 // 100, np.float32)])
for name, sid, label in (('aru', 3, 'Aru (speaker 3)'), ('aru', 0, 'Aru (speaker 0)'), ('jenny', 0, 'Jenny')):
    v = Voice(name)
    for comma in (100, 300):
        outs = {k: passage(v, sid, comma, e) for k, e in (('A comma (as now)', None), ('B full stop', '.'), ('C semicolon', ';'))}
        g = 0.9 / max(np.abs(x).max() for x in outs.values())
        for k, x in outs.items(): sf.write(f'{OUT}/{label}, comma {comma} ms - {k}.wav', x * g, v.sr)
        print(label, comma, {k: round(len(x) / v.sr, 2) for k, x in outs.items()}, flush=True)
