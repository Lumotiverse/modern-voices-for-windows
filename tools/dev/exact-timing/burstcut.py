"""(E: as D, but after a voiced sound its fade-out is kept: cut only where a hiss or a rise starts.)
His comma "t" (Aru: "sirt", "patience't"): samples of his Knox text said in parts, three ways.
A: as now (each part ending in its comma). B: each comma part said ending in a full stop (clean, but falls).
D: the comma version (its intonation) with the burst cut: when the word's last sound is voiced (vowel, r, l, m, n...),
everything after the voicing stops inside the comma's own frames (from the model's times) is faded out and dropped."""
import json, os, sys, re, shutil, numpy as np, soundfile as sf
sys.path.insert(0, '.'); from piperpy import Voice
rows = [json.loads(l) for l in open('knox.jsonl')]
OUT = '/tmp/Comma burst cut samples'; shutil.rmtree(OUT, ignore_errors=True); os.makedirs(OUT)
gap = lambda ms, sr: int(round(ms / 1000 * sr)) if ms > 0 else 0
OBSTRUENT = set('fθsʃhxçvðzʒ')
PLOSIVE = set('ptkbdgʔ')
MARKS = set('ˈˌ ː')
def trim(a, head, tail, margin):
    loud = np.abs(a).max()
    if loud <= 0: return a
    idx = np.nonzero(np.abs(a) > loud / 50)[0]
    f, l = (idx[0], idx[-1] + 1) if len(idx) else (0, len(a))
    return a[(max(f - margin, 0) if head else 0):(min(l + margin, len(a)) if tail else len(a))]
STATS = []
GENTLE = False
def cut_burst(v, a, sents):
    """the comma version with what follows the voicing (inside the comma mark's frames) taken out"""
    s = sents[-1]; ph = s['phonemes']
    k = max((i for i, c in enumerate(ph) if c == ','), default=None)
    if k is None: return a, 'no mark'
    j = k - 1
    while j >= 0 and ph[j] in MARKS: j -= 1
    if j < 0 or ph[j] in PLOSIVE: return a, f'kept (ends in {ph[j] if j >= 0 else "?"})'
    hissing = ph[j] in OBSTRUENT          # s, sh, f, th, z...: its own hiss is kept, up to the first silence
    i = s['idx'].index(k); mark = s['starts'][i]
    n = v.sr * 5 // 1000; loud = np.abs(a).max()
    at = mark
    while at + n <= len(a) and at - mark < v.sr * 150 // 1000:
        f = a[at:at + n]; rms = np.sqrt((f * f).mean()); zcr = (np.abs(np.diff(np.sign(f))) > 0).mean()
        if hissing:
            if rms <= loud / 50: break              # quiet: a closure before a "t", or the end
        elif GENTLE:
            # (E) after a voiced sound: keep its fade-out and the silence; cut where something starts again, an
            # audible hiss or a rise to twice the quietest so far (the "t")
            low = rms if at == mark else min(low, rms)
            if rms > loud / 150 and (zcr > 0.3 or rms > 2 * low): break
        else:
            if rms <= loud / 50: break
            if zcr > 0.3: break                     # after a voiced sound, a hiss is the comma's own
        at += n
    rest = a[at:]
    if hissing and not (np.abs(rest) > loud / 50).any(): return a, 'kept (nothing after its hiss)'

    fade = v.sr * 10 // 1000
    b = a.copy(); s0 = max(at - fade, 0)
    b[s0:at] *= np.linspace(1, 0, at - s0); b[at:] = 0
    return b, f'cut {round((len(a) - at) / v.sr * 1000)} ms after {round((at - mark) / v.sr * 1000)} ms of voicing'
def say(v, r, sid, comma, way):
    parts, out = r['parts'], []
    m = v.sr * 40 // 1000
    for k, p in enumerate(parts):
        if k: out.append(np.zeros(gap(comma, v.sr), np.float32))
        last = k + 1 == len(parts)
        ends_comma = p.endswith(',') and not last
        text = p[:-1] + '.' if (way == 'B' and ends_comma) else p
        a, sents = v.generate(text, sid, 1.0)
        if way in ('D', 'E') and ends_comma:
            global GENTLE
            GENTLE = way == 'E'
            a, note = cut_burst(v, a, sents); STATS.append((way, p.split()[-1], note))
        out.append(trim(a, k > 0, not last, m))
    return np.concatenate(out)
def passage(v, sid, comma, way):
    pieces = [np.zeros(v.sr // 10, np.float32)]
    for i, r in enumerate(rows):
        if i: pieces.append(np.zeros(gap(1200 if r['para'] != rows[i - 1]['para'] else 500, v.sr), np.float32))
        pieces.append(say(v, r, sid, comma, way))
    return np.concatenate(pieces + [np.zeros(v.sr * 15 // 100, np.float32)])
if __name__ == '__main__':
    for name, sid, label in (('aru', 3, 'Aru (speaker 3)'), ('aru', 0, 'Aru (speaker 0)'), ('jenny', 0, 'Jenny')):
        v = Voice(name, noise_scale=0.667 * 0.6)
        for comma in (100, 300):
            np.random.seed(1)
            outs = {}
            for way, tag in (('A', 'A comma (as now)'), ('B', 'B full stop'), ('D', 'D comma, burst cut'), ('E', 'E comma, burst cut, fade-out kept')):
                outs[tag] = passage(v, sid, comma, way)
            g = 0.9 / max(np.abs(x).max() for x in outs.values())
            for tag, x in outs.items(): sf.write(f'{OUT}/{label}, comma {comma} ms - {tag}.wav', x * g, v.sr)
            if comma == 100:
                print(label); [print('   ', *x) for x in STATS if x[1].startswith(('sea', 'sir')) and x[0] == 'E' or x[1].startswith('sea')]
            STATS.clear()
