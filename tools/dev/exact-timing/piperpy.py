"""The engine's own run (espeak.rs + piper.rs) in Python, for stage 6a research."""
import ctypes, json, os, unicodedata
import numpy as np, onnx, onnxruntime as ort
import espeakng_loader

import sherpa_onnx, glob
LIB = ctypes.CDLL(glob.glob(os.path.dirname(sherpa_onnx.__file__) + '/lib/_sherpa_onnx*.so')[0])
LIB.espeak_TextToPhonemesWithTerminator.restype = ctypes.c_char_p
LIB.espeak_TextToPhonemesWithTerminator.argtypes = [ctypes.POINTER(ctypes.c_void_p), ctypes.c_int, ctypes.c_int, ctypes.POINTER(ctypes.c_int)]
_inited = False
CL = {40 | 0x80000: '.', 40 | 0x2000 | 0x80000: '?', 45 | 0x3000 | 0x80000: '!',
      20 | 0x1000 | 0x40000: ', ', 30 | 0x40000: ': ', 30 | 0x1000 | 0x40000: '; '}
FRAME = 256
VOICES = '/home/claude/voices'


def init(data_dir):
    global _inited
    if not _inited and not os.environ.get('SHERPA_INITS'):
        r = LIB.espeak_Initialize(2, 0, data_dir.encode(), 0)
        assert r == 22050, r
        _inited = True


def phonemize(text, voice):
    assert LIB.espeak_SetVoiceByName(voice.encode()) == 0
    buf = ctypes.create_string_buffer(text.encode('utf-8'))
    ptr = ctypes.c_void_p(ctypes.addressof(buf))
    term = ctypes.c_int(0)
    sentences, open_ = [], False
    while ptr.value:
        p = LIB.espeak_TextToPhonemesWithTerminator(ctypes.byref(ptr), 0, 2, ctypes.byref(term))
        clause = unicodedata.normalize('NFD', p.decode('utf-8')) if p else ''
        if not open_:
            sentences.append([]); open_ = True
        cur, in_flag = sentences[-1], False
        for c in clause:
            if in_flag: in_flag = c != ')'
            elif c == '(': in_flag = True
            else: cur.append(c)
        cur.extend(CL.get(term.value & 0xFFFFF, ''))
        if term.value & 0x80000: open_ = False
    return sentences


def scale_silence(x, sr, scale=0.2):
    thr = int(sr * 0.2); n = len(x); iv = []; last = -1
    quiet = np.abs(x) <= 0.01
    for i in range(n):
        if quiet[i]:
            if last == -1: last = i
            continue
        if last != -1 and i - last < thr: last = -1; continue
        if last != -1: iv.append((last, i)); last = -1
    if last != -1 and n - last > thr: iv.append((last, n))
    out, cuts, i = [], [], 0
    for s, e in iv:
        out.append(x[i:s]); i = e; ln = e - s; keep = int(ln * scale)
        out.append(x[s:s + keep]); cuts.append((s, ln, keep))
    out.append(x[i:])
    return np.concatenate(out) if out else x, cuts


def position(raw, start, raw_len, cuts):
    removed = 0
    for s, ln, kept in cuts:
        if raw < s + kept: break
        if raw < s + ln: return start + s + kept - removed
        removed += ln - kept
    return start + min(raw, raw_len) - removed


class Voice:
    def __init__(self, name, noise_scale=0.667 * 0.6, noise_w_scale=1.0):
        d = next(os.path.join(VOICES, x) for x in os.listdir(VOICES) if name in x)
        onnx_file = next(f for f in os.listdir(d) if f.endswith('.onnx'))
        info = json.load(open(os.path.join(d, onnx_file + '.json')))
        init(os.path.join(d, 'espeak-ng-data'))
        self.voice = info['espeak']['voice']; self.sr = info['audio']['sample_rate']
        self.speakers = info.get('num_speakers', 1)
        self.tokens = {}
        for line in open(os.path.join(d, 'tokens.txt'), encoding='utf-8'):
            f = line.rstrip('\n').split(' ')
            sym, i = (' ', f[-1]) if len(f) == 3 or line.startswith(' ') else (f[0], f[1])
            if len(sym) == 1: self.tokens.setdefault(sym, int(i))
        m = onnx.load(os.path.join(d, onnx_file))
        m.graph.output.append(onnx.helper.make_tensor_value_info('/Ceil_output_0', onnx.TensorProto.FLOAT, None))
        so = ort.SessionOptions(); so.intra_op_num_threads = 1
        self.sess = ort.InferenceSession(m.SerializeToString(), so)
        self.has_sid = len(self.sess.get_inputs()) > 3
        self.ns, self.nw = noise_scale, info['inference']['noise_w'] * noise_w_scale

    def ids(self, ph):
        pad, bos, eos = self.tokens['_'], self.tokens['^'], self.tokens['$']
        v, keep = [bos, pad], [None, None]
        for k, c in enumerate(ph):
            if c in self.tokens: v += [self.tokens[c], pad]; keep += [k, k]
        return v + [eos], keep + [None]

    def generate(self, text, sid=0, speed=1.0):
        """Made: samples + sentences (phonemes, ids, phoneme index per id, id_starts in samples)."""
        ls = np.float32(1.0 / speed) if speed != 1.0 else np.float32(1.0)
        samples, sents = [], []
        total = 0
        for ph in phonemize(text, self.voice):
            ids, idx = self.ids(ph)
            feed = {'input': np.array([ids], np.int64), 'input_lengths': np.array([len(ids)], np.int64),
                    'scales': np.array([self.ns, ls, self.nw], np.float32)}
            if self.has_sid: feed['sid'] = np.array([sid], np.int64)
            audio, ceil = self.sess.run(['output', '/Ceil_output_0'], feed)
            audio = audio.reshape(-1).astype(np.float32); frames = np.maximum(ceil.reshape(-1), 0).astype(int)
            out, cuts = scale_silence(audio, self.sr)
            at, starts = 0, [position(0, total, len(audio), cuts)]
            for f in frames:
                at += f * FRAME; starts.append(position(at, total, len(audio), cuts))
            sents.append(dict(phonemes=ph, ids=ids, idx=idx, frames=frames, starts=starts, start=total))
            samples.append(out); total += len(out)
        return np.concatenate(samples) if samples else np.zeros(0, np.float32), sents
