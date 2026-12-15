# Third-party notices

Modern Voices' speech engine (`modern_voices.dll`) is based on the Spoken Players
voicepack's engine (https://github.com/f-rolf/spoken-players-voicepack, GPL-3.0-or-later): the
notices below are that project's, and apply to this engine as they did to `spoken_voice.dll`.

The Spoken Players voice engine (`spoken_voice.dll`) and its installer are free software under the
GNU General Public License, version 3 or (at your option) any later version: [LICENSE](LICENSE).
They have to be: the engine has espeak-ng, which is GPL-3.0, built into it. Their complete source code:
https://github.com/f-rolf/spoken-players-voicepack

The engine is one DLL with the following built into it, each under its own license. The full texts are
in [licenses/](licenses) (and, installed, in `C:\Program Files\Spoken Players\licenses`).

## Built into the engine

| Component | License | Source |
|---|---|---|
| **espeak-ng** (text to phonemes, with **ucd-tools**), by Jonathan Duddington, Reece H. Dunn and the espeak-ng contributors | GPL-3.0-or-later ([LICENSE](LICENSE)) | https://github.com/espeak-ng/espeak-ng |
| **espeak-ng's data** (`engine/dist/espeak-ng-data`, installed beside the engine), as packaged by the sherpa-onnx project | GPL-3.0-or-later ([LICENSE](LICENSE)) | https://github.com/espeak-ng/espeak-ng, https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models |
| **sherpa-onnx** 1.13.8 (its prebuilt libraries, unmodified: they supply ONNX Runtime and espeak-ng; its speech synthesis runs the voices only when legacy voice generation is chosen in Settings), by Xiaomi Corporation and the k2-fsa contributors, with its Rust bindings (`sherpa-onnx`, `sherpa-onnx-sys`) | Apache-2.0 ([licenses/Apache-2.0.txt](licenses/Apache-2.0.txt)) | https://github.com/k2-fsa/sherpa-onnx |
| **ONNX Runtime** (runs the models), by Microsoft Corporation | MIT ([licenses/MIT-onnxruntime.txt](licenses/MIT-onnxruntime.txt)) | https://github.com/microsoft/onnxruntime |
| **piper-phonemize** (Piper's phonemes from espeak-ng), by Michael Hansen | MIT ([licenses/MIT-piper-phonemize.txt](licenses/MIT-piper-phonemize.txt)) | https://github.com/rhasspy/piper-phonemize |
| **kaldi-native-fbank**, **kaldi-decoder**, **kaldifst** (parts of sherpa-onnx's build), by Xiaomi Corporation and contributors | Apache-2.0 ([licenses/Apache-2.0.txt](licenses/Apache-2.0.txt)) | https://github.com/csukuangfj/kaldi-native-fbank, https://github.com/k2-fsa/kaldi-decoder, https://github.com/k2-fsa/kaldifst |
| **OpenFst** (in sherpa-onnx's build), by Google and contributors | Apache-2.0 ([licenses/Apache-2.0.txt](licenses/Apache-2.0.txt)) | https://www.openfst.org |
| **simple-sentencepiece** (in sherpa-onnx's build), by the k2-fsa contributors | Apache-2.0 ([licenses/Apache-2.0.txt](licenses/Apache-2.0.txt)) | https://github.com/pkufool/simple-sentencepiece |
| **KISS FFT** (in sherpa-onnx's build), by Mark Borgerding | BSD-3-Clause ([licenses/BSD-3-Clause-kissfft.txt](licenses/BSD-3-Clause-kissfft.txt)) | https://github.com/mborgerding/kissfft |
| **windows-rs** (`windows`, `windows-core` and their companion crates: the Windows and COM bindings), by Microsoft Corporation | MIT or Apache-2.0, used under MIT ([licenses/MIT-windows-rs.txt](licenses/MIT-windows-rs.txt)) | https://github.com/microsoft/windows-rs |
| `serde`, `serde_core`, `serde_json`, `itoa`, `memchr`, `zmij` (Rust crates used by the bindings); `unicode-normalization` and `tinyvec` (the engine's phonemes, since 0.23.2) | MIT or Apache-2.0 (memchr: Unlicense or MIT; tinyvec: Zlib, Apache-2.0 or MIT), used under MIT ([licenses/MIT-rust-crates.txt](licenses/MIT-rust-crates.txt)) | https://crates.io |
| The Rust standard library | MIT or Apache-2.0 | https://github.com/rust-lang/rust |

The C runtime is Microsoft's, linked statically as Visual Studio's license allows. The sherpa-onnx
libraries are the project's own prebuilt static release (`sherpa-onnx-v1.13.8-win-x64-static-MT-Release-lib`),
which the `sherpa-onnx-sys` crate downloads at the first build; the components above are what that
release is made of.

## Beside the Reader

Two libraries lie beside `ModernVoicesReader.exe` as files of their own, unchanged, and are loaded
only when they are needed. Neither is part of the engine. They are kept, unchanged, in this repository's
`third-party/reader` folder; `tools/Package.ps1` names where each came from and checks its SHA-256.

| Component | License | Source |
|---|---|---|
| **PdfPig** 0.1.8 (`UglyToad.PdfPig*.dll`: reads the text of PDFs), by UglyToad (Eliot Jones) and contributors | Apache-2.0 ([licenses/Apache-2.0.txt](licenses/Apache-2.0.txt)) | https://github.com/UglyToad/PdfPig |
| **LAME** 3.100 (`libmp3lame.64.dll`, `libmp3lame.32.dll`: makes MP3 files), by the LAME Project; these builds are RareWares', as distributed with NAudio.Lame | LGPL-2.0-or-later ([licenses/LGPL-2.0-lame.txt](licenses/LGPL-2.0-lame.txt)) | https://lame.sourceforge.io (source), https://www.rarewares.org/mp3-lame-libraries.php (builds), https://github.com/Corey-M/NAudio.Lame |

LAME is used as a separate library, as the LGPL allows: to use another build of it, replace the two
`libmp3lame` files in the Reader's folder.

## Not built into the engine

- **The voice models** are separate files the engine loads (`model.onnx`, `tokens.txt`, `voice.json`
  per race), published on their own, under their own terms. They are Piper (VITS) models.
- **The installer** is compiled by Inno Setup (https://jrsoftware.org/isinfo.php), whose license lets
  setups made with it be distributed freely.
- **The Spoken Players addon** is a separate program (on CurseForge): it talks to WoW, not to the engine.
