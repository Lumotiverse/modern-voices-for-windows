import json, sys
sys.path.insert(0, '.'); from piperpy import *
v = Voice('jenny')
rows = [json.loads(l) for l in open('sent.jsonl')]
ok = bad = split = 0
for r in rows:
    sents = phonemize(r['onego'], v.voice)
    flat = [c for s in sents for c in s]
    marks = [i for i, c in enumerate(flat) if c in ',;:']
    if marks and marks[-1] >= len(flat) - 2: marks = marks[:-1]   # a final comma ("Yes, sir,")
    n = len(r['kinds'])
    split += len(sents) > 1
    if len(marks) == n: ok += 1
    else:
        bad += 1; print('MISMATCH', n, len(marks), r['onego'], '|', ' / '.join(''.join(s) for s in sents))
    if len(sents) > 1: print('ESPEAK SPLIT', len(sents), r['onego'], '|', ' / '.join(''.join(s) for s in sents))
print(f'{ok} match, {bad} mismatch, {split} split by espeak, of {len(rows)}')
import re
ok2 = 0; left = []
for r in rows:
    sents = phonemize(r['onego'], v.voice); flat = [c for s in sents for c in s]
    marks = [i for i, c in enumerate(flat) if c in ',;:']
    if marks and marks[-1] >= len(flat) - 2: marks = marks[:-1]
    extra = len(re.findall(r'[,;:]["\'”’»)\]]+\s+(?=\S)', r['said']))
    if len(marks) == len(r['kinds']) + extra: ok2 += 1
    else: left.append(r['said'])
print('with quoted commas counted:', ok2, 'of', len(rows), left)
ok3 = 0; left = []
for r in rows:
    sents = phonemize(r['onego'], v.voice); flat = [c for s in sents for c in s]
    marks = [i for i, c in enumerate(flat) if c in ',;:']
    if marks and marks[-1] >= len(flat) - 2: marks = marks[:-1]
    extra = len(re.findall(r'[,;:]["\'”’»)\]]+\s+(?=\S)', r['said']))
    swallowed = len(re.findall(r'\w\.,\s', r['said']))
    if len(marks) == len(r['kinds']) + extra - swallowed: ok3 += 1
    else: left.append(r['said'])
print('abbreviation commas expected silent:', ok3, 'of', len(rows), left)
