//! Modern Voices: a Windows speech (SAPI 5) engine that speaks with offline Piper voices,
//! so any program that uses Windows' speech API can use them like any installed voice.
//!
//! Based on the Spoken Players voice engine (https://github.com/f-rolf/spoken-players-voicepack),
//! GPL-3.0-or-later; changed from it by Lumoti, November to December 2026. Changed from it: its own class ID (so the two never share a registration), and
//! the events programs follow speech by: bookmarks, sentence and word boundaries. Speech is made a
//! sentence at a time (sentences split here, so each one's text and audio are known), and each
//! sentence's audio is written word by word, every word's event just before its sound. Piper does not
//! say when each word starts, so that is estimated from the words' lengths across the sentence's
//! voiced audio; close enough for a program to highlight the word being said.
//!
//! Each voice is a SAPI voice token in the registry whose CLSID is this engine's and which names
//! its model folder (`ModelDir`: model.onnx, tokens.txt, voice.json), espeak-ng's data (`DataDir`)
//! and, for a model with several speakers, the speaker (`SpeakerId`). Models are loaded once per
//! process and shared by every utterance that uses them.
//!
//! Model loads and anything that went wrong are always logged. With the log's `verbose` switch on,
//! every call the program makes into the engine is too, with how long it took, on which thread, and
//! from where (the modules on the calling thread's stack, as module+offset).

mod espeak;
mod log;
mod ort;
mod piper;
mod text;

use text::*;

use std::collections::HashMap;
use std::ffi::c_void;
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::atomic::{AtomicU32, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex, OnceLock};
use std::time::{Instant, SystemTime};

use sherpa_onnx::{GenerationConfig, OfflineTts, OfflineTtsConfig, OfflineTtsModelConfig, OfflineTtsVitsModelConfig};
use windows::Win32::Foundation::{CLASS_E_CLASSNOTAVAILABLE, CLASS_E_NOAGGREGATION, E_FAIL, E_POINTER, HMODULE, LPARAM,
    S_FALSE, WPARAM};
use windows::Win32::Media::Audio::{WAVE_FORMAT_PCM, WAVEFORMATEX};
use windows::Win32::Media::Speech::*;
use windows::Win32::System::Com::{CoTaskMemAlloc, CoTaskMemFree, IClassFactory, IClassFactory_Impl};
use windows::Win32::System::Diagnostics::Debug::RtlCaptureStackBackTrace;
use windows::Win32::System::LibraryLoader::{GetModuleFileNameW, GetModuleHandleExW};
use windows::Win32::System::ProcessStatus::{GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS};
use windows::Win32::System::Registry::{HKEY_LOCAL_MACHINE, RRF_RT_REG_DWORD, RegGetValueW};
use windows::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows::Win32::Foundation::{CloseHandle, HANDLE};
use windows::Win32::Security::{GetSidSubAuthority, GetSidSubAuthorityCount, GetTokenInformation, TOKEN_MANDATORY_LABEL,
    TOKEN_QUERY, TokenIntegrityLevel};
use windows::Win32::System::Threading::{GetCurrentProcess, OpenProcessToken};
use windows::core::{BOOL, GUID, HRESULT, IUnknown, Interface, PCWSTR, Ref, Result, implement, w};

/// This DLL, set when it is loaded: its frames are left out of the callers logged.
static MODULE: AtomicUsize = AtomicUsize::new(0);
static FACTORIES: AtomicU32 = AtomicU32::new(0);
static INSTANCES: AtomicU32 = AtomicU32::new(0);
static TOKENS: AtomicU32 = AtomicU32::new(0);

/// Who called: the modules on this thread's stack outside the engine, nearest first, as
/// module+offset (Wow.exe+0x1a2b3c < sapi.dll+0x4d5e). Only addresses, read from the engine's own
/// call; nothing of the program's is changed.
fn caller() -> String {
    let mut frames = [std::ptr::null_mut(); 32];
    let count = unsafe { RtlCaptureStackBackTrace(1, &mut frames, None) } as usize;
    let ours = MODULE.load(Ordering::Relaxed);
    let mut chain: Vec<String> = Vec::new();
    for &address in &frames[..count] {
        let mut module = HMODULE::default();
        // GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT
        if unsafe { GetModuleHandleExW(4 | 2, PCWSTR(address as *const u16), &mut module) }.is_err() {
            chain.push(format!("{address:p}"));
            continue;
        }
        if module.0 as usize == ours {
            continue;
        }
        let mut name = [0u16; 260];
        let length = unsafe { GetModuleFileNameW(Some(module), &mut name) } as usize;
        let path = String::from_utf16_lossy(&name[..length]);
        let file = path.rsplit('\\').next().unwrap_or(&path).to_string();
        chain.push(format!("{file}+{:#x}", address as usize - module.0 as usize));
        if chain.len() >= 10 {
            break;
        }
    }
    chain.join(" < ")
}

/// The program's memory: what it has in RAM and what it has committed, in MB.
fn memory() -> String {
    let mut counters = PROCESS_MEMORY_COUNTERS { cb: size_of::<PROCESS_MEMORY_COUNTERS>() as u32, ..Default::default() };
    match unsafe { GetProcessMemoryInfo(GetCurrentProcess(), &mut counters, counters.cb) } {
        Ok(()) => format!("{} MB in RAM, {} MB committed", counters.WorkingSetSize >> 20, counters.PagefileUsage >> 20),
        Err(_) => "memory unknown".into(),
    }
}

/// The program's integrity level (low means sandboxed: it may write to AppData\LocalLow only).
fn integrity() -> String {
    unsafe {
        let mut token = HANDLE::default();
        if OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token).is_err() {
            return "unknown".into();
        }
        let mut buffer = [0u8; 256];
        let mut length = 0u32;
        let read = GetTokenInformation(token, TokenIntegrityLevel, Some(buffer.as_mut_ptr() as *mut c_void),
            buffer.len() as u32, &mut length);
        let _ = CloseHandle(token);
        if read.is_err() {
            return "unknown".into();
        }
        let label = &*(buffer.as_ptr() as *const TOKEN_MANDATORY_LABEL);
        let count = *GetSidSubAuthorityCount(label.Label.Sid) as u32;
        let level = *GetSidSubAuthority(label.Label.Sid, count.saturating_sub(1));
        let name = match level {
            0..=0x0fff => "untrusted",
            0x1000..=0x1fff => "low",
            0x2000..=0x2fff => "medium",
            0x3000..=0x3fff => "high",
            _ => "system",
        };
        format!("{name} ({level:#x})")
    }
}

/// Logs, once, which program loaded the engine: the first sign it is in use there at all.
fn announce() {
    static DONE: OnceLock<()> = OnceLock::new();
    DONE.get_or_init(|| {
        let exe = std::env::current_exe().map(|p| p.display().to_string()).unwrap_or_default();
        log::write(&format!("engine {} ({}-bit) loaded into {exe} ({:?} before its first use; {}; integrity {}; log in {:?})",
            env!("CARGO_PKG_VERSION"), usize::BITS, log::start().elapsed(), memory(), integrity(), log::folder()));
    });
}

/// This engine's class: the CLSID the voice tokens name. Not the Spoken Players voicepack's
/// ({055BF9E8-68B3-4CB2-8090-50895F4BCC68}): the two can be installed side by side, and installing or
/// removing one never touches the other's registration.
pub const CLSID_MODERN_VOICES: GUID = GUID::from_u128(0xf9857585_ff01_467b_84c0_d6ca4e0572d2);
/// SAPI's format ID for "a WAVEFORMATEX follows" (SPDFID_WaveFormatEx).
const SPDFID_WAVEFORMATEX: GUID = GUID::from_u128(0xc31adbae_527f_4ff5_a230_f62bb61ff70c);
const DEFAULT_RATE: u32 = 22050;

/// A loaded model, shared by every engine instance (every SpVoice) that speaks with it. One
/// sentence at a time per model: each takes a fraction of its length to make, so programs speaking at
/// once only wait a moment for each other. Up to max_models of them stay loaded.
struct Model {
    tts: Voicing,
    sample_rate: u32,
    busy: Mutex<()>,
    /// The model's folder, for its voice.json.
    dir: String,
    /// The voice's settings: when the files they come from were last changed when they were read (its
    /// voice.json, and its own settings file; None before the first reading), their text (the own
    /// file's first), and what it gives each speaker asked for since (see `Settings::of`).
    settings: Mutex<(Option<(Option<SystemTime>, Option<SystemTime>)>, String, HashMap<i32, Settings>)>,
}

/// (0.23.4, stage 4c) What makes a model's speech: sherpa-onnx's OfflineTts, or with the exact-timing switch on,
/// the engine's own run (piper.rs; same audio, plus each phoneme's length). One or the other in a process.
enum Voicing {
    Sherpa(OfflineTts),
    Own(piper::Piper),
}

impl Model {
    /// `text` said with `config`'s speed, speaker and silence scale. None when nothing was made.
    fn generate(&self, text: &str, config: &GenerationConfig) -> Option<Vec<f32>> {
        match &self.tts {
            Voicing::Sherpa(tts) => tts.generate_with_config(text, config, None::<fn(&[f32], f32) -> bool>)
                .map(|made| made.samples().to_vec()),
            Voicing::Own(own) => own.generate(text, config.sid as i64, config.speed, config.silence_scale).map(|made| made.samples),
        }
    }

    /// (0.23.6, stage 6b) With the engine's own run only: `text` said (as `generate`), and for each , ; or : mark
    /// espeak put in it (but the last), where its sound starts and where the next word's starts, in the audio.
    /// (0.23.7: with the `Made`, for the word events.)
    fn one_go(&self, text: &str, config: &GenerationConfig) -> Option<(piper::Made, Vec<(usize, usize, bool)>)> {
        let Voicing::Own(own) = &self.tts else { return None };
        let made = own.generate(text, config.sid as i64, config.speed, config.silence_scale)?;
        let regions = made.sentences.iter().flat_map(|sentence| own.breaks(sentence)).collect();
        Some((made, regions))
    }

    /// (0.23.7, stage 6c) `text` said, as `generate`, with its phonemes and their times when it is the engine's
    /// own run (with sherpa-onnx: the samples only, no sentences).
    fn made(&self, text: &str, config: &GenerationConfig) -> Option<piper::Made> {
        match &self.tts {
            Voicing::Own(own) => own.generate(text, config.sid as i64, config.speed, config.silence_scale),
            Voicing::Sherpa(_) => self.generate(text, config).map(|samples| piper::Made { samples, sentences: Vec::new() }),
        }
    }

    /// (0.23.8) With the engine's own run only: a part said ending in a , ; or : has the voice's "t" or hiss after its
    /// last word cut out (`comma_cut`, from the model's time for the mark), its intonation kept. A note for the log.
    fn cut_comma_burst(&self, made: &mut piper::Made) -> Option<String> {
        let Voicing::Own(own) = &self.tts else { return None };
        let (mark, ending) = own.final_mark(made)?;
        let rate = self.sample_rate;
        let note = match comma_cut(&made.samples, mark, ending, rate) {
            Some(at) => {
                let fade = (rate * COMMA_CUT_FADE_MS / 1000) as usize;
                let dropped = made.samples.len().saturating_sub(at);
                cut_after(&mut made.samples, at, fade);
                format!("comma ending ({ending:?}): {} ms cut, {} ms after the mark kept", dropped as u64 * 1000 / rate as u64,
                    at.saturating_sub(mark) as u64 * 1000 / rate as u64)
            }
            None => format!("comma ending ({ending:?}): nothing cut"),
        };
        Some(note)
    }

    /// (0.23.7, stage 6c) With the engine's own run only: where each of `words` (the words given to the voice for
    /// `made`, in order) is said in `made.samples`, as (start, end), from the model's own times for its phonemes:
    /// each word said on its own by espeak and its phonemes lined up with the text's (`align_words`); one that
    /// can't be lined up goes between its neighbours (`place_words`). And how many were lined up.
    fn word_spans(&self, made: &piper::Made, words: &[String]) -> Option<(Vec<(usize, usize)>, usize)> {
        let Voicing::Own(own) = &self.tts else { return None };
        if made.sentences.is_empty() { return None; }
        let phones = own.phones(made);
        let chars: Vec<char> = phones.iter().map(|p| p.0).collect();
        let alone: Vec<Vec<char>> = words.iter().map(|w| own.phonemize_word(w)).collect();
        let found = align_words(&alone, &chars);
        let placed = found.iter().filter(|f| f.is_some()).count();
        let spans: Vec<Option<(usize, usize)>> = found.iter().map(|f| f.map(|(a, b)| (phones[a].1, phones[b].2))).collect();
        let speech = (phones.first().map_or(0, |p| p.1), phones.last().map_or(made.samples.len(), |p| p.2));
        let weights: Vec<f32> = words.iter().map(|w| weight(&w.encode_utf16().collect::<Vec<u16>>())).collect();
        Some((place_words(&spans, &weights, speech), placed))
    }
}

/// What is set for how a voice sounds, read while speaking (so a change takes effect from the next
/// thing said, in programs that are already using the voice): its loudness (see text::apply_loudness)
/// and its speed (`length_scale`, Piper's: higher is slower). Its voice.json has them as the voice was
/// installed; what people change since is in the voice's own settings file (see `own_file`), read first.
#[derive(Clone, Copy, Debug, PartialEq)]
struct Settings {
    peak: f32,
    boost: f32,
    length_scale: f32,
    /// (0.25.0, his ask) How much higher (or, below 0, lower) the voice is set, in semitones (`pitch_semitones`,
    /// -6 to 6; a speaker's `s_pitch_semitones`), on top of a program's own pitch. Its speed is kept.
    pitch: f32,
    /// The voice's own pause offsets (`"own_pauses": 1` in its settings): + or - ms on the pauses for
    /// every voice (since 0.19.13); None: the pauses for every voice as they are.
    own_pauses: Option<Pauses>,
}

impl Settings {
    /// From voice.json's text; a voice.json without them leaves the voice as Piper made it.
    fn from(info: &str) -> Settings {
        Settings {
            peak: number(info, "peak", 0.0).min(1.0),
            boost: number(info, "boost", 1.0).clamp(1.0, 5.0),
            length_scale: number(info, "length_scale", 1.0).clamp(0.3, 4.0),
            pitch: signed(info, "pitch_semitones", 0.0).clamp(-PITCH_LIMIT, PITCH_LIMIT),
            own_pauses: (number(info, "own_pauses", 0.0) >= 1.0).then(|| Pauses::offsets(info)),
        }
    }

    /// For one speaker of the voice: what its own block in the voice's settings sets
    /// (`text::speaker_block`), and the voice's for whatever it leaves out. A voice of one speaker,
    /// or a speaker nobody has set anything for, has no block: the voice's settings as they are.
    fn of(info: &str, speaker: i32) -> Settings {
        let voice = Settings::from(info);
        let own = speaker_block(info, speaker);
        if own.is_empty() {
            return voice;
        }
        Settings {
            peak: number(own, "s_peak", voice.peak).min(1.0),
            boost: number(own, "s_boost", voice.boost).clamp(1.0, 5.0),
            length_scale: number(own, "s_length_scale", voice.length_scale).clamp(0.3, 4.0),
            pitch: signed(own, "s_pitch_semitones", voice.pitch).clamp(-PITCH_LIMIT, PITCH_LIMIT),
            own_pauses: speaker_pauses(own, Pauses::offsets(info)).unwrap_or(voice.own_pauses),
        }
    }
}

/// (0.25.6, voice tags stage 0) The voice's settings with a voice tag's in place: its speed replaces the
/// Dictation speed (120% is length_scale 1/1.2), its pitch adds to the voice's own; the rest as they are.
fn tagged(settings: Settings, tag: &VoiceTag) -> Settings {
    Settings {
        length_scale: tag.speed.map_or(settings.length_scale, |percent| 100.0 / percent),
        pitch: settings.pitch + tag.pitch.unwrap_or(0.0),
        ..settings
    }
}

/// (0.25.0) The most a voice's own pitch moves it, in semitones, either way.
const PITCH_LIMIT: f32 = 6.0;

/// What the program's settings file sets for every voice: the pauses (for a voice without its own),
/// the speed every voice speaks at before the program's own rate, and how loud everything comes out
/// (the output volume: 1 unless turned down).
#[derive(Clone, Copy, Debug, PartialEq)]
struct Global {
    pauses: Pauses,
    speed: f32,
    output: f32,
}

impl Global {
    fn from(info: &str) -> Global {
        Global { pauses: Pauses::read(info), speed: global_speed(info), output: output_level(info) }
    }
}

/// A voice's own settings file, for the settings file its token names and its model's folder:
/// `voices\<the folder's name>.json` beside the settings file. (The settings people change are kept
/// together there, where changing them needs no administrator; the model's folder is the installer's.)
fn own_file(settings_file: &str, model_dir: &str) -> std::path::PathBuf {
    let name = std::path::Path::new(model_dir).file_name().map(|n| n.to_string_lossy().to_string()).unwrap_or_default();
    std::path::Path::new(settings_file).with_file_name("voices").join(format!("{name}.json"))
}

/// The settings file the voice token names (`SettingsFile`), read again whenever it changes. The
/// defaults without one.
fn global_settings(path: Option<&str>) -> Global {
    let fallback = Global::from("");
    let Some(path) = path else { return fallback };
    static CACHE: OnceLock<Mutex<HashMap<String, (Option<SystemTime>, Global)>>> = OnceLock::new();
    let changed = std::fs::metadata(path).and_then(|m| m.modified()).ok();
    let Ok(mut cache) = CACHE.get_or_init(|| Mutex::new(HashMap::new())).lock() else { return fallback };
    if let Some((when, global)) = cache.get(path) {
        if *when == changed {
            return *global;
        }
    }
    let global = Global::from(&std::fs::read_to_string(path).unwrap_or_default());
    if cache.contains_key(path) || log::enabled() {
        log::write(&format!("settings for every voice: {global:?} ({path})"));
    }
    cache.insert(path.to_string(), (changed, global));
    global
}

/// The pronunciation dictionary for the voices of a language: beside the settings file the voice token
/// names, `dictionary.txt` for English and `dictionary-<language>.txt` for another (`dictionary_file`),
/// read again whenever it changes. Empty without one, or when it is switched off.
fn dictionary(settings_path: Option<&str>, language: &str) -> Arc<Dictionary> {
    static CACHE: OnceLock<Mutex<HashMap<String, (Option<SystemTime>, Arc<Dictionary>)>>> = OnceLock::new();
    let Some(settings_path) = settings_path else { return Arc::new(Dictionary::default()) };
    let path = std::path::Path::new(settings_path).with_file_name(dictionary_file(language));
    let key = path.to_string_lossy().to_string();
    let changed = std::fs::metadata(&path).and_then(|m| m.modified()).ok();
    let Ok(mut cache) = CACHE.get_or_init(|| Mutex::new(HashMap::new())).lock() else { return Arc::new(Dictionary::default()) };
    if let Some((when, found)) = cache.get(&key) {
        if *when == changed {
            return found.clone();
        }
    }
    let read = Arc::new(Dictionary::read(&std::fs::read_to_string(&path).unwrap_or_default()));
    if cache.contains_key(&key) || log::enabled() {
        log::write(&format!("pronunciation dictionary: {} rule(s) ({key})", read.rules.len()));
    }
    cache.insert(key, (changed, read.clone()));
    read
}

impl Model {
    /// A speaker's settings now: the files are read again when the voice's voice.json or its own
    /// settings file (beside the settings file the token names) has changed since last time. What the
    /// own file sets comes first, and in it what it sets for this speaker.
    fn settings(&self, settings_file: Option<&str>, speaker: i32) -> Settings {
        let path = format!("{}\\voice.json", self.dir);
        let own = settings_file.map(|file| own_file(file, &self.dir));
        let when = |path: &std::path::Path| std::fs::metadata(path).and_then(|m| m.modified()).ok();
        let changed = Some((when(std::path::Path::new(&path)), own.as_deref().and_then(when)));
        let Ok(mut cached) = self.settings.lock() else { return Settings::from("") };
        let again = cached.0.is_some();
        if cached.0 != changed {
            let first = own.as_deref().and_then(|own| std::fs::read_to_string(own).ok()).unwrap_or_default();
            *cached = (changed, format!("{first}\n{}", std::fs::read_to_string(&path).unwrap_or_default()), HashMap::new());
        }
        if let Some(settings) = cached.2.get(&speaker) {
            return *settings;
        }
        let settings = Settings::of(&cached.1, speaker);
        if again || log::enabled() {
            log::write(&format!("{} (speaker {speaker}): settings {settings:?}", self.dir));
        }
        cached.2.insert(speaker, settings);
        settings
    }
}

/// One model's place in the cache: the model once loaded (None before, or after it was unloaded to
/// make room), and when it was last asked for. Each model loads under its own lock, so a model being
/// loaded holds up only the lines waiting for that model, never a line of one already loaded.
struct Slot {
    model: Mutex<Option<Arc<Model>>>,
    used: AtomicU64,
}

fn slots() -> &'static Mutex<HashMap<String, Arc<Slot>>> {
    static SLOTS: OnceLock<Mutex<HashMap<String, Arc<Slot>>>> = OnceLock::new();
    SLOTS.get_or_init(|| Mutex::new(HashMap::new()))
}

/// Ticks for "last asked for": a count, not a time.
static CLOCK: AtomicU64 = AtomicU64::new(0);

/// What a loaded model takes in RAM, about: a medium Piper model's 63 MB of weights and onnxruntime's
/// graph and buffers around them.
const MODEL_MB: u64 = 110;

/// How many models stay loaded at once: as many as fit in a tenth of the PC's RAM (8 GB: 7, 16 GB:
/// 14, 32 GB: 29), at least 2, and at most half that in a 32-bit program. Past that, the one asked
/// for longest ago is unloaded. `MaxModels` (DWORD) under HKLM\SOFTWARE\Modern Voices sets
/// it instead, as does the environment variable MODERN_VOICES_MAX_MODELS (for trying it out).
fn max_models() -> usize {
    static MAX: OnceLock<usize> = OnceLock::new();
    *MAX.get_or_init(|| {
        let mut chosen = 0u32;
        let mut size = size_of::<u32>() as u32;
        let set = unsafe {
            RegGetValueW(HKEY_LOCAL_MACHINE, w!("SOFTWARE\\Modern Voices"), w!("MaxModels"), RRF_RT_REG_DWORD,
                None, Some(&mut chosen as *mut u32 as *mut c_void), Some(&mut size))
        };
        let (count, why) = if set.is_ok() && chosen > 0 {
            (chosen as usize, "MaxModels".to_string())
        } else if let Some(count) = std::env::var("MODERN_VOICES_MAX_MODELS").ok().and_then(|v| v.parse::<usize>().ok()) {
            (count.max(1), "MODERN_VOICES_MAX_MODELS".to_string())
        } else {
            let mut status = MEMORYSTATUSEX { dwLength: size_of::<MEMORYSTATUSEX>() as u32, ..Default::default() };
            let total = if unsafe { GlobalMemoryStatusEx(&mut status) }.is_ok() { status.ullTotalPhys } else { 8 << 30 };
            // A 32-bit program has 2 to 4 GB of address space, whatever the PC has.
            let budget = if usize::BITS == 32 { (total >> 20).min(1600) } else { (total >> 20) / 10 };
            ((budget / MODEL_MB).max(2) as usize, format!("{} GB of RAM, {}-bit", (total + (1 << 29)) >> 30, usize::BITS))
        };
        log::write(&format!("keeps up to {count} model(s) loaded ({why}, ~{} MB)", count as u64 * MODEL_MB));
        count
    })
}

/// Over the limit (max_models), the models asked for longest ago are unloaded, but never `keep` (the
/// one just loaded), one being loaded or one speaking. A model an engine instance still holds stays
/// in memory until that instance lets go of it; it is only out of the cache.
fn make_room(keep: &str) {
    let Ok(map) = slots().lock() else { return };
    let loaded = |slot: &Slot| slot.model.try_lock().map(|model| model.is_some()).unwrap_or(true);
    let mut count = map.values().filter(|slot| loaded(slot)).count();
    let limit = max_models();
    while count > limit {
        let oldest = map.iter()
            .filter(|(key, slot)| key.as_str() != keep && slot.model.try_lock().is_ok_and(|model| {
                model.as_ref().is_some_and(|m| m.busy.try_lock().is_ok())
            }))
            .min_by_key(|(_, slot)| slot.used.load(Ordering::Relaxed));
        let Some((key, slot)) = oldest else { break };
        // Taken meanwhile (loading again): left as it is.
        let Ok(mut model) = slot.model.try_lock() else { break };
        *model = None;
        drop(model);
        count -= 1;
        log::write(&format!("unloaded {} to make room ({count} model(s) now, up to {limit}; {})",
            key.split('|').next().unwrap_or(key), memory()));
    }
}

/// Piper's sampling for a model whose voice.json does not set it: the noise of the sound itself
/// (`noise_scale`) and of each sound's length (`noise_w`), below Piper's own 0.667 and 0.8.
const NOISE_SCALE: f32 = 0.6;
const NOISE_W: f32 = 0.65;
/// How much of that variation is used, whatever sets it (a voice.json has its model's own, Piper's 0.667
/// and 0.8 for most), is the settings file's Expression (noise_scale) and Rhythm (noise_w) (`text::variation`;
/// without: Expression 60% (0.667 becomes 0.4), Rhythm 65% (0.24.0)). A model is loaded with it, so a change is heard from the next time a
/// program takes up a voice (a model loaded with another amount is another model here).
fn load_model(model_dir: &str, data_dir: &str, settings_file: Option<&str>, speaker: i32) -> Option<Arc<Model>> {
    // (A voice that overrides the settings for every voice can have its own: its own settings file's; a
    // speaker of a voice of several its own too, since 0.19.15: then a model of the same voice loaded with
    // another amount is another model in memory, ~75 MB, while it is in use.)
    let own = settings_file.and_then(|path| std::fs::read_to_string(own_file(path, model_dir)).ok()).unwrap_or_default();
    // (0.22.0) Expression (noise_scale) and Rhythm (noise_w) apart.
    let all = settings_file.and_then(|path| std::fs::read_to_string(path).ok()).unwrap_or_default();
    let expression = speaker_variation(&own, speaker, Vary::Expression).unwrap_or_else(|| variation(&all, Vary::Expression));
    let rhythm = speaker_variation(&own, speaker, Vary::Rhythm).unwrap_or_else(|| variation(&all, Vary::Rhythm));
    let key = format!("{model_dir}|{data_dir}|{:.0}|{:.0}", expression * 100.0, rhythm * 100.0);
    let slot = slots().lock().ok()?.entry(key.clone())
        .or_insert_with(|| Arc::new(Slot { model: Mutex::new(None), used: AtomicU64::new(0) })).clone();
    slot.used.store(CLOCK.fetch_add(1, Ordering::Relaxed) + 1, Ordering::Relaxed);
    let waited = Instant::now();
    let mut cell = slot.model.lock().ok()?;
    if waited.elapsed().as_millis() >= 10 {
        log::write(&format!("waited {:?} for {model_dir} to finish loading", waited.elapsed()));
    }
    if let Some(model) = cell.as_ref() {
        return Some(model.clone());
    }
    log::write(&format!("loading {model_dir} ..."));
    let started = Instant::now();
    let info = std::fs::read_to_string(format!("{model_dir}\\voice.json")).unwrap_or_default();
    // sherpa-onnx takes 0 as "not set" and uses its own 0.667 and 0.8: 0 here is near enough 0 instead.
    let (noise_scale, noise_w) = ((number(&info, "noise_scale", NOISE_SCALE) * expression).max(0.001), (number(&info, "noise_w", NOISE_W) * rhythm).max(0.001));
    // (0.23.4, stage 4c) With the exact-timing switch on, the engine's own run (piper.rs) and espeak-ng set up here;
    // sherpa-onnx makes nothing in this process.
    let (tts, sample_rate, speakers) = if exact_timing_on() {
        if let Err(code) = espeak::initialize(data_dir) {
            log::write(&format!("could not set up espeak-ng with {data_dir} (it answered {code})"));
            return None;
        }
        match piper::Piper::load(model_dir, noise_scale, noise_w, 2) {
            Ok(own) => {
                let (rate, speakers) = (own.sample_rate, own.speakers() as i32);
                (Voicing::Own(own), rate, speakers)
            }
            Err(e) => {
                log::write(&format!("could not load the model in {model_dir} (own run): {e}"));
                return None;
            }
        }
    } else {
        let config = OfflineTtsConfig {
            model: OfflineTtsModelConfig {
                vits: OfflineTtsVitsModelConfig {
                    model: Some(format!("{model_dir}\\model.onnx")),
                    tokens: Some(format!("{model_dir}\\tokens.txt")),
                    data_dir: Some(data_dir.to_string()),
                    noise_scale,
                    noise_scale_w: noise_w,
                    // Speed is applied per line instead, from the voice's settings as they are then.
                    length_scale: 1.0,
                    ..Default::default()
                },
                num_threads: 2,
                debug: false,
                provider: Some("cpu".into()),
                ..Default::default()
            },
            // The engine splits sentences itself and asks for one at a time.
            max_num_sentences: 1,
            ..Default::default()
        };
        let Some(tts) = OfflineTts::create(&config) else {
            log::write(&format!("could not load the model in {model_dir} (espeak data: {data_dir})"));
            return None;
        };
        let sample_rate = u32::try_from(tts.sample_rate()).unwrap_or(DEFAULT_RATE);
        let speakers = tts.num_speakers().max(1);
        (Voicing::Sherpa(tts), sample_rate, speakers)
    };
    let model = Arc::new(Model { tts, sample_rate, busy: Mutex::new(()), dir: model_dir.to_string(),
        settings: Mutex::new((None, String::new(), HashMap::new())) });
    *cell = Some(model.clone());
    drop(cell);
    log::write(&format!("loaded {model_dir}: {sample_rate} Hz, {speakers} speaker(s), noise {noise_scale}/{noise_w}, {}{:?} ({})",
        if matches!(model.tts, Voicing::Own(_)) { "own run, " } else { "" }, started.elapsed(), memory()));
    static EXACT_TIMING_CHECK: OnceLock<()> = OnceLock::new();
    EXACT_TIMING_CHECK.get_or_init(|| exact_timing_check(&info, model_dir, &model));
    make_room(&key);
    Some(model)
}

/// (0.23.3, exact-timing stage 4b) The switch for the engine's own model run (piper.rs), looked for once per process.
/// (0.23.4, stage 4c) On: every voice in the process is loaded and said with the own run, not sherpa-onnx.
/// (0.24.0, his choice) ON by default; the file `MV-Speech-OFF` beside engine.log (as `verbose` is) turns it off
/// (sherpa-onnx's run, comma parts split as 0.23.1).
/// (0.24.5, his name) The file is `MV-Speech-OFF` (Config's Settings, "Use legacy voice generation").
fn exact_timing_on() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        let off = log::folder().is_some_and(|folder| folder.join("MV-Speech-OFF").exists());
        if off {
            log::write("MV-Speech: switched off (the file MV-Speech-OFF beside this log: Settings, legacy voice generation): voices said by sherpa-onnx");
        }
        !off
    })
}

/// (0.23.2, exact-timing stage 4a) Shows in the log, once per process after the first voice has loaded, that the
/// engine reaches the onnxruntime and espeak-ng inside the static sherpa-onnx libraries. (0.23.4, 4c) With the
/// switch on, that voice (said with the own run) says "Hello, world." too, and the log shows its phoneme frames.
fn exact_timing_check(info: &str, model_dir: &str, model: &Model) {
    log::write("MV-Speech check: onnxruntime ...");
    let ort = match ort::Api::get() { Some(_) => format!("onnxruntime {} (C API ok)", ort::Api::version()), None => "onnxruntime: no C API".into() };
    log::write(&format!("MV-Speech check: {ort}; espeak ..."));
    let voice = espeak::voice_name(info).unwrap_or_default();
    let tokens = espeak::read_tokens(&std::fs::read_to_string(format!("{model_dir}\\tokens.txt")).unwrap_or_default());
    let sentences = espeak::phonemize("Hello, world.", &voice);
    let phonemes: Vec<String> = sentences.iter().map(|s| s.iter().collect()).collect();
    let ids: usize = sentences.iter().filter_map(|s| espeak::ids(s, &tokens)).map(|v| v.len()).sum();
    log::write(&format!("MV-Speech check: {ort}; espeak ({voice}) \"Hello, world.\" -> {phonemes:?}, {ids} ids"));
    let Voicing::Own(own) = &model.tts else { return };
    let said = Instant::now();
    let made = {
        let _turn = model.busy.lock();
        own.generate("Hello, world.", 0, 1.0, piper::SILENCE_SCALE)
    };
    match made {
        Some(made) => {
            let frames: Vec<u32> = made.sentences.iter().map(|s| s.frames.iter().sum()).collect();
            let raw: Vec<usize> = made.sentences.iter().map(|s| s.raw_len).collect();
            log::write(&format!("MV-Speech check: own model run ok ({}-bit): \"Hello, world.\" in {:?}: \
                {} samples at {} Hz, {} sentence(s), frames {frames:?} (x{} = {raw:?} before ScaleSilence)",
                usize::BITS, said.elapsed(), made.samples.len(), own.sample_rate, made.sentences.len(), piper::FRAME));
        }
        None => log::write("MV-Speech check: own model run: nothing made for \"Hello, world.\""),
    }
}

/// The voice a token names: its model and speaker.
#[derive(Clone)]
struct Voice {
    model: Arc<Model>,
    speaker: i32,
    name: String,
    /// The program's settings file (pauses for every voice), from the token's `SettingsFile`.
    settings_file: Option<String>,
    /// The voice's language ("en", "de"), from its model folder's name: which pronunciation rules it uses.
    language: String,
    /// (0.24.8) Its token's own name (`ModernVoices_en_GB-alba-medium`): which rules for chosen voices are its.
    token: String,
}

#[implement(ISpTTSEngine, ISpObjectWithToken)]
struct Engine {
    token: Mutex<Option<ISpObjectToken>>,
    voice: Mutex<Option<Voice>>,
}

fn token_string(token: &ISpObjectToken, name: PCWSTR) -> Option<String> {
    unsafe {
        let value = token.GetStringValue(name).ok()?;
        let text = value.to_string().ok();
        CoTaskMemFree(Some(value.0 as *const c_void));
        text
    }
}

/// The token's id: its registry key's path (`HKEY_LOCAL_MACHINE\...\Tokens\ModernVoices_...`).
fn token_id(token: &ISpObjectToken) -> Option<String> {
    unsafe {
        let value = token.GetId().ok()?;
        let text = value.to_string().ok();
        CoTaskMemFree(Some(value.0 as *const c_void));
        text
    }
}

fn token_dword(token: &ISpObjectToken, name: PCWSTR) -> Option<u32> {
    let mut value = 0u32;
    unsafe { token.GetDWORD(name, &mut value).ok()? };
    Some(value)
}

impl ISpObjectWithToken_Impl for Engine_Impl {
    fn SetObjectToken(&self, ptoken: Ref<ISpObjectToken>) -> Result<()> {
        let token = ptoken.ok()?.clone();
        let started = Instant::now();
        let number = TOKENS.fetch_add(1, Ordering::Relaxed) + 1;
        let result = catch_unwind(AssertUnwindSafe(|| {
            let name = token_string(&token, PCWSTR::null()).unwrap_or_else(|| "Modern voice".into());
            let model_dir = token_string(&token, w!("ModelDir"));
            let data_dir = token_string(&token, w!("DataDir"));
            let (Some(model_dir), Some(data_dir)) = (model_dir, data_dir) else {
                log::write(&format!("{name}: the voice token has no ModelDir or DataDir"));
                return None;
            };
            let speaker = token_dword(&token, w!("SpeakerId")).unwrap_or(0) as i32;
            let settings_file = token_string(&token, w!("SettingsFile"));
            let model = load_model(&model_dir, &data_dir, settings_file.as_deref(), speaker)?;
            if log::enabled() {
                log::write(&format!("voice #{number} {name}: {:?} (from {})", started.elapsed(), caller()));
            }
            let language = language_of(&model.dir);
            let key = token_id(&token).and_then(|id| id.rsplit('\\').next().map(str::to_string)).unwrap_or_default();
            Some(Voice { model, speaker, name, settings_file, language, token: key })
        }));
        match result {
            Ok(Some(voice)) => {
                *self.voice.lock().map_err(|_| E_FAIL)? = Some(voice);
                *self.token.lock().map_err(|_| E_FAIL)? = Some(token);
                Ok(())
            }
            Ok(None) => Err(E_FAIL.into()),
            Err(_) => {
                log::write("panic while loading a voice");
                Err(E_FAIL.into())
            }
        }
    }

    fn GetObjectToken(&self) -> Result<ISpObjectToken> {
        self.token.lock().map_err(|_| E_FAIL)?.clone().ok_or_else(|| E_POINTER.into())
    }
}

// --- What to say: SAPI's text fragments, as runs of text that keep where each character came from ---

/// A stretch of text to say, with SAPI's adjustments as they stood for it. `text` is UTF-16, as the
/// program gave it; `offsets[i]` is where `text[i]` is in the program's own text (what the events
/// report back, so it can find the word being said).
struct Run {
    text: Vec<u16>,
    offsets: Vec<u32>,
    rate: i32,
    pitch: i32,
    volume: u32,
}

enum Part {
    Say(Run),
    Silence(u32),
    /// A bookmark's name, to report when speech reaches it.
    Bookmark(Vec<u16>),
}


/// The text fragments SAPI hands over (it has already parsed any XML tags into their state), joined
/// into runs that share their rate, pitch and volume. Text to spell out becomes its characters with
/// spaces between, each still pointing at its own place in the program's text.
unsafe fn parts(mut fragment: *const SPVTEXTFRAG) -> Vec<Part> {
    let mut parts: Vec<Part> = Vec::new();
    while let Some(frag) = unsafe { fragment.as_ref() } {
        let state = &frag.State;
        let action = state.eAction;
        let units: &[u16] = if frag.pTextStart.is_null() || frag.ulTextLen == 0 {
            &[]
        } else {
            unsafe { std::slice::from_raw_parts(frag.pTextStart.0, frag.ulTextLen as usize) }
        };
        if (action == SPVA_Speak || action == SPVA_SpellOut || action == SPVA_Pronounce) && !units.is_empty() {
            let start = frag.ulTextSrcOffset;
            let (text, offsets): (Vec<u16>, Vec<u32>) = if action == SPVA_SpellOut {
                let mut text = Vec::with_capacity(units.len() * 2);
                let mut offsets = Vec::with_capacity(units.len() * 2);
                for (i, &unit) in units.iter().enumerate() {
                    if i > 0 {
                        text.push(SPACE);
                        offsets.push(start + i as u32);
                    }
                    text.push(unit);
                    offsets.push(start + i as u32);
                }
                (text, offsets)
            } else {
                (units.to_vec(), (0..units.len() as u32).map(|i| start + i).collect())
            };
            let (rate, pitch, volume) = (state.RateAdj, state.PitchAdj.MiddleAdj, state.Volume);
            match parts.last_mut() {
                Some(Part::Say(run)) if run.rate == rate && run.pitch == pitch && run.volume == volume => {
                    run.text.push(SPACE);
                    run.offsets.push(offsets[0]);
                    run.text.extend_from_slice(&text);
                    run.offsets.extend_from_slice(&offsets);
                }
                _ => parts.push(Part::Say(Run { text, offsets, rate, pitch, volume })),
            }
        } else if action == SPVA_Silence {
            parts.push(Part::Silence(state.SilenceMSecs));
        } else if action == SPVA_Bookmark {
            parts.push(Part::Bookmark(units.to_vec()));
        }
        fragment = frag.pNext;
    }
    parts
}

// --- Speaking ---

/// Where speech goes: SAPI's site, how much has been written to it (the events' positions, in bytes
/// of the output format) and which events the program wants.
struct Output<'a> {
    site: &'a ISpTTSEngineSite,
    written: u64,
    interest: u64,
    /// A sentence has ended and nothing since: the next one starts with the pause between them.
    /// (Written then, not after the sentence, so speech never ends on an added pause.)
    after_sentence: bool,
    /// (0.26.2) A voice tag asked for the paragraph pause before the next sentence (with after_sentence).
    paragraph_next: bool,
    /// The settings file the voice's token names: its output volume is looked at as speech goes out.
    settings_file: Option<String>,
    /// The output level the last piece went out at (below 0: nothing has gone out yet).
    level: f32,
}

fn event(id: SPEVENTENUM, kind: SPEVENTLPARAMTYPE, offset: u64, wparam: usize, lparam: isize) -> SPEVENT {
    SPEVENT {
        // eEventId : 16, elParamType : 16
        _bitfield: (id.0 & 0xffff) | (kind.0 << 16),
        ulStreamNum: 0,
        ullAudioStreamOffset: offset,
        wParam: WPARAM(wparam),
        lParam: LPARAM(lparam),
    }
}

impl Output<'_> {
    fn wants(&self, id: SPEVENTENUM) -> bool {
        self.interest & (1u64 << id.0) != 0
    }

    /// Writes 16-bit samples to SAPI. False when SAPI will take no more (the write failed).
    ///
    /// A successful write took all of it, as in Microsoft's sample engine, which never reads the
    /// count written: not every site fills it in (System.Speech's says 0 and has taken the lot),
    /// and treating that 0 as "full" stopped speech after its first piece.
    ///
    /// It goes out in pieces of about 50 ms, each at the output volume as it is set at that moment (the
    /// settings file's `output_percent`): turned down or up while a sentence is being said, it is heard
    /// within what SAPI holds ahead (a moment), in any program.
    fn write(&mut self, samples: &[i16]) -> bool {
        let mut scaled = [0i16; 1024];
        for piece in samples.chunks(scaled.len()) {
            let level = global_settings(self.settings_file.as_deref()).output;
            let from = if self.level < 0.0 { level } else { self.level };
            self.level = level;
            let sent = if from >= 0.9999 && level >= 0.9999 {
                self.send(piece)
            } else {
                scale_into(piece, from, level, &mut scaled);
                self.send(&scaled[..piece.len()])
            };
            if !sent {
                return false;
            }
        }
        true
    }

    fn send(&mut self, samples: &[i16]) -> bool {
        if samples.is_empty() {
            return true;
        }
        let bytes: &[u8] = unsafe { std::slice::from_raw_parts(samples.as_ptr() as *const u8, samples.len() * 2) };
        match unsafe { self.site.Write(bytes.as_ptr() as *const c_void, bytes.len() as u32) } {
            Ok(_) => {
                self.written += bytes.len() as u64;
                true
            }
            Err(e) => {
                log::write(&format!("SAPI refused {} bytes of audio: {e}", bytes.len()));
                false
            }
        }
    }

    /// Silence, written in pieces of about 50 ms so that stopping cuts it short at once. False when
    /// stopped or SAPI took no more.
    fn silence(&mut self, mut count: usize) -> bool {
        let piece = [0i16; 1024];
        while count > 0 {
            if self.aborted() {
                return false;
            }
            let n = count.min(piece.len());
            if !self.write(&piece[..n]) {
                return false;
            }
            count -= n;
        }
        true
    }

    fn aborted(&self) -> bool {
        unsafe { self.site.GetActions() as i32 & SPVES_ABORT.0 != 0 }
    }

    /// A word or sentence boundary here: where it is in the program's text, and how long it is there.
    fn boundary(&self, id: SPEVENTENUM, offsets: &[u32], from: usize, to: usize) {
        if !self.wants(id) || from >= to {
            return;
        }
        let start = offsets[from];
        let length = offsets[to - 1].saturating_sub(start) + 1;
        let e = event(id, SPET_LPARAM_IS_UNDEFINED, self.written, length as usize, start as isize);
        let _ = unsafe { self.site.AddEvents(&e, 1) };
    }

    fn bookmark(&self, name: &[u16]) {
        if !self.wants(SPEI_TTS_BOOKMARK) {
            return;
        }
        // SAPI copies the string while it queues the event.
        let mut text: Vec<u16> = name.to_vec();
        text.push(0);
        let e = event(SPEI_TTS_BOOKMARK, SPET_LPARAM_IS_STRING, self.written, bookmark_number(name) as isize as usize,
            text.as_ptr() as isize);
        let _ = unsafe { self.site.AddEvents(&e, 1) };
    }
}

impl Engine_Impl {
    fn speak(&self, parts: Vec<Part>, out: &mut Output) -> Result<()> {
        let voice = self.voice.lock().map_err(|_| E_FAIL)?.clone().ok_or(E_FAIL)?;
        out.settings_file = voice.settings_file.clone();
        let base_rate = unsafe { out.site.GetRate() }.unwrap_or(0);
        let base_volume = unsafe { out.site.GetVolume() }.unwrap_or(100) as f32 / 100.0;
        // (0.23.5) A short lead-in of silence, so that what an audio device swallows as it starts is silence
        // and not the first word's first sound (see HEAD_MS). Only when there is something to say.
        if parts.iter().any(|part| matches!(part, Part::Say(_)))
            && !out.silence((voice.model.sample_rate as u64 * HEAD_MS as u64 / 1000) as usize) {
            return Ok(());
        }
        // (0.25.6, voice tags stage 0) What the last `mv:` bookmark in this call set; normal at the start of each call.
        let mut tag = VoiceTag::default();
        for part in parts {
            if out.aborted() {
                return Ok(());
            }
            match part {
                Part::Silence(ms) => {
                    // The program's own pause, in place of the one between sentences.
                    out.after_sentence = false;
                    out.paragraph_next = false;
                    let count = (voice.model.sample_rate as u64 * ms as u64 / 1000) as usize;
                    if !out.silence(count) {
                        return Ok(());
                    }
                }
                // (0.25.6) A voice tag is the engine's own: taken, not reported to the program as a bookmark.
                Part::Bookmark(name) => match voice_tag(&name) {
                    Some(set) => {
                        tag = set;
                        // (0.26.2) Its pause comes before the next sentence said, as one between sentences does.
                        if let Some(gap) = set.pause {
                            out.after_sentence = true;
                            out.paragraph_next = gap == Gap::Paragraph;
                        }
                    }
                    None => out.bookmark(&name),
                },
                Part::Say(run) => {
                    if !self.say(&voice, &run, &tag, base_rate, base_volume, out) {
                        return Ok(());
                    }
                }
            }
        }
        // A short tail of silence after the last word, so that what gets swallowed at the end of the
        // stream is silence and not the word's last sound.
        if out.written > 0 && !out.aborted() {
            out.silence((voice.model.sample_rate as u64 * TAIL_MS as u64 / 1000) as usize);
        }
        Ok(())
    }

    /// One run, sentence by sentence, each sentence word by word. Between sentences, the voice's
    /// pause plus the set gap (a paragraph's at a line break); within one, when commas have a gap, the
    /// sentence said a part at a time (split at each , ; : dash and ellipsis) with that gap between (0.23.1). Gaps shrink as speech speeds up: at rate 0 and 100% for
    /// every voice, the full gap. A voice's own Dictation speed (length_scale) does NOT change them (0.19.11,
    /// his choice: he evens out the voices' pace with it, and their gaps should stay alike). False when it
    /// was stopped or SAPI took no more.
    fn say(&self, voice: &Voice, run: &Run, tag: &VoiceTag, base_rate: i32, base_volume: f32, out: &mut Output) -> bool {
        // SAPI's rate is -10 to 10, a third to three times as fast; its pitch is taken as
        // semitones, a few at most, by which the speech is shifted.
        let rate = (base_rate + run.rate).clamp(-10, 10) as f32;
        // (0.25.6) A voice tag's volume scales it down from the voice's master volume, never above it.
        let gain = base_volume * (run.volume.min(100) as f32 / 100.0) * tag.volume.map_or(1.0, |v| v / 100.0);
        let settings = tagged(voice.model.settings(voice.settings_file.as_deref(), voice.speaker), tag);
        // (0.25.0) The voice's own pitch on top of the program's: made slower or faster by as much as the
        // pitch moves, then resampled back to its length (so its speed stays as set). Twelve either way at most.
        let semitones = (run.pitch.clamp(-6, 6) as f32 + settings.pitch).clamp(-12.0, 12.0);
        let shift = 2f32.powf(semitones / 12.0);
        let global = global_settings(voice.settings_file.as_deref());
        let pauses = settings.own_pauses.map_or(global.pauses, |offsets| global.pauses.plus(offsets));
        // (0.24.8) Only the rules for every voice and those for this one.
        let dictionary = dictionary(voice.settings_file.as_deref(), &voice.language).for_voice(&voice.token);
        // The program's rate on top of the speed set for every voice (the window's Speed and pauses
        // tab): 100% unless set; 125% is about as fast as rate +2.
        let speed = (3f32.powf(rate / 10.0).clamp(0.4, 2.5) * global.speed).clamp(0.1, 3.0);
        // (The gaps follow the program's rate and the speed for every voice, not the voice's own speed.)
        let pace = speed;
        let rate_hz = voice.model.sample_rate;
        let config = GenerationConfig { speed: speed / shift / settings.length_scale, sid: voice.speaker, ..Default::default() };

        let found = sentences(&run.text);
        for (i, &(from, to)) in found.iter().enumerate() {
            if out.aborted() {
                return false;
            }
            if out.after_sentence {
                let before = if i > 0 { found[i - 1].1 } else { 0 };
                let paragraph = out.paragraph_next || line_break_between(&run.text, before, from);
                let ms = if paragraph { pauses.paragraph_ms } else { pauses.sentence_ms };
                if !out.silence(gap_samples(ms, pace, rate_hz)) {
                    return false;
                }
                out.after_sentence = false;
                out.paragraph_next = false;
            }
            out.boundary(SPEI_SENTENCE_BOUNDARY, &run.offsets, from, to);
            // (0.23.1) Said a part at a time when commas have a gap (as up to 0.22.2; see say_sentence).
            if !self.say_sentence(voice, run, (from, to), &config, &settings, &dictionary, (shift, gain), (pauses.comma_ms, pace), out) {
                return false;
            }
            out.after_sentence = true;
        }
        true
    }

    /// Makes the sentence text[from..to) of a run and writes it word by word, each word's event just
    /// before it. (0.23.1) When commas have a gap (`comma_ms` above 0), said in parts as up to 0.22.2, with
    /// the gap between them (three times it after an ellipsis, following `pace`), but split where what is
    /// SAID has a , ; : dash or ellipsis: after the pronunciation rules, so one that a rule puts in gets the
    /// gap too. (0.23.0 said the sentence once and looked for the voice's own pause in the audio: Piper
    /// often makes none at a comma, and the silence inside a word, "bo-ks", was taken for it.)
    #[allow(clippy::too_many_arguments)]
    fn say_sentence(&self, voice: &Voice, run: &Run, (from, to): (usize, usize), config: &GenerationConfig,
                    settings: &Settings, dictionary: &Dictionary, (shift, gain): (f32, f32),
                    (comma_ms, pace): (f32, f32), out: &mut Output) -> bool {
        // Said as the pronunciation dictionary has it (the words reported to the program stay the text's
        // own), and sums of money the way they are read aloud ("£150": "150 pounds").
        // (Money the English way for an English voice only: another language's voice reads "150 €" itself.)
        let replaced = dictionary.apply(&String::from_utf16_lossy(&run.text[from..to]));
        let spoken = if voice.language == "en" { money(&replaced) } else { replaced };
        let said: Vec<u16> = spoken.encode_utf16().collect();
        let mut parts = if comma_ms > 0.0 { clauses(&said, 0, said.len()) } else { Vec::new() };
        if parts.is_empty() {
            parts.push((0, said.len()));
        }
        let rate_hz = voice.model.sample_rate;
        // Word events: where the text's own clauses match the parts said, each part's words over its own
        // audio, written as each part is made; else (a rule added or took away a break) the sentence's
        // words over all of it, written once it is all made.
        let spoken_words = words(&run.text, from, to);
        let own = if parts.len() > 1 { clauses(&run.text, from, to) } else { vec![(from, to)] };
        let per_part: Vec<Vec<(usize, usize)>> = own.iter().map(|&(a, b)| words(&run.text, a, b)).collect();
        let matched = own.len() == parts.len() && per_part.iter().map(Vec::len).sum::<usize>() == spoken_words.len();
        // (0.23.7, stage 6c) With the engine's own run (the exact-timing switch), each word's event where the model
        // starts saying it (`Model::word_spans`): the text's own words mapped to the words said clause by clause
        // (`own_word_starts`), written as each part is made when there are as many clauses as parts, else once
        // the sentence is all made. With sherpa-onnx, by the words' weights as before.
        let exact = matches!(voice.model.tts, Voicing::Own(_));
        let own_groups: Vec<Vec<(f32, bool)>> = per_part.iter()
            .map(|ws| ws.iter().map(|&(a, b)| (weight(&run.text[a..b]), says_something(&run.text[a..b]))).collect())
            .collect();
        let own_words: Vec<(usize, usize)> = per_part.concat();
        let streaming = if exact { own.len() == parts.len() } else { matched };
        // (0.23.6, stage 6b) With the engine's own run (the exact-timing switch), a sentence with breaks is said
        // in one go when the voice pauses cleanly at each one (see `say_in_one_go`); else in parts, as below.
        if parts.len() > 1 && exact {
            if let Some(done) = self.say_in_one_go(voice, run, &said, &parts, config, settings, (shift, gain), (comma_ms, pace),
                                                   (&own_groups, &own_words, &spoken_words), out) {
                return done;
            }
        }
        let mut held: Vec<f32> = Vec::new();
        // (0.23.7) Per part, the said words' (start, end) in `held` (exact, not streaming).
        let mut heard_groups: Vec<Vec<(usize, usize)>> = Vec::new();
        let (mut placed_all, mut said_all) = (0, 0);
        for (k, &(a, b)) in parts.iter().enumerate() {
            // (0.22.1, his ask) After an ellipsis, three times the comma pause.
            if k > 0 {
                let ms = if ends_in_ellipsis(&said, parts[k - 1].0, parts[k - 1].1) { comma_ms * 3.0 } else { comma_ms };
                let gap = gap_samples(ms, pace, rate_hz);
                if streaming {
                    if !out.silence(gap) {
                        return false;
                    }
                } else {
                    held.resize(held.len() + gap, 0.0);
                }
            }
            // (0.23.0) A word that espeak leaves unstressed, said on its own (a sentence, or a part of one),
            // respelled so it isn't mumbled. With an end mark where it has none, which the voice needs to
            // finish its last word.
            let piece = String::from_utf16_lossy(&said[a..b]);
            let piece = if voice.language == "en" { lone_word_respelling(&piece).unwrap_or(piece) } else { piece };
            let text = with_end_mark(&piece);
            let started = Instant::now();
            let made = {
                let _turn = voice.model.busy.lock();
                voice.model.made(&text, config)
            };
            let mut heard: Vec<(usize, usize)> = Vec::new();
            let audio = match made {
                Some(mut made) => {
                    let spans = if exact { voice.model.word_spans(&made, &said_words(&text)) } else { None };
                    // (0.23.8) The comma's "t" ("sirt", "patience't") cut out, with the own run.
                    if exact && ends_in_comma(&text) {
                        if let Some(note) = voice.model.cut_comma_burst(&mut made) {
                            if log::enabled() {
                                log::write(&format!("{} (speaker {}): {text:?}: {note}", voice.name, voice.speaker));
                            }
                        }
                    }
                    let raw = &mut made.samples;
                    apply_loudness(raw, settings.peak, settings.boost);
                    // Said in parts: the silence where a part meets the next comes off (the gap replaces it).
                    let margin = (rate_hz as usize) * 40 / 1000;
                    let (from, to) = trim_bounds(raw, k > 0, k + 1 < parts.len(), margin);
                    let piece = resample(&raw[from..to], shift);
                    if let Some((spans, placed)) = spans {
                        // Moved as the audio is: trimmed, resampled, and (held) after what is held already.
                        let base = if streaming { 0 } else { held.len() };
                        let moved = |p: usize| through_pieces(p, &[(from, to)], &[(base, piece.len())]);
                        heard = spans.iter().map(|&(s, e)| (moved(s), moved(e))).collect();
                        placed_all += placed;
                        said_all += spans.len();
                    }
                    piece
                }
                None => {
                    log::write(&format!("{}: nothing made for {text:?}", voice.name));
                    Vec::new()
                }
            };
            if log::enabled() {
                log::write(&format!("{} (speaker {}): {text:?}, {} samples in {:?} (speed {:.2}, shift {shift:.2})",
                    voice.name, voice.speaker, audio.len(), started.elapsed(), config.speed));
            }
            if out.aborted() {
                return false;
            }
            if exact && streaming {
                let starts = own_word_starts(std::slice::from_ref(&own_groups[k]), std::slice::from_ref(&heard));
                let done = match starts {
                    Some(starts) => self.write_at(run, &audio, &per_part[k], &starts, gain, out, Some(rate_hz)),
                    None => self.write_words(run, &audio, &per_part[k], gain, out),
                };
                if !done {
                    return false;
                }
            } else if streaming {
                if !self.write_words(run, &audio, &per_part[k], gain, out) {
                    return false;
                }
            } else {
                held.extend(audio);
                if exact { heard_groups.push(heard); }
            }
        }
        if exact && log::enabled() {
            log::write(&format!("{}: exact word events, said in parts: {placed_all} of {said_all} said words lined up", voice.name));
        }
        if streaming {
            return true;
        }
        match if exact { own_word_starts(&own_groups, &heard_groups) } else { None } {
            Some(starts) => self.write_at(run, &held, &own_words, &starts, gain, out, Some(rate_hz)),
            None => self.write_words(run, &held, &spoken_words, gain, out),
        }
    }

    /// (0.23.6, stage 6b) The sentence `said` (in `parts`, at least two) said in one go, by the engine's own run:
    /// no "t" where a part ends in a comma, no restart of pitch and loudness at each part (his ask since 0.23.0).
    /// Each break's gap goes where the voice paused there, found between the model's own times for the
    /// mark and the next word (`one_go_cuts`): the same silence as said in parts (40 ms of the voice's own
    /// pause each side of the gap). None, with nothing written, when it can't be: the voice's marks don't
    /// match the breaks, or at a break it made a sound and no clean pause (Aru's commas: a hiss or a "t",
    /// cut through in 6a's samples, "wells", "tif"); the caller then says it in parts. Else whether to go on.
    #[allow(clippy::too_many_arguments)]
    fn say_in_one_go(&self, voice: &Voice, run: &Run, said: &[u16], parts: &[(usize, usize)], config: &GenerationConfig,
                     settings: &Settings, (shift, gain): (f32, f32), (comma_ms, pace): (f32, f32),
                     (own_groups, own_words, spoken_words): (&[Vec<(f32, bool)>], &[(usize, usize)], &[(usize, usize)]),
                     out: &mut Output) -> Option<bool> {
        let (texts, breaks) = one_go_pieces(said, parts);
        let text = with_end_mark(&texts.join(" "));
        let rate_hz = voice.model.sample_rate;
        let started = Instant::now();
        let made = {
            let _turn = voice.model.busy.lock();
            voice.model.one_go(&text, config)
        };
        let (mut made, regions) = made?;
        let marked: Vec<Break> = breaks.iter().copied().filter(|b| *b != Break::Silent).collect();
        if regions.len() != marked.len() {
            log::write(&format!("{}: said in parts: {} breaks, the voice marked {}: {text:?}", voice.name, marked.len(), regions.len()));
            return None;
        }
        let cuts = match one_go_cuts(&made.samples, &regions, rate_hz) {
            Ok(cuts) => cuts,
            Err(why) => {
                if log::enabled() {
                    log::write(&format!("{} (speaker {}): said in parts: {why}: {text:?}", voice.name, voice.speaker));
                }
                return None;
            }
        };
        // (0.23.7) Each part's words, as given to the voice, and where each is said.
        let groups: Vec<Vec<String>> = texts.iter().map(|t| said_words(t)).collect();
        let spans = voice.model.word_spans(&made, &groups.concat());
        let audio = &mut made.samples;
        apply_loudness(audio, settings.peak, settings.boost);
        // The pieces between the cuts, each with its gap after it (three times the comma pause after an ellipsis),
        // and (0.23.7) where each was in the model's audio and is in what is put out.
        let mut pieces: Vec<(Vec<f32>, usize)> = Vec::with_capacity(cuts.len() + 1);
        let (mut raw, mut put): (Vec<(usize, usize)>, Vec<(usize, usize)>) = (Vec::new(), Vec::new());
        let mut at = 0;
        let mut length = 0;
        for k in 0..=cuts.len() {
            let (from, to) = cuts.get(k).copied().unwrap_or((audio.len(), audio.len()));
            let ms = if marked.get(k) == Some(&Break::Ellipsis) { comma_ms * 3.0 } else { comma_ms };
            let piece = resample(&audio[at..from], shift);
            let gap = if k < cuts.len() { gap_samples(ms, pace, rate_hz) } else { 0 };
            raw.push((at, from));
            put.push((length, piece.len()));
            length += piece.len() + gap;
            pieces.push((piece, gap));
            at = to;
        }
        if log::enabled() {
            log::write(&format!("{} (speaker {}): {text:?} said in one go, {} breaks, {} samples in {:?} (speed {:.2}, shift {shift:.2})",
                voice.name, voice.speaker, marked.len(), pieces.iter().map(|(p, g)| p.len() + g).sum::<usize>(),
                started.elapsed(), config.speed));
        }
        if out.aborted() {
            return Some(false);
        }
        let mut held = Vec::with_capacity(length);
        for (piece, gap) in pieces {
            held.extend(piece);
            held.resize(held.len() + gap, 0.0);
        }
        // (0.23.7, stage 6c) The words' events where the model starts saying them, moved with the cuts and gaps.
        let starts = spans.and_then(|(spans, placed)| {
            if log::enabled() {
                log::write(&format!("{}: exact word events, said in one go: {placed} of {} said words lined up", voice.name, spans.len()));
            }
            let moved = |p: usize| through_pieces(p, &raw, &put);
            let mut heard: Vec<Vec<(usize, usize)>> = Vec::with_capacity(groups.len());
            let mut next = spans.iter();
            for group in &groups {
                heard.push(next.by_ref().take(group.len()).map(|&(s, e)| (moved(s), moved(e))).collect());
            }
            own_word_starts(own_groups, &heard)
        });
        Some(match starts {
            Some(starts) => self.write_at(run, &held, own_words, &starts, gain, out, Some(rate_hz)),
            None => self.write_words(run, &held, spoken_words, gain, out),
        })
    }

    /// `audio` written word by word, each word's event (of `spoken`, ranges of the run's text) just before
    /// where its sound starts (`word_starts`, by the words' weights).
    fn write_words(&self, run: &Run, audio: &[f32], spoken: &[(usize, usize)], gain: f32, out: &mut Output) -> bool {
        let weights: Vec<f32> = spoken.iter().map(|&(a, b)| weight(&run.text[a..b])).collect();
        let starts = word_starts(audio, &weights);
        self.write_at(run, audio, spoken, &starts, gain, out, None)
    }

    /// `audio` written word by word, each word's event (of `spoken`) at `starts` (samples, one per word; never
    /// before the one before). (0.23.7) With `log_rate` and the verbose log: each event's place in the stream
    /// logged in ms, "word events (ms in the stream): Pulling@112 | in@405 | ..." (Test-Kit checks SAPI's against it).
    #[allow(clippy::too_many_arguments)]
    fn write_at(&self, run: &Run, audio: &[f32], spoken: &[(usize, usize)], starts: &[usize], gain: f32, out: &mut Output,
                log_rate: Option<u32>) -> bool {
        let pcm: Vec<i16> = audio.iter().map(|s| (s * gain * 32767.0).clamp(-32768.0, 32767.0) as i16).collect();
        let log_rate = log_rate.filter(|&r| r > 0 && log::enabled());
        let mut times: Vec<String> = Vec::new();
        let mut at = 0usize;
        for (k, &(a, b)) in spoken.iter().enumerate() {
            let next = starts.get(k).copied().unwrap_or(at).max(at).min(pcm.len());
            if !out.write(&pcm[at..next]) || out.aborted() {
                return false;
            }
            at = next;
            if let Some(rate) = log_rate {
                times.push(format!("{}@{}", String::from_utf16_lossy(&run.text[a..b]), out.written / 2 * 1000 / rate as u64));
            }
            out.boundary(SPEI_WORD_BOUNDARY, &run.offsets, a, b);
        }
        if !times.is_empty() {
            log::write(&format!("word events (ms in the stream): {}", times.join(" | ")));
        }
        out.write(&pcm[at..])
    }

    fn sample_rate(&self) -> u32 {
        self.voice.lock().ok().and_then(|v| v.as_ref().map(|v| v.model.sample_rate)).unwrap_or(DEFAULT_RATE)
    }
}

impl ISpTTSEngine_Impl for Engine_Impl {
    fn Speak(&self, flags: u32, format: *const GUID, wave: *const WAVEFORMATEX, fragments: *const SPVTEXTFRAG,
             site: Ref<ISpTTSEngineSite>) -> Result<()> {
        let rate = unsafe { wave.as_ref() }.map(|w| (w.nSamplesPerSec, w.wBitsPerSample, w.nChannels));
        if log::enabled() {
            log::write(&format!("speak: flags {flags:#x}, format {:?}, wave {rate:?} (from {})", unsafe { format.as_ref() },
                caller()));
        }
        let started = Instant::now();
        let site = site.ok()?.clone();
        if log::enabled() {
            // Each fragment as SAPI hands it over: what the program's text became on the way.
            let mut fragment = fragments;
            while let Some(frag) = unsafe { fragment.as_ref() } {
                let text = if frag.pTextStart.is_null() { String::new() } else {
                    String::from_utf16_lossy(unsafe { std::slice::from_raw_parts(frag.pTextStart.0, frag.ulTextLen as usize) })
                };
                log::write(&format!("  fragment: action {}, offset {}, {text:?}", frag.State.eAction.0, frag.ulTextSrcOffset));
                fragment = frag.pNext;
            }
        }
        let mut interest = 0u64;
        let _ = unsafe { site.GetEventInterest(&mut interest) };
        let result = match catch_unwind(AssertUnwindSafe(|| {
            let parts = unsafe { parts(fragments) };
            let mut out = Output { site: &site, written: 0, interest, after_sentence: false, paragraph_next: false, settings_file: None, level: -1.0 };
            self.speak(parts, &mut out)
        })) {
            Ok(result) => result,
            Err(_) => {
                log::write("panic while speaking");
                Err(E_FAIL.into())
            }
        };
        if log::enabled() {
            log::write(&format!("speak done in {:?} (events wanted {interest:#x})", started.elapsed()));
        }
        result
    }

    fn GetOutputFormat(&self, _target_format: *const GUID, _target_wave: *const WAVEFORMATEX,
                       output_format: *mut GUID, output_wave: *mut *mut WAVEFORMATEX) -> Result<()> {
        if output_format.is_null() || output_wave.is_null() {
            return Err(E_POINTER.into());
        }
        let rate = self.sample_rate();
        if log::enabled() {
            log::write(&format!("output format asked (target {:?}): giving PCM {rate} Hz 16-bit mono",
                unsafe { _target_format.as_ref() }));
        }
        unsafe {
            let wave = CoTaskMemAlloc(size_of::<WAVEFORMATEX>()) as *mut WAVEFORMATEX;
            if wave.is_null() {
                return Err(E_FAIL.into());
            }
            wave.write(WAVEFORMATEX {
                wFormatTag: WAVE_FORMAT_PCM as u16,
                nChannels: 1,
                nSamplesPerSec: rate,
                nAvgBytesPerSec: rate * 2,
                nBlockAlign: 2,
                wBitsPerSample: 16,
                cbSize: 0,
            });
            *output_format = SPDFID_WAVEFORMATEX;
            *output_wave = wave;
        }
        Ok(())
    }
}

#[implement(IClassFactory)]
struct Factory;

impl IClassFactory_Impl for Factory_Impl {
    fn CreateInstance(&self, outer: Ref<IUnknown>, iid: *const GUID, object: *mut *mut c_void) -> Result<()> {
        if object.is_null() {
            return Err(E_POINTER.into());
        }
        unsafe { *object = std::ptr::null_mut() };
        if outer.is_some() {
            return Err(CLASS_E_NOAGGREGATION.into());
        }
        let number = INSTANCES.fetch_add(1, Ordering::Relaxed) + 1;
        if log::enabled() {
            log::write(&format!("engine instance #{number} (from {})", caller()));
        }
        let engine: IUnknown = Engine { token: Mutex::new(None), voice: Mutex::new(None) }.into();
        unsafe { engine.query(iid, object).ok() }
    }

    fn LockServer(&self, _lock: BOOL) -> Result<()> {
        Ok(())
    }
}

/// Notes when and where the engine was loaded, nothing more: the loader lock is held here, so the
/// log line waits for the first call (`announce`).
#[unsafe(no_mangle)]
pub extern "system" fn DllMain(module: *mut c_void, reason: u32, _reserved: *mut c_void) -> BOOL {
    const DLL_PROCESS_ATTACH: u32 = 1;
    if reason == DLL_PROCESS_ATTACH {
        MODULE.store(module as usize, Ordering::Relaxed);
        log::start();
    }
    true.into()
}

/// COM's way in: the class factory for this engine's CLSID.
#[unsafe(no_mangle)]
pub unsafe extern "system" fn DllGetClassObject(clsid: *const GUID, iid: *const GUID, object: *mut *mut c_void) -> HRESULT {
    if clsid.is_null() || iid.is_null() || object.is_null() {
        return E_POINTER;
    }
    announce();
    unsafe {
        *object = std::ptr::null_mut();
        if *clsid != CLSID_MODERN_VOICES {
            log::write(&format!("asked for an unknown class {:?}", *clsid));
            return CLASS_E_CLASSNOTAVAILABLE;
        }
        let factory: IClassFactory = Factory.into();
        let result = factory.query(iid, object);
        let number = FACTORIES.fetch_add(1, Ordering::Relaxed) + 1;
        if log::enabled() {
            log::write(&format!("class factory #{number} requested (interface {:?}): {result:?} (from {})", *iid, caller()));
        }
        result
    }
}

/// Never unloaded once loaded: the models it holds are what makes the next line quick.
#[unsafe(no_mangle)]
pub extern "system" fn DllCanUnloadNow() -> HRESULT {
    S_FALSE
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn voice_tag_settings() {
        let voice = Settings { peak: 0.9, boost: 2.0, length_scale: 1.4, pitch: -2.5, own_pauses: None };
        assert_eq!(tagged(voice, &VoiceTag::default()), voice);
        let set = VoiceTag { speed: Some(125.0), pitch: Some(3.0), volume: Some(50.0), pause: Some(Gap::Paragraph) };
        assert_eq!(tagged(voice, &set), Settings { length_scale: 0.8, pitch: 0.5, ..voice });
        assert_eq!(tagged(voice, &VoiceTag { pitch: Some(-6.0), ..Default::default() }).length_scale, 1.4);
    }

    #[test]
    fn settings_from_voice_json() {
        let set = r#"{ "inference": { "noise_scale": 0.667, "length_scale": 1.2, "noise_w": 0.8 },
            "loudness": { "peak": 0.9, "boost": 2 } }"#;
        assert_eq!(Settings::from(set), Settings { peak: 0.9, boost: 2.0, length_scale: 1.2, pitch: 0.0, own_pauses: None });
        let own = r#"{ "pauses": { "own_pauses": 1, "sentence_add_ms": 300, "comma_add_ms": -20, "paragraph_add_ms": 900 } }"#;
        assert_eq!(Settings::from(own).own_pauses, Some(Pauses { sentence_ms: 300.0, comma_ms: -20.0, paragraph_ms: 900.0 }));
        assert_eq!(Settings::from(""), Settings { peak: 0.0, boost: 1.0, length_scale: 1.0, pitch: 0.0, own_pauses: None });
        assert_eq!(Settings::from(r#"{ "loudness": { "peak": 1.7, "boost": 1 } }"#).peak, 1.0);
        // A speaker's own: what its block sets, the voice's for the rest; a speaker without one, the voice's.
        let several = r#"{ "loudness": { "peak": 0.9, "boost": 2 }, "inference": { "length_scale": 1.2 },
            "pauses": { "own_pauses": 1, "sentence_add_ms": 300, "comma_add_ms": 0, "paragraph_add_ms": -900 }, "pitch": { "pitch_semitones": 1.5 },
            "speaker_4": { "s_peak": 0.5, "s_boost": 1, "s_length_scale": 0.8, "s_pitch_semitones": -2.5, "s_own_pauses": 0, "s_sentence_add_ms": 100 },
            "speaker_5": { "s_boost": 9, "s_own_pauses": 1, "s_comma_add_ms": -40 } }"#;
        let voice = Settings::from(several);
        assert_eq!(Settings::of(several, 0), voice);
        assert_eq!(Settings::of(several, 4), Settings { peak: 0.5, boost: 1.0, length_scale: 0.8, pitch: -2.5, own_pauses: None });
        assert_eq!(Settings::of(several, 5), Settings { peak: 0.9, boost: 5.0, length_scale: 1.2, pitch: 1.5,
            own_pauses: Some(Pauses { sentence_ms: 300.0, comma_ms: -40.0, paragraph_ms: -900.0 }) });
        assert_eq!(Settings::of("", 3), Settings::from(""));
        // (0.25.0) Pitch: up to 6 semitones either way; a speaker's own is not the voice's.
        assert_eq!(Settings::from(r#"{ "pitch": { "pitch_semitones": -9 } }"#).pitch, -6.0);
        assert_eq!(Settings::from(r#"{ "speaker_2": { "s_pitch_semitones": 3 } }"#).pitch, 0.0);
        assert_eq!(own_file(r"C:\ProgramData\Modern Voices\settings.json", r"C:\Program Files\Modern Voices\voices\en_GB-alba-medium"),
            std::path::PathBuf::from(r"C:\ProgramData\Modern Voices\voices\en_GB-alba-medium.json"));
        assert_eq!(Global::from(r#"{ "output_percent": 25 }"#).output, 0.25);
    }

    #[test]
    fn event_bitfield() {
        let e = event(SPEI_WORD_BOUNDARY, SPET_LPARAM_IS_STRING, 10, 3, 5);
        assert_eq!(e._bitfield & 0xffff, 5);
        assert_eq!(e._bitfield >> 16, 4);
    }
}
