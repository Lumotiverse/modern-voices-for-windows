//! Piper phoneme ids made by the engine itself, exactly as sherpa-onnx 1.13.8 makes them
//! (piper-phonemize's phonemize_eSpeak + sherpa's PiperPhonemesToIdsVits), using the espeak-ng
//! that is inside the static sherpa-onnx libraries.
//!
//! espeak-ng is set up once per process, by whoever comes first. With the exact-timing switch off, sherpa-onnx
//! does it (std::call_once, when the first voice loads, with that voice's data dir), so only call `phonemize`
//! after an OfflineTts exists. (0.23.4, stage 4c) With it on, the engine creates no OfflineTts and `initialize`
//! does it here, as sherpa-onnx would; never both in one process. espeak-ng isn't thread-safe: everything goes
//! through LOCK. sherpa-onnx has its own lock that we can't reach, so don't phonemize while sherpa-onnx is
//! generating on another thread (with the switch on, no sherpa-onnx is generating).
#![allow(dead_code)]
use std::collections::HashMap;
use std::ffi::{c_char, c_int, c_void, CStr, CString};
use std::sync::Mutex;
use unicode_normalization::UnicodeNormalization;

unsafe extern "C" {
    // cdecl on both x64 and x86 (x86 names: _espeak_..., no @n).
    fn espeak_Initialize(output: c_int, buflength: c_int, path: *const c_char, options: c_int) -> c_int;
    fn espeak_SetVoiceByName(name: *const c_char) -> c_int;
    fn espeak_TextToPhonemesWithTerminator(text: *mut *const c_void, textmode: c_int, phonememode: c_int, terminator: *mut c_int) -> *const c_char;
}

static LOCK: Mutex<()> = Mutex::new(());

const CHARS_AUTO: c_int = 0;
const PHONEMES_IPA: c_int = 0x02;
const CLAUSE_TYPE_SENTENCE: c_int = 0x0008_0000;
const CLAUSE_PERIOD: c_int = 40 | 0x0000 | 0x0008_0000;
const CLAUSE_QUESTION: c_int = 40 | 0x2000 | 0x0008_0000;
const CLAUSE_EXCLAMATION: c_int = 45 | 0x3000 | 0x0008_0000;
const CLAUSE_COMMA: c_int = 20 | 0x1000 | 0x0004_0000;
const CLAUSE_COLON: c_int = 30 | 0x0000 | 0x0004_0000;
const CLAUSE_SEMICOLON: c_int = 30 | 0x1000 | 0x0004_0000;

const AUDIO_OUTPUT_SYNCHRONOUS: c_int = 2;

/// (0.23.4) Sets espeak-ng up with `data_dir` (espeak-ng-data), once per process, as sherpa-onnx's InitEspeak does:
/// later calls return the first one's result, whatever folder they name. Ok when espeak-ng answered 22050 (its
/// sample rate), as sherpa-onnx requires; else its answer. Only in a process where sherpa-onnx never loads a voice.
pub fn initialize(data_dir: &str) -> Result<(), i32> {
    static DONE: std::sync::OnceLock<Result<(), i32>> = std::sync::OnceLock::new();
    *DONE.get_or_init(|| {
        let _guard = LOCK.lock().unwrap_or_else(|e| e.into_inner());
        let Ok(path) = CString::new(data_dir) else { return Err(-1) };
        match unsafe { espeak_Initialize(AUDIO_OUTPUT_SYNCHRONOUS, 0, path.as_ptr(), 0) } {
            22050 => Ok(()),
            other => Err(other),
        }
    })
}

/// Text to phonemes, one Vec per sentence as espeak-ng splits it (piper-phonemize's phonemize_eSpeak).
/// `voice` is the model's espeak voice (voice.json "espeak": {"voice": ...}).
pub fn phonemize(text: &str, voice: &str) -> Vec<Vec<char>> {
    let _guard = LOCK.lock().unwrap_or_else(|e| e.into_inner());
    // (0.23.2) With no voice set, espeak-ng crashes (null translator): refuse an empty or unknown voice.
    if voice.is_empty() { return Vec::new(); }
    let (Ok(text), Ok(voice)) = (CString::new(text), CString::new(voice)) else { return Vec::new() };
    let mut sentences: Vec<Vec<char>> = Vec::new();
    let mut open = false;
    unsafe {
        if espeak_SetVoiceByName(voice.as_ptr()) != 0 { return Vec::new(); } // EE_OK is 0
        let mut ptr = text.as_ptr() as *const c_void;
        let mut terminator: c_int = 0;
        while !ptr.is_null() {
            let p = espeak_TextToPhonemesWithTerminator(&mut ptr, CHARS_AUTO, PHONEMES_IPA, &mut terminator);
            let clause = if p.is_null() { String::new() } else { CStr::from_ptr(p).to_string_lossy().nfd().collect() };
            if !open { sentences.push(Vec::new()); open = true; }
            let cur = sentences.last_mut().unwrap();
            let mut in_flag = false; // drop "(en)"-style language switches
            for c in clause.chars() {
                if in_flag { in_flag = c != ')'; } else if c == '(' { in_flag = true; } else { cur.push(c); }
            }
            match terminator & 0x000F_FFFF {
                CLAUSE_PERIOD => cur.push('.'),
                CLAUSE_QUESTION => cur.push('?'),
                CLAUSE_EXCLAMATION => cur.push('!'),
                CLAUSE_COMMA => cur.extend([',', ' ']),
                CLAUSE_COLON => cur.extend([':', ' ']),
                CLAUSE_SEMICOLON => cur.extend([';', ' ']),
                _ => {}
            }
            if terminator & CLAUSE_TYPE_SENTENCE == CLAUSE_TYPE_SENTENCE { open = false; }
        }
    }
    sentences
}

/// tokens.txt read as sherpa-onnx reads it: "<symbol> <id>", or just "<id>" for the space.
pub fn read_tokens(text: &str) -> HashMap<char, i64> {
    let mut map = HashMap::new();
    for line in text.lines() {
        let fields: Vec<&str> = line.split_whitespace().collect();
        let (sym, id) = match fields.as_slice() {
            [id] => (" ", *id),
            [sym, id] => (*sym, *id),
            _ => continue,
        };
        let mut chars = sym.chars();
        if let (Some(c), None, Ok(id)) = (chars.next(), chars.next(), id.parse()) { map.entry(c).or_insert(id); }
    }
    map
}

/// One sentence's ids: ^ _ (phoneme _)* $. Phonemes that aren't in tokens.txt are skipped, as sherpa-onnx does.
/// None if tokens.txt lacks _ ^ or $ (not a Piper voice).
pub fn ids(sentence: &[char], tokens: &HashMap<char, i64>) -> Option<Vec<i64>> {
    let (pad, bos, eos) = (*tokens.get(&'_')?, *tokens.get(&'^')?, *tokens.get(&'$')?);
    let mut v = vec![bos, pad];
    for c in sentence {
        if let Some(&id) = tokens.get(c) { v.push(id); v.push(pad); }
    }
    v.push(eos);
    Some(v)
}

/// The espeak voice in a voice.json: the engine's own (written by the installer's Convert-PiperVoice,
/// `"voice": "en-gb-x-rp"` at the top level, as in the model's metadata) or Piper's (`"espeak": { "voice": ... }`).
pub fn voice_name(info: &str) -> Option<String> {
    let value = |rest: &str| -> Option<String> {
        let rest = rest.trim_start().strip_prefix(':')?.trim_start().strip_prefix('"')?;
        Some(rest[..rest.find('"')?].to_string()).filter(|v| !v.is_empty())
    };
    if let Some(at) = info.find("\"espeak\"") {
        let rest = &info[at..];
        if let Some(v) = rest.find("\"voice\"").and_then(|i| value(&rest[i + 7..])) { return Some(v); }
    }
    value(&info[info.find("\"voice\"")? + 7..])
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn voice_name_and_ids() {
        let info = r#"{ "audio": { "sample_rate": 22050 }, "espeak": { "voice": "en-gb-x-rp" }, "inference": { "noise_scale": 0.667 } }"#;
        assert_eq!(voice_name(info).as_deref(), Some("en-gb-x-rp"));
        assert_eq!(voice_name("{}"), None);
        // The engine's own voice.json (installer's Convert-PiperVoice): top level, and "has_espeak" must not confuse it.
        let own = "{\n  \"name\": \"x\",\n  \"voice\": \"en-gb-x-rp\",\n  \"has_espeak\": 1,\n  \"inference\": {}\n}";
        assert_eq!(voice_name(own).as_deref(), Some("en-gb-x-rp"));
        assert_eq!(voice_name(r#"{ "voice": "" }"#), None);
        assert!(phonemize("Hello.", "").is_empty());
        let tokens = read_tokens("_ 0\n^ 1\n$ 2\n 3\nh 20\n");
        assert_eq!(tokens[&' '], 3);
        // ^ _ h _ (space) _ $, the unknown x skipped.
        assert_eq!(ids(&['h', 'x', ' '], &tokens), Some(vec![1, 0, 20, 0, 3, 0, 2]));
        assert_eq!(ids(&['h'], &read_tokens("h 20\n")), None);
    }
}
