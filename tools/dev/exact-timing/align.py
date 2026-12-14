import json, sys, re, difflib
sys.path.insert(0, '.'); from piperpy import *
rows = [json.loads(l) for l in open('sent.jsonl')]
v = Voice('jenny')
STRIP = re.compile(r'[ˈˌ\s,;:.?!]')
def core(s): return STRIP.sub('', s)
def word_starts(sentence_text, words):
    """index in the flat (stripped) sentence phonemes where each word starts, by aligning each word said alone"""
    flat = core(''.join(''.join(s) for s in phonemize(sentence_text, v.voice)))
    pieces = [core(''.join(''.join(s) for s in phonemize(w, v.voice))) for w in words]
    cat = ''.join(pieces); bounds = []; at = 0
    for p in pieces: bounds.append(at); at += len(p)
    sm = difflib.SequenceMatcher(None, cat, flat, autojunk=False)
    m = {}
    for a, b, n in sm.get_matching_blocks():
        for k in range(n): m[a + k] = b + k
    out = []
    for i, b in enumerate(bounds):
        # first matched char of this word, else carry on from the previous
        end = bounds[i + 1] if i + 1 < len(bounds) else len(cat)
        hit = next((m[k] for k in range(b, end) if k in m), None)
        out.append(hit)
    return flat, out
right = total = 0; nones = 0; mono = 0; checked = 0
for r in rows:
    flat_sents = ''.join(''.join(s) for s in phonemize(r['said'], v.voice))
    pw = [w for w in re.split(r'\s+', flat_sents) if re.search(r'\w', w)]
    words = [w for w in re.split(r'\s+', r['said']) if re.search(r'\w', w)]
    flat, starts = word_starts(r['said'], words)
    checked += 1
    nones += sum(s is None for s in starts)
    got = [s for s in starts if s is not None]
    mono += got == sorted(got)
    if len(pw) == len(words):
        truth, at = [], 0
        for w in pw: truth.append(at); at += len(core(w))
        total += len(words); right += sum(a == b for a, b in zip(starts, truth))
print(f'where counts match: {right} of {total} word starts exactly right; all sentences: {nones} words unplaced, {mono} of {checked} in order')
