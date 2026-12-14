import json, os, sys, re, numpy as np, soundfile as sf
sys.path.insert(0, '.'); from piperpy import *
from regions import env, regions
from quiet import quiet_run
rows = [json.loads(l) for l in open('passage.jsonl')]
OUT = 'Stage 6a samples'; os.makedirs(OUT, exist_ok=True)
gap = lambda ms, pace, sr: int(round(ms / 1000 * sr / pace)) if ms > 0 else 0

def trim(a, head, tail, margin):
    loud = np.abs(a).max()
    if loud <= 0: return a
    idx = np.nonzero(np.abs(a) > loud / 50)[0]
    f, l = (idx[0], idx[-1] + 1) if len(idx) else (0, len(a))
    return a[(max(f - margin, 0) if head else 0):(min(l + margin, len(a)) if tail else len(a))]

def split_way(v, r, sid, speed, comma):
    parts, out = r['parts'], []
    m = v.sr * 40 // 1000
    for k, p in enumerate(parts):
        if k:
            out.append(np.zeros(gap(comma * (3 if r['kinds'][k - 1] == 'ellipsis' else 1), speed, v.sr), np.float32))
        a, _ = v.generate(p, sid, speed)
        out.append(trim(a, k > 0, k + 1 < len(parts), m))
    return np.concatenate(out)

def fade(x, n, up):
    n = min(n, len(x))
    if n: x[:n] *= np.linspace(0, 1, n) if up else 1; x[len(x) - n:] *= 1 if up else np.linspace(1, 0, n)
    return x

def one_go(v, r, sid, speed, comma):
    text = re.sub(r',(["\'”’]*)\s*$', r'.\1', r['onego'])   # a final comma said as a full stop
    audio, sents = v.generate(text, sid, speed)
    if comma <= 0: return audio
    kinds = list(r['kinds'])
    regs = regions(sents, None)
    # quoted commas the split way never had: the gap they'd get is the plain comma one
    while len(kinds) < len(regs): kinds.append('comma')
    e, n = env(audio, v.sr); loud = e.max(); m = v.sr * 40 // 1000; f5 = v.sr * 5 // 1000
    out, at, fade_in = [], 0, False
    for (a, b), kind in zip(regs, kinds):
        q = quiet_run(e, a // n, max(a // n + 1, b // n), loud)
        if q:   # its quiet part out, keeping 40 ms of it each side, as the split way keeps
            cs, ce = q[0] * n, q[1] * n
            cut_from, cut_to = (cs + m, ce - m) if ce - cs > 2 * m else ((cs + ce) // 2,) * 2
        else:   # no quiet part: at the quietest 5 ms inside the comma's own frames, with 5 ms fades
            seg = e[a // n: max(a // n + 1, b // n)]
            cut_from = cut_to = (a // n + int(np.argmin(seg))) * n + n // 2
        head = audio[at:cut_from].copy()
        if fade_in: head = fade(head, f5, True)
        if not q: head = fade(head, f5, False)
        out += [head, np.zeros(gap(comma * (3 if kind == 'ellipsis' else 1), speed, v.sr), np.float32)]
        at, fade_in = cut_to, not q
    last = audio[at:].copy()
    out.append(fade(last, f5, True) if fade_in else last)
    return np.concatenate(out)

def passage(v, sid, speed, comma, way):
    pieces = []
    for i, r in enumerate(rows):
        if i: pieces.append(np.zeros(gap(500, speed, v.sr), np.float32))
        pieces.append(way(v, r, sid, speed, comma))
    x = np.concatenate([np.zeros(v.sr // 10, np.float32)] + pieces + [np.zeros(v.sr * 15 // 100, np.float32)])
    return x

for name, sid, label in (('jenny', 0, 'Jenny'), ('aru', 3, 'Aru 04'), ('alba', 0, 'Alba')):
    v = Voice(name)
    for speed, comma in ((1.0, 100), (1.0, 300), (0.6, 100), (2.0, 100)):
        a = passage(v, sid, speed, comma, split_way); b = passage(v, sid, speed, comma, one_go)
        g = 0.9 / max(np.abs(a).max(), np.abs(b).max())
        tag = f'{label}, speed {int(speed * 100)}%, comma {comma} ms'
        sf.write(f'{OUT}/{tag} - A now (split).wav', a * g, v.sr)
        sf.write(f'{OUT}/{tag} - B one go.wav', b * g, v.sr)
        print(tag, f'{len(a)/v.sr:.1f}s vs {len(b)/v.sr:.1f}s', flush=True)
