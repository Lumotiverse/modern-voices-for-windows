//! Text and audio helpers with no Windows in them (tested on their own): where sentences and words
//! are, about when each word is heard, bookmark numbers, pitch shifting by resampling, loudness, and
//! numbers from a voice.json.

pub const SPACE: u16 = b' ' as u16;

pub fn char_of(unit: u16) -> char {
    char::from_u32(unit as u32).unwrap_or('\u{fffd}')
}

pub fn is_space(unit: u16) -> bool {
    char_of(unit).is_whitespace()
}

pub fn is_wordy(unit: u16) -> bool {
    char_of(unit).is_alphanumeric()
}

/// A sentence longer than this (UTF-16 units) is cut at a comma or a space, so speech starts soon.
pub const LONGEST_SENTENCE: usize = 400;

/// A closing quote or bracket.
fn is_closing(u: u16) -> bool {
    matches!(char_of(u), '"' | '\'' | '\u{201d}' | '\u{2019}' | ')' | ']' | '}' | '\u{bb}')
}

/// (0.22.1, his ask) An ellipsis starting at text[i]: "…", or three or more full stops (any more of
/// either straight after it are part of it). Its length in units; 0 when there is none there.
pub fn ellipsis_at(text: &[u16], i: usize) -> usize {
    let dots = text[i..].iter().take_while(|&&u| char_of(u) == '.').count();
    if dots >= 3 || (dots == 0 && char_of(text[i]) == '\u{2026}') {
        text[i..].iter().take_while(|&&u| matches!(char_of(u), '.' | '\u{2026}')).count()
    } else {
        0
    }
}

/// Whether text[from..to) ends in an ellipsis (closing quotes or brackets after it aside).
pub fn ends_in_ellipsis(text: &[u16], from: usize, to: usize) -> bool {
    let mut end = to;
    while end > from && is_closing(text[end - 1]) { end -= 1; }
    end > from && (char_of(text[end - 1]) == '\u{2026}' || (end >= from + 3 && text[end - 3..end].iter().all(|&u| char_of(u) == '.')))
}

/// The sentences of `text`, as [start, end) ranges without the space around them: each ends after
/// . ! ? followed by a space (and any closing quotes or brackets), at a line break, or where a long one
/// is cut. Ranges with nothing to say (no letters or digits) are left out. (0.22.1) An ellipsis ("..."
/// or "…") does not end one: it is a pause inside it (`clauses`), three times the comma pause.
pub fn sentences(text: &[u16]) -> Vec<(usize, usize)> {
    let closing = |u: u16| is_closing(u);
    let mut found = Vec::new();
    let mut start = 0;
    let mut i = 0;
    let push = |from: usize, to: usize, found: &mut Vec<(usize, usize)>| {
        let mut a = from;
        let mut b = to;
        while a < b && is_space(text[a]) { a += 1; }
        while b > a && is_space(text[b - 1]) { b -= 1; }
        if text[a..b].iter().any(|&u| is_wordy(u)) {
            found.push((a, b));
        }
    };
    while i < text.len() {
        let c = char_of(text[i]);
        let mut end = None;
        if c == '\n' || c == '\r' {
            end = Some(i + 1);
        } else if matches!(c, '.' | '\u{2026}') && ellipsis_at(text, i) > 0 {
            i += ellipsis_at(text, i);
            continue;
        } else if matches!(c, '.' | '!' | '?') {
            let mut j = i + 1;
            while j < text.len() && (matches!(char_of(text[j]), '.' | '!' | '?') || closing(text[j])) { j += 1; }
            if j >= text.len() || is_space(text[j]) {
                end = Some(j);
            }
        }
        if end.is_none() && i - start >= LONGEST_SENTENCE {
            // Cut at the last comma-like mark, else the last space, in the second half.
            let window = start + LONGEST_SENTENCE / 2..i;
            let cut = window.clone().rev().find(|&k| matches!(char_of(text[k]), ',' | ';' | ':'))
                .or_else(|| window.rev().find(|&k| is_space(text[k])))
                .map(|k| k + 1)
                .unwrap_or(i);
            end = Some(cut);
        }
        if let Some(e) = end {
            push(start, e, &mut found);
            start = e;
            i = e;
        } else {
            i += 1;
        }
    }
    if start < text.len() {
        push(start, text.len(), &mut found);
    }
    found
}

/// The words of text[from..to): maximal stretches without spaces, as [start, end) ranges.
pub fn words(text: &[u16], from: usize, to: usize) -> Vec<(usize, usize)> {
    let mut found = Vec::new();
    let mut i = from;
    while i < to {
        while i < to && is_space(text[i]) { i += 1; }
        let start = i;
        while i < to && !is_space(text[i]) { i += 1; }
        if i > start {
            found.push((start, i));
        }
    }
    found
}

/// How long a word takes to say, roughly, against the others in its sentence: its letters and digits,
/// one for the word itself, and the pause its punctuation makes.
pub fn weight(word: &[u16]) -> f32 {
    let letters = word.iter().filter(|&&u| is_wordy(u)).count() as f32;
    let pause = match word.last().map(|&u| char_of(u)) {
        Some(',' | ';' | ':' | '\u{2014}' | '\u{2013}') => 2.0,
        Some('.' | '!' | '?' | '\u{2026}') => 3.0,
        _ => 0.0,
    };
    letters + 1.0 + pause
}

/// (0.25.6, voice tags stage 0) What a bookmark named `mv:...` sets for the text after it in the same call
/// (the Reader's tags send it; any program can): `speed` 25-200 (% of normal, in place of the voice's
/// Dictation speed), `pitch` -6 to 6 (semitones on top of the voice's own pitch), `volume` 1-100 (% of the
/// voice's master volume). None: as the voice is set. Each `mv:` bookmark sets all three afresh, so `mv:`
/// alone puts the voice back to normal. (0.26.2) `pause=paragraph` or `pause=sentence`: that pause (as Speed &
/// Pauses sets it for the voice, following the speed, as between paragraphs or sentences) before the text after it:
/// the Reader's gap where one voice hands over to the next.
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct VoiceTag {
    pub speed: Option<f32>,
    pub pitch: Option<f32>,
    pub volume: Option<f32>,
    pub pause: Option<Gap>,
}

/// (0.26.2) Which of the voice's pauses a voice tag asks for before its text.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Gap {
    Sentence,
    Paragraph,
}

/// A bookmark name read as a voice tag: `mv:speed=120;pitch=-2;volume=80` (any order, case and spaces
/// ignored, out-of-range values clamped, unknown words and unreadable values skipped). None: not ours (a
/// program's own bookmark, reported to it as before).
pub fn voice_tag(name: &[u16]) -> Option<VoiceTag> {
    let text = String::from_utf16_lossy(name);
    let text = text.trim();
    if !text.get(..3).is_some_and(|start| start.eq_ignore_ascii_case("mv:")) {
        return None;
    }
    let mut tag = VoiceTag::default();
    for item in text[3..].split(';') {
        let Some((key, value)) = item.split_once('=') else { continue };
        if key.trim().eq_ignore_ascii_case("pause") {
            match value.trim().to_ascii_lowercase().as_str() {
                "paragraph" => tag.pause = Some(Gap::Paragraph),
                "sentence" => tag.pause = Some(Gap::Sentence),
                _ => {}
            }
            continue;
        }
        let Ok(value) = value.trim().parse::<f32>() else { continue };
        if !value.is_finite() {
            continue;
        }
        match key.trim().to_ascii_lowercase().as_str() {
            "speed" => tag.speed = Some(value.clamp(25.0, 200.0)),
            "pitch" => tag.pitch = Some(value.clamp(-6.0, 6.0)),
            "volume" => tag.volume = Some(value.clamp(1.0, 100.0)),
            _ => {}
        }
    }
    Some(tag)
}

/// A bookmark's number, as SAPI gives it to programs beside its name: the number its name starts with
/// (what C's _wtol makes of it), else 0.
pub fn bookmark_number(name: &[u16]) -> i64 {
    let text = String::from_utf16_lossy(name);
    let text = text.trim_start();
    let (sign, digits) = match text.strip_prefix('-') {
        Some(rest) => (-1, rest),
        None => (1, text.strip_prefix('+').unwrap_or(text)),
    };
    let end = digits.find(|c: char| !c.is_ascii_digit()).unwrap_or(digits.len());
    digits[..end].parse::<i64>().map(|n| sign * n).unwrap_or(0)
}

/// `samples` played `factor` times as fast (linear interpolation): higher by that factor, and
/// shorter; the caller made them that much slower to begin with.
pub fn resample(samples: &[f32], factor: f32) -> Vec<f32> {
    if (factor - 1.0).abs() < 1e-3 || samples.len() < 2 {
        return samples.to_vec();
    }
    let length = (samples.len() as f32 / factor) as usize;
    (0..length)
        .map(|i| {
            let position = i as f32 * factor;
            let index = position as usize;
            let next = (index + 1).min(samples.len() - 1);
            let weight = position - index as f32;
            samples[index] * (1.0 - weight) + samples[next] * weight
        })
        .collect()
}

/// Where each word's sound starts in a sentence's audio (one position per word): the voiced part (from
/// the first to the last sound above a fiftieth of the loudest) shared out by the words' weights.
pub fn word_starts(audio: &[f32], weights: &[f32]) -> Vec<usize> {
    let loudest = audio.iter().fold(0f32, |m, s| m.max(s.abs()));
    let threshold = loudest / 50.0;
    let first = audio.iter().position(|s| s.abs() > threshold).unwrap_or(0);
    let last = audio.iter().rposition(|s| s.abs() > threshold).map(|p| p + 1).unwrap_or(audio.len());
    let span = last.saturating_sub(first) as f32;
    let total: f32 = weights.iter().sum::<f32>().max(1.0);
    let mut before = 0f32;
    weights.iter().map(|w| {
        let at = first + (span * before / total) as usize;
        before += w;
        at.min(audio.len())
    }).collect()
}

/// A number from a voice.json (`"length_scale": 1.2`, wherever it is), else `default`. The keys
/// used are unique in that file, so a plain search does; no JSON parser for a few numbers.
pub fn number(info: &str, key: &str, default: f32) -> f32 {
    let v = signed(info, key, default);
    if v >= 0.0 { v } else { default }
}

/// As `number`, but a number below 0 is taken as it is (the + / - pause offsets, since 0.19.13).
pub fn signed(info: &str, key: &str, default: f32) -> f32 {
    let Some(at) = info.find(&format!("\"{key}\"")) else { return default };
    let rest = info[at + key.len() + 2..].trim_start().strip_prefix(':').unwrap_or("").trim_start();
    let end = rest.find(|c: char| !(c.is_ascii_digit() || c == '.' || c == '-')).unwrap_or(rest.len());
    rest[..end].parse().ok().filter(|v: &f32| v.is_finite()).unwrap_or(default)
}

/// What a voice's own settings file sets for one speaker of a voice of several, as text: the inside of
/// its `"speaker_<number>": { ... }` block (the number is the model's, as in the token's SpeakerId),
/// or "" when the speaker has none. The keys in there are the voice's own with `s_` in front
/// (`s_peak`, `s_boost`, `s_length_scale`, `s_own_pauses`, `s_sentence_add_ms`, `s_comma_add_ms`,
/// `s_paragraph_add_ms`), so that a search for the voice's own key never finds a speaker's.
pub fn speaker_block(info: &str, speaker: i32) -> &str {
    let key = format!("\"speaker_{speaker}\"");
    let Some(at) = info.find(&key) else { return "" };
    let Some(rest) = info[at + key.len()..].trim_start().strip_prefix(':') else { return "" };
    let Some(body) = rest.trim_start().strip_prefix('{') else { return "" };
    &body[..body.find('}').unwrap_or(body.len())]
}

/// A speaker's own pause offsets (+ or - ms on the pauses for every voice, since 0.19.13), from its
/// block (`speaker_block`): Some(Some(offsets)) with `s_own_pauses` 1 (any the block leaves out is
/// `voice`'s, the voice's own offsets), Some(None) with `s_own_pauses` 0 (the pauses for every voice,
/// whatever the voice itself has), None when the block does not say (as the voice has it).
pub fn speaker_pauses(block: &str, voice: Pauses) -> Option<Option<Pauses>> {
    let own = number(block, "s_own_pauses", -1.0);
    if own < 0.0 {
        return None;
    }
    Some((own >= 1.0).then(|| Pauses {
        sentence_ms: offset(block, "s_sentence_add_ms", voice.sentence_ms),
        comma_ms: offset(block, "s_comma_add_ms", voice.comma_ms),
        paragraph_ms: offset(block, "s_paragraph_add_ms", voice.paragraph_ms),
    }))
}

/// One pause offset by its key, `default` when not set.
fn offset(info: &str, key: &str, default: f32) -> f32 {
    signed(info, key, default).clamp(-10_000.0, 10_000.0)
}

/// How loud a piece of speech is on the whole: the level (rms) of the louder half of its 1024-sample
/// stretches (about 50 ms each), which leaves out the silence around and between its words.
pub fn speech_level(audio: &[f32]) -> f32 {
    let mut levels: Vec<f32> = audio.chunks(1024).map(|c| c.iter().map(|s| s * s).sum::<f32>() / c.len() as f32).collect();
    if levels.is_empty() {
        return 0.0;
    }
    levels.sort_by(|a, b| b.total_cmp(a));
    let half = (levels.len() + 1) / 2;
    (levels[..half].iter().sum::<f32>() / half as f32).sqrt()
}

/// A voice's loudest moments are about this many times its level on the whole (measured: 4.2 to 5 for
/// Piper's voices, line by line from 2.4 to 7).
const CREST: f32 = 4.2;

/// A sentence's audio made as loud as the voice is set:
///   peak:  1 = as loud as sound goes for speech (its loudest moments at full), 0.5 half that. 0 = left
///          as the model made it.
///   boost: above 1, the quieter parts lifted more than the loud ones (tanh, a soft limiter), so it
///          is louder overall without its peaks clipping. 1 = none.
/// Every line comes out as loud as the next. It is scaled by how loud it is on the whole
/// (`speech_level`), not by its one loudest moment as before 0.12.2 (and as Piper's own program does):
/// that way a line with a stray loud moment came out quiet, and a line without one (many short ones,
/// "No.", "Hello there.") up to 8 dB louder than the rest. The moments that would now pass full are
/// eased under it (the same soft limiter).
/// The level is taken as at least what goes with a loudest moment of 0.01, so near-silence is not blown up.
pub fn apply_loudness(audio: &mut [f32], peak: f32, boost: f32) {
    if peak <= 0.0 || audio.is_empty() {
        return;
    }
    let full = (speech_level(audio) * CREST).max(0.01);
    if boost > 1.0001 {
        // (What is at `full` comes out at the peak, as it always did; the little above it is eased under.)
        let level = peak / boost.tanh();
        for s in audio.iter_mut() {
            *s = ease((*s / full * boost).tanh() * level, peak, 0.85);
        }
    } else {
        for s in audio.iter_mut() {
            *s = ease(*s / full * peak, peak, 0.7);
        }
    }
}

/// A sample kept under `peak`: unchanged up to `knee` of it, above that eased towards the peak (tanh),
/// never past it.
fn ease(sample: f32, peak: f32, knee: f32) -> f32 {
    let (knee, room) = (knee * peak, (1.0 - knee) * peak);
    let size = sample.abs();
    if size <= knee {
        sample
    } else {
        (knee + room * ((size - knee) / room).tanh()).copysign(sample)
    }
}

/// How loud everything comes out, of what the voices' own settings make (a settings file's
/// `output_percent`, 0 to 100): 1 unless set, 0 for silence. Read while speaking, so it can be turned
/// down in the middle of a sentence.
pub fn output_level(info: &str) -> f32 {
    number(info, "output_percent", 100.0).clamp(0.0, 100.0) / 100.0
}

/// A piece of speech on its way out, at the output level: from `from` at its first sample to `to` at
/// its end (a change of level spread over the piece, so it makes no click).
pub fn scale_into(piece: &[i16], from: f32, to: f32, out: &mut [i16]) {
    let n = piece.len().max(1) as f32;
    for (i, (s, o)) in piece.iter().zip(out.iter_mut()).enumerate() {
        let level = from + (to - from) * (i as f32 / n);
        *o = (*s as f32 * level) as i16;
    }
}

/// Pause lengths, in milliseconds at normal speed: what each gap adds to the voice's own pause.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Pauses {
    pub sentence_ms: f32,
    pub comma_ms: f32,
    pub paragraph_ms: f32,
}

/// Before any are set: 0.6 s after a sentence, 1.2 s at a paragraph, 200 ms at commas (0.24.0, his ask: were
/// 500 and 100).
pub const DEFAULT_PAUSES: Pauses = Pauses { sentence_ms: 600.0, comma_ms: 200.0, paragraph_ms: 1200.0 };

impl Pauses {
    /// From a settings file's or voice.json's text (keys sentence_ms, comma_ms, paragraph_ms); the
    /// default for any it does not set.
    pub fn read(info: &str) -> Pauses {
        Pauses {
            sentence_ms: number(info, "sentence_ms", DEFAULT_PAUSES.sentence_ms).min(10_000.0),
            comma_ms: number(info, "comma_ms", DEFAULT_PAUSES.comma_ms).min(10_000.0),
            paragraph_ms: number(info, "paragraph_ms", DEFAULT_PAUSES.paragraph_ms).min(10_000.0),
        }
    }

    /// (0.19.13) A voice's own offsets, + or - ms on the pauses for every voice: the keys
    /// sentence_add_ms, comma_add_ms, paragraph_add_ms of its settings (0 for any not set).
    pub fn offsets(info: &str) -> Pauses {
        Pauses {
            sentence_ms: offset(info, "sentence_add_ms", 0.0),
            comma_ms: offset(info, "comma_add_ms", 0.0),
            paragraph_ms: offset(info, "paragraph_add_ms", 0.0),
        }
    }

    /// These pauses with `offsets` added, none below 0.
    pub fn plus(self, offsets: Pauses) -> Pauses {
        Pauses {
            sentence_ms: (self.sentence_ms + offsets.sentence_ms).clamp(0.0, 10_000.0),
            comma_ms: (self.comma_ms + offsets.comma_ms).clamp(0.0, 10_000.0),
            paragraph_ms: (self.paragraph_ms + offsets.paragraph_ms).clamp(0.0, 10_000.0),
        }
    }
}

/// The speed every voice speaks at before a program's rate, unless set: 100%, the voices' own pace.
pub const DEFAULT_SPEED_PERCENT: f32 = 100.0;

/// The speed for every voice a settings file sets (`speed_percent`, 25 to 200) as a multiple of the
/// voices' own: 1.25 for 125%.
pub fn global_speed(info: &str) -> f32 {
    number(info, "speed_percent", DEFAULT_SPEED_PERCENT).clamp(25.0, 200.0) / 100.0
}

/// How much of Piper's own variation the voices use, as a factor (100% is Piper's own). Without a
/// setting, Expression 0.6 (Piper's own wanders further in tone than sounds natural) and (0.22.1, his
/// ask) Rhythm 1.0, as the voices were made.
/// (0.22.0, his ask) Two parts, set apart: `Vary::Expression` scales Piper's `noise_scale` (the sound:
/// intonation, how a word is coloured) and `Vary::Rhythm` its `noise_w` (how long each sound lasts). Each
/// is its own key (`expression_percent`, `rhythm_percent`; a voice's `own_expression_percent`...; a
/// speaker's `s_own_expression_percent`...).
pub const DEFAULT_EXPRESSION_PERCENT: f32 = 60.0;
/// (0.24.0, his ask) Rhythm 65% by default (was 100%, as made): his best setting for Aru's commas.
pub const DEFAULT_RHYTHM_PERCENT: f32 = 65.0;

#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Vary { Expression, Rhythm }

impl Vary {
    fn word(self) -> &'static str {
        match self { Vary::Expression => "expression", Vary::Rhythm => "rhythm" }
    }
    fn default_percent(self) -> f32 {
        match self { Vary::Expression => DEFAULT_EXPRESSION_PERCENT, Vary::Rhythm => DEFAULT_RHYTHM_PERCENT }
    }
}

/// The percentage `info` sets for `part` under `prefix` ("", "own_", "s_own_"); below 0 when not set.
fn part_percent(info: &str, prefix: &str, part: Vary) -> f32 {
    number(info, &format!("{prefix}{}_percent", part.word()), -1.0)
}

/// The setting for every voice (settings.json).
pub fn variation(info: &str, part: Vary) -> f32 {
    let percent = part_percent(info, "", part);
    (if percent >= 0.0 { percent } else { part.default_percent() }).clamp(0.0, 150.0) / 100.0
}

/// A voice's own, from its own settings file, when the voice overrides the settings for every voice
/// (`"own_pauses": 1`, the one tick for pauses and variation). None otherwise.
pub fn own_variation(info: &str, part: Vary) -> Option<f32> {
    let percent = part_percent(info, "own_", part);
    (number(info, "own_pauses", 0.0) >= 1.0 && percent >= 0.0).then(|| percent.clamp(0.0, 150.0) / 100.0)
}

/// (0.19.15) One speaker's of a voice: with its own block (`speaker_block`), ticked (`s_own_pauses` 1) and
/// set, that; ticked without it, or unticked (`s_own_pauses` 0), none of its own (the setting for every
/// voice). A speaker without a block, or a block that does not say, is as the voice has it
/// (`own_variation`). Absolute, not added on: 20 is 20%.
pub fn speaker_variation(info: &str, speaker: i32, part: Vary) -> Option<f32> {
    let block = speaker_block(info, speaker);
    let ticked = number(block, "s_own_pauses", -1.0);
    if block.is_empty() || ticked < 0.0 {
        return own_variation(info, part);
    }
    let percent = part_percent(block, "s_own_", part);
    (ticked >= 1.0 && percent >= 0.0).then(|| percent.clamp(0.0, 150.0) / 100.0)
}

/// Samples of silence for a pause of `ms` (at normal speed) when speaking `speed` times as fast:
/// faster speech, shorter pauses, in proportion.
pub fn gap_samples(ms: f32, speed: f32, sample_rate: u32) -> usize {
    if ms <= 0.0 || speed <= 0.0 {
        return 0;
    }
    (ms / 1000.0 * sample_rate as f32 / speed).round() as usize
}

/// Whether a line break lies in text[from..to): between two sentences, a new paragraph.
pub fn line_break_between(text: &[u16], from: usize, to: usize) -> bool {
    text[from.min(to)..to].iter().any(|&u| u == b'\n' as u16 || u == b'\r' as u16)
}

/// The clauses of the sentence text[from..to): it split after each , ; or : that a space follows
/// (not "3,000" or "10:30"; (0.23.6) closing quotes or brackets between them go with the clause), and (0.23.0) after a dash (`dash_at`), each with its mark. Pieces with nothing to say join the one before.
pub fn clauses(text: &[u16], from: usize, to: usize) -> Vec<(usize, usize)> {
    let mut found: Vec<(usize, usize)> = Vec::new();
    let mut start = from;
    let mut i = from;
    while i < to {
        let c = char_of(text[i]);
        // (0.23.6) Also inside closing quotes or brackets: `"I don't know," he said` (the voice pauses there too).
        let mut after = i + 1;
        while matches!(c, ',' | ';' | ':') && after < to && is_closing(text[after]) { after += 1; }
        if matches!(c, ',' | ';' | ':') && after < to && is_space(text[after]) {
            if text[start..after].iter().any(|&u| is_wordy(u)) {
                found.push((start, after));
                start = after;
            }
            i = after;
            continue;
        } else if dash_at(text, i, from, to) > 0 {
            // (0.23.0, his ask) After a dash, when more follows: "wait—no", "wait - no".
            let j = i + dash_at(text, i, from, to);
            if text[start..j].iter().any(|&u| is_wordy(u)) && text[j..to].iter().any(|&u| is_wordy(u)) {
                found.push((start, j));
                start = j;
            }
            i = j;
            continue;
        } else if matches!(c, '?' | '!') && i > from && char_of(text[i - 1]).is_alphabetic() {
            // (0.26.18, his ask) A ? or ! with no space after it, straight on to a word ("who did this?Come on"): said
            // with its own intonation, but with the comma's pause after it, not a sentence's (with a space, it ends the
            // sentence as before: `sentences`).
            let mut j = i + 1;
            while j < to && (matches!(char_of(text[j]), '?' | '!') || is_closing(text[j])) { j += 1; }
            if j < to && char_of(text[j]).is_alphabetic() && text[start..j].iter().any(|&u| is_wordy(u)) {
                found.push((start, j));
                start = j;
            }
            i = j;
            continue;
        } else if matches!(c, '.' | '\u{2026}') && ellipsis_at(text, i) > 0 {
            // (0.22.1) After an ellipsis (and its closing quotes), when more follows: "Wait... what", "wait...what".
            let mut j = (i + ellipsis_at(text, i)).min(to);
            while j < to && is_closing(text[j]) { j += 1; }
            if j < to && (is_space(text[j]) || is_wordy(text[j])) && text[start..j].iter().any(|&u| is_wordy(u)) {
                found.push((start, j));
                start = j;
            }
            i = j;
            continue;
        }
        i += 1;
    }
    if start < to {
        if text[start..to].iter().any(|&u| is_wordy(u)) || found.is_empty() {
            found.push((start, to));
        } else if let Some(last) = found.last_mut() {
            last.1 = to;
        }
    }
    // Without the spaces around them.
    found.into_iter().map(|(mut a, mut b)| {
        while a < b && is_space(text[a]) { a += 1; }
        while b > a && is_space(text[b - 1]) { b -= 1; }
        (a, b)
    }).collect()
}

/// (0.23.6, stage 6b) What a break between two clauses becomes when the sentence is said in one go.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Break {
    /// A , ; : or dash: the comma pause.
    Comma,
    /// An ellipsis: three times the comma pause.
    Ellipsis,
    /// A comma straight after an abbreviation's full stop ("e.g.,", "etc."): espeak says none, so no pause
    /// (dropping the full stop would keep the comma but change the reading: "e.g," is "ee-jee").
    Silent,
}

/// (0.23.6) The sentence `said`, split into `parts` by `clauses`, as one text for the voice, and what each
/// break between parts is. espeak gives an ellipsis or a dash no mark (no pause: "Hmm... let" is "hamlet"),
/// so each one that ends a part is said as a comma; a comma ending the whole sentence ("Yes, sir,") is said
/// as a full stop (so the voice ends it properly). The caller adds `with_end_mark`.
#[allow(dead_code)] // (0.23.7: the engine uses one_go_pieces; kept for the tests)
pub fn one_go_text(said: &[u16], parts: &[(usize, usize)]) -> (String, Vec<Break>) {
    let (pieces, breaks) = one_go_pieces(said, parts);
    (pieces.join(" "), breaks)
}

/// (0.23.7) As `one_go_text`, each part's text on its own (joined with a space, they are the one text).
pub fn one_go_pieces(said: &[u16], parts: &[(usize, usize)]) -> (Vec<String>, Vec<Break>) {
    let mut out = Vec::with_capacity(parts.len());
    let mut breaks = Vec::new();
    for (k, &(a, b)) in parts.iter().enumerate() {
        let mut e = b;
        while e > a && is_closing(said[e - 1]) { e -= 1; }
        let close = String::from_utf16_lossy(&said[e..b]);
        let last = k + 1 == parts.len();
        let piece = if e == a {
            String::from_utf16_lossy(&said[a..b])
        } else if !last && ends_in_ellipsis(said, a, e) {
            breaks.push(Break::Ellipsis);
            let mut f = e;
            while f > a && matches!(char_of(said[f - 1]), '.' | '\u{2026}') { f -= 1; }
            format!("{},{close}", String::from_utf16_lossy(&said[a..f]).trim_end())
        } else if !last && matches!(char_of(said[e - 1]), '-' | '\u{2014}' | '\u{2013}') {
            breaks.push(Break::Comma);
            let mut f = e;
            while f > a && (matches!(char_of(said[f - 1]), '-' | '\u{2014}' | '\u{2013}') || is_space(said[f - 1])) { f -= 1; }
            format!("{},{close}", String::from_utf16_lossy(&said[a..f]))
        } else if !last {
            let abbreviation = char_of(said[e - 1]) == ',' && e >= a + 3 && char_of(said[e - 2]) == '.' && is_wordy(said[e - 3])
                && !ends_in_ellipsis(said, a, e - 1);
            breaks.push(if abbreviation { Break::Silent } else { Break::Comma });
            String::from_utf16_lossy(&said[a..b])
        } else if char_of(said[e - 1]) == ',' {
            format!("{}.{close}", String::from_utf16_lossy(&said[a..e - 1]))
        } else {
            String::from_utf16_lossy(&said[a..b])
        };
        out.push(piece);
    }
    (out, breaks)
}

/// (0.23.6) Each `n` samples' loudness (root mean square); a last part shorter than `n` is left out.
pub fn frame_rms(audio: &[f32], n: usize) -> Vec<f32> {
    if n == 0 { return Vec::new(); }
    audio.chunks_exact(n).map(|f| (f.iter().map(|s| s * s).sum::<f32>() / n as f32).sqrt()).collect()
}

/// (0.23.6) The longest run of frames in [from, to) at or below `limit`, as [start, end) frames.
pub fn longest_quiet(rms: &[f32], from: usize, to: usize, limit: f32) -> Option<(usize, usize)> {
    let mut best: Option<(usize, usize)> = None;
    let mut start = None;
    for i in from..to.min(rms.len()) {
        if rms[i] <= limit {
            let s = *start.get_or_insert(i);
            if best.is_none_or(|(a, b)| i + 1 - s > b - a) { best = Some((s, i + 1)); }
        } else {
            start = None;
        }
    }
    best
}

/// (0.23.6) Frames of 5 ms for finding pauses; a pause must be quiet (a fiftieth of the sentence's loudest
/// 5 ms) for at least 20 ms; 40 ms of it are kept each side of a gap put in it (as the split way keeps).
pub const ONE_GO_FRAME_MS: u32 = 5;
pub const ONE_GO_QUIET_MS: u32 = 20;
pub const ONE_GO_KEEP_MS: u32 = 40;

/// (0.23.6, stage 6b) Where to put the gaps in a sentence said in one go. `regions`: for each break that has
/// a mark, where the mark's sound starts and where the next word's starts, and (0.23.9) whether that word starts
/// with a hissing sound (`is_hissing`: its hiss can begin inside the mark's frames) (the model's own timing, so the
/// pause found is never inside a word, as 0.23.0's guesses were). For each, the stretch to take out and put
/// the gap in: the region's longest quiet run, less 40 ms each side (its middle when shorter than 80 ms:
/// nothing taken out). None when any region has no quiet run of 20 ms: some voices (Aru) make a sound at
/// a comma instead of a pause (a hiss, a "t"), and cutting through it is heard ("wells", "tomorrowd ... tif",
/// 6a); such a sentence is said in parts, as before. (0.23.9) Also in parts when, after the quiet run and before
/// the next word, the voice makes a burst or hiss (audible, a thirtieth of the loudest, and crossing zero often):
/// the comma's "t" is a silence and then a burst, so it passed as a clean pause and the burst was kept before the
/// next word ("sir ... 't"; his report on 0.23.8); in parts, `comma_cut` takes it out. Not when the next word starts
/// with a hissing sound (its own start). Err: why (for the log).
/// (0.24.1, his choice) When the next word starts with a voiceless hiss (`is_voiceless_hiss`: f, s, sh, th, h), the
/// sentence is said in parts: its hiss can't be told from the comma's "t", so 0.23.9 skipped the check there and
/// let the "t" through ("chicks on fox, fox": "fox ... 't fox", his report on 0.24.0). In parts, `comma_cut` takes it
/// out. A voiced one (the, v, z) gets the "t" check as any other word (measured: it rarely trips on its own sound).
pub fn one_go_cuts(audio: &[f32], regions: &[(usize, usize, bool)], sample_rate: u32) -> Result<Vec<(usize, usize)>, &'static str> {
    let n = (sample_rate * ONE_GO_FRAME_MS / 1000) as usize;
    let rms = frame_rms(audio, n);
    let loudest = rms.iter().fold(0f32, |m, &x| m.max(x));
    if loudest <= 0.0 { return Err("no sound"); }
    let keep = (sample_rate * ONE_GO_KEEP_MS / 1000) as usize;
    let mut cuts = Vec::with_capacity(regions.len());
    for &(a, b, hissing_next) in regions {
        if hissing_next { return Err("the next word starts with a hiss at a break"); }
        let (fa, fb) = (a / n, (b / n).max(a / n + 1));
        let (qa, qb) = longest_quiet(&rms, fa, fb, loudest / 50.0).ok_or("no clean pause at a break")?;
        if (qb - qa) * (ONE_GO_FRAME_MS as usize) < ONE_GO_QUIET_MS as usize { return Err("no clean pause at a break"); }
        // The next word's own first 15 ms (an onset can start a frame or two early) aren't looked at.
        if (qb..fb.saturating_sub(ONE_GO_ONSET_FRAMES).min(rms.len())).any(|f| {
            let (r, z) = frame_sound(&audio[f * n..(f * n + n).min(audio.len())]);
            r > loudest / 30.0 && z > 0.35
        }) {
            return Err("a \"t\" after the pause at a break");
        }
        let (s, e) = (qa * n, qb * n);
        cuts.push(if e - s > 2 * keep { (s + keep, e - keep) } else { ((s + e) / 2, (s + e) / 2) });
    }
    // In order and apart (regions are; a stray overlap would mean bad timing: said in parts then).
    if cuts.windows(2).all(|w| w[0].1 <= w[1].0) { Ok(cuts) } else { Err("breaks out of order") }
}

/// (0.23.9) Frames before the next word left out of `one_go_cuts`' burst check (its onset, 15 ms).
pub const ONE_GO_ONSET_FRAMES: usize = 3;

/// (0.23.9) A hissing sound (s, sh, f, th, z, h...), in espeak's IPA: `comma_cut` keeps its hiss; `one_go_cuts`
/// doesn't take a word's start with one for the comma's burst.
pub fn is_hissing(c: char) -> bool {
    "f\u{3b8}s\u{283}hx\u{e7}v\u{f0}z\u{292}".contains(c)
}

/// (0.24.1) The voiceless ones of those (f, th as in "think", s, sh, h...): a word starting with one, after a comma,
/// sends the sentence to parts (`one_go_cuts`).
pub fn is_voiceless_hiss(c: char) -> bool {
    "f\u{3b8}s\u{283}hx\u{e7}".contains(c)
}

// --- (0.23.7, stage 6c) Exact word events: each word's event where the model starts saying it ---
//
// The model's own times (`Sentence::id_starts`) say where each phoneme starts. Which phonemes are which word
// is found by saying each word on its own and lining those phonemes up against the sentence's (stage 6a,
// align.py): espeak's own word breaks can't be used, as it joins short words ("on the" is one) and turns
// numbers, money and smileys into several.

/// (0.23.7) Whether a phoneme counts when lining words up: stress marks, spaces and punctuation marks don't.
pub fn counts_as_phoneme(c: char) -> bool {
    !(c.is_whitespace() || matches!(c, '\u{2c8}' | '\u{2cc}' | ',' | ';' | ':' | '.' | '?' | '!'))
}

/// (0.23.7) Whether a word of the text is said at all: a letter, digit or a sign said as a word ("&", "%").
/// A dash or a lone mark isn't (its event goes with the next word that is).
pub fn says_something(word: &[u16]) -> bool {
    word.iter().any(|&u| {
        let c = char_of(u);
        c.is_alphanumeric() || matches!(c, '&' | '%' | '@' | '#' | '$' | '\u{a3}' | '\u{20ac}' | '+' | '=' | '\u{b0}' | '\u{a7}')
    })
}

/// (0.23.7) The words of a text given to the voice that say something, in order (as `words`, `says_something`).
pub fn said_words(text: &str) -> Vec<String> {
    let units: Vec<u16> = text.encode_utf16().collect();
    words(&units, 0, units.len()).into_iter().filter(|&(a, b)| says_something(&units[a..b]))
        .map(|(a, b)| String::from_utf16_lossy(&units[a..b])).collect()
}

/// (0.23.7) A longest common subsequence of `a` and `b`: for each `a[i]`, the `b` index it is matched to.
/// Matched pairs are in order in both. (Nothing matched when the two are too long to compare: over 4 million cells.)
pub fn lcs_matches(a: &[char], b: &[char]) -> Vec<Option<usize>> {
    let (n, m) = (a.len(), b.len());
    let mut out = vec![None; n];
    if n == 0 || m == 0 || (n + 1) * (m + 1) > 4_000_000 { return out; }
    let w = m + 1;
    // dp[i][j]: the longest common subsequence of a[i..] and b[j..].
    let mut dp = vec![0u16; (n + 1) * w];
    for i in (0..n).rev() {
        for j in (0..m).rev() {
            dp[i * w + j] = if a[i] == b[j] { dp[(i + 1) * w + j + 1] + 1 } else { dp[(i + 1) * w + j].max(dp[i * w + j + 1]) };
        }
    }
    let (mut i, mut j) = (0, 0);
    while i < n && j < m {
        if a[i] == b[j] {
            out[i] = Some(j);
            i += 1;
            j += 1;
        } else if dp[(i + 1) * w + j] >= dp[i * w + j + 1] {
            i += 1;
        } else {
            j += 1;
        }
    }
    out
}

/// (0.23.7) Where each word is in a sentence's phonemes. `words`: each word's phonemes, said on its own;
/// `phones`: the sentence's. Stress marks, spaces and punctuation marks are left out of both, the rest lined
/// up (`lcs_matches`), and each word gets the first and last of `phones` (indexes) its phonemes matched. None
/// for a word nothing of which matched (most often "a", said alone as the letter, "ay").
pub fn align_words(words: &[Vec<char>], phones: &[char]) -> Vec<Option<(usize, usize)>> {
    let at: Vec<usize> = (0..phones.len()).filter(|&i| counts_as_phoneme(phones[i])).collect();
    let b: Vec<char> = at.iter().map(|&i| phones[i]).collect();
    let mut a = Vec::new();
    let mut owner = Vec::new();
    for (k, word) in words.iter().enumerate() {
        for &c in word.iter().filter(|&&c| counts_as_phoneme(c)) {
            a.push(c);
            owner.push(k);
        }
    }
    let mut spans: Vec<Option<(usize, usize)>> = vec![None; words.len()];
    for (i, hit) in lcs_matches(&a, &b).into_iter().enumerate() {
        if let Some(j) = hit {
            let p = at[j];
            let span = &mut spans[owner[i]];
            *span = Some(span.map_or((p, p), |(first, _)| (first, p)));
        }
    }
    spans
}

/// (0.23.7) Each word's (start, end) in samples, from `spans` (those placed by `align_words`, as samples) and
/// `speech` (where the sound of all of them starts and ends). An unplaced word starts where the word before it
/// ends (in 6a's test sentences, nearly always right: "has | a | dog"); several unplaced in a row share the
/// stretch to the next placed word by their `weights`. Always in order.
pub fn place_words(spans: &[Option<(usize, usize)>], weights: &[f32], speech: (usize, usize)) -> Vec<(usize, usize)> {
    let mut placed: Vec<(usize, usize)> = Vec::with_capacity(spans.len());
    let mut i = 0;
    while i < spans.len() {
        let (prev_start, prev_end) = placed.last().copied().unwrap_or((speech.0, speech.0));
        if let Some((s, e)) = spans[i] {
            let s = s.max(prev_start);
            placed.push((s, e.max(s)));
            i += 1;
            continue;
        }
        let j = (i..spans.len()).find(|&k| spans[k].is_some()).unwrap_or(spans.len());
        let next = if j < spans.len() { spans[j].unwrap().0 } else { speech.1 };
        let from = prev_end.max(prev_start).min(next.max(prev_start));
        let to = next.max(from);
        if j - i == 1 {
            placed.push((from, to));
        } else {
            let total: f32 = weights[i..j].iter().sum::<f32>().max(1e-6);
            let mut before = 0f32;
            for k in i..j {
                let s = from + ((to - from) as f32 * before / total) as usize;
                before += weights[k];
                let e = from + ((to - from) as f32 * before / total) as usize;
                placed.push((s, e.max(s)));
            }
        }
        i = j;
    }
    placed
}

/// (0.23.7) Where each of the text's own words starts. `own`: per clause, each word's weight and whether it
/// `says_something`; `said`: per clause (the same clauses, as said: after pronunciation rules and money), the
/// said words' (start, end), those that say something. Clause by clause when there are as many clauses of
/// each (else the whole sentence as one): a clause with as many words each way gets each said word's start;
/// one where a rule changed the count ("lf" -> "looking for"), its words by weight over its said words. A word
/// that says nothing ("-") starts with the next word that does (or where the last one ended). None when
/// nothing was said.
pub fn own_word_starts(own: &[Vec<(f32, bool)>], said: &[Vec<(usize, usize)>]) -> Option<Vec<usize>> {
    let flat = |groups: &[Vec<(f32, bool)>]| vec![groups.concat()];
    let (own, said): (Vec<Vec<(f32, bool)>>, Vec<Vec<(usize, usize)>>) =
        if own.len() == said.len() && own.iter().zip(said).all(|(o, s)| !s.is_empty() || !o.iter().any(|w| w.1)) {
            (own.to_vec(), said.to_vec())
        } else {
            (flat(own), vec![said.concat()])
        };
    let end = said.iter().flatten().map(|w| w.1).max()?;
    let mut starts: Vec<Option<usize>> = Vec::new();
    for (words, heard) in own.iter().zip(&said) {
        let counted: Vec<f32> = words.iter().filter(|w| w.1).map(|w| w.0).collect();
        let mut at: Vec<usize> = if counted.len() == heard.len() {
            heard.iter().map(|w| w.0).collect()
        } else if counted.is_empty() {
            Vec::new()
        } else {
            let (a, b) = (heard[0].0, heard.iter().map(|w| w.1).max().unwrap_or(heard[0].0).max(heard[0].0));
            let total: f32 = counted.iter().sum::<f32>().max(1e-6);
            let mut before = 0f32;
            counted.iter().map(|w| {
                let s = a + ((b - a) as f32 * before / total) as usize;
                before += w;
                s
            }).collect()
        }.into_iter().rev().collect();
        for w in words {
            starts.push(if w.1 { at.pop() } else { None });
        }
    }
    // Words that say nothing: with the next that does.
    let mut next = end;
    let mut out = vec![0; starts.len()];
    for (k, s) in starts.iter().enumerate().rev() {
        if let Some(s) = s { next = *s; }
        out[k] = next;
    }
    // In order.
    for k in 1..out.len() { out[k] = out[k].max(out[k - 1]); }
    Some(out)
}

/// (0.23.7) A position in audio that was put out in pieces: `raw` is each piece's [from, to) in it, `out` each
/// piece's start and length as put out (after resampling, with gaps between). Inside a piece, in proportion;
/// before a piece (or in what was taken out before it), that piece's start; after the last, its end.
pub fn through_pieces(p: usize, raw: &[(usize, usize)], out: &[(usize, usize)]) -> usize {
    for (&(a, b), &(start, len)) in raw.iter().zip(out) {
        if p < a { return start; }
        if p < b { return start + ((p - a) as u64 * len as u64 / (b - a).max(1) as u64) as usize; }
    }
    out.last().map_or(0, |&(start, len)| start + len)
}

// --- (0.23.8) The comma's "t": some voices (Aru most) end a word before a comma with a "t", "d" or hiss ("sirt",
// "patience't"); a full stop doesn't, but falls like a sentence's end. So the comma version is kept (its intonation)
// and what comes after the word, inside the comma mark's own frames, is cut out (his choice, samples E, 15 Dec). ---

/// (0.23.8) How the word before a , ; or : ends, for `comma_cut`.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Ending {
    /// A vowel, r, l, m, n...: its own fade-out is kept; cut where a hiss or a rise (the "t") starts.
    Voiced,
    /// s, sh, f, th, z...: its own hiss is kept, cut at the first silence after it (the closure before a "t").
    Hissing,
    /// p, t, k, b, d, g: left alone (its own release could be cut).
    Plosive,
}

/// (0.23.8) How the word before `phonemes[mark]` (a , ; or :) ends: its last phoneme, stress marks, spaces, length
/// marks and combining marks passed over. None when there is no word before it.
pub fn ending_before(phonemes: &[char], mark: usize) -> Option<Ending> {
    let last = phonemes[..mark.min(phonemes.len())].iter().rev()
        .find(|&&c| !(c.is_whitespace() || matches!(c, '\u{2c8}' | '\u{2cc}' | '\u{2d0}' | '\u{2d1}' | '\u{300}'..='\u{36f}')))?;
    Some(if "ptkbdg\u{294}".contains(*last) {
        Ending::Plosive
    } else if is_hissing(*last) {
        Ending::Hissing
    } else if matches!(last, ',' | ';' | ':' | '.' | '!' | '?') {
        return None;
    } else {
        Ending::Voiced
    })
}

/// (0.23.8) A 5 ms frame's loudness (root mean square) and how often it crosses zero (0 to 1: a hiss is high).
fn frame_sound(f: &[f32]) -> (f32, f32) {
    let rms = (f.iter().map(|s| s * s).sum::<f32>() / f.len().max(1) as f32).sqrt();
    let sign = |x: f32| if x > 0.0 { 1 } else if x < 0.0 { -1 } else { 0 };
    let crossings = f.windows(2).filter(|w| sign(w[0]) != sign(w[1])).count();
    (rms, crossings as f32 / (f.len().max(2) - 1) as f32)
}

/// (0.23.8) Look no further than this past the comma mark's start.
pub const COMMA_CUT_REACH_MS: u32 = 150;
/// (0.23.8) The fade-out ending at the cut.
pub const COMMA_CUT_FADE_MS: u32 = 10;

/// (0.23.8) Where to cut a part said ending in a , ; or : (its mark's sound starting at `mark` in `audio`), so the
/// voice's "t" or hiss after the word goes and the word itself stays. From the mark on, in 5 ms frames (loudness
/// against the part's loudest): after a voiced ending, its fade-out and any silence are kept and the cut is where
/// something starts again (audible, and a hiss or twice the quietest so far); after a hissing one, at its first
/// silent frame (a fiftieth of the loudest). At most COMMA_CUT_REACH_MS on. None: nothing to cut (a plosive ending,
/// the audio ends first, or after a hiss nothing audible follows).
pub fn comma_cut(audio: &[f32], mark: usize, ending: Ending, sample_rate: u32) -> Option<usize> {
    if ending == Ending::Plosive || mark >= audio.len() { return None; }
    let n = (sample_rate * 5 / 1000).max(1) as usize;
    let loud = audio.iter().fold(0f32, |m, s| m.max(s.abs()));
    if loud <= 0.0 { return None; }
    let reach = mark + (sample_rate * COMMA_CUT_REACH_MS / 1000) as usize;
    let mut at = mark;
    let mut low = f32::MAX;
    while at + n <= audio.len() && at < reach {
        let (rms, zcr) = frame_sound(&audio[at..at + n]);
        let stop = match ending {
            Ending::Hissing => rms <= loud / 50.0,
            _ => {
                low = low.min(rms);
                rms > loud / 150.0 && (zcr > 0.3 || rms > 2.0 * low)
            }
        };
        if stop { break; }
        at += n;
    }
    match ending {
        // (A faint hiss below a fiftieth is still cut, as in his samples E.)
        Ending::Voiced => (at < audio.len()).then_some(at),
        _ => audio[at.min(audio.len())..].iter().any(|s| s.abs() > loud / 50.0).then_some(at),
    }
}

/// (0.23.8) `audio` faded out over `fade` samples up to `at`, and silent from there.
pub fn cut_after(audio: &mut [f32], at: usize, fade: usize) {
    let at = at.min(audio.len());
    let from = at.saturating_sub(fade);
    let len = (at - from).max(1) as f32;
    for (i, s) in audio[from..at].iter_mut().enumerate() { *s *= 1.0 - (i as f32 + 1.0) / len; }
    for s in &mut audio[at..] { *s = 0.0; }
}

/// (0.23.8) Whether a part's text ends in a , ; or : (closing quotes or brackets after it aside): the voice is given it
/// with that mark, so the comma's "t" can follow its last word.
pub fn ends_in_comma(text: &str) -> bool {
    text.trim_end().trim_end_matches(['"', '\'', '\u{201d}', '\u{2019}', ')', ']', '}', '\u{bb}']).ends_with([',', ';', ':'])
}

/// Silence written after the last thing a Speak call says, in milliseconds: the voice's audio ends on
/// the final phoneme's last sample, and audio devices and format converters often swallow the last few
/// ms of a stream, taking a quiet final "s" or "t" with them. Piper's own program adds 200 ms after
/// every sentence; this is added once, at the end.
pub const TAIL_MS: u32 = 150;

/// (0.23.5) Silence written before the first thing a Speak call says, in milliseconds: an audio device
/// (or the stream to it) starting up often swallows the first few ms, and Piper's own silence before the
/// first sound varies with Rhythm, sometimes almost none, so the start of the first word was cut (his
/// report: Reader, Jenny worst, Aru). Now what gets swallowed is this silence.
pub const HEAD_MS: u32 = 100;

/// The text as the voice should be given it: ending in a full stop when it ends in a letter or digit
/// (or a closing quote or bracket after one). A Piper voice says a sentence with no end mark more
/// abruptly, clipping its last sound, since the end mark is part of what it learned a sentence is.
/// Pieces ending in a comma, colon or the like are left alone: those marks give the voice its ending.
pub fn with_end_mark(text: &str) -> String {
    let trimmed = text.trim_end();
    let last = trimmed.chars().rev().find(|c| !matches!(c, '"' | '\'' | '\u{201d}' | '\u{2019}' | ')' | ']' | '}' | '\u{bb}'));
    match last {
        Some(c) if c.is_alphanumeric() => format!("{trimmed}."),
        _ => text.to_string(),
    }
}

/// Sums of money said as they are read aloud: "£150" as "150 pounds" (the voice, left to itself, says
/// "pound 150"). A £, $ or € with a number straight after it: "£1" is "1 pound", "£1.50" "1 pound 50",
/// "£0.99" "99 pence", "£2.05" "2 pounds and 5 pence", "$3.5m" and "$3.5 million" "3.5 million dollars".
pub fn money(text: &str) -> String {
    let chars: Vec<char> = text.chars().collect();
    let mut made = String::with_capacity(text.len() + 16);
    let mut i = 0;
    while i < chars.len() {
        let (one, many, small_one, small_many) = match chars[i] {
            '£' => ("pound", "pounds", "penny", "pence"),
            '$' => ("dollar", "dollars", "cent", "cents"),
            '€' => ("euro", "euros", "cent", "cents"),
            c => { made.push(c); i += 1; continue; }
        };
        let digit = |at: usize| chars.get(at).is_some_and(|c| c.is_ascii_digit());
        if !digit(i + 1) {
            made.push(chars[i]);
            i += 1;
            continue;
        }
        // The whole part (with its commas: "1,500"), then the part after a decimal point.
        let mut at = i + 1;
        let mut whole = String::new();
        while digit(at) || (chars.get(at) == Some(&',') && digit(at + 1)) {
            whole.push(chars[at]);
            at += 1;
        }
        let mut part = String::new();
        if chars.get(at) == Some(&'.') && digit(at + 1) {
            at += 1;
            while digit(at) {
                part.push(chars[at]);
                at += 1;
            }
        }
        // Thousands and millions: "k", "m", "bn" straight after, or the word after a space.
        let letters = |from: usize| -> String {
            chars[from.min(chars.len())..].iter().take_while(|c| c.is_alphabetic()).collect::<String>()
        };
        let short = letters(at);
        let mut scale = match short.to_lowercase().as_str() {
            "k" => "thousand", "m" | "mn" => "million", "b" | "bn" => "billion", "tn" => "trillion", _ => "",
        }.to_string();
        if !scale.is_empty() {
            at += short.chars().count();
        } else if chars.get(at) == Some(&' ') {
            let word = letters(at + 1);
            if matches!(word.to_lowercase().as_str(), "thousand" | "million" | "billion" | "trillion") {
                at += 1 + word.chars().count();
                scale = word;
            }
        }
        let is_one = whole.trim_start_matches('0') == "1";
        if !scale.is_empty() {
            made.push_str(&whole);
            if !part.is_empty() { made.push('.'); made.push_str(&part); }
            made.push_str(&format!(" {scale} {many}"));
        } else if part.len() == 2 {
            let small: u32 = part.parse().unwrap_or(0);
            let nothing = whole.chars().all(|c| c == '0' || c == ',');
            if nothing && small > 0 {
                made.push_str(&format!("{small} {}", if small == 1 { small_one } else { small_many }));
            } else {
                made.push_str(&format!("{whole} {}", if is_one { one } else { many }));
                if small >= 10 {
                    made.push_str(&format!(" {small}"));
                } else if small > 0 {
                    made.push_str(&format!(" and {small} {}", if small == 1 { small_one } else { small_many }));
                }
            }
        } else if !part.is_empty() {
            made.push_str(&format!("{whole}.{part} {many}"));
        } else {
            made.push_str(&format!("{whole} {}", if is_one { one } else { many }));
        }
        if chars.get(at).is_some_and(|c| c.is_alphanumeric()) { made.push(' '); }
        i = at;
    }
    made
}

/// The part of `audio` from just before its first sound to just after its last (sound: above a fiftieth
/// of its loudest), keeping `margin` samples of the silence on each side that is trimmed: where a
/// sentence is said in parts (a gap at its commas), the silence each part starts and ends with comes
/// off, so only the gap is added to the voice's own short pause. `head`/`tail`: which ends to trim.
#[allow(dead_code)] // (0.23.7: the engine uses trim_bounds)
pub fn trim_silence(audio: &[f32], head: bool, tail: bool, margin: usize) -> &[f32] {
    let (from, to) = trim_bounds(audio, head, tail, margin);
    &audio[from..to]
}

/// (0.23.7) What `trim_silence` keeps, as [from, to) in `audio`.
pub fn trim_bounds(audio: &[f32], head: bool, tail: bool, margin: usize) -> (usize, usize) {
    let loudest = audio.iter().fold(0f32, |m, s| m.max(s.abs()));
    if loudest <= 0.0 {
        return (0, audio.len());
    }
    let threshold = loudest / 50.0;
    let first = audio.iter().position(|s| s.abs() > threshold).unwrap_or(0);
    let last = audio.iter().rposition(|s| s.abs() > threshold).map(|p| p + 1).unwrap_or(audio.len());
    let from = if head { first.saturating_sub(margin) } else { 0 };
    let to = if tail { (last + margin).min(audio.len()) } else { audio.len() };
    (from, to.max(from))
}


/// A rule of the pronunciation dictionary: `from`, where it is found in text to be spoken, is said as
/// `to`. `whole`: only as whole words ("cat" not in "catalogue"); `case`: only with these capitals.
#[derive(Clone, Debug, PartialEq)]
pub struct Rule {
    pub from: Vec<char>,
    pub to: String,
    pub whole: bool,
    pub case: bool,
    /// (0.24.8, his ask) The voices it is for, as their tokens are named (`token_name`, small letters);
    /// empty: every voice.
    pub voices: Vec<String>,
}

/// The pronunciation dictionary for every voice: the program's `dictionary.txt`, a rule a line as
/// `on<TAB>whole<TAB>case<TAB>from<TAB>to[<TAB>voices]` (on: 1 or 0; whole: w, or p for parts of words
/// too; case: c to match capitals, or i; voices: the voice ids it is for, `key` or `key#speaker`, with
/// commas between, none or empty for every voice). Lines that aren't that are passed over.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Dictionary {
    /// The rules that are on, longest `from` first (so that the longest that fits is the one used).
    pub rules: Vec<Rule>,
}

/// A voice's language, from its model folder (named as Piper names voices: `en_GB-alba-medium`, or a
/// path ending in that): the letters before the first `_` or `-`, in small letters ("en", "de").
/// "en" when the name does not start with two or three letters and one of those marks.
pub fn language_of(model_dir: &str) -> String {
    let name = model_dir.trim_end_matches(['\\', '/']).rsplit(['\\', '/']).next().unwrap_or("");
    let letters: String = name.chars().take_while(|c| c.is_ascii_alphabetic()).collect();
    let marked = name[letters.len()..].starts_with(['_', '-']);
    if marked && (2..=3).contains(&letters.len()) { letters.to_ascii_lowercase() } else { "en".to_string() }
}

/// The file of a language's pronunciation rules: `dictionary.txt` for English (as before there were
/// other languages), `dictionary-de.txt` for German.
pub fn dictionary_file(language: &str) -> String {
    if language == "en" { "dictionary.txt".to_string() } else { format!("dictionary-{language}.txt") }
}

/// (0.24.8) The name of a voice's token for its id (`en_GB-alba-medium`, or `en_GB-vctk-medium#p225`
/// for a speaker), in small letters, as the installer and Config name it (Get-TokenName, TokenName):
/// `ModernVoices_` and the id, `#` as `_s`, anything but letters, digits, `_` and `-` as `_`.
pub fn token_name(id: &str) -> String {
    format!("ModernVoices_{}", id.trim().replace('#', "_s"))
        .chars()
        .map(|c| if c.is_ascii_alphanumeric() || c == '_' || c == '-' { c.to_ascii_lowercase() } else { '_' })
        .collect()
}

/// A character that is part of a word (for "whole words only").
fn in_word(c: char) -> bool {
    c.is_alphanumeric() || c == '_'
}

/// A character without its capital (one character for one, so that places in the text stay put).
fn lower(c: char) -> char {
    c.to_lowercase().next().unwrap_or(c)
}

impl Dictionary {
    pub fn read(text: &str) -> Dictionary {
        let mut rules = Vec::new();
        for line in text.lines() {
            let line = line.trim_start_matches('\u{feff}').trim_end_matches('\r');
            // A line `#off`: the whole list is switched off (its rules kept in the file).
            if line.trim() == "#off" {
                return Dictionary::default();
            }
            let parts: Vec<&str> = line.split('\t').collect();
            if parts.len() < 5 || parts[0] != "1" {
                continue;
            }
            let case = parts[2] == "c";
            let from: Vec<char> = parts[3].trim().chars().map(|c| if case { c } else { lower(c) }).collect();
            if from.is_empty() {
                continue;
            }
            let voices: Vec<String> = parts.get(5).map_or(Vec::new(), |list| {
                list.split(',').filter(|id| !id.trim().is_empty()).map(token_name).collect()
            });
            rules.push(Rule { from, to: parts[4].trim().to_string(), whole: parts[1] != "p", case, voices });
        }
        // Longest first; of the same length, one for chosen voices before one for every voice (so a voice's
        // own spelling wins over the general one). Stable: otherwise in the file's order.
        rules.sort_by(|a, b| b.from.len().cmp(&a.from.len()).then(a.voices.is_empty().cmp(&b.voices.is_empty())));
        Dictionary { rules }
    }

    /// (0.24.8) The rules a voice uses: those for every voice and those that name its token (`token`,
    /// the token's own name, any case).
    pub fn for_voice(&self, token: &str) -> Dictionary {
        let token = token.to_ascii_lowercase();
        Dictionary { rules: self.rules.iter().filter(|r| r.voices.is_empty() || r.voices.contains(&token)).cloned().collect() }
    }

    /// The text as it is to be said: in one pass, so a rule's result is not changed by another rule.
    pub fn apply(&self, text: &str) -> String {
        if self.rules.is_empty() {
            return text.to_string();
        }
        let chars: Vec<char> = text.chars().collect();
        let lowered: Vec<char> = chars.iter().map(|&c| lower(c)).collect();
        let mut out = String::with_capacity(text.len());
        let mut i = 0;
        'text: while i < chars.len() {
            for rule in &self.rules {
                let end = i + rule.from.len();
                if end > chars.len() {
                    continue;
                }
                let here = if rule.case { &chars[i..end] } else { &lowered[i..end] };
                if here != rule.from.as_slice() {
                    continue;
                }
                if rule.whole {
                    // An end of the rule that is a letter or digit must not be in the middle of a word.
                    let starts_in_word = in_word(chars[i]) && i > 0 && in_word(chars[i - 1]);
                    let ends_in_word = in_word(chars[end - 1]) && end < chars.len() && in_word(chars[end]);
                    if starts_in_word || ends_in_word {
                        continue;
                    }
                }
                out.push_str(&rule.to);
                i = end;
                continue 'text;
            }
            out.push(chars[i]);
            i += 1;
        }
        out
    }
}

/// (0.23.0, his ask) A dash that gets the comma pause, starting at text[i] in text[from..to): its length
/// in units, else 0. An em dash (or a run of them, or of two or more hyphens), with or without spaces
/// ("wait—no", "wait -- no"); an en dash or a hyphen only with a space each side ("wait - no"; not
/// "10–20" or "well-known").
pub fn dash_at(text: &[u16], i: usize, from: usize, to: usize) -> usize {
    let c = char_of(text[i]);
    if c == '\u{2014}' {
        return text[i..to].iter().take_while(|&&u| char_of(u) == '\u{2014}').count();
    }
    if c == '-' {
        let n = text[i..to].iter().take_while(|&&u| char_of(u) == '-').count();
        if n >= 2 {
            return n;
        }
    }
    if matches!(c, '-' | '\u{2013}') && i > from && is_space(text[i - 1]) && i + 1 < to && is_space(text[i + 1]) {
        return 1;
    }
    0
}

/// (0.23.0) The words of text[from..to) (as `words`), a word that a cut falls inside split there:
/// "wait—no" with a cut after the dash is "wait—" and "no". `cuts` in order.
pub fn split_words(text: &[u16], from: usize, to: usize, cuts: &[usize]) -> Vec<(usize, usize)> {
    let mut found = Vec::new();
    for (a, b) in words(text, from, to) {
        let mut s = a;
        for &c in cuts {
            if c > s && c < b {
                found.push((s, c));
                s = c;
            }
        }
        found.push((s, b));
    }
    found
}

fn peak(audio: &[f32]) -> f32 {
    audio.iter().fold(0f32, |m, s| m.max(s.abs()))
}

/// From the first to just after the last sound (above a fiftieth of the loudest), as `word_starts` has it.
fn voiced(audio: &[f32]) -> (usize, usize) {
    let threshold = peak(audio) / 50.0;
    let first = audio.iter().position(|s| s.abs() > threshold).unwrap_or(0);
    let last = audio.iter().rposition(|s| s.abs() > threshold).map(|p| p + 1).unwrap_or(audio.len());
    (first, last.max(first))
}

/// (0.23.0) About where the pause before each unit in `next` (indexes into `weights`) is in `audio`,
/// the voiced part shared out by weight as in `word_starts`: one weight before where that unit starts,
/// the middle of the pause that a , ; : or dash adds to the weight of the unit before it.
pub fn pause_points(audio: &[f32], weights: &[f32], next: &[usize]) -> Vec<usize> {
    let (first, last) = voiced(audio);
    let span = (last - first) as f32;
    let total = weights.iter().sum::<f32>().max(1.0);
    next.iter().map(|&n| {
        let before = weights[..n.min(weights.len())].iter().sum::<f32>() - 1.0;
        first + (span * before.max(0.0) / total) as usize
    }).collect()
}

/// (0.23.0) The voice's own pauses inside its sentence: stretches of `frame`-long frames whose loudest
/// sample is at most a fiftieth of the sentence's loudest (one louder frame alone inside counts as
/// quiet: a click), at least `min` samples long, between its first and last sound. In order, as
/// sample ranges, their ends taken to the sample.
pub fn quiet_runs(audio: &[f32], frame: usize, min: usize) -> Vec<(usize, usize)> {
    let loudest = peak(audio);
    if loudest <= 0.0 || frame == 0 {
        return Vec::new();
    }
    let floor = loudest / 50.0;
    let (first, last) = voiced(audio);
    let levels: Vec<f32> = audio[first..last].chunks(frame).map(peak).collect();
    let quiet: Vec<bool> = (0..levels.len())
        .map(|f| levels[f] <= floor || (f > 0 && f + 1 < levels.len() && levels[f - 1] <= floor && levels[f + 1] <= floor))
        .collect();
    let mut runs: Vec<(usize, usize)> = Vec::new();
    let mut f = 0;
    while f < quiet.len() {
        if !quiet[f] {
            f += 1;
            continue;
        }
        let fa = f;
        while f < quiet.len() && quiet[f] { f += 1; }
        let mut s = first + fa * frame;
        let mut e = (first + f * frame).min(last);
        while s > first && audio[s - 1].abs() <= floor { s -= 1; }
        while e < last && audio[e].abs() <= floor { e += 1; }
        match runs.last_mut() {
            Some(p) if s <= p.1 => p.1 = p.1.max(e),
            _ if e - s >= min => runs.push((s, e)),
            _ => {}
        }
    }
    runs
}

/// (0.23.0) Which of `runs` is the pause at each expected point (both in order): the in-order pairing
/// with the best total of (length - distance / 8), only within `reach` of the expected point, so a
/// longer pause wins over a stop consonant's short silence and nearness settles the rest. None: no run.
pub fn match_pauses(runs: &[(usize, usize)], expected: &[usize], reach: usize) -> Vec<Option<usize>> {
    let (n, m) = (expected.len(), runs.len());
    let score = |i: usize, j: usize| -> Option<f32> {
        let (a, b) = runs[j];
        let distance = ((a + b) / 2).abs_diff(expected[i]);
        (distance <= reach).then(|| (b - a) as f32 - distance as f32 / 8.0)
    };
    // best[i][j]: the best total for the points from i and the runs from j.
    let mut best = vec![vec![0f32; m + 1]; n + 1];
    for i in (0..n).rev() {
        for j in (0..=m).rev() {
            let mut v = best[i + 1][j];
            if j < m {
                v = v.max(best[i][j + 1]);
                if let Some(s) = score(i, j) {
                    v = v.max(s + best[i + 1][j + 1]);
                }
            }
            best[i][j] = v;
        }
    }
    let mut found = vec![None; n];
    let (mut i, mut j) = (0, 0);
    while i < n {
        if j < m {
            if score(i, j).is_some_and(|s| s + best[i + 1][j + 1] == best[i][j]) {
                found[i] = Some(j);
                i += 1;
                j += 1;
                continue;
            }
            if best[i][j + 1] == best[i][j] {
                j += 1;
                continue;
            }
        }
        i += 1;
    }
    found
}

/// (0.23.0) Where the quietest 4 frames are within `reach` of `at` (inside the voiced part): their
/// middle, and their level (the mean of the frames' loudest samples).
pub fn quietest_near(audio: &[f32], at: usize, reach: usize, frame: usize) -> Option<(usize, f32)> {
    let width = 4 * frame;
    let (first, last) = voiced(audio);
    if frame == 0 || last - first < width {
        return None;
    }
    let lo = at.saturating_sub(reach + width / 2).max(first);
    let hi = (at + reach).saturating_sub(width / 2).min(last - width);
    (lo..=hi.max(lo)).step_by(frame).filter(|&s| s + width <= last).map(|s| {
        let level = audio[s..s + width].chunks(frame).map(peak).sum::<f32>() / 4.0;
        (s + width / 2, level)
    }).min_by(|x, y| x.1.total_cmp(&y.1))
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Found {
    /// The voice's own pause: `from..to` is it.
    Clear,
    /// None found: the quietest point near where it should be (`from` == `to`).
    Quietest,
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Cut {
    pub from: usize,
    pub to: usize,
    pub found: Found,
}

/// (0.23.0, his ask) Where the comma pause goes for each expected point, in a sentence's audio said
/// `tempo` times as fast as the voice's normal: the voice's own pause there (quiet for 40 ms / tempo,
/// 20 to 60 ms, within 350 ms / tempo or a fifth of the sentence of the point), else the quietest point
/// within 150 ms / tempo if it is quiet enough (an eighth of the loudest), else none (no gap: better
/// than a cut word).
pub fn pause_cuts(audio: &[f32], expected: &[usize], sample_rate: u32, tempo: f32) -> Vec<Option<Cut>> {
    let tempo = tempo.clamp(0.3, 3.0);
    let raw = |ms: f32| (ms * sample_rate as f32 / 1000.0) as usize;
    let frame = raw(5.0).max(1);
    let min = raw((40.0 / tempo).clamp(20.0, 60.0));
    let runs = quiet_runs(audio, frame, min);
    let (first, last) = voiced(audio);
    let reach = raw(350.0 / tempo).max((last - first) / 5);
    let loudest = peak(audio);
    expected.iter().zip(match_pauses(&runs, expected, reach)).map(|(&at, run)| match run {
        Some(j) => Some(Cut { from: runs[j].0, to: runs[j].1, found: Found::Clear }),
        None => quietest_near(audio, at, raw(150.0 / tempo), frame)
            .filter(|&(_, level)| level <= loudest / 8.0)
            .map(|(at, _)| Cut { from: at, to: at, found: Found::Quietest }),
    }).collect()
}

/// (0.23.0) A change to a sentence's audio: `remove` samples at `at` taken out, `add` of silence put in;
/// `fade`: the 5 ms either side faded (where there was sound).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Edit {
    pub at: usize,
    pub remove: usize,
    pub add: usize,
    pub fade: bool,
}

/// (0.23.0, his ask: the pause is the set value) The change that makes the silence at `cut` exactly
/// `gap` samples: the voice's own pause shortened or lengthened (keeping up to 10 ms of each end, its
/// fade), or, where it had none, `gap` of silence at the quietest point.
pub fn edit_for(cut: &Cut, gap: usize, sample_rate: u32) -> Edit {
    match cut.found {
        Found::Clear => {
            let length = cut.to - cut.from;
            let keep = (sample_rate as usize / 100).min(length / 4).min(gap / 2);
            Edit { at: cut.from + keep, remove: length - 2 * keep, add: gap - 2 * keep, fade: false }
        }
        Found::Quietest => Edit { at: cut.from, remove: 0, add: gap, fade: true },
    }
}

/// `edits` in order, without those that overlap one before (or its fade-in, `fade` samples).
pub fn tidy(mut edits: Vec<Edit>, fade: usize) -> Vec<Edit> {
    edits.sort_by_key(|e| e.at);
    let mut kept: Vec<Edit> = Vec::new();
    for e in edits {
        let free = kept.last().map_or(0, |p| p.at + p.remove + if p.fade { fade } else { 0 });
        if e.at >= free {
            kept.push(e);
        }
    }
    kept
}

/// The audio with `edits` (from `tidy`, all within it) made.
pub fn set_pauses(audio: &[f32], edits: &[Edit], fade: usize) -> Vec<f32> {
    let mut made = Vec::with_capacity(audio.len() + edits.iter().map(|e| e.add).sum::<usize>());
    let mut at = 0;
    for e in edits {
        if e.at < at || e.at + e.remove > audio.len() {
            continue;
        }
        made.extend_from_slice(&audio[at..e.at]);
        if e.fade {
            let n = fade.min(e.at - at);
            let len = made.len();
            for k in 0..n {
                made[len - n + k] *= (n - 1 - k) as f32 / n as f32;
            }
        }
        made.resize(made.len() + e.add, 0.0);
        at = e.at + e.remove;
        if e.fade {
            let n = fade.min(audio.len() - at);
            for k in 0..n {
                made.push(audio[at + k] * k as f32 / n as f32);
            }
            at += n;
        }
    }
    made.extend_from_slice(&audio[at..]);
    made
}

/// Where position `p` of the audio is once `edits` (from `tidy`) are made: one in a stretch taken out
/// goes to just after the silence put in there.
pub fn moved(p: usize, edits: &[Edit]) -> usize {
    let mut shift = 0isize;
    for e in edits {
        if p < e.at {
            break;
        }
        if p < e.at + e.remove {
            return (e.at as isize + shift) as usize + e.add;
        }
        shift += e.add as isize - e.remove as isize;
    }
    (p as isize + shift) as usize
}

/// (0.23.0, NOT the comma work: words said on their own) espeak leaves these unstressed when one is the
/// whole sentence, and voices mumble them ("and" as "anl"). For an English voice, the sentence (after the
/// pronunciation rules) as a spelling espeak stresses, when it is one of them; checked with espeak-ng in
/// en-us and en-gb (ð is read as the "th" of "they"). Its marks around it stay; case doesn't matter.
pub fn lone_word_respelling(text: &str) -> Option<String> {
    let start = text.find(|c: char| c.is_alphanumeric())?;
    let end = text.char_indices().filter(|&(_, c)| c.is_alphanumeric()).last().map(|(i, c)| i + c.len_utf8())?;
    let word = &text[start..end];
    if !word.chars().all(char::is_alphabetic) || text[..start].chars().chain(text[end..].chars()).any(char::is_alphanumeric) {
        return None;
    }
    let said = match word.to_lowercase().as_str() {
        "an" => "ann", "the" => "thee", "and" => "andd", "or" => "ore", "if" => "iff", "as" => "azz",
        "at" => "att", "for" => "fore", "from" => "fromm", "of" => "ovv", "to" => "too", "with" => "withe",
        "than" => "\u{f0}an", "their" => "there", "they" => "\u{f0}ay", "he" => "hee", "she" => "shee",
        "her" => "hurr", "it" => "itt", "its" => "itts", "we" => "wee", "you" => "yoo", "your" => "yore",
        "am" => "amm", "is" => "izz", "are" => "arr", "was" => "wozz", "were" => "wurr",
        _ => return None,
    };
    Some(format!("{}{said}{}", &text[..start], &text[end..]))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn utf16(s: &str) -> Vec<u16> { s.encode_utf16().collect() }

    #[test]
    fn sums_of_money() {
        assert_eq!(money("It costs £150 a session."), "It costs 150 pounds a session.");
        assert_eq!(money("£1"), "1 pound");
        assert_eq!(money("£1,500"), "1,500 pounds");
        assert_eq!(money("£1.50"), "1 pound 50");
        assert_eq!(money("£12.99, or $20.00."), "12 pounds 99, or 20 dollars.");
        assert_eq!(money("£0.99"), "99 pence");
        assert_eq!(money("$0.01"), "1 cent");
        assert_eq!(money("£2.05"), "2 pounds and 5 pence");
        assert_eq!(money("€3.5"), "3.5 euros");
        assert_eq!(money("$3.5m"), "3.5 million dollars");
        assert_eq!(money("£2bn"), "2 billion pounds");
        assert_eq!(money("£40k."), "40 thousand pounds.");
        assert_eq!(money("$5 million more"), "5 million dollars more");
        assert_eq!(money("£5 more"), "5 pounds more");
        assert_eq!(money("£150."), "150 pounds.");
        assert_eq!(money("£5, then"), "5 pounds, then");
        assert_eq!(money("£5 Million"), "5 Million pounds");
        assert_eq!(money("£5 per month"), "5 pounds per month");
        assert_eq!(money("£5members"), "5 pounds members");
        assert_eq!(money("the £ sign, $x and 150"), "the £ sign, $x and 150");
        assert_eq!(money(""), "");
        // (A sum with pence is not cut in two as sentences.)
        let t = utf16("It was £1.50 then. Now £2.");
        assert_eq!(sentences(&t).len(), 2);
    }

    #[test]
    fn end_marks() {
        assert_eq!(with_end_mark("this is a test"), "this is a test.");
        assert_eq!(with_end_mark("a test "), "a test.");
        assert_eq!(with_end_mark("in 2026"), "in 2026.");
        assert_eq!(with_end_mark("he said \"test\""), "he said \"test\".");
        assert_eq!(with_end_mark("(a test)"), "(a test).");
        assert_eq!(with_end_mark("this is a test."), "this is a test.");
        assert_eq!(with_end_mark("Really?"), "Really?");
        assert_eq!(with_end_mark("first,"), "first,");
        assert_eq!(with_end_mark("note:"), "note:");
        assert_eq!(with_end_mark("Hello!\""), "Hello!\"");
        assert_eq!(with_end_mark("100%"), "100%");
        assert_eq!(with_end_mark(""), "");
    }
    fn texts(s: &str, ranges: &[(usize, usize)]) -> Vec<String> {
        let t = utf16(s);
        ranges.iter().map(|&(a, b)| String::from_utf16_lossy(&t[a..b])).collect()
    }

    #[test]
    fn splits_sentences() {
        // (0.22.1) An ellipsis does not end a sentence (its pause is made inside it).
        let e = "Well... I think so. Wait\u{2026} no. Stop...";
        let v = utf16(e);
        assert_eq!(texts(e, &sentences(&v)), ["Well... I think so.", "Wait\u{2026} no.", "Stop..."]);
        let c = "Wait... what? \"Stop\u{2026}\" she said, wait...what, and 3.5 or Mr. Smith.. here";
        let w = utf16(c);
        assert_eq!(texts(c, &clauses(&w, 0, w.len())), ["Wait...", "what? \"Stop\u{2026}\"", "she said,", "wait...", "what,", "and 3.5 or Mr. Smith.. here"]);
        assert!(ends_in_ellipsis(&w, 0, 7) && !ends_in_ellipsis(&w, 8, 13));
        let q = utf16("\"Stop\u{2026}\"");
        assert!(ends_in_ellipsis(&q, 0, q.len()));
        assert_eq!(ellipsis_at(&utf16("...."), 0), 4);
        assert_eq!(ellipsis_at(&utf16(".."), 0), 0);
        let s = "  Hello there. \"Is it?\" Yes!  Mr. Smith said 3.5 is fine...\nNew line  ";
        assert_eq!(texts(s, &sentences(&utf16(s))),
            ["Hello there.", "\"Is it?\"", "Yes!", "Mr.", "Smith said 3.5 is fine...", "New line"]);
        assert!(sentences(&utf16(" ... ?! ")).is_empty());
        assert_eq!(texts("no end", &sentences(&utf16("no end"))), ["no end"]);
    }

    #[test]
    fn cuts_long_sentences() {
        let long = "word, ".repeat(150);
        let found = sentences(&utf16(&long));
        assert!(found.len() > 1);
        assert!(found.iter().all(|&(a, b)| b - a <= LONGEST_SENTENCE + 1));
        let t = utf16(&long);
        assert!(found[..found.len() - 1].iter().all(|&(_, b)| t[b - 1] == b',' as u16));
    }

    #[test]
    fn finds_words() {
        let s = utf16("  Hi,  there  you. ");
        assert_eq!(texts("  Hi,  there  you. ", &words(&s, 0, s.len())), ["Hi,", "there", "you."]);
    }

    #[test]
    fn word_starts_cover_voiced_audio() {
        let mut audio = vec![0f32; 1000];
        for s in &mut audio[200..800] { *s = 0.5; }
        let starts = word_starts(&audio, &[1.0, 1.0, 2.0]);
        assert_eq!(starts, vec![200, 350, 500]);
        assert_eq!(word_starts(&[], &[1.0]), vec![0]);
    }

    #[test]
    fn voice_tags() {
        let tag = |s: &str| voice_tag(&utf16(s));
        assert_eq!(tag("mv:speed=120;pitch=2;volume=80"), Some(VoiceTag { speed: Some(120.0), pitch: Some(2.0), volume: Some(80.0), pause: None }));
        assert_eq!(tag(" MV: Pitch = -2 ; speed=150 "), Some(VoiceTag { speed: Some(150.0), pitch: Some(-2.0), volume: None, pause: None }));
        assert_eq!(tag("mv:"), Some(VoiceTag::default()));
        // Clamped to the ranges.
        assert_eq!(tag("mv:speed=300;pitch=9;volume=0"), Some(VoiceTag { speed: Some(200.0), pitch: Some(6.0), volume: Some(1.0), pause: None }));
        assert_eq!(tag("mv:speed=10;pitch=-9;volume=150"), Some(VoiceTag { speed: Some(25.0), pitch: Some(-6.0), volume: Some(100.0), pause: None }));
        // Unknown words and unreadable values are skipped.
        assert_eq!(tag("mv:rhythm=50;speed=abc;pitch=1.5;volume"), Some(VoiceTag { speed: None, pitch: Some(1.5), volume: None, pause: None }));
        assert_eq!(tag("mv:speed=NaN"), Some(VoiceTag::default()));
        // (0.26.2) The pause before the text after it.
        assert_eq!(tag("mv:pause=paragraph"), Some(VoiceTag { pause: Some(Gap::Paragraph), ..Default::default() }));
        assert_eq!(tag("mv:pitch=2; Pause = Sentence"), Some(VoiceTag { pitch: Some(2.0), pause: Some(Gap::Sentence), ..Default::default() }));
        assert_eq!(tag("mv:pause=long"), Some(VoiceTag::default()));
        // Not ours: a program's own bookmarks.
        assert_eq!(tag("7"), None);
        assert_eq!(tag("mvp"), None);
        assert_eq!(tag("m"), None);
        assert_eq!(tag("é:speed=1"), None);
        assert_eq!(tag(""), None);
    }

    #[test]
    fn bookmark_numbers() {
        assert_eq!(bookmark_number(&utf16("42")), 42);
        assert_eq!(bookmark_number(&utf16(" -7x")), -7);
        assert_eq!(bookmark_number(&utf16("Start")), 0);
    }

    #[test]
    fn loudness() {
        // A tone at 0.3: its level on the whole is 0.3 / sqrt(2), so its tops come to sqrt(2) / CREST of full.
        let quiet: Vec<f32> = (0..4096).map(|i| (i as f32 * 0.05).sin() * 0.3).collect();
        let loudest = |a: &[f32]| a.iter().fold(0f32, |m, s| m.max(s.abs()));
        let rms = |a: &[f32]| (a.iter().map(|s| s * s).sum::<f32>() / a.len() as f32).sqrt();
        assert!((speech_level(&quiet) - 0.3 / 2f32.sqrt()).abs() < 0.003);
        let tops = 2f32.sqrt() / CREST;
        let mut plain = quiet.clone();
        apply_loudness(&mut plain, 0.95, 1.0);
        assert!((loudest(&plain) - 0.95 * tops).abs() < 0.01, "{}", loudest(&plain));
        let mut boosted = quiet.clone();
        apply_loudness(&mut boosted, 0.95, 1.5);
        assert!((loudest(&boosted) - (tops * 1.5).tanh() * 0.95 / 1.5f32.tanh()).abs() < 0.01 && loudest(&boosted) < 0.85 * 0.95);
        assert!(rms(&boosted) > rms(&plain));
        // Half the Volume: half as loud.
        let mut half = quiet.clone();
        apply_loudness(&mut half, 0.475, 1.0);
        assert!((rms(&half) / rms(&plain) - 0.5).abs() < 1e-3);
        // As loud as each other, whatever the model made them: the same line at a tenth, and one with
        // a stray loud moment in it (which is eased under full, not let through or clipped).
        for boost in [1.0f32, 1.5] {
            let mut same = quiet.clone();
            apply_loudness(&mut same, 0.95, boost);
            let mut faint: Vec<f32> = quiet.iter().map(|s| s * 0.1).collect();
            apply_loudness(&mut faint, 0.95, boost);
            assert!((rms(&faint) / rms(&same) - 1.0).abs() < 1e-3);
            let mut spiked = quiet.clone();
            spiked[2000] = 0.9;
            spiked[2001] = -1.2;
            apply_loudness(&mut spiked, 0.95, boost);
            assert!((rms(&spiked[..1024]) / rms(&same[..1024]) - 1.0).abs() < 0.02, "{}", rms(&spiked[..1024]) / rms(&same[..1024]));
            assert!(loudest(&spiked) <= 0.95 + 1e-4 && loudest(&spiked) > 0.9);
            assert!(spiked[2000] > 0.6 && spiked[2001] < -0.9);
        }
        // Off, silence, nothing.
        let mut off = quiet.clone();
        apply_loudness(&mut off, 0.0, 2.0);
        assert_eq!(off, quiet);
        let mut silence = vec![0.001f32; 10];
        apply_loudness(&mut silence, 0.95, 1.0);
        assert!((silence[0] - 0.095).abs() < 1e-6);
        apply_loudness(&mut [], 0.95, 1.0);
        assert_eq!(speech_level(&[]), 0.0);
        // The louder half only: silence around the words does not count.
        let mut padded = vec![0f32; 4096];
        padded.extend(&quiet);
        assert!((speech_level(&padded) - speech_level(&quiet)).abs() < 0.003);
    }

    #[test]
    fn output() {
        assert_eq!(output_level(""), 1.0);
        assert_eq!(output_level(r#"{ "speed_percent": 100, "output_percent": 40 }"#), 0.4);
        assert_eq!(output_level(r#"{"output_percent": 0}"#), 0.0);
        assert_eq!(output_level(r#"{"output_percent": 250}"#), 1.0);
        let piece = [1000i16; 4];
        let mut out = [0i16; 4];
        scale_into(&piece, 1.0, 0.0, &mut out);
        assert_eq!(out, [1000, 750, 500, 250]);
        scale_into(&piece, 0.5, 0.5, &mut out);
        assert_eq!(out, [500; 4]);
        scale_into(&piece, 0.0, 0.0, &mut out);
        assert_eq!(out, [0; 4]);
    }

    #[test]
    fn own_settings_come_first() {
        // A voice's own settings file is read in front of its voice.json: what it sets wins, the rest
        // is the voice.json's.
        let own = r#"{ "loudness": { "peak": 0.5, "boost": 1 } }"#;
        let made = r#"{ "inference": { "length_scale": 1.1 }, "loudness": { "peak": 1, "boost": 1.5 } }"#;
        let both = format!("{own}\n{made}");
        assert_eq!(number(&both, "peak", 0.0), 0.5);
        assert_eq!(number(&both, "boost", 0.0), 1.0);
        assert_eq!(number(&both, "length_scale", 1.0), 1.1);
    }

    #[test]
    fn pause_offsets() {
        let own = r#"{ "pauses": { "own_pauses": 1, "sentence_add_ms": 200, "comma_add_ms": -40, "paragraph_add_ms": -2000 } }"#;
        let o = Pauses::offsets(own);
        assert_eq!(o, Pauses { sentence_ms: 200.0, comma_ms: -40.0, paragraph_ms: -2000.0 });
        let all = Pauses { sentence_ms: 500.0, comma_ms: 100.0, paragraph_ms: 1200.0 };
        // Added on, never below 0.
        assert_eq!(all.plus(o), Pauses { sentence_ms: 700.0, comma_ms: 60.0, paragraph_ms: 0.0 });
        // number() still refuses below 0; signed() takes it.
        assert_eq!(number(own, "comma_add_ms", 7.0), 7.0);
        assert_eq!(signed(own, "comma_add_ms", 7.0), -40.0);
    }

    #[test]
    fn speakers_own_settings() {
        let info = r#"{ "loudness": { "peak": 1, "boost": 1.5 },
  "inference": { "length_scale": 1 },
  "pauses": { "own_pauses": 0, "sentence_add_ms": 400, "comma_add_ms": 50, "paragraph_add_ms": 900 },
  "speaker_1": { "s_peak": 0.3, "s_boost": 2, "s_length_scale": 1.25, "s_own_pauses": 1, "s_sentence_add_ms": -300, "s_comma_add_ms": 0 },
  "speaker_12" : {"s_peak": 0.6, "s_own_pauses": 0},
  "speaker_3": { "s_length_scale": 0.8 }
}
{ "speakers": ["p239"], "loudness": { "peak": 0.9 } }"#;
        // The voice's own keys are still found first, never a speaker's.
        assert_eq!(number(info, "peak", 0.0), 1.0);
        assert_eq!(number(info, "length_scale", 0.0), 1.0);
        assert_eq!(number(info, "own_pauses", 9.0), 0.0);
        assert_eq!(signed(info, "sentence_add_ms", 0.0), 400.0);
        // Each speaker's block is its own: 1 is not 12.
        let one = speaker_block(info, 1);
        assert_eq!((number(one, "s_peak", 9.0), number(one, "s_boost", 9.0), number(one, "s_length_scale", 9.0)), (0.3, 2.0, 1.25));
        assert_eq!(number(speaker_block(info, 12), "s_peak", 9.0), 0.6);
        assert_eq!(number(speaker_block(info, 12), "s_boost", 9.0), 9.0);
        assert_eq!(number(speaker_block(info, 3), "s_length_scale", 9.0), 0.8);
        assert_eq!(speaker_block(info, 2), "");
        assert_eq!(speaker_block(info, 0), "");
        assert_eq!(speaker_block("", 0), "");
        assert_eq!(speaker_block(r#"{ "speaker_0": 5 }"#, 0), "");
        // Its pauses: its own (a gap it leaves out is the voice's), those for every voice, or as the voice has it.
        let voice = Pauses::offsets(info);
        assert_eq!(speaker_pauses(one, voice), Some(Some(Pauses { sentence_ms: -300.0, comma_ms: 0.0, paragraph_ms: 900.0 })));
        assert_eq!(speaker_pauses(speaker_block(info, 12), voice), Some(None));
        assert_eq!(speaker_pauses(speaker_block(info, 3), voice), None);
        assert_eq!(speaker_pauses("", voice), None);
    }

    #[test]
    fn numbers() {
        let j = r#"{ "inference": { "noise_scale": 0.667, "length_scale": 1.25 }, "loudness": { "peak": 0.9 } }"#;
        assert_eq!(number(j, "length_scale", 1.0), 1.25);
        assert_eq!(number(j, "peak", 0.0), 0.9);
        assert_eq!(number(j, "boost", 1.5), 1.5);
        assert_eq!(number(r#"{"peak": -1}"#, "peak", 0.5), 0.5);
    }

    #[test]
    fn pauses() {
        assert_eq!(Pauses::read(""), DEFAULT_PAUSES);
        let p = Pauses::read(r#"{ "pauses": { "sentence_ms": 750, "comma_ms": 200, "paragraph_ms": 1500 } }"#);
        assert_eq!(p, Pauses { sentence_ms: 750.0, comma_ms: 200.0, paragraph_ms: 1500.0 });
        assert_eq!(Pauses::read(r#"{"sentence_ms": 300}"#).paragraph_ms, 1200.0);
        // 600 ms at 22050 Hz: rate 0 all of it; faster, less; slower, more.
        assert_eq!(gap_samples(600.0, 1.0, 22050), 13230);
        let near = |got: usize, ms: f32| (got as f32 - ms * 22.05).abs() <= 2.0;
        assert!(near(gap_samples(600.0, 3f32.powf(0.2), 22050), 481.7));   // rate +2: 482 ms
        assert!(near(gap_samples(600.0, 3f32.powf(-0.2), 22050), 747.4));  // rate -2: 747 ms
        assert_eq!(gap_samples(0.0, 1.0, 22050), 0);
    }

    #[test]
    fn speed_for_every_voice() {
        assert_eq!(global_speed(""), 1.0);
        assert_eq!(global_speed("{\n  \"speed_percent\": 100,\n  \"pauses\": { \"sentence_ms\": 600 }\n}"), 1.0);
        assert_eq!(global_speed(r#"{"speed_percent": 900}"#), 2.0);
        assert_eq!(global_speed(r#"{"speed_percent": 10}"#), 0.25);
        // 600 ms at 120% and rate 0: 500 ms.
        assert_eq!(gap_samples(600.0, global_speed(r#"{"speed_percent": 120}"#), 22050), 11025);
    }

    #[test]
    fn paragraphs_and_clauses() {
        let s = utf16("One. Two.\nThree.");
        assert!(!line_break_between(&s, 4, 5));
        assert!(line_break_between(&s, 9, 10));
        let c = "Pulling in three, watch the patrol; it has 3,000 hit points: run.";
        let t = utf16(c);
        assert_eq!(texts(c, &clauses(&t, 0, t.len())),
            ["Pulling in three,", "watch the patrol;", "it has 3,000 hit points:", "run."]);
        let d = "Well, , then.";
        let u = utf16(d);
        assert_eq!(texts(d, &clauses(&u, 0, u.len())), ["Well,", ", then."]);
        let e = "No commas here.";
        let v = utf16(e);
        assert_eq!(texts(e, &clauses(&v, 0, v.len())), ["No commas here."]);
    }

    #[test]
    fn trims_silence() {
        let mut audio = vec![0f32; 1000];
        for s in &mut audio[300..600] { *s = 0.5; }
        assert_eq!(trim_silence(&audio, true, true, 40).len(), 380);      // 260..640
        assert_eq!(trim_silence(&audio, false, true, 40).len(), 640);     // 0..640
        assert_eq!(trim_silence(&audio, true, false, 40).len(), 740);     // 260..1000
        assert_eq!(trim_silence(&audio, false, false, 40).len(), 1000);
        assert_eq!(trim_silence(&[0f32; 10], true, true, 2).len(), 10);
    }

    #[test]
    fn dictionary_rules() {
        let d = Dictionary::read("1\tw\ti\tGIF\tjif\r\n1\tw\ti\tcat\tfeline\n0\tw\ti\tdog\thound\n1\tp\ti\tcolour\tcolor\n1\tw\tc\tUS\tU S\n\
            1\tw\ti\tNew York\tthe big apple\n1\tw\ti\tyork\tyork city\n# a note\n1\tw\ti\tC++\tC plus plus\n1\tw\ti\tNiamh\tNeev\n");
        assert_eq!(d.rules.len(), 8);
        // Whole words, any capitals; not inside other words; a rule that is off does nothing.
        assert_eq!(d.apply("A gif, a GIF and gifts for the Cat's catalogue dog."), "A jif, a jif and gifts for the feline's catalogue dog.");
        // Parts of words too.
        assert_eq!(d.apply("Colourful colours"), "colorful colors");
        // Capitals matched: "US" but not "us".
        assert_eq!(d.apply("US and us"), "U S and us");
        // The longest rule that fits is used, and a result is not changed again.
        assert_eq!(d.apply("new york, York."), "the big apple, york city.");
        // Rules that end in symbols; names.
        assert_eq!(d.apply("C++ and c++14, Niamh's."), "C plus plus and C plus plus14, Neev's.");
        assert_eq!(Dictionary::read("").apply("unchanged"), "unchanged");
        // A list switched off: none of its rules, wherever the line is.
        assert!(Dictionary::read("# comment\n#off\n1\tw\ti\tcat\tfeline\n").rules.is_empty());
        assert!(Dictionary::read("1\tw\ti\tcat\tfeline\n#off\n").rules.is_empty());
        assert_eq!(Dictionary::read("# off\n1\tw\ti\tcat\tfeline\n").rules.len(), 1);
    }

    #[test]
    fn rules_for_chosen_voices() {
        assert_eq!(token_name("en_GB-vctk-medium#p225"), "modernvoices_en_gb-vctk-medium_sp225");
        assert_eq!(token_name(" en_US-libritts_r-medium#12 "), "modernvoices_en_us-libritts_r-medium_s12");
        // Thx: "thanks" for every voice, "cheers" for Alba and VCTK p225 (whose own wins); cat: Alba's only;
        // an empty sixth column is every voice.
        let d = Dictionary::read("1\tw\ti\tthx\tthanks\t\n1\tw\ti\tthx\tcheers\ten_GB-alba-medium, en_GB-vctk-medium#p225\n\
                                  1\tw\ti\tcat\tfeline\ten_GB-alba-medium\n1\tw\ti\tdog\thound\t\n");
        let alba = d.for_voice("ModernVoices_en_GB-alba-medium");
        let p225 = d.for_voice("MODERNVOICES_EN_GB-VCTK-MEDIUM_SP225");
        let other = d.for_voice("ModernVoices_en_GB-vctk-medium_sp226");
        assert_eq!(alba.apply("thx cat dog"), "cheers feline hound");
        assert_eq!(p225.apply("thx cat dog"), "cheers cat hound");
        assert_eq!(other.apply("thx cat dog"), "thanks cat hound");
        assert_eq!(d.for_voice("").apply("thx cat"), "thanks cat");
    }

    #[test]
    fn variation_setting() {
        use Vary::{Expression as E, Rhythm as R};
        assert_eq!(variation("", E), 0.6);
        assert_eq!(variation("", R), 0.65);      // (0.24.0) 65% by default
        assert_eq!(variation(r#"{ "speed_percent": 100, "expression_percent": 100 }"#, E), 1.0);
        assert_eq!(variation(r#"{ "rhythm_percent": 0 }"#, R), 0.0);
        assert_eq!(variation(r#"{ "expression_percent": 400 }"#, E), 1.5);
        // (0.22.0) Each its own: one set, the other at its default.
        let split = r#"{ "expression_percent": 30 }"#;
        assert_eq!(variation(split, E), 0.3);
        assert_eq!(variation(split, R), 0.65);
        assert_eq!(variation(r#"{ "expression_percent": 0, "rhythm_percent": 120 }"#, E), 0.0);
        assert_eq!(variation(r#"{ "expression_percent": 0, "rhythm_percent": 120 }"#, R), 1.2);
        // A voice's own: only with its override on, and set.
        assert_eq!(own_variation(r#"{ "own_expression_percent": 120, "pauses": { "own_pauses": 1 } }"#, E), Some(1.2));
        assert_eq!(own_variation(r#"{ "own_rhythm_percent": 120, "pauses": { "own_pauses": 0 } }"#, R), None);
        assert_eq!(own_variation(r#"{ "pauses": { "own_pauses": 1 } }"#, E), None);
        assert_eq!(own_variation(r#"{ "own_rhythm_percent": 0, "pauses": { "own_pauses": 1 } }"#, R), Some(0.0));
        let own_split = r#"{ "pauses": { "own_pauses": 1 }, "own_rhythm_percent": 10 }"#;
        assert_eq!(own_variation(own_split, R), Some(0.1));
        assert_eq!(own_variation(own_split, E), None);
        // (The key for every voice is not found in a voice's own, nor the other way round.)
        assert_eq!(variation(r#"{ "own_expression_percent": 10 }"#, E), 0.6);
        assert_eq!(variation(r#"{ "own_rhythm_percent": 10 }"#, R), 0.65);
        assert_eq!(own_variation(r#"{ "pauses": { "own_pauses": 1 }, "expression_percent": 10 }"#, E), None);
        // A speaker's own (0.19.15): its block, ticked and set; unticked or not set: none; no block: the voice's.
        let several = r#"{ "pauses": { "own_pauses": 1 }, "own_expression_percent": 90, "own_rhythm_percent": 90,
  "speaker_2": { "s_own_pauses": 1, "s_own_expression_percent": 20, "s_own_rhythm_percent": 20 },
  "speaker_3": { "s_own_pauses": 0, "s_own_expression_percent": 20, "s_own_rhythm_percent": 20 },
  "speaker_4": { "s_own_pauses": 1 },
  "speaker_5": { "s_peak": 1 },
  "speaker_6": { "s_own_pauses": 1, "s_own_expression_percent": 40, "s_own_rhythm_percent": 70 } }"#;
        assert_eq!(speaker_variation(several, 2, E), Some(0.2));
        assert_eq!(speaker_variation(several, 2, R), Some(0.2));
        assert_eq!(speaker_variation(several, 3, E), None);
        assert_eq!(speaker_variation(several, 4, R), None);
        assert_eq!(speaker_variation(several, 5, E), Some(0.9));
        assert_eq!(speaker_variation(several, 7, R), Some(0.9));
        assert_eq!(speaker_variation(several, 6, E), Some(0.4));
        assert_eq!(speaker_variation(several, 6, R), Some(0.7));
        assert_eq!(speaker_variation("", 0, E), None);
        // (The voice's own key is not a speaker's, nor the other way round.)
        assert_eq!(own_variation(r#"{ "pauses": { "own_pauses": 1 }, "speaker_2": { "s_own_expression_percent": 20 } }"#, E), None);
        assert_eq!(own_variation(r#"{ "pauses": { "own_pauses": 1 }, "speaker_2": { "s_own_rhythm_percent": 20 } }"#, R), None);
    }

    #[test]
    fn languages_of_voices() {
        assert_eq!(language_of(r"C:\Program Files\Modern Voices\voices\en_GB-alba-medium"), "en");
        assert_eq!(language_of(r"C:\voices\de_DE-thorsten-medium\"), "de");
        assert_eq!(language_of("es_MX-claude-high"), "es");
        assert_eq!(language_of("PT_br-faber-medium"), "pt");
        assert_eq!(language_of("voices/something"), "en");
        assert_eq!(language_of(""), "en");
        assert_eq!(dictionary_file("en"), "dictionary.txt");
        assert_eq!(dictionary_file("de"), "dictionary-de.txt");
        assert!(Dictionary::read("not a rule\n1\tw\ti\t\tx\n").rules.is_empty());
    }

    // (0.23.0) Comma pauses inside one sentence's audio. 22050 Hz: 22.05 samples a ms.
    const HZ: u32 = 22050;
    fn ms(n: f32) -> usize { (n * HZ as f32 / 1000.0) as usize }
    fn tone(n: f32) -> Vec<f32> { (0..ms(n)).map(|i| 0.5 * (i as f32 * 0.07).sin().signum() * 0.9).collect() }
    fn hush(n: f32) -> Vec<f32> { vec![0.0; ms(n)] }
    fn join(parts: &[Vec<f32>]) -> Vec<f32> { parts.concat() }

    #[test]
    fn quoted_commas_split_clauses() {
        let s = "\"I don't know,\" he said, \"but I'll find out.\"";
        let t = utf16(s);
        assert_eq!(texts(s, &clauses(&t, 0, t.len())), ["\"I don't know,\"", "he said,", "\"but I'll find out.\""]);
        let s = "'Fine,' she said (quietly,) then left.";
        let t = utf16(s);
        assert_eq!(texts(s, &clauses(&t, 0, t.len())), ["'Fine,'", "she said (quietly,)", "then left."]);
        let s = "He said \"no,\"";
        let t = utf16(s);
        assert_eq!(clauses(&t, 0, t.len()).len(), 1);
        // (0.26.18) With a space after it, ? still ends the sentence; with none, it doesn't (a clause does instead).
        let q = "Who did this? Come on. Who did this?Come on.";
        let w = utf16(q);
        assert_eq!(texts(q, &sentences(&w)), ["Who did this?", "Come on.", "Who did this?Come on."]);
        let (a, b) = sentences(&w)[2];
        assert_eq!(texts(q, &clauses(&w, a, b)), ["Who did this?", "Come on."]);
    }

    #[test]
    fn one_go_text_and_breaks() {
        let go = |s: &str| { let t = utf16(s); one_go_text(&t, &clauses(&t, 0, t.len())) };
        assert_eq!(go("Hmm... let me think."), ("Hmm, let me think.".to_string(), vec![Break::Ellipsis]));
        assert_eq!(go("I was going to tell you\u{2014}but then I forgot."), ("I was going to tell you, but then I forgot.".to_string(), vec![Break::Comma]));
        assert_eq!(go("It was late - far too late - to turn back."), ("It was late, far too late, to turn back.".to_string(), vec![Break::Comma, Break::Comma]));
        assert_eq!(go("\"Wait...\" she whispered, \"do you hear it?\""), ("\"Wait,\" she whispered, \"do you hear it?\"".to_string(), vec![Break::Ellipsis, Break::Comma]));
        assert_eq!(go("Some fruits, e.g., apples, keep."), ("Some fruits, e.g., apples, keep.".to_string(), vec![Break::Comma, Break::Silent, Break::Comma]));
        assert_eq!(go("Yes, sir,"), ("Yes, sir.".to_string(), vec![Break::Comma]));
        assert_eq!(go("\"Yes, sir,\""), ("\"Yes, sir.\"".to_string(), vec![Break::Comma]));
        assert_eq!(go("Wait... what... no."), ("Wait, what, no.".to_string(), vec![Break::Ellipsis, Break::Ellipsis]));
        assert_eq!(go("No breaks here."), ("No breaks here.".to_string(), vec![]));
        // (0.26.18, his ask) ? or ! straight on to a word: its own intonation, the comma's pause.
        assert_eq!(go("Who did this?Come on, admit it."), ("Who did this? Come on, admit it.".to_string(), vec![Break::Comma, Break::Comma]));
        assert_eq!(go("Stop!\"No,\" he said."), ("Stop!\" No,\" he said.".to_string(), vec![Break::Comma, Break::Comma]));
        assert_eq!(go("Really?!Yes."), ("Really?! Yes.".to_string(), vec![Break::Comma]));
        assert_eq!(go("Who? 5?3 a?"), ("Who? 5?3 a?".to_string(), vec![]));
    }

    #[test]
    fn one_go_cuts_in_quiet_runs() {
        let sr = 22050u32;
        let ms = |m: usize| m * sr as usize / 1000;
        let tone = |m: usize| (0..ms(m)).map(|i| (i as f32 * 0.3).sin() * 0.5).collect::<Vec<f32>>();
        let quiet = |m: usize| vec![0.0f32; ms(m)];
        // word, 200 ms pause, word: the gap goes in the pause, 40 ms kept each side.
        let audio = [tone(300), quiet(200), tone(300)].concat();
        let cuts = one_go_cuts(&audio, &[(ms(290), ms(510), false)], sr).unwrap();
        assert_eq!(cuts.len(), 1);
        let (a, b) = cuts[0];
        assert!(a.abs_diff(ms(340)) <= ms(5) && b.abs_diff(ms(460)) <= ms(5), "{a} {b}");
        // a 60 ms pause: nothing taken out, the gap in its middle.
        let audio = [tone(300), quiet(60), tone(300)].concat();
        let (a, b) = one_go_cuts(&audio, &[(ms(295), ms(365), false)], sr).unwrap()[0];
        assert!(a == b && a.abs_diff(ms(330)) <= ms(5));
        // no quiet run (a hiss at the comma), or one under 20 ms: None (said in parts).
        let hiss: Vec<f32> = (0..ms(100)).map(|i| if i % 2 == 0 { 0.1 } else { -0.1 }).collect();
        let audio = [tone(300), hiss, tone(300)].concat();
        assert!(one_go_cuts(&audio, &[(ms(300), ms(400), false)], sr).is_err());
        let audio = [tone(300), quiet(12), tone(300)].concat();
        assert!(one_go_cuts(&audio, &[(ms(290), ms(320), false)], sr).is_err());
        // silence: None (nothing to measure against).
        assert!(one_go_cuts(&vec![0.0; ms(500)], &[(ms(100), ms(200), false)], sr).is_err());
        // (0.23.9) The comma's "t": a clean pause, then a burst before the next word: in parts. Unless the burst is in
        // the next word's first 15 ms (its onset). (0.24.1) A next word starting with a voiceless hiss: in parts, always.
        let burst: Vec<f32> = (0..ms(20)).map(|i| if i % 2 == 0 { 0.2 } else { -0.2 }).collect();
        let audio = [tone(300), quiet(100), burst.clone(), quiet(60), tone(300)].concat();
        assert_eq!(one_go_cuts(&audio, &[(ms(300), ms(480), false)], sr), Err("a \"t\" after the pause at a break"));
        assert_eq!(one_go_cuts(&audio, &[(ms(300), ms(480), true)], sr), Err("the next word starts with a hiss at a break"));
        let clean = [tone(300), quiet(160), tone(300)].concat();
        assert_eq!(one_go_cuts(&clean, &[(ms(300), ms(460), true)], sr), Err("the next word starts with a hiss at a break"));
        assert!(one_go_cuts(&clean, &[(ms(300), ms(460), false)], sr).is_ok());
        assert!(is_voiceless_hiss('f') && is_voiceless_hiss('\u{283}') && !is_voiceless_hiss('\u{f0}') && !is_voiceless_hiss('z'));
        let audio = [tone(300), quiet(100), burst[..ms(10)].to_vec(), tone(300)].concat();
        assert!(one_go_cuts(&audio, &[(ms(300), ms(410), false)], sr).is_ok());
    }

    #[test]
    fn dashes_split_clauses() {
        for s in ["wait\u{2014}no", "wait \u{2014} no", "wait -- no", "wait - no", "wait \u{2013} no", "wait--no"] {
            let t = utf16(s);
            assert_eq!(clauses(&t, 0, t.len()).len(), 2, "{s}");
        }
        for s in ["10\u{2013}20 of them", "a well-known one", "a (quiet) aside", "ends in a dash \u{2014}"] {
            let t = utf16(s);
            assert_eq!(clauses(&t, 0, t.len()).len(), 1, "{s}");
        }
        let s = "wait\u{2014}no, stop";
        let t = utf16(s);
        assert_eq!(texts(s, &clauses(&t, 0, t.len())), ["wait\u{2014}", "no,", "stop"]);
        assert_eq!(texts(s, &split_words(&t, 0, t.len(), &[5])), ["wait\u{2014}", "no,", "stop"]);
    }

    #[test]
    fn quiet_runs_find_the_pause() {
        let a = join(&[hush(100.0), tone(300.0), hush(120.0), tone(300.0), hush(100.0)]);
        let runs = quiet_runs(&a, ms(5.0), ms(40.0));
        assert_eq!(runs.len(), 1);
        assert!(runs[0].0.abs_diff(ms(400.0)) <= ms(5.0) && runs[0].1.abs_diff(ms(520.0)) <= ms(5.0), "{runs:?}");
        // Too short; then a lone click inside a pause doesn't split it; faint noise is quiet.
        assert!(quiet_runs(&join(&[tone(200.0), hush(15.0), tone(200.0)]), ms(5.0), ms(40.0)).is_empty());
        let mut b = join(&[tone(200.0), hush(120.0), tone(200.0)]);
        let click = ms(260.0);
        for s in &mut b[click..click + ms(3.0)] { *s = 0.5; }
        for s in &mut b[ms(205.0)..ms(250.0)] { *s = 0.002; }
        assert_eq!(quiet_runs(&b, ms(5.0), ms(40.0)).len(), 1);
        // A 30 ms pause counts at twice the speed, not at normal speed.
        let c = join(&[tone(200.0), hush(30.0), tone(200.0)]);
        assert_eq!(pause_cuts(&c, &[ms(215.0)], HZ, 2.0)[0].map(|c| c.found), Some(Found::Clear));
        assert_ne!(pause_cuts(&c, &[ms(215.0)], HZ, 1.0)[0].map(|c| c.found), Some(Found::Clear));
    }

    #[test]
    fn pauses_matched_in_order_longest_first() {
        // A "t" (60 ms) right at the expected point loses to the comma's 150 ms nearby.
        let runs = vec![(ms(300.0), ms(360.0)), (ms(600.0), ms(750.0))];
        assert_eq!(match_pauses(&runs, &[ms(330.0)], ms(350.0)), [Some(1)]);
        // Three pauses, expected points all early: each its own, in order.
        let runs = vec![(ms(300.0), ms(420.0)), (ms(800.0), ms(920.0)), (ms(1300.0), ms(1420.0))];
        assert_eq!(match_pauses(&runs, &[ms(250.0), ms(700.0), ms(1200.0)], ms(350.0)), [Some(0), Some(1), Some(2)]);
        // A dash's pause between two commas' (more pauses than breaks).
        let runs = vec![(ms(300.0), ms(450.0)), (ms(800.0), ms(940.0)), (ms(1300.0), ms(1450.0))];
        assert_eq!(match_pauses(&runs, &[ms(380.0), ms(1370.0)], ms(350.0)), [Some(0), Some(2)]);
        // Fewer: one stays without.
        let runs = vec![(ms(300.0), ms(420.0))];
        assert_eq!(match_pauses(&runs, &[ms(350.0), ms(1500.0)], ms(350.0)), [Some(0), None]);
    }

    #[test]
    fn fallback_quietest_or_none() {
        // No pause, but a dip to a tenth: cut there. Loud right through: no cut.
        let mut a = join(&[tone(300.0), tone(300.0)]);
        for s in &mut a[ms(290.0)..ms(315.0)] { *s *= 0.1; }
        let cut = pause_cuts(&a, &[ms(320.0)], HZ, 1.0)[0].unwrap();
        assert_eq!(cut.found, Found::Quietest);
        assert!(cut.from.abs_diff(ms(302.0)) <= ms(8.0), "{cut:?}");
        assert_eq!(pause_cuts(&tone(600.0), &[ms(300.0)], HZ, 1.0), [None]);
    }

    #[test]
    fn pauses_set_to_the_gap() {
        let a = join(&[tone(300.0), hush(150.0), tone(300.0)]);
        let fade = ms(5.0);
        for (own, want) in [(150.0, 100.0), (150.0, 300.0)] {
            let a = join(&[tone(300.0), hush(own), tone(300.0)]);
            let cut = pause_cuts(&a, &[ms(375.0)], HZ, 1.0)[0].unwrap();
            assert_eq!(cut.found, Found::Clear);
            let edits = tidy(vec![edit_for(&cut, ms(want), HZ)], fade);
            let made = set_pauses(&a, &edits, fade);
            let quiet = quiet_runs(&made, ms(5.0), ms(20.0));
            assert_eq!(quiet.len(), 1);
            assert!((quiet[0].1 - quiet[0].0).abs_diff(ms(want)) <= 2, "{own} -> {want}: {quiet:?}");
            assert_eq!(made.len() as isize, a.len() as isize + ms(want) as isize - (cut.to - cut.from) as isize);
            assert_eq!(&made[..ms(300.0)], &a[..ms(300.0)]);
            assert_eq!(&made[made.len() - ms(300.0)..], &a[a.len() - ms(300.0)..]);
            // A word start after the pause moves by the change; one before it doesn't.
            assert_eq!(moved(ms(100.0), &edits), ms(100.0));
            assert_eq!(moved(a.len() - ms(300.0), &edits), made.len() - ms(300.0));
        }
        assert_eq!(set_pauses(&a, &[], fade), a);
        // Quietest: silence put in, faded either side.
        let edit = Edit { at: ms(100.0), remove: 0, add: ms(100.0), fade: true };
        let t = tone(200.0);
        let made = set_pauses(&t, &[edit], fade);
        assert_eq!(made.len(), t.len() + ms(100.0));
        assert!(made[ms(100.0) - 1].abs() < 0.01 && made[ms(100.0)] == 0.0 && made[ms(200.0)].abs() < 0.01);
        assert_eq!(moved(ms(150.0), &[edit]), ms(250.0));
    }

    #[test]
    fn pause_points_before_the_next_part() {
        // Units weighing 4, 6 (with a comma's 2) and 4, sounding 0..1400: the pause before the third is 1
        // weight before it, at 900.
        let a = vec![0.5f32; 1400];
        assert_eq!(pause_points(&a, &[4.0, 6.0, 4.0], &[2]), [900]);
        assert!((gap_samples(100.0, 2.0, HZ) * 2).abs_diff(gap_samples(100.0, 1.0, HZ)) <= 1);
    }

    #[test]
    fn words_lined_up_with_the_sentence() {
        let ch = |s: &str| s.chars().collect::<Vec<char>>();
        // Plain LCS: in order, each matched once.
        let m = lcs_matches(&ch("abcd"), &ch("xaybzd"));
        assert_eq!(m, [Some(1), Some(3), None, Some(5)]);
        assert!(lcs_matches(&[], &ch("ab")).is_empty());
        // "on the" said as one espeak word ("ɒnðə"); each word alone lined up: stress marks, spaces, marks left out.
        // Sentence: "sit on the mat." -> sˈɪt ɒnðə mˈat.
        let sentence = ch("s\u{2c8}\u{26a}t \u{252}n\u{f0}\u{259} m\u{2c8}at.");
        let words = [ch("s\u{2c8}\u{26a}t"), ch("\u{2c8}\u{252}n"), ch("\u{f0}\u{259}"), ch("m\u{2c8}at.")];
        assert_eq!(align_words(&words, &sentence), [Some((0, 3)), Some((5, 6)), Some((7, 8)), Some((10, 13))]);
        // "a" alone is the letter ("ˈeɪ"); in the sentence "ɐ": not placed.
        let sentence = ch("h\u{2c8}az \u{250} d\u{2c8}\u{252}\u{261}.");
        let words = [ch("h\u{2c8}az"), ch("\u{2c8}e\u{26a}"), ch("d\u{2c8}\u{252}\u{261}.")];
        assert_eq!(align_words(&words, &sentence), [Some((0, 3)), None, Some((7, 10))]);
    }

    #[test]
    fn unplaced_words_between_their_neighbours() {
        // "has a dog": "a" from where "has" ends to where "dog" starts.
        let spans = [Some((100, 400)), None, Some((500, 900))];
        assert_eq!(place_words(&spans, &[4.0, 2.0, 4.0], (50, 950)), [(100, 400), (400, 500), (500, 900)]);
        // Two in a row share the stretch by weight; a first one starts with the speech.
        let spans = [None, Some((300, 400)), None, None, Some((1000, 1100))];
        let got = place_words(&spans, &[1.0, 1.0, 1.0, 3.0, 1.0], (100, 1200));
        assert_eq!(got, [(100, 300), (300, 400), (400, 550), (550, 1000), (1000, 1100)]);
        // A last one runs to the end of speech; never before the word before.
        assert_eq!(place_words(&[Some((300, 400)), None], &[1.0, 1.0], (0, 700)), [(300, 400), (400, 700)]);
        assert_eq!(place_words(&[Some((300, 400)), Some((250, 500))], &[1.0, 1.0], (0, 700)), [(300, 400), (300, 500)]);
    }

    #[test]
    fn own_words_mapped_to_said_words() {
        let w = |n: f32| (n, true);
        // As many words each way: each its said word's start, clause by clause.
        let own = vec![vec![w(5.0)], vec![w(2.0), w(6.0)]];
        let said = vec![vec![(100, 300)], vec![(500, 600), (650, 900)]];
        assert_eq!(own_word_starts(&own, &said), Some(vec![100, 500, 650]));
        // A rule made one word two ("lf" -> "looking for"): that clause by weight over its said words; the other exact.
        let own = vec![vec![w(3.0), w(3.0)], vec![w(4.0)]];
        let said = vec![vec![(100, 200), (200, 300), (300, 400)], vec![(600, 800)]];
        assert_eq!(own_word_starts(&own, &said), Some(vec![100, 250, 600]));
        // A dash says nothing: it starts with the next word; at the end, where the last ended.
        let own = vec![vec![w(5.0), (3.0, false)], vec![w(3.0), (1.0, false)]];
        let said = vec![vec![(100, 300)], vec![(400, 600)]];
        assert_eq!(own_word_starts(&own, &said), Some(vec![100, 400, 400, 600]));
        // Clauses that don't match (a rule added a comma): the whole sentence as one.
        let own = vec![vec![w(1.0), w(1.0), w(1.0)]];
        let said = vec![vec![(100, 200)], vec![(300, 400), (500, 600)]];
        assert_eq!(own_word_starts(&own, &said), Some(vec![100, 300, 500]));
        assert_eq!(own_word_starts(&[vec![w(1.0)]], &[vec![]]), None);
    }

    #[test]
    fn positions_through_cut_pieces() {
        // Pieces [0, 1000) and [1200, 2000) of the model's audio, resampled to half and put out with a 300 gap.
        let raw = [(0, 1000), (1200, 2000)];
        let out = [(0, 500), (800, 400)];
        assert_eq!(through_pieces(0, &raw, &out), 0);
        assert_eq!(through_pieces(600, &raw, &out), 300);
        assert_eq!(through_pieces(1100, &raw, &out), 800); // in what was taken out: the next piece's start
        assert_eq!(through_pieces(1600, &raw, &out), 1000);
        assert_eq!(through_pieces(5000, &raw, &out), 1200);
        // One piece, trimmed at its head (the parts path): before what was kept, its start.
        assert_eq!(through_pieces(10, &[(50, 450)], &[(7, 400)]), 7);
        assert_eq!(trim_bounds(&[0.0, 0.0, 0.5, 0.5, 0.0, 0.0], true, true, 1), (1, 5));
        assert_eq!(trim_bounds(&[0.0, 0.0, 0.5, 0.5, 0.0, 0.0], false, true, 0), (0, 4));
        assert!(says_something(&"&".encode_utf16().collect::<Vec<u16>>()));
        assert!(!says_something(&"\u{2014}".encode_utf16().collect::<Vec<u16>>()));
        // The pieces, joined, are one_go_text's text.
        let said: Vec<u16> = "Wait... what - no, \"fine,\" she said.".encode_utf16().collect();
        let parts = clauses(&said, 0, said.len());
        let (pieces, breaks) = one_go_pieces(&said, &parts);
        assert_eq!(pieces.len(), parts.len());
        assert_eq!(one_go_text(&said, &parts), (pieces.join(" "), breaks));
    }

    #[test]
    fn comma_burst_cut() {
        let ch = |s: &str| s.chars().collect::<Vec<char>>();
        // "sir," -> sˈɜː, ; "patience," -> pˈeɪʃəns, ; "stack," -> stˈak,
        assert_eq!(ending_before(&ch("s\u{2c8}\u{25c}\u{2d0}, "), 4), Some(Ending::Voiced));
        assert_eq!(ending_before(&ch("p\u{2c8}e\u{26a}\u{283}\u{259}ns, "), 8), Some(Ending::Hissing));
        assert_eq!(ending_before(&ch("st\u{2c8}ak, "), 5), Some(Ending::Plosive));
        assert_eq!(ending_before(&ch(", "), 0), None);
        assert!(ends_in_comma("Look sir,") && ends_in_comma("\"Fine,\" ") && ends_in_comma("a; ") && !ends_in_comma("sir.") && !ends_in_comma("wait-"));
        // A vowel fading out from the mark, silence, then a hissy burst (the "t"): the fade-out kept, cut at the burst.
        let vowel = |len: f32, amp: f32| (0..ms(len)).map(|i| amp * (i as f32 * 0.06).sin()).collect::<Vec<f32>>();
        let burst = |len: f32| (0..ms(len)).map(|i| if i % 2 == 0 { 0.2 } else { -0.2 }).collect::<Vec<f32>>();
        let mut a = vowel(300.0, 0.8);
        let mark = a.len();
        a.extend(vowel(20.0, 0.012)); // the fade-out, below a fiftieth but audible
        a.extend(hush(40.0));
        let t = a.len();
        a.extend(burst(30.0));
        a.extend(hush(50.0));
        let cut = comma_cut(&a, mark, Ending::Voiced, HZ).unwrap();
        assert!(cut.abs_diff(t) <= ms(5.0), "{cut} vs {t}");
        // Hissing: its own hiss kept up to the silence, then the burst dropped.
        let mut h = vowel(300.0, 0.8);
        let mark = h.len();
        h.extend(burst(40.0));
        let quiet = h.len();
        h.extend(hush(30.0));
        h.extend(burst(20.0));
        let cut = comma_cut(&h, mark, Ending::Hissing, HZ).unwrap();
        assert!(cut.abs_diff(quiet) <= ms(5.0), "{cut} vs {quiet}");
        // Silence to the end: only silence cut. A hiss with nothing after it: kept. A plosive: left alone.
        let mut plain = vowel(300.0, 0.8);
        let mark = plain.len();
        plain.extend(hush(100.0));
        assert!(comma_cut(&plain, mark, Ending::Voiced, HZ).is_none_or(|c| plain[c..].iter().all(|&s| s == 0.0)));
        let mut hiss = vowel(300.0, 0.8);
        let mark = hiss.len();
        hiss.extend(burst(40.0));
        hiss.extend(hush(60.0));
        assert_eq!(comma_cut(&hiss, mark, Ending::Hissing, HZ), None);
        assert_eq!(comma_cut(&a, mark, Ending::Plosive, HZ), None);
        // Faded out up to the cut, silent after.
        let mut b = vec![1.0f32; 100];
        cut_after(&mut b, 60, 10);
        assert!(b[49] == 1.0 && b[55] < 1.0 && b[59] < 0.11 && b[60..].iter().all(|&s| s == 0.0));
    }

    #[test]
    fn lone_words_respelled() {
        assert_eq!(lone_word_respelling("And."), Some("andd.".into()));
        assert_eq!(lone_word_respelling("\"they?\""), Some("\"\u{f0}ay?\"".into()));
        assert_eq!(lone_word_respelling("their"), Some("there".into()));
        assert_eq!(lone_word_respelling("and then"), None);
        assert_eq!(lone_word_respelling("Andy."), None);
        assert_eq!(lone_word_respelling("..."), None);
    }
}
