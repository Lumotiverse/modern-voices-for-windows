"""Stage 6c: align.py's word placing as the engine does it (text.rs align_words, place_words): a plain LCS
instead of difflib, and an unplaced word starting where the word before it ends. Run where align.py runs
(sent.jsonl from the helper). 14 Dec 2026: LCS alone 925/949 word starts exact (as difflib); with the
unplaced rule 942/949 (the unplaced were nearly all "a", said alone as the letter)."""
import json, sys, re
sys.path.insert(0, '.'); from piperpy import *
rows = [json.loads(l) for l in open('sent.jsonl')]
v = Voice('jenny')
STRIP = re.compile(r'[ˈˌ\s,;:.?!]')
def core(s): return STRIP.sub('', s)
def lcs_pairs(a, b, prefer):
    n, m = len(a), len(b)
    # dp[i][j] = LCS of a[i:], b[j:]  (suffix table, so we walk forward)
    dp = [[0]*(m+1) for _ in range(n+1)]
    for i in range(n-1, -1, -1):
        for j in range(m-1, -1, -1):
            dp[i][j] = dp[i+1][j+1]+1 if a[i]==b[j] else max(dp[i+1][j], dp[i][j+1])
    i = j = 0; out = {}
    while i < n and j < m:
        if a[i]==b[j] and dp[i][j]==dp[i+1][j+1]+1: out[i]=j; i+=1; j+=1
        elif prefer=='a' and dp[i+1][j] >= dp[i][j+1]: i+=1
        elif prefer=='a': j+=1
        elif dp[i][j+1] >= dp[i+1][j]: j+=1
        else: i+=1
    return out
def starts(text, words, prefer):
    flat = core(''.join(''.join(s) for s in phonemize(text, v.voice)))
    pieces = [core(''.join(''.join(s) for s in phonemize(w, v.voice))) for w in words]
    cat=''.join(pieces); bounds=[]; at=0
    for p in pieces: bounds.append(at); at+=len(p)
    m = lcs_pairs(cat, flat, prefer)
    out=[]
    for i,b in enumerate(bounds):
        end = bounds[i+1] if i+1<len(bounds) else len(cat)
        out.append(next((m[k] for k in range(b,end) if k in m), None))
    return out
def starts2(text, words):
    flat = core(''.join(''.join(s) for s in phonemize(text, v.voice)))
    pieces = [core(''.join(''.join(s) for s in phonemize(w, v.voice))) for w in words]
    cat=''.join(pieces); bounds=[]; at=0
    for p in pieces: bounds.append(at); at+=len(p)
    m = lcs_pairs(cat, flat, 'a'); out=[]
    spans=[]
    for i,b in enumerate(bounds):
        end = bounds[i+1] if i+1<len(bounds) else len(cat)
        hit=[m[k] for k in range(b,end) if k in m]
        spans.append((hit[0],hit[-1]+1) if hit else None)
    # fill
    res=[]
    for i,s in enumerate(spans):
        if s: res.append(s[0]); continue
        prev = next((spans[k][1] for k in range(i-1,-1,-1) if spans[k]), 0)
        prev = max(prev, res[-1] if res else 0)
        res.append(prev)
    return res
right=total=0
for r in rows:
    fs=''.join(''.join(s) for s in phonemize(r['said'], v.voice))
    pw=[w for w in re.split(r'\s+', fs) if re.search(r'\w', w)]
    words=[w for w in re.split(r'\s+', r['said']) if re.search(r'\w', w)]
    st=starts2(r['said'], words)
    if len(pw)==len(words):
        truth=[];at=0
        for w in pw: truth.append(at); at+=len(core(w))
        total+=len(words); right+=sum(a==b for a,b in zip(st,truth))
print(right,total)
