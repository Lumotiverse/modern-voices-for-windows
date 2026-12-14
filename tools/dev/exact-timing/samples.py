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


def frames(x, sr, ms=5):
    n = sr * ms // 1000; k = len(x) // n; f = x[:k * n].reshape(k, n)
    return np.sqrt((f ** 2).mean(1)), (np.diff(np.sign(f), axis=1) != 0).mean(1), n

def one_go_clean(v, r, sid, speed, comma, extra_ms=40):
    """C: the comma's own sound out. Inside the comma's frames, only voiced sound at the edges is kept
    (the previous word ringing out, the next word starting early; up to 40 ms each); the rest, Aru's hiss or
    burst included, becomes the gap (+ extra_ms, about the voice's own silence that the split way keeps)."""
    text = re.sub(r',(["\'\u201d\u2019]*)\s*$', r'.\1', r['onego'])
    audio, sents = v.generate(text, sid, speed)
    if comma <= 0: return audio
    kinds = list(r['kinds']); regs = regions(sents, None)
    while len(kinds) < len(regs): kinds.append('comma')
    rms, zcr, n = frames(audio, v.sr); loud = rms.max()
    voiced = lambda i: rms[i] > loud / 50 and zcr[i] < 0.15
    edge = v.sr * 40 // 1000 // n
    f_out, f_in = v.sr * 10 // 1000, v.sr * 5 // 1000
    out, at, fade_in = [], 0, False
    for (a, b), kind in zip(regs, kinds):
        fa, fb = a // n, max(a // n, b // n)
        i = fa
        while i < fb and i - fa < edge and voiced(i): i += 1
        # C2: the last part always kept (the next word's start, voiced or not), 40 ms at speed 100%
        keep_end = int(round(v.sr * 0.040 / speed)) // n
        j = max(i, fb - min(keep_end, (fb - fa) // 2))
        cut_from, cut_to = i * n, j * n
        head = audio[at:cut_from].copy()
        if fade_in: head = fade(head, f_in, True)
        head = fade(head, f_out, False)
        out += [head, np.zeros(gap(comma * (3 if kind == 'ellipsis' else 1) + extra_ms, speed, v.sr), np.float32)]
        at, fade_in = cut_to, True
    last = audio[at:].copy()
    out.append(fade(last, f_in, True) if fade_in else last)
    return np.concatenate(out)

import shutil
STATS = {}
def hybrid(v, r, sid, speed, comma):
    """D: one go (B) when every comma has a quiet run of >= 20 ms inside its own frames, else the split way (A)."""
    if comma <= 0 or not r['kinds']: return one_go(v, r, sid, speed, comma)
    text = re.sub(r',(["\'\u201d\u2019]*)\s*$', r'.\1', r['onego'])
    audio, sents = v.generate(text, sid, speed)
    e, n = env(audio, v.sr); loud = e.max()
    clean = all((q := quiet_run(e, a // n, max(a // n + 1, b // n), loud)) and (q[1] - q[0]) * 5 >= 20 for a, b in regions(sents, None))
    STATS.setdefault(v, []).append(clean)
    return one_go(v, r, sid, speed, comma) if clean else split_way(v, r, sid, speed, comma)
OUT = 'Stage 6a samples D'; shutil.rmtree(OUT, ignore_errors=True); os.makedirs(OUT)
if __name__ == '__main__':
  for name, sid, label, sets in (('jenny', 0, 'Jenny', ((1.0, 100), (1.0, 300))), ('alba', 0, 'Alba', ((1.0, 100), (1.0, 300))),
                                 ('aru', 3, 'Aru (speaker 3)', ((1.0, 100), (1.0, 300), (0.6, 100), (2.0, 100))),
                                 ('aru', 0, 'Aru (speaker 0)', ((1.0, 100),))):
    v = Voice(name)
    for speed, comma in sets:
        a = passage(v, sid, speed, comma, split_way); c = passage(v, sid, speed, comma, hybrid)
        g = 0.9 / max(np.abs(a).max(), np.abs(c).max())
        tag = f'{label}, speed {int(speed * 100)}%, comma {comma} ms'
        sf.write(f'{OUT}/{tag} - A now (split).wav', a * g, v.sr)
        sf.write(f'{OUT}/{tag} - D one go where the voice pauses cleanly.wav', c * g, v.sr)
        # hiss next to the gaps: unvoiced, audible 5 ms frames within 30 ms either side of each silence
        def hiss(x):
            rms, zcr, n = frames(x, v.sr); loud = rms.max(); q = rms <= loud / 50
            cnt = 0; k = 0
            while k < len(q):
                if q[k]:
                    e = k
                    while e < len(q) and q[e]: e += 1
                    if (e - k) * 5 >= 60:
                        for t in list(range(max(k - 6, 0), k)) + list(range(e, min(e + 6, len(q)))):
                            cnt += rms[t] > loud / 30 and zcr[t] > 0.35
                    k = e
                else: k += 1
            return cnt
        st = STATS.pop(v, []); print(tag, f'passage: {sum(st)} of {len(st)} sentences with commas said in one go', flush=True)
