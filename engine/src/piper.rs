//! (0.23.3, exact-timing stage 4b) The engine's own run of a Piper model: what sherpa-onnx 1.13.8's
//! OfflineTts::generate_with_config does for a Piper voice (max_num_sentences 1, length_scale 1), done here
//! with the onnxruntime (ort.rs) and espeak-ng (espeak.rs) inside the static sherpa-onnx libraries, so the
//! engine also gets each phoneme's length (`/Ceil_output_0`, frames of 256 samples) for exact timings.
//!
//! Step for step as sherpa-onnx (offline-tts-vits-impl.h, offline-tts-vits-model.cc, offline-tts.cc):
//! text -> espeak's sentences -> ids `^ _ (phoneme _)* $` per sentence; one model run per sentence with
//! scales [noise_scale, length_scale, noise_w], length_scale = 1/speed (1 at speed 1), the speaker only
//! when the model has a `sid` input (a speaker out of range is 0); each sentence's audio through
//! ScaleSilence(silence_scale) on its own, then joined with nothing between.
//!
//! (0.23.4, stage 4c) With the switch on (0.24.0: on unless the file `MV-Speech-OFF` (0.24.5; was `exact-timing-off`) is beside engine.log), every voice is loaded and
//! said with this instead of sherpa-onnx (lib.rs: `Model`, `Voicing::Own`), and the engine sets espeak-ng up
//! itself (espeak::initialize). With it off, sherpa-onnx as before and nothing here is used.
#![allow(dead_code)]
use std::collections::HashMap;

use crate::{espeak, ort};

/// sherpa-onnx's own default (GenerationConfig, and the C API's 0 -> 0.2): long pauses cut to 20%.
pub const SILENCE_SCALE: f32 = 0.2;
/// Samples per /Ceil frame (Piper's hop length).
pub const FRAME: usize = 256;

pub struct Piper {
    session: ort::Session<'static>,
    tokens: HashMap<char, i64>,
    /// The espeak voice (voice.json's "voice", or Piper's "espeak": {"voice"}).
    voice: String,
    pub sample_rate: u32,
    /// The model's speakers (voice.json "n_speakers"; 0 or 1 for a voice of one).
    speakers: i64,
    /// Whether the model takes a speaker (`sid`, its 4th input), as sherpa-onnx checks.
    has_sid: bool,
    noise_scale: f32,
    noise_w: f32,
    /// (0.23.10) The model's Ceil output (`ort::ceil_output_name`): "/Ceil_output_0", or "w_ceil" in older exports.
    ceil: std::ffi::CString,
}

/// A stretch of silence that ScaleSilence shortened: where it started and how long it was in the model's
/// audio for the sentence, and how much of it was kept (its start; the rest was cut).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Cut {
    pub start: usize,
    pub len: usize,
    pub kept: usize,
}

/// One espeak sentence as said.
#[derive(Clone, Debug, PartialEq)]
pub struct Sentence {
    /// The phonemes (espeak's IPA, NFD, with the punctuation marks Piper adds).
    pub phonemes: Vec<char>,
    pub ids: Vec<i64>,
    /// Frames (of FRAME samples) per id, in the model's audio before ScaleSilence.
    pub frames: Vec<u32>,
    /// Where this sentence's audio starts in `Made::samples`.
    pub start: usize,
    /// Its length in the model's audio (frames x FRAME) and after ScaleSilence.
    pub raw_len: usize,
    pub len: usize,
    pub cuts: Vec<Cut>,
}

impl Sentence {
    /// A position in the model's audio for this sentence (such as where an id starts, frames x FRAME)
    /// as a position in `Made::samples`: a position inside a cut part goes to where the cut was.
    pub fn position(&self, raw: usize) -> usize {
        let mut removed = 0;
        for cut in &self.cuts {
            if raw < cut.start + cut.kept {
                break;
            }
            if raw < cut.start + cut.len {
                return self.start + cut.start + cut.kept - removed;
            }
            removed += cut.len - cut.kept;
        }
        self.start + raw.min(self.raw_len) - removed
    }

    /// Where each id starts in `Made::samples` (one more at the end: where the sentence ends).
    pub fn id_starts(&self) -> Vec<usize> {
        let mut at = 0usize;
        let mut starts = Vec::with_capacity(self.frames.len() + 1);
        starts.push(self.position(0));
        for &f in &self.frames {
            at += f as usize * FRAME;
            starts.push(self.position(at));
        }
        starts
    }
}

/// What a text gave: the audio (as sherpa-onnx's generate_with_config gives it) and its sentences.
#[derive(Clone, Debug, Default)]
pub struct Made {
    pub samples: Vec<f32>,
    pub sentences: Vec<Sentence>,
}

impl Piper {
    /// Loads `<model_dir>/model.onnx` (with its Ceil step's output added as an output), its tokens.txt and voice.json.
    /// The model's bytes are freed once the session is made (onnxruntime keeps its own copy).
    /// `noise_scale` and `noise_w` as the engine works them out for sherpa-onnx (voice.json's x Expression / Rhythm).
    pub fn load(model_dir: &str, noise_scale: f32, noise_w: f32, threads: i32) -> Result<Piper, String> {
        let api = ort::Api::shared().ok_or("onnxruntime: no C API")?;
        let path = |name: &str| std::path::Path::new(model_dir).join(name);
        let info = std::fs::read_to_string(path("voice.json")).map_err(|e| format!("voice.json: {e}"))?;
        let voice = espeak::voice_name(&info).ok_or("voice.json names no espeak voice")?;
        let tokens = espeak::read_tokens(&std::fs::read_to_string(path("tokens.txt")).map_err(|e| format!("tokens.txt: {e}"))?);
        if espeak::ids(&[], &tokens).is_none() {
            return Err("tokens.txt lacks _ ^ or $ (not a Piper voice)".into());
        }
        let (session, ceil) = {
            let model = std::fs::read(path("model.onnx")).map_err(|e| format!("model.onnx: {e}"))?;
            let ceil = ort::ceil_output_name(&model).ok_or("the model has no Ceil step (no phoneme lengths)")?;
            let session = ort::Session::new(api, &ort::with_ceil_output(model, &ceil), threads)?;
            (session, std::ffi::CString::new(ceil).map_err(|_| "the model's Ceil output name")?)
        };
        let inputs = session.input_names()?;
        let has_sid = inputs.get(3).is_some_and(|n| n == "sid");
        let sample_rate = whole(&info, "sample_rate").filter(|&r| r > 0).unwrap_or(22050) as u32;
        let speakers = whole(&info, "n_speakers").or_else(|| whole(&info, "num_speakers")).unwrap_or(1);
        Ok(Piper { session, tokens, voice, sample_rate, speakers, has_sid, noise_scale, noise_w, ceil })
    }

    /// The model's speakers, at least 1.
    pub fn speakers(&self) -> i64 {
        self.speakers.max(1)
    }

    pub fn voice(&self) -> &str {
        &self.voice
    }

    /// (0.23.6, stage 6b) Each , ; or : that espeak put in a sentence, but its last thing: where the mark's
    /// sound starts and where the next word's first sound starts, in `Made::samples` (through ScaleSilence's
    /// cuts). A mark whose phoneme isn't in tokens.txt is passed over (the caller's count then differs).
    /// (0.23.9) And whether that word starts with a hissing sound; (0.24.1) a voiceless one (`text::is_voiceless_hiss`).
    pub fn breaks(&self, s: &Sentence) -> Vec<(usize, usize, bool)> {
        let starts = s.id_starts();
        let id_of = self.id_of(&s.phonemes);
        let mut found = Vec::new();
        for (p, &c) in s.phonemes.iter().enumerate() {
            let Some(mark) = id_of[p].filter(|_| matches!(c, ',' | ';' | ':')) else { continue };
            let next = (p + 1..s.phonemes.len())
                .find(|&q| id_of[q].is_some() && !matches!(s.phonemes[q], ',' | ';' | ':' | ' '));
            if let Some((q, id)) = next.and_then(|q| id_of[q].map(|id| (q, id))) {
                // (0.23.9) The word's first sound (past any stress mark).
                let hissing = s.phonemes[q..].iter().find(|c| !matches!(c, '\u{2c8}' | '\u{2cc}'))
                    .is_some_and(|&c| crate::text::is_voiceless_hiss(c));
                if let (Some(&a), Some(&b)) = (starts.get(mark), starts.get(id)) { found.push((a, b, hissing)); }
            }
        }
        found
    }

    /// Each phoneme's id index in its sentence's ids: ^ _ then two (the phoneme, a pad) for each phoneme found
    /// in tokens.txt, as `espeak::ids`; None for one that isn't (it has no id, so no sound).
    fn id_of(&self, phonemes: &[char]) -> Vec<Option<usize>> {
        let mut at = 2;
        phonemes.iter().map(|c| self.tokens.contains_key(c).then(|| { at += 2; at - 2 })).collect()
    }

    /// (0.23.7, stage 6c) Every phoneme of `made` that has an id, in order through its sentences: the phoneme,
    /// where its sound starts and where it ends (its pad's end: where the next phoneme starts), in `Made::samples`.
    pub fn phones(&self, made: &Made) -> Vec<(char, usize, usize)> {
        let mut out = Vec::new();
        for s in &made.sentences {
            let starts = s.id_starts();
            for (&c, id) in s.phonemes.iter().zip(self.id_of(&s.phonemes)) {
                if let Some(id) = id {
                    if let (Some(&a), Some(&b)) = (starts.get(id), starts.get(id + 2)) { out.push((c, a, b.max(a))); }
                }
            }
        }
        out
    }

    /// (0.23.8) The last , ; or : that espeak put in `made` (its last sentence), when nothing but spaces follows it:
    /// where its sound starts in `Made::samples`, and how the word before it ends (`text::ending_before`).
    pub fn final_mark(&self, made: &Made) -> Option<(usize, crate::text::Ending)> {
        let s = made.sentences.iter().rev().find(|s| s.phonemes.iter().any(|c| !c.is_whitespace()))?;
        let mark = s.phonemes.iter().rposition(|c| !c.is_whitespace())?;
        if !matches!(s.phonemes[mark], ',' | ';' | ':') { return None; }
        let id = self.id_of(&s.phonemes)[mark]?;
        let ending = crate::text::ending_before(&s.phonemes, mark)?;
        Some((*s.id_starts().get(id)?, ending))
    }

    /// (0.23.7) A word said on its own: its phonemes (espeak's, as for a sentence; all its sentences joined).
    pub fn phonemize_word(&self, word: &str) -> Vec<char> {
        espeak::phonemize(word, &self.voice).concat()
    }

    /// `text` said at `speed` (as GenerationConfig's: 1 is the model's own) by speaker `sid`, each
    /// sentence's long pauses scaled by `silence_scale` (SILENCE_SCALE is sherpa-onnx's). None when espeak
    /// gave nothing (as sherpa-onnx: "Failed to convert ... to token IDs") or the model failed.
    pub fn generate(&self, text: &str, sid: i64, speed: f32, silence_scale: f32) -> Option<Made> {
        let sentences = espeak::phonemize(text, &self.voice);
        if sentences.is_empty() || (sentences.len() == 1 && sentences[0].is_empty()) {
            return None;
        }
        // offline-tts-vits-model.cc: length_scale = 1. / speed (double, then float) unless speed is 1.
        let length_scale = if speed != 1.0 && speed > 0.0 { (1.0f64 / speed as f64) as f32 } else { 1.0 };
        let sid = if self.speakers > 0 && (sid < 0 || sid >= self.speakers) { 0 } else { sid };
        let mut made = Made::default();
        for phonemes in sentences {
            let ids = espeak::ids(&phonemes, &self.tokens)?;
            let (audio, frames) = self.session
                .piper(&ids, self.has_sid.then_some(sid), self.noise_scale, length_scale, self.noise_w, Some(&self.ceil))
                .map_err(|e| crate_log(&format!("own model run failed: {e}")))
                .ok()?;
            let (audio_out, cuts) = scale_silence(&audio, self.sample_rate, silence_scale);
            made.sentences.push(Sentence {
                phonemes,
                ids,
                frames: frames.iter().map(|&f| f.max(0.0) as u32).collect(),
                start: made.samples.len(),
                raw_len: audio.len(),
                len: audio_out.len(),
                cuts,
            });
            made.samples.extend_from_slice(&audio_out);
        }
        Some(made)
    }
}

#[cfg(not(test))]
fn crate_log(line: &str) {
    crate::log::write(line);
}
#[cfg(test)]
fn crate_log(line: &str) {
    eprintln!("{line}");
}

/// A whole number from voice.json (`"sample_rate": 22050`).
fn whole(info: &str, key: &str) -> Option<i64> {
    let at = info.find(&format!("\"{key}\""))?;
    let rest = info[at + key.len() + 2..].trim_start().strip_prefix(':')?.trim_start();
    let end = rest.find(|c: char| !c.is_ascii_digit()).unwrap_or(rest.len());
    rest[..end].parse().ok()
}

/// sherpa-onnx's GeneratedAudio::ScaleSilence (offline-tts.cc), and where it cut. Each run of samples with
/// |x| <= 0.01 lasting at least 0.2 s (one at the very end: longer than 0.2 s) keeps its first len x scale
/// samples; a scale above 1 keeps it all and adds silence after it. Scales outside 0.01..10 change nothing.
pub fn scale_silence(samples: &[f32], sample_rate: u32, scale: f32) -> (Vec<f32>, Vec<Cut>) {
    if scale == 1.0 || !(0.01..=10.0).contains(&scale) {
        return (samples.to_vec(), Vec::new());
    }
    let threshold = (sample_rate as f64 * 0.2) as i32; // static_cast<int32_t>(sample_rate * 0.2): a double
    let n = samples.len() as i32;
    let mut intervals: Vec<(i32, i32)> = Vec::new();
    let mut last = -1i32;
    for i in 0..n {
        // fabs(float) <= 0.01 (a double): compared as doubles, as in C++.
        if (samples[i as usize].abs() as f64) <= 0.01 {
            if last == -1 {
                last = i;
            }
            continue;
        }
        if last != -1 && i - last < threshold {
            last = -1;
            continue;
        }
        if last != -1 {
            intervals.push((last, i));
            last = -1;
        }
    }
    if last != -1 && n - last > threshold {
        intervals.push((last, n));
    }
    if intervals.is_empty() {
        return (samples.to_vec(), Vec::new());
    }
    let mut out = Vec::with_capacity(samples.len());
    let mut cuts = Vec::with_capacity(intervals.len());
    let mut i = 0usize;
    for (start, end) in intervals {
        let (start, end) = (start as usize, end as usize);
        out.extend_from_slice(&samples[i..start]);
        i = end;
        let len = end - start;
        let keep = (len as f32 * scale) as usize; // static_cast<int32_t>(len * scale): float
        if keep <= len {
            out.extend_from_slice(&samples[start..start + keep]);
            cuts.push(Cut { start, len, kept: keep });
        } else {
            out.extend_from_slice(&samples[start..end]);
            out.resize(out.len() + keep - len, 0.0);
            cuts.push(Cut { start, len, kept: keep });
        }
    }
    out.extend_from_slice(&samples[i..]);
    (out, cuts)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn silence_scaled_as_sherpa() {
        let rate = 1000; // threshold 200 samples
        // 100 sound, 300 silence, 100 sound, 150 silence (too short), 50 sound, 250 silence at the end.
        let mut s = vec![0.5f32; 100];
        s.extend(vec![0.0; 300]);
        s.extend(vec![0.5; 100]);
        s.extend(vec![0.005; 150]);
        s.extend(vec![-0.5; 50]);
        s.extend(vec![0.0; 250]);
        let (out, cuts) = scale_silence(&s, rate, 0.2);
        assert_eq!(cuts, vec![Cut { start: 100, len: 300, kept: 60 }, Cut { start: 700, len: 250, kept: 50 }]);
        assert_eq!(out.len(), s.len() - 240 - 200);
        assert_eq!(scale_silence(&s, rate, 1.0).0, s);
        assert_eq!(scale_silence(&s, rate, 0.0).0, s); // out of range: unchanged
        // A pause of exactly the threshold in the middle counts; at the very end it doesn't.
        let mut t = vec![0.5f32; 10];
        t.extend(vec![0.0; 200]);
        t.push(0.5);
        assert_eq!(scale_silence(&t, rate, 0.2).1.len(), 1);
        assert_eq!(scale_silence(&t[..210], rate, 0.2).1.len(), 0);
        // Scaled up: the pause kept whole, silence added after it.
        let (up, cuts) = scale_silence(&t, rate, 2.0);
        assert_eq!(up.len(), t.len() + 200);
        assert_eq!(cuts[0], Cut { start: 10, len: 200, kept: 400 });
    }

    #[test]
    fn positions_through_cuts() {
        let sentence = Sentence {
            phonemes: vec![], ids: vec![1, 2, 3], frames: vec![1, 3, 1], start: 1000, raw_len: 5 * FRAME,
            len: 5 * FRAME - 512, cuts: vec![Cut { start: 256, len: 640, kept: 128 }],
        };
        assert_eq!(sentence.position(0), 1000);
        assert_eq!(sentence.position(256 + 100), 1000 + 356); // in the kept part
        assert_eq!(sentence.position(256 + 300), 1000 + 256 + 128); // in the cut part: where it was cut
        assert_eq!(sentence.position(4 * FRAME), 1000 + 4 * FRAME - 512);
        assert_eq!(sentence.id_starts(), vec![1000, 1256, 1000 + 4 * FRAME - 512, 1000 + 5 * FRAME - 512]);
        assert_eq!(whole(r#"{ "n_speakers": 4, "sample_rate":22050 }"#, "sample_rate"), Some(22050));
        assert_eq!(whole("{}", "n_speakers"), None);
    }
}
