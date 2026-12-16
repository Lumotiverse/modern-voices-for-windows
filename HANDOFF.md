# Handoff: Modern Voices for Windows

For a fresh Claude session continuing this project. Read this first, then the code it points to.
Last updated at version 0.19.7 (12 Dec 2026). Model rule: say which model a batch suits BEFORE
starting; Opus-level work while he is on Fable: recommend switching and wait (he often answers
"build on Fable": then go ahead).

**Version:** he asked "0.14 or perhaps v1.0?"; I suggested 1.0.0 be a build with nothing new, once he has
used the current one for a few days. Ask/confirm before calling a build 1.0.

**Builds skip text-only pushes (12 Dec 2026):** build.yml has `paths-ignore` for HANDOFF.md, README.md,
VOICE-LICENCES.md and licences.yml: a push changing only those starts no build. LICENSE,
THIRD-PARTY-NOTICES.md, licenses/ and kit/README.txt are NOT ignored (they go in the kit). Other pushes
that need no build: put `[skip ci]` in the commit message. A build can always be run by hand (Actions,
build, Run workflow).
Do NOT push a change to build.yml while a build is running: its publish step then fails with "HTTP 403:
Resource not accessible by integration" (the token may not tag a commit whose workflow differs from main),
and re-runs keep failing. Fix: Actions, build, Run workflow on main (0.19.8 hit this on 12 Dec 2026).

**Run titles (14 Dec 2026, his ask):** a run started by hand has no commit message, so runs 236-243 were all
titled just "build". build.yml now has `run-name` and a `description` input: ALWAYS start a hand run with the
commit's message as its title, e.g. `gh workflow run build.yml --ref exact-gaps -f description="0.23.6: ..."`
(through the API: POST .../actions/workflows/build.yml/dispatches with `{"ref": ..., "inputs": {"description": ...}}`).
Left empty it reads "build (BRANCH, run by hand)". Pushes still show their commit message.

**The repo is public since 16 Nov 2026** (he made it so when private-repo Actions minutes ran out:
run #109 was refused for billing). Builds are free again. Anything pushed is visible to everyone.

## State for a new chat (16 Dec 2026, ~15:10): 0.26.19 RELEASED (run 49824978234, all tests pass; his ask 14:46); 0.26.18 RELEASED (his asks 14:35, see its section); 0.26.17 RELEASED. Before: 0.26.12 RELEASED (run 49707619109, all tests pass; his asks 03:06, see its section). Before: 0.26.11 RELEASED (run 49705303703: "Speaking: NAME" from the start), 0.26.10 RELEASED (HE CONFIRMED colours stay while reading, "web address"), 0.26.9 ... 0.26.5 RELEASED (0.26.5's kit test step took ~45 min, others ~10: watch for a hang).

## Older state (15 Dec 2026, small hours): FIRST read "NEXT for a new chat" below (merge with new default pauses comma 200 / sentence 600, and comma artifacts at other Expression/Rhythm values). Branch `exact-words` 0.23.10 BUILT, all tests pass, HE CONFIRMED Ryan HQ works and Aru sounds good (Ryan HQ and other older Piper exports load with the switch on; see its section) on 0.23.9, all tests pass (one-go sentences with a comma "t" after the pause go in parts; his "sir't" on 0.23.8) on 0.23.8 (the comma's "t" cut out, his samples E; see its section) on top of 0.23.7 (stage 6c, exact word events, run 248, all tests pass); kit = run 252's artifact (https://github.com/Lumotiverse/modern-voices-for-windows/actions/runs/49446361362). NOT merged; main is 0.23.6 RELEASED (exact-gaps merged by his OK, fast-forward; release run 245). Next: his listening on Windows (Aru's commas with the switch file on) and watching the Reader's highlighting (6d), then merge exact-words. Before that: 0.23.6 (stage 6b) built (run 244); HIS LISTENING: both Aru and Jenny work; Jenny sounds better than before, Aru the same (expected: most of its sentences fall back to parts). Run titles fixed (build.yml `run-name`, see the top). Before that: branch `exact-timing` 0.23.5 RELEASED from main (exact-timing merged, fast-forward; switch off by default), he confirmed the cut-off first word fixed (100 ms lead-in; see its section). FLAKY TEST: "an ellipsis pauses three times the comma pause" failed again on main's first try (150 ms, 300 wanted; 2nd time, after 0.23.2's), passed on re-running the failed job; always exactly 150: worth finding why, 0.23.4 built, all tests pass (stage 4c done; his listening: own run sounds the same as sherpa; next: merge), 0.23.3 built, all tests pass (stage 4b), 0.23.2 built, all tests pass (stage 4a done: onnxruntime and espeak reached in 64- and 32-bit), 0.23.1 built (comma splitting back; see its section), 0.23.0 built (one go per sentence, exact comma pauses, dashes, lone words stressed; see its section; ask how it sounds), 0.22.2 built (Speed & Pauses tidied, Preview text.txt), 0.22.1 delivered (Rhythm default 100% and first; ellipsis = 3x comma pause), 0.22.0 delivered (Voice variation split into Expression and Rhythm), 0.21.4 delivered (Reader: nickname shown with accent), 0.21.3 delivered (the message once per start, his ask), 0.21.2 delivered (his tray wording, Instant read copy in the icon's menu, the message in the corner), 0.21.1 delivered (the Reader closes to the notification area; see its section; ask how it went), 0.20.10 built (nickname checks at his chosen moments, no timers), 0.20.9 delivered, 0.20.7 delivered (Reader warm-up, log split). The slow opens: his thousands of installed fonts (he agrees; no font manager), see 0.20.7 and 0.20.8, 0.20.6 delivered (Opening the Reader window + Reader start-up log), 0.20.5 delivered (his ask: a blank line before the installer's "Please wait..." after "testing each voice through Windows' speech API"), 0.20.4 delivered (columns, Preview position, double-click reset; see its section), 0.20.3 delivered (row-change flashes, see its section; ask if gone), 0.20.2 delivered (he asked for darker greyed sliders: Fade 0.4 -> 0.3), 0.20.1 delivered (slider light flash, see its section; ask if it is gone), 0.20.0 delivered (greyed sliders faded), 0.19.15 built (own Voice variation; ask how it went), 0.19.14 delivered (10 ms steps), 0.19.13 delivered (pause offsets, see its section), 0.19.12 delivered, 0.19.11 confirmed working, 0.19.10 released, 0.19.9 released, 0.19.8 released, 0.19.7 delivered (see its section), 0.19.3-0.19.6 too, 0.19.2 too, 0.19.0/0.19.1 confirmed working, 0.18.22-0.18.24 too; 0.18.21 delivered, see its section, 0.18.20's, 0.18.19's and 0.18.17's (the settings-folder bug); older notes below

## State for a new chat (19 Nov 2026, afternoon)

**He confirmed 0.18.11 is good.** 0.18.12 (job A without the MP3s, on Opus 5.5) and 0.18.13 (job B,
per-speaker settings, on Fable) are built: see their sections. Still to do: the language MP3s (job A's
section 1, waiting for his recordings; it will be 0.18.14 or later). Ask how 0.18.12 and 0.18.13 went. 0.18.2 to 0.18.11 were all built on Opus 5.5 in one long chat and
delivered (each zip sent); he has been trying them as they came (he hit 0.18.2's start-up crash, fixed in
0.18.3, and corrected 0.18.9's Amplify default in 0.18.10).
What changed across them, newest first, is in the sections below; the main things a new chat should know:
- Voice manager list: Accent and Gender columns, sorting by heading (both lists), columns that can be
  dragged (all kept in HKCU), a right-click menu; gender is written to Windows by the elevated helper.
- Add or remove voices: a voice's name plays its sample (one speaker); ticking a voice of several speakers
  ticks them all (more than two: it asks, "Select all" / "Choose").
- Layout: the section outlines are centred on the page; the default voice box, the preview box, the bottom
  message and (0.18.11) the first tab all line up with things below them; the bottom message fades.
- Loudness: the per-voice slider is "Amplify" ("off (default)" at 0, MAX at 100, the default 100); Boost up
  to 2.5x; output volume 50% on a new install.
Ideas still on the shelf: see "Ideas" (the pronunciation ignore list is dropped: a rule with "Say it as"
empty does it).

## PLANNED: Reader voice tags and script lines (his spec, 15 Dec 2026 17:23; NOT BUILT, wait for his go)

Purpose: write a conversation in the Reader and have the voices (and their settings) change automatically.
Model: first thought Fable to plan; with only speed/pitch/volume (no engine change), Opus 5.5 in careful stages (it
touches the Reader's speaking loop, highlighting, play-from-position and MP3 saving: the parts that break quietly).
All his decisions are below: ready to build when he says go. Tell him the model before starting.

### What he asked for
1. Script lines, each with its own tick on Config's Settings page (Reader section), BOTH ON BY DEFAULT:
   - `alba: text` : a line starting with a voice's name and a colon is spoken by that voice.
   - `nickname: text` : the same with a nickname (he renames voices' nicknames to match names already in a script).
2. Tags in curly braces, ALWAYS ON (no tick), settings inside the same tag, in any order:
   `{alba}`  `{nickname}`  `{alba pitch 1}`  `{alba pitch -2 speed 120}`  `{alba speed 120 pitch 3}`
3. Settings and their ranges:
   - speed 25-200 (%)          - pitch -6 to 6 (semitones)      - volume 1-100 (%: the voice's master volume,
   - sentence 0-2000 (ms)      - comma 0-1000 (ms)              the slider at the top of the Voice Modifier)
   - paragraph 0-3000 (ms)     - rhythm 0-150 (%)               - expression 0-100 (%)

### Guard rails (agreed in discussion)
- Only a tag/line naming a voice or nickname the person has, or a known setting word, counts. Anything else
  (`{whatever}`, `a<b`, "Note: ...") is read as text, unchanged. (Curly braces chosen because ordinary prose almost
  never uses them; <> [] / clash with web pages, code, maths, editorial notes, paths.)
- Tags only in the Reader's text box, NOT in "Instantly read on copy" (copied text must not switch voices).
- Tags and the "alba:" prefixes are not spoken and not highlighted (perhaps shown grey).

### How (suggested in discussion)
- The Reader splits the text at each tag/script line and speaks each piece with its own voice and settings, keeping
  each piece's offsets into the box: highlighting, play from the cursor and MP3 saving keep working. Each voice change
  starts a fresh model run (each speaker starts their line from their own natural pitch: wanted for dialogue, see the
  Cori findings). Not SAPI XML for the whole text (offsets get hard), though the plumbing exists.
- Existing plumbing: a program's SAPI pitch reaches the engine as 1 unit = 1 semitone (`run.pitch`, clamped +-6, plus
  the voice's own Pitch, +-12 in all); SAPI rate/volume/silence too (`parts()` in lib.rs). Per-piece voice settings
  that SAPI has no channel for (rhythm, expression, the pauses, master volume) need a way in: e.g. the Reader passing
  overrides the engine reads for that piece (to design: a bookmark-style marker, a temp per-process override, ...).

### His answers (15 Dec 17:34)
- Values REPLACE the voice's own settings (absolute): speed 120 = Dictation speed 120% for that stretch; pitch in
  semitones from the voice's normal.
- Names in {} and before ":" match the name AS SHOWN IN THE READER'S VOICE LIST, without the accent: "Aru 05
  (British)" is `{aru 05}` / `aru 05:` (his example is lower case: match ignoring case). Or a nickname. NOT `{aru 5}`.
  Names can have spaces and digits, so parse by the longest voice name/nickname the tag starts with, then settings.
- A voice set by a tag or script line STAYS (not just to the end of its line) until: another tag/script line
  changes it, the voice is chosen in the Reader's dropdown, or the Reader restarts.
- FIRST VERSION: speed, pitch and volume only. Rhythm, expression and the sentence/comma/paragraph pauses are
  possible additions later (they need a new way into the engine per piece of text, see "How" above).
- Volume 1-100 (his yes, 17:39): through SAPI's own volume channel, which already reaches the engine (`run.volume`):
  it scales the voice down from its master level (the Voice Modifier's top slider), never above it. Not the master
  slider itself.
- A voice change resets speed, pitch and volume to that voice's normal; a bare `{alba}` puts her back to normal.
- Out-of-range values are clamped to the range (pitch 9 -> 6, speed 300 -> 200).
- Reading from the cursor (or a later Read) part-way through: the last tag/script line before that point applies.
- The Reader's speed slider MULTIPLIES a tag's speed (his reason: to speed the whole script up, raise the Reader's
  slider). E.g. tag speed 120 with the Reader at 150% = 180%.
- So with the engine untouched (speed, pitch and volume all have SAPI channels), the job is all in the Reader:
  Opus 5.5 can likely build it in careful stages (told him; Fable no longer clearly needed).

## 0.26.19 (16 Dec 2026, main): ? or ! straight on to a word: its intonation, the comma's pause (Opus 5.5)

His ask (14:46): "who did this?Come on, admit it" reads "who did this?" (comma pause) "Come on," (comma pause) "admit it".
With a space after the mark it ends the sentence as before (sentence pause). Engine: `clauses` (text.rs) cuts after a ? or !
(and any more ?/! and closing quotes) that follows a letter and is followed straight by a letter; one_go_pieces then joins the
parts with a space and a Break::Comma. Tests in splits_sentences and one_go_text_and_breaks. (Digits either side don't count:
"5?3".) The engine's tests can't run in the cloud workspace (sherpa-onnx's download fails TLS); CI runs them.

## 0.26.18 (16 Dec 2026, main): voices by number ({voice1}, voice2:); tag colour rows shaded for contrast (Opus 5.5)

His asks (14:35):
- {voice1} / voice 12: etc.: Script.NumberNames adds "Voice N" names (N = place in the Reader's list, from 1, ours then
  others, alphabetical), ordinary names so the "script lines with voice names" switch covers voiceN:. README says so.
- Config's tag colour list: a colour with contrast under 2.5:1 against the box gets a light grey (225) row behind dark words or
  a dark grey (45) behind light ones (TagRowBack, WCAG luminance), in the list and the box.
- Nickname script lines ("name:") not working: SETTLED, his "Script lines with nicknames" box was unticked (defaults are on in
  both programs); no fix.

## 0.26.17 (16 Dec 2026, main): tag colours listed in their own colours; the colour + 1 px down (Opus 5.5)

His asks (14:12): the + back down 1 px (DrawPlusMinus keeps only the left nudge). TagColourBox is OwnerDrawFixed
(DrawTagColourItem): each row's words in TagItemColour (Green = ConfigForm.TagGreen #03F20F as the Reader's, Grey = the
palette's Muted, his own = the hex), in the list and the closed box; the highlighted row gets a light shade of the text colour
behind it. Test: the custom-colours check also checks those colours.

## 0.26.16 (16 Dec 2026, main): Config's preview says "Generating voice..." then "Speaking: NAME" (Opus 5.5)

His ask (06:24): as in the Reader. A preview is a second copy of Config (--speak), which loads the voice afresh each time, so
StartPreview shows ConfigForm.GeneratingText at once (ShowPreviewLine, with Refresh). The copy writes "speaking" to its output
at its first SpeakProgress (its SynchronizationContext set to a plain one so events reach the thread pool during the
synchronous Speak); StartSpeaker(..., watch: true) redirects and reads it; the line then says "Speaking: " + the voice name.
The line doesn't fade while previewLine (StatusFadeTick), is cleared by StopPreview/PreviewEnded, and any other message
replaces it (TextChanged clears previewLine). Test: a row's speaker shows the message at once, then "Speaking: ...", cleared
when stopped.

## 0.26.15 (16 Dec 2026, main): "Generating voice..." drawn before a voice loads; installer's "Please wait..." under the font note (Opus 5.5)

His find (05:54): 0.26.14 showed nothing during the pause at the start. Cause: System.Speech's SelectVoice creates the engine
on the calling (window's) thread, and the engine loads its model in SetObjectToken, so the window is frozen during the load:
the 250 ms timer can't tick and the label can't redraw. Now SpeakSegment, for a Modern Voice not in `loadedVoices` (voices this
Reader has spoken with, or loaded ahead in Preload), puts "Generating voice..." and calls statusLabel.Refresh() BEFORE SayPiece.
The timers stay for the generating after the load. (A guess: the engine can drop an unused model, so a voice counted as loaded
may load again with no message.) Installer: "Please wait..." now comes after the yellow font note (by hand), with no blank line
of its own then (the note ends with one); Repair/Apply changes keep the blank line before it.

## 0.26.14 (16 Dec 2026, main): "Generating voice..." only for a real wait (Opus 5.5)

His note (05:20): preloading works; the wait he means is a first voice not yet loaded (e.g. the Reader opened with saved
text starting with a tag). So the first piece too shows the message only after FirstWaitMs (250 ms) with no word (the line
empty until then), so a quick start doesn't flash it. Test: the line just after Play may be empty, the message or the name.

## 0.26.13 (16 Dec 2026, main): "Generating voice..." until the voice speaks; the colour + nudged (Opus 5.5)

His asks (05:17): while a voice loads/generates after Play, the bottom line says "Generating voice..." (MainForm.GeneratingText)
until the piece's first word event (OnProgress -> VoiceHeard), then "Speaking: NAME". At once for the first piece; for a later
voice only if no word comes within 500 ms (LaterWaitMs; the last voice stays named meanwhile, so quick changes don't flicker).
VoicesNamed records only "Speaking: ..." lines; the test now accepts either line just after Play. Config's + is drawn Px(1)
left and up of centre (DrawPlusMinus); the - is unchanged.

## 0.26.12 (16 Dec 2026, main): + and - drawn bold and centred; two Settings rows start where the ticks' words do (Opus 5.5)

His asks (03:06): the colour + and - sat low and thin: now drawn (DrawPlusMinus: bars Px(3) thick, half the button's
side, centred; dimmed when greyed). "Colour of voice tags" and "When the Reader closes with text in it" (with their
controls after them) start at NoteIndent (Px(20)), where the ticks' words and their notes start. Self-test: both labels'
left = a tick's cell left + NoteIndent, and the dropdown after the label.

## 0.26.11 (16 Dec 2026, main): the "Speaking: NAME" line shows from the start (Opus 5.5)

His find (02:52): the bottom line never named the voice. Cause: StartAt called Status("") AFTER the first SpeakSegment,
wiping the "Speaking: ..." it had just put there (only later pieces' names stayed, so a one-voice text showed nothing).
Status("") now comes before SpeakSegment. The 0.26.8 test only logged the names as written (VoicesNamed); it now also
checks the line itself just after Play.

## 0.26.10 (16 Dec 2026, main): tag and red colours kept while reading; addresses read as "web address" (Opus 5.5)

His find (02:22): while reading, a tag or a red link went white once the highlight had passed over its line, back only
after Stop (a full repaint). Cause: EM_SETSEL makes the edit control redraw the letters whose selection changed at once,
with no WM_PAINT, so the overlay (0.26.6) wasn't drawn again. PasteBox.WndProc now calls PaintTags after EM_SETSEL (0xB1)
and EM_SCROLLCARET (0xB7) too. Self-test: after two Select calls, letters drawn again (red and tag).
His word: an address left out by tidying is read as "web address" (was "link"); test and kit README follow.

## 0.26.9 (16 Dec 2026, main): custom tag colours kept (+/-); what the Reader leaves out shown red; {aru12} (Opus 5.5)

His asks (01:50):
1. Config "Colour of voice tags": the dropdown is Green, Grey, then his own colours (Reader State.TagColours, a list, kept
   in the Reader's State too so its saves don't drop it; ReaderSettings.Texts). + (AddTagColour) keeps the colour typed
   and chooses it; - (RemoveTagColour, greyed for Green/Grey) removes the chosen one, Green chosen. Leaving the box
   (ApplyTagHex): with one of his colours chosen, changes it; with Green/Grey, keeps it as new; not finished: put back.
   Leaving by pressing + skips that (+ adds). No more "Custom" item, no saving while typing.
2. Reader: what Cleaner.Prepare's tidying leaves out or says otherwise (Prepared.Ignored: links, code blocks, the marks of
   formatted text, table bars) drawn red (#E00000) in the box, under the tags (drawn after, in their colour: a name is
   not an "ignore"). PasteBox.PaintRanges, clamped to the visible letters. Only with "Don't read links" on (it is tidying).
   NOT red: what the engine itself skips or the pronunciation rules change (the Reader doesn't know those).
3. Names match with the spaces inside them left out or doubled: {aru12}, aru12: = Aru 12 (NameAt walks the name, a space
   in it matching 0+ spaces; returns the length taken). Still not {aru 5} for Aru 05.
Self-tests: Reader script cases ({aru05}, aru05:, Aru  05:, {northernenglishmale}, {aru5}/{aru0} not); red ranges with a
tag, none with tidying off. Config: + and - with the settings put back after.

## 0.26.8 (16 Dec 2026, main): his round of colour and layout asks; the voice speaking named at the bottom (Opus 5.5)

His asks (01:32):
1. Tag green is #03F20F (`TagGreen`; the Reader's Play stays #06B025). Reader Stop red #E00000 (`StopRed`).
2. Config's custom colour box: always starts with '#' (TextChanged keeps "#" + up to 6 hex digits, caret kept; `hexTidying`);
   Enter/Escape or a click on anything that can't take focus (LeaveHexOnClick over the Settings tab) sets ActiveControl
   null; Leave -> `ApplyTagHex` (saves a whole colour, else puts the saved one back with a message). Choosing Custom
   focuses the box at its end.
3. Voice Modifier: the middle preview button drawn (DrawSpeaker) green triangle / red square (ConfigForm.PlayGreen /
   StopRed, as the Reader); the list's play column: the SELECTED row's triangle green / square red, other rows as before.
4. Settings page: ticks' top margin 16 (was 8), the colour and save lines 16; section headings (Voices, Reader) in
   SectionFont (Segoe UI 11 bold; the page title stays HeadingFont 12); Open log folder at the right of Detailed engine log
   and its note (SettingBox's `side` button: a Line with the tick+note stacked left, the button right, centred);
   Reset all notifications at the right of its note on one row (ResetNoticesNote, starting where the ticks do).
5. Reader: while reading, the bottom line says "Speaking: NAME" (the voice list's name), changed as each piece starts
   (SpeakSegment -> ShowSpeaking); no fading; another message meanwhile shows its 5 s then the voice comes back (FadeStatus);
   Halt and the end of reading clear it (SpeakingEnded; the end then says Finished).
Self-tests: Reader: the three-piece text names A | B | A then "Finished."; the green value. Config: log button / reset
button placement, the '#' box tidying.

## 0.26.7 (16 Dec 2026, main): Reader's Play green and Stop red; the preview's buttons Up / Play-Stop / Down (Opus 5.5)

His asks (00:11): 1. Reader: the Play triangle in the progress bar's green (#06B025, `PlayGreen`), the Stop square red
(#E81123, `StopRed`); Pause and From the start stay the text's colour (PaintShape; greyed when disabled as before).
2. Config, Voice Modifier: pausing the preview removed (he found it slowed the preview's start; unneeded): no stdin
redirect, SpeakNow back to synth.Speak; previewPaused/TellSpeaker/PreviewPaused gone. The three buttons beside the box are
now PreviewUp (E74A: the voice above in InstalledList), PreviewPlay (play / stop the selected voice, E768/E71A), PreviewDown
(E74B: the voice below); `StepInstalled` as the arrow keys (selects and focuses, no wrap; the arrow greyed at that end,
`UpdateStepButtons` on SelectedIndexChanged). Reset (and ResetPreviewText, DrawResetArrow) removed: the box's text still goes
back to the original when Config closes. kit README updated. Self-test: play/stop, down/up select rows 1/0, greyed ends.

## 0.26.6 (16 Dec 2026, main): voice tags shown in colour (Opus 5.5)

His ask (23:56): tags (and script lines' names) shown in the box in the progress bar's green, with a choice: green / grey /
custom #colour (e.g. #ffffff).
Reader: the box is a plain TextBox (can't colour parts), so PasteBox draws over it: after each WM_PAINT, and after typing
(TextChanged -> 120 ms tagTimer -> ShowTags) and MouseUp/KeyUp, `PaintTags` draws each letter of `Tags` ({start, length},
= ScriptOf(text).Hidden; none for "Instantly read on copy" text) at GetPositionFromCharIndex, on the box's background, in
TagColour; selected letters skipped. State.TagColour "green" (#06B025, Windows' progress green) | "grey" (Theme Muted) |
"#rrggbb" (#rgb and no # accepted; anything else green): `TagColourOf`. ReloadSettings and FollowTheme call ShowTags.
Config Settings, Reader: "Colour of voice tags": Green / Grey / Custom + a #hex box (enabled for Custom; saved as typed
once valid; ReaderSettings.Text / HexColour). kit README: a line in the tags bullet.
Self-tests: Reader: the ranges, green with letters drawn, grey/#ffffff/#abc/nonsense, none for copied text. Config: the
cog test's `filled` includes the colour choice and HexColour cases. NOT tested: how it looks (CI can't see the screen).

## 0.26.5 (15 Dec 2026, branch `voice-tags`): voice tags stage 5; the voice already shown can be chosen again (Opus 5.5)

1. Config Settings, Reader: "Script lines with voice names" and "Script lines with nicknames" (both on; ReaderFlag
   ScriptNames / ScriptNicknames; in the cog test's `filled`). Reader State.ScriptNames/ScriptNicknames (default true),
   copied by ReloadSettings, used by ScriptOf. Tags stay always on. Self-test: "name: Hello." read whole with both off.
2. His find (23:04): choosing the voice already shown did nothing (SelectedIndexChanged only), so it could not overrule
   a tag. `PickBox` (ComboBox) raises Picked on the reflected CBN_SELENDOK (0x2111, HIWORD 9); VoicePicked (deferred):
   same index as voiceIndex, not on a dot, no VoiceChosen in the last 500 ms -> dropdownChosen, PickedAgain++, Restart
   while reading. Self-test sends that message, then Play from inside b's piece: voice A only.
3. kit README: a "Voice tags and script lines" bullet (names as listed without the accent, settings and ranges, the
   rules agreed); Save as audio mentions them. (The Reader has no help text of its own: the README is it.)

## 0.26.4 (15 Dec 2026, branch `voice-tags`): voice tags stage 4, Save as audio in pieces (Opus 5.5)

SaveAudio: `Segments(script, whole, 0, false)` (Segments now takes the Prepared it maps into; reading passes `prepared`):
the same pieces as reading from the start, each said by the saver in turn into the one WAV (SetOutputToWaveFile once;
each SpeakAsync appends), chained on SpeakCompleted (BeginInvoke; a stale or cancelled prompt ends it); the MP3 is made
from that WAV as before. The text as written: chosenFirst false, so a voice just picked in the list does not replace the
first tag (it still reads wherever the text has no tag before it). Loading ahead as in reading (the pieces after the first).
Shared with reading: `SayPiece(speaker, prep, segment, volume, out heard)` (SelectVoice, Rate from the slider, the bookmark
with the gap as SSML or plain text) and `MapPlace` (progress %). Volume: the saver starts from the volume slider (as
before); another program's voice with a tag's volume: slider x volume / 100. Nothing to read: "Nothing to save: ...".
Self-test (2+ Modern Voices): the three-piece `turns` text saved: VoicesSaved = the same voices/bookmarks as reading
(incl. pause=sentence at each change of voice); the file longer than the first line saved alone by > 2 s.

## 0.26.3 (15 Dec 2026, branch `voice-tags`): his corrections to 0.26.2 (Opus 5.5)

His asks (22:12): 1. the gap where one voice hands over to another is the sentence pause, not the paragraph gap
(Segments: another voice = Gap 1, `pause=sentence`; the same voice with other settings unchanged: paragraph after a
line break, sentence after . ! ?, else none). 2. Config's switch is labelled "Preload voices into reader buffer" (his
wording; its note unchanged). Self-tests' expected bookmarks changed to match.

## 0.26.2 (15 Dec 2026, branch `voice-tags`): a paragraph gap between voices; voices loaded ahead (Opus 5.5)

His listening to 0.26.1 (21:20): it works; once loaded a voice change is instant, but the first play waits for each voice
to load, and he wants a paragraph gap where one voice ends and the next starts. He asked for loading ahead, with a
switch to turn it off (it may stutter on a slow PC).
Engine: the voice tag takes `pause=paragraph` / `pause=sentence` (text.rs `Gap`, VoiceTag.pause): before the next sentence
said, that pause as the voice's Speed & Pauses has it (own offsets, following the pace), like the gap between sentences
(Output.after_sentence + new `paragraph_next`). Works at the start of a call (the Reader's case). Kit test: +1000 ms with
paragraph 1000, at the start and between sentences.
Reader: Segment.Gap: another voice = paragraph; the same voice with other settings = paragraph after a line break,
sentence after . ! ? (or an ellipsis; closing quotes/brackets skipped), else none. Sent in the piece's bookmark (so such a
piece goes as SSML even with no settings). Loading ahead (`Preload`): a SpeechSynthesizer of its own on a background
thread (BelowNormal), output to nothing, says "Hi." with each Modern Voice still to come, in order, each once, never the
one speaking (it would wait for it); a newer run stops an older one between voices. From StartAt (the pieces after the
first) and LoadText (BeginInvoke, only while stopped and only when the text's tags name voices; Instantly read on copy
finds no tags). Works because the engine's model cache is per process and each model loads under its own lock.
Switch: State.Preload (default true; ReloadSettings copies it); Config Settings, Reader: "Load voices ahead" (PreloadBox,
ReaderFlag "Preload"), checked in the cog test's `filled`.
Self-tests: the three-piece text heard with the gaps in the bookmarks; the second voice loaded ahead while the first spoke;
loading ahead on putting the text in the box (both voices, in order); switched off: nothing; the same voice with
{pitch} tags: paragraph / sentence / no pause as the text has there.

## 0.26.1 (15 Dec 2026, branch `voice-tags`): voice tags stage 3, reading in pieces (Opus 5.5)

StartAt: `segments = Segments(ScriptOf(text), start, dropdownChosen)`: each ScriptPiece mapped into the prepared text
(FromOriginal of its Start/End), cut to start from `start`, its voice (Voice -1 or unknown = the dropdown's), whitespace-only
pieces dropped, neighbours with the same voice AND settings joined (the gap, a tag's space, with them). `SpeakSegment()`:
SelectVoice, Rate = the Reader's slider (the engine multiplies a tag's speed by it), then a piece with settings (a Modern
Voice) as SSML from `Script.Ssml` (xml:lang = synth.Voice.Culture: the stage 0 finding; `<mark name="mv:..."/>` first;
& < > escaped; CR and other control characters a space, same length; a map SSML index -> prepared index); a piece with no
settings as plain text (exactly as before). Another program's voice: plain text, a tag's volume as synth.Volume, the rest
ignored. OnCompleted (not stopping, not cancelled, no error) starts the next piece; the last one ends as before.
OnProgress: `PlaceOf(e)`: plain = piece start + CharacterPosition; SSML = through the map (markup -> next letter); if the
word is not there, looked for from the last word to the piece's end (`Refound`, logged by the self-test), else Misplaced.
Dropdown (his rule): `dropdownChosen` set in VoiceChosen (a person's choice, not RefreshVoices), cleared by LoadText and
by StartAt after use: the first piece from the start point reads with the dropdown's voice and no settings, up to the next
tag. (So after a Stop and Play from the same place, the tag before it applies again.)
Self-tests: Script.Ssml (escaping, map, valid XML); with 2+ Modern Voices: "A: ..." / "{b speed 150 pitch -2}..." /
"{A}...": three pieces heard in their voices and settings (VoicesHeard), first/last word, 0 misplaced; from a place after
b's tag: b with its settings; a voice picked in the list then Play: the picked voice, then A at the next tag.
NOT yet: Save as audio still one voice (stage 4); the status line naming the voice (stage 6).
Run 49640837546: all pass; "words found by looking: 0": System.Speech reports SSML word places as places in the SSML
string itself (markup and entities counted as written), so the map alone is exact; Refound stays as a safety net.

## 0.26.0 (15 Dec 2026, branch `voice-tags`): voice tags stage 2, tags and script lines' names not read (Opus 5.5)

`Cleaner.Prepare(text, tidy, hidden)`: each hidden range (ScriptText.Hidden) is an edit like tidying's, "" or " " when
it sits between two non-space characters ("Hi.{alba}Hello" reads "Hi. Hello"); the map keeps highlighting and
click-to-read right. MainForm: `scriptNames`/`scriptVoices` built in FillVoices (ours first, then others, as listed;
Voice = index into scriptVoices), `ScriptOf(text)` (both script-line switches on until stage 5), used by StartAt and
SaveAudio. `copiedText`: set by ReadClipboard(copiedJustNow: true) after LoadText, cleared by LoadText: while the box
holds exactly that text, ScriptOf finds nothing ("Paste and read" and typed/opened text DO use tags). Still one voice:
the tags' voices and settings are not applied yet (stage 3).
Self-tests: Prepare with tags (plain and tidied, map back); reading a tagged text with the first Modern Voice
(`{name pitch 1}...` and `Name: ...`): nothing hidden read, first/last word, 0 misplaced; TestCopied: tags kept as text;
TestType after it: looked for again. (Prepare checked locally with mcs first.)

## 0.25.7 (15 Dec 2026, branch `voice-tags`): voice tags stage 1, the Reader's parser (no change in behaviour) (Opus 5.5)

Reader.cs, after Cleaner: `ScriptName` {Name, Voice (index into the caller's list), Nickname}, `ScriptPiece` {Start, End,
Voice (-1 = the dropdown's), Speed/Pitch/Volume int?; `Bookmark()` = the engine's `mv:...`}, `ScriptText` {Pieces, Hidden
{start,length}; `At(pos)` = what applies reading from pos (inside/at a tag: that tag's), `IsHidden`}, `Script.NamesOf(
windowsName, index, ours, nicknames)` (name = Windows name less the final "(...)", plus the nickname when that bracket is
one; others: their name less any final brackets) and `Script.Parse(text, names, linesByName, linesByNickname)`.
Rules as built: names longest first, ignoring case, not inside a longer word ("albanian:" is text); a tag is `{name
[word value]...}` or `{word value ...}` (settings only: keeps the voice and other settings) on one line, words speed/pitch/
volume only, whole numbers, clamped; anything else in braces is text (`{aru 5}`, `{alba rhythm 50}`, `{}`). A script line:
at a line's start, optional spaces, a name, optional spaces, ':'; the hidden part is from the line's start through the
colon and the spaces after it. A voice change (tag or line) resets the settings. Not wired into reading yet (stage 2/3:
FillVoices has the nicknames set; build names from voiceBox's items).
Self-test `ScriptChecks()` (in SelfTest.Run, after the clock check): names, 19 texts, the two switches, hidden ranges,
At(), Bookmark(). Also checked locally with Mono's mcs -langversion:5 before pushing (mono-mcs installs in the sandbox).

## 0.25.6 (15 Dec 2026, branch `voice-tags`): voice tags stage 0, the engine's `mv:` bookmark (Opus 5.5)

A bookmark named `mv:speed=120;pitch=2;volume=80` (any order, case and spaces ignored) sets these for the text after it in
the same Speak call: speed 25-200 replaces the voice's Dictation speed (length_scale = 100/speed), pitch -6..6 adds
semitones to the voice's own Pitch (total still +-12 with a program's SAPI pitch), volume 1-100 scales down from the
voice's master volume (multiplies the gain). Clamped; unknown words/values skipped. Each `mv:` bookmark sets all three
afresh, so `mv:` alone = the voice as normal; every Speak call starts normal. It is NOT reported to the program as a
bookmark event; any other bookmark still is. The program's Rate still multiplies on top (the Reader's slider, his rule).
Pauses are untouched (as with Dictation speed, 0.19.11).
Code: text.rs `VoiceTag` + `voice_tag()` (tests `voice_tags`); lib.rs `speak()` keeps the last tag, `say()` takes it,
`tagged()` (test `voice_tag_settings`). Test.ps1 -Measure: `[[NAME]]` in the text is sent as a bookmark through
PromptBuilder.AppendBookmark (as the Reader will), and it now reports `peak` and the bookmarks reached (`marks`).
Test-Kit (Pauses step, after the pitch check): speed 200 shorter, pitch 6 higher at the same length, volume 50 about half
the peak, `mv:` alone as normal, mv: bookmarks never reported, a tag mid-text beside bookmark '7': 9 word events in order.
FINDING (run 49620836898, its first build): a PromptBuilder made WITHOUT a culture is in Windows' language (en-US on the
build machine); for an en-GB voice System.Speech then silently speaks with a Microsoft en-US voice instead (all tagged
measurements identical, bookmarks reported by Microsoft's engine). Make it with the selected voice's culture:
`new PromptBuilder(synth.Voice.Culture)`. STAGE 3 (the Reader) MUST DO THE SAME.
Run 49624017914 (fixed): all pass. speed 200: 2.08 s against 3.18 s; pitch 6: 1.23x the zero crossings, 0.91x as long;
volume 50: peak 0.492 against 0.985; `mv:` alone identical; 0 tags reported, '7' still reported; tag mid-text: 9 words in order.

## 0.25.5 (15 Dec 2026, main): registry keys and Start menu folder named "Modern Voices" (Opus 5.5)

His ask (18:26, 18:28 go ahead): everything he can see named "Modern Voices" (the program folder already was, since
0.19.8), the program/repo name staying "Modern Voices for Windows". He reinstalls: no upgrade code.
Renamed: HKLM\SOFTWARE\Modern Voices (Nicknames, Genders, UsEnglishTags, RuleSets, MaxModels: Install.ps1 $Settings,
Nickname.ps1, Config OurSettings and Genders, Reader nicknames, engine MaxModels), HKCU\Software\Modern Voices (Config's
four OurKey, the Reader's), the Start menu folder (Install.ps1/Uninstall.ps1 `$AppName` = 'Modern Voices', now the same
as $ProductName), Uninstall's keys, Test-Kit's paths, kit README wording, engine test paths.
Kept on purpose (never seen): the Uninstall entry's key ModernVoicesForWindows, the AppUserModelID, the User-Agent, the
COM class's default name ($AppName, so now "Modern Voices"), the signing certificate's subject, the zip name.

## 0.25.4 (15 Dec 2026, main): the settings folder is C:\ProgramData\Modern Voices (Opus 5.5)

His ask (18:07): no more "Modern Voices for Windows" folder in ProgramData; its contents in "Modern Voices". He chose
(18:08) to reinstall rather than have upgrade code: NO move. Changed: Config `App.FolderName` "Modern Voices"; Install.ps1
`$SettingsFolder`; VoiceConvert `$script:UserData`; Uninstall's settings folder; Test-Kit `$Data`; engine test paths;
kit README and README. The engine finds it through each token's SettingsFile, so an update over an older install
points the tokens there only when the voices are registered again (an interactive update or Repair does).
Removed: the 0.18.15 stray-folder rescue (`App.StrayFolder`, `RescueStrayRules`, its start-up call and test): its
"stray" folder was exactly "C:\ProgramData\Modern Voices" and it would have deleted the real dictionary files.
Registry keys (HKLM/HKCU\Software\Modern Voices for Windows), the program folder and the Start menu folder keep their names.

## 0.25.3 (15 Dec 2026, main): his corrections to 0.25.2 (Opus 5.5)

1. His call (17:43): the override Rhythm and Expression double click goes back to following those for all voices
   (ResetOwnVariation, as since 0.20.4); his "65/60" was the double click's extra step, fixed in 0.25.2. Self-test wants
   the all-voices values (rounded to 5).
2. English preview text: "...to modify each voice to your liking." (was "each voice sound"), so it fits the narrower box.
   His PC's "Preview text.txt" (C:\ProgramData\Modern Voices for Windows) still holds the old text: no upgrade code
   (his rule); he deletes the file once and Config makes it again with the new text.

### Stages (planned 15 Dec 17:50; Opus 5.5; each stage its own build with self-tests; WAIT for his go)

Finding while planning: Windows' rate is whole steps of ~12% (speed = 3^(rate/10), rate -10..10, shared with the
Reader's slider) and can only MULTIPLY on top of the voice's Dictation speed, so "speed 120 = Dictation speed 120%"
can't be exact through it. Proposed instead: a small engine channel, settings sent as bookmarks. A program's
bookmarks already reach the engine in order with the text (`parts()`: SPVA_Bookmark -> Part::Bookmark), and
System.Speech's PromptBuilder.AppendBookmark sends them without any XML text. Exact, and it is the same route the
later additions (rhythm, expression, pauses) would use. (HE AGREED, 17:48: the bookmark route, exact speed.)

0. Engine (0.25.x): a bookmark named `mv:speed=120;pitch=2;volume=80` (`mv:` alone = back to the voice's normal)
   sets those for the text after it in that call, replacing Dictation speed / adding the semitones to the voice's
   normal / scaling from its master volume; clamped to the ranges; not passed on as a bookmark event. Unit tests
   in lib.rs; a Test-Kit/Config check: a prompt with `mv:speed=200` is clearly shorter, `mv:pitch=6` measurably
   higher, word positions still right.
1. Reader, parser only (no change in behaviour): text -> pieces {start/end in the box's text, voice, speed, pitch,
   volume} and the hidden ranges (tags, `name:` prefixes). Known names = the voice list's names without the accent
   and nicknames, ignoring case, longest match first; setting words; clamping; a voice change resets the settings;
   script lines by name / by nickname each switchable. Self-tests on many cases (incl. `a<b`, `{whatever}`,
   "Note: x", `{aru 05 pitch 9}`).
2. Reader (0.26.0): tags and prefixes not read and not highlighted (Cleaner.Prepare drops them, mapped like tidy's
   edits, so highlighting stays right); "Instantly read on copy" never looks for tags. Still one voice: safe step.
3. Reader (0.26.1): reading in pieces: from the start point, the last tag before it applies; one SpeakAsync per
   voice piece, chained on SpeakCompleted (SelectVoice; Rate from the Reader's slider, which multiplies; the
   `mv:` bookmark at the piece's start); progress offsets per piece; Pause/Resume/Stop, click-a-word, Restart,
   time left. The voice in force stays until a tag changes it, the dropdown is used, or the Reader restarts.
4. Reader (0.26.2): Save as MP3/WAV speaks the same pieces into the one file.
5. Config (0.26.3): the two ticks in Settings (Reader: "Script lines with voice names", "... with nicknames"; both
   on), Reader state keys + ReloadSettings; kit README and the Reader's help text describe tags and script lines.
6. Polish (optional): tags shown grey in the box; the status line names the voice speaking.
Decided (his call, 23:06): a tag's voice lasts only within its text; a new or cleared text with no tag reads with the dropdown's voice (as built). Known small gap (not fixed, offered): choosing the voice ALREADY shown in the dropdown does nothing (SelectedIndexChanged only), so it can't override a tag on Play.
Decided (his yes, 17:48): the Reader's voice dropdown does NOT follow a tag's voice; it stays as chosen, so choosing
in it is the clear "back to this voice". ALL DECISIONS MADE: start with stage 0 when he says go.

## 0.25.2 (15 Dec 2026, main): a double click on a slider's handle resets it exactly (Opus 5.5)

His find (16:38): double-click resets gave odd values. Cause: ShadedBar ran the reset on the second WM_LBUTTONDOWN and
then passed that press on to Windows, which, the handle now moved to its default, took it as a click on the track and
stepped the slider a LargeChange towards the pointer. Now `PressHandle` returns true for the reset press and WndProc
swallows it (WM_LBUTTONDBLCLK too). His values: Dictation speed the maker's, Pitch no change, Boost 1.5x, Amplify MAX,
the gaps no change, the override Rhythm 65% and Expression 60% (now the defaults, not the all-voices values as since 0.20.4).
The old test called PressHandle directly (no real message), so it never saw the step: `ClickAt` sends real down/up
messages; the self-test double-clicks seven sliders that way and wants each exactly on its default.

## 0.25.1 (15 Dec 2026, main): Play/Pause, Stop and Reset beside the preview box (Opus 5.5)

His asks (16:27, 16:28): the Voice Modifier's preview box narrower, its right edge on the output volume's track end;
in the room, three square buttons stacked (Play/Pause, Stop, Reset to the original preview text), top and bottom on the
box's, small gaps, their right edges on the frames' line; Reset's symbol a broken circle with a left-pointing arrow.
1. `PreviewRow` (Line fill/auto; carries the margins the box had; the "Preview says:" centring now moves its top
   margin) holds PreviewBox and `PreviewButtons` (a Panel). `PlacePreviewButtons` (box SizeChanged/LocationChanged/
   VisibleChanged, OutputBar's): squares of (box height - 2 x Px(4)) / 3, and the box's right margin set so its right
   edge = OutputBar's right - TrackInset. Symbols: E768/E769 (MDL2), E71A; Reset drawn (`DrawResetArrow`: arc 300
   degrees from 285, arrowhead at the top pointing left).
2. Pause: `StartSpeaker` redirects stdin; the --speak process speaks with SpeakAsync and reads lines "pause"/"resume"
   (a background thread, handled on the main one: synth.Pause/Resume). `PlayOrPausePreview`: nothing playing, the
   selected voice (as its row's play button); playing, pause; paused, resume. StopPreview/PreviewEnded clear the pause.
3. Self-test: layout (box ends at the track end, squares stacked top to bottom on the box, right on the frame line);
   behaviour (play, pause, resume, stop, reset). NOT tested: that the sound really pauses (CI speaks to nowhere).

## 0.25.0 (15 Dec 2026, main): Pitch on the Voice Modifier; Applies to before Conditions (Opus 5.5)

His asks (15:48): a Pitch slider under Dictation speed (Balabolka's pitch already works with these voices, speed kept);
version 0.25; swap the Pronunciation columns (Applies to, then Conditions).
1. Engine: the shift was already there for a program's SAPI pitch (made faster/slower by the shift, then resampled
   back: speed kept). `Settings.pitch` (semitones, `pitch_semitones` in the voice's own file, a speaker's
   `s_pitch_semitones`; read with `signed`, clamped to PITCH_LIMIT 6). `say`: semitones = program's (±6) + the voice's,
   clamped ±12. Unit tests in `settings_from_voice_json`.
2. Config: `Sliders["Pitch"]` (bar = half semitones, -12..12, ticks each semitone) between Dictation speed and Boost;
   value "no change" / "+1.5 higher" / "\u22122 lower" (`FormatPitch`); Reset and a double click on its handle: 0;
   Store.SetVoice/SetSpeaker take pitch (block `"pitch": { "pitch_semitones": x }`), GetVoice/GetSpeaker read it;
   Installed voices.txt shows Pitch when not 0. Self-test: values, saving, reload, its row under Dictation speed.
3. VoiceConvert: Get-VoiceSettings/Get-SpeakerSettings read Pitch; Set-VoiceSettings takes an optional -Pitch (left out:
   untouched, so Test.ps1's loudness round trip keeps his pitch). Set-SpeakerSettings (tests only) doesn't write it.
4. Test.ps1 -Measure also reports `crossings` (zero crossings with hysteresis); Test-Kit: Alba at +6 / -6 crosses
   more / less often, length within 12%.
NOT tested: how it sounds (formants move with the pitch, as with Balabolka's).

## 0.24.8 (15 Dec 2026, main): pronunciation rules for chosen voices; Pronunciation's lower row laid out his way (Opus 5.5)

His asks (14:48): (1) the four buttons (Add/Save rule, New rule, Remove, Hear it) one width, together spanning the
"Say it as" box (left edge with its left, right with its right); (2) the two ticks start where the "Word or phrase"
label does; (3) between them a voices list: "All voices" at the top, then every installed voice, all with dots, any
number chosen; choosing a voice clears All voices, choosing All voices clears the rest; (4) an "Applies to" column.
1. Layout: the ticks, list and buttons are a second row of `wordLine` (same grid as the boxes): `WordTools` (ticks +
   `WordVoices`, spanning columns 0-2) and `WordButtons` (4 percent columns, buttons Dock Fill, AutoSize off) in column 3.
   Columns now 230/220/200/180 (Applies to added).
2. `VoicePicker : ComboBox` (one item: the summary) whose list never drops: a click, F4, Alt+Down, Space or Enter opens a
   ContextMenuStrip made afresh (All voices, separator, `Offered()` = the installed voices of the rules' language by the
   name programs see, then any chosen id no longer installed). Items' Image is a ring, filled when chosen (`Dot`, in
   `DotColour` = palette.Text); `Closing` cancels ItemClicked so it stays open. None chosen = All voices. Summary: names
   without their bracket if they fit, else "N voices". ThemeMenu sets its renderer (DarkMenuLook in dark).
3. File format: dictionary lines may have a 6th column, the voice ids (`key` or `key#speaker`) with commas; none or
   empty = every voice (old 5-column lines unchanged). Config Store, VoiceConvert Get/Set-Dictionary keep it (the
   installer's default-rule adds no longer drop it). SaveWord: the same word with other voices is a separate rule.
4. Engine: `Voice.token` = the last part of the token's GetId (`ModernVoices_...`); text.rs `token_name(id)` (same as
   Get-TokenName, small letters), `Rule.voices`, `Dictionary::for_voice` (used in `say`). Sort: longest first, then a
   rule for chosen voices before an all-voices one of the same length (so "Thx" for Alba wins over "Thx" for all).
   Unit test `rules_for_chosen_voices`. Type-checked locally (setup-check) and Config with mcs.
5. Tests: Config self-test (layout: buttons span WordTo within 1 px, equal widths, ticks at the label, list between;
   behaviour: All/one/two/none, a "Zibbo" rule for one voice beside a general one, file column, Applies to text);
   Test-Kit: a rule for another voice leaves Alba as she was, one naming Alba changes her, the Voices field kept.
NOT tested by CI: a real mouse click on the list (the test calls Toggle), keyboard opening, the menu's look (no picture of it open).
Two test-only fixes on the way (runs 270, 271): a TextBox's PointToScreen is inside its 2 px border (measure Bounds via Parent.RectangleToScreen); Rules() returns new objects, so find rows by content.

## 0.24.7 (15 Dec 2026, main): the installer stays open when something went wrong; MV-Speech in About (Opus 5.5)

His asks (11:12): (1) installing by hand, the PowerShell window stays open, even after Config opens, until he closes
it, if there was any error (a voice not loading etc.). Install.ps1: `Add-Problem` (yellow as it happens, kept in
$script:Problems) for: the voice list not refreshed, a language not offered, an update's voices failing their test
(Set-InstalledVoices' result was thrown away before: [void]) or not registered. After Config is opened, any problems
are listed in red and the window waits (Read-Host; not with -NoPause). No problems: closes as before. Errors that stop
the install already waited (Stop-Here). (2) About: "MV-Speech" and a line on it under sherpa-onnx (Credit.MVSpeechName,
Credit.MVSpeech; no author or link: it is the program's own; not in the Powered-by window). Self-test checks its place.

## 0.24.6 (15 Dec 2026, main): old-version (upgrade) code removed (Opus 5.5)

His rule (10:54): he is the only one with the program, so code kept only for settings or files left by older
versions is bloat: take it out. Removed (code, comments and their tests):
1. 0.24.5's handling of the old switch name `exact-timing-off` (Config's Migrate, deleting both, the engine reading it).
2. The Reader's `SaveOnClose` (before 0.18.12): `State.SaveText` now defaults to "Ask"; an unknown value reads as Ask.
3. The Voice manager column name "Windows default" (before 0.19.6) read as "Default" in a kept order or sort.
4. The one Voice variation (`variation_percent`, `own_`, `s_own_`; before 0.22.0) standing for Expression and Rhythm
   (Config's ReadPart and SplitOwnVariation; the engine's part_percent; their tests rewritten with the two keys).
5. Absolute own pauses (before 0.19.13): VoiceConvert's Reset-OldOwnPauses and its Test-Kit check; engine/Config tests
   and comments about ignoring the old keys.
6. Installer: moving settings.json/dictionary.txt from the program folder (before 0.12.0); the once-per-install
   default moves marked "pause_offsets" (0.19.13: comma 60 -> 100) and "defaults_024" (0.24.0: 500/100/Rhythm 100 ->
   600/200/65). New installs still get the defaults from Set-Global*; existing marks in settings.json are just unused.
   Test-Kit's update step now checks the speed, pauses and rules set before the update are kept (no faked old layout).
7. Config's two old English preview texts (OldPreviewText, PreviewText0187) and the pre-0.18.8 line-gap match.
8. Installer: closing Config as a PowerShell window (before 0.11.0); deleting pre-0.9.7 launcher names. Kept: closing
   any Reader still running after --quit (the safety net).
9. Uninstall: only a folder named "Modern Voices" (his install is there; "Modern Voices for Windows" was before 0.19.8).
Kept on purpose: voice.json read where a voice's own file says nothing (current: a new voice's starting settings);
the Voice manager letting go of a kept column order that doesn't match its columns (a general guard).

## 0.24.5 (15 Dec 2026, main): the switch file exact-timing-off is now MV-Speech-OFF (Opus 5.5)

His ask (10:34): rename the switch files. He kept `verbose` (told it is the standard term; "MV-ErrorLog" would have
been wrong: errors are logged anyway, the file adds detail) and had only `exact-timing-off` renamed: now `MV-Speech-OFF`.
There is no "on" file (MV-Speech is on by default). The engine still honours the old name (a file Config hasn't renamed);
Config's `EngineSwitches.Migrate()` renames an old file when Config opens (deletes it if the new one exists), and
switching legacy off deletes both. Test-Kit removes/uses the new name; Config self-test for the rename and switch-off.

## 0.24.4 (15 Dec 2026, main): Config's Settings page (cog); MV-Speech; Reader undo 25 (Opus 5.5)

His asks (08:52-09:03): a settings cog in Config's header like the Reader's, LEFT of Windows' speech settings, Open Reader
moved left to make room (header now: Open Reader, cog, panes, About, moon); a Settings page (no tab; the cog opens it,
clicked again back to the tab that was open) for switches with no home. His names: the own run is now called
**MV-Speech**; its off switch reads "Use legacy voice generation" with the grey note "Use sherpa-onnx if voices sound
strange or won't speak with MV-Speech". Version: kept a patch (0.24.4), "only adding UI". Reader undo 10 -> 25.
1. Config: `EngineSwitches` (files beside engine.log, %LOCALAPPDATA%\ModernVoices: `verbose`, `exact-timing-off`; the
   file names kept so existing switches still work) and `ReaderSettings` (the Reader's state.json, %APPDATA%\Modern Voices
   Reader: read as a dictionary, only the changed keys written, other keys kept; then PostMessage HWND_BROADCAST
   "ModernVoicesReader.Settings"). Pages[4] = Settings (`ConfigForm.SettingsPage`); ShowPage skips tab buttons past 3;
   the cog is in the text colour while Settings is open. Voices: Use legacy voice generation, Detailed engine log, Open log
   folder. Reader: Close to tray, Show a message when the Reader closes to the tray (TrayNoticeOff inverted), Instantly
   read on copy, Don't read links (Tidy), Show the warning before Read screen (ScreenWarningOff inverted), the save-on-close
   choice (Ask/Always/Never, as a list: SaveText has three values, not a tick), Reset all notifications (TrayNoticeOff and
   ScreenWarningOff false; the save choice NOT reset: it is a setting shown right there). Values re-read on opening the
   page and on Activated while it is open.
2. Reader: `Program.SettingsMessage`, allowed through UIPI like Show/Quit; `ReloadSettings()` takes those 7 values from
   the file and shows them (autoBox, tidyBox, saveChoice, the tray menu's tick). Self-test: the file changed, the
   signal, taken up and kept on the Reader's next save. UndoSteps 25 (test: 30 loads, 25 undone, back to "text 4").
3. Config self-test: Open Reader, cog, panes in that order (<30 px gaps); the cog opens Settings with no tab lit and its
   values from the files, and goes back. Pictures() now also takes Settings (page 5).
4. Texts: engine log lines "MV-Speech: switched off ..." and "MV-Speech check: ..." (were "exact timing ..."; Test-Kit's
   regex follows); About's sherpa-onnx credit, README (credits, How it works step 4 names MV-Speech), THIRD-PARTY-NOTICES,
   kit README troubleshooting (the Settings page instead of making files by hand).
   NOT done (his "separate admin job for after"): the GitHub repo description.
Local check: both programs compile with mono's mcs against stub System.Speech/MediaPlayer (not part of the repo).

## 0.24.3 (15 Dec 2026, main): About's coding line; the Reader opens with the voice used last (Opus 5.5)

1. His wording: Credit.Coding "Initial coding done by Anthropic's Fable 5.2. Modifications and updates by Opus 5.5. Testing
   and UX done by Lumoti."; README the same. (First push failed to compile: my comment swallowed the line's ";".)
2. His ask (07:05): the Reader opened on Windows' default voice, not the one he chose last. `StartVoiceIndex` now: the
   voice used last (State.Voice, token or name) if still listed; else Windows' default; else the first. Self-test: no
   voice used before -> default; last used -> it; last used gone -> default.
3. Test-Kit flake found on main's run 49485941130: word events counted by process id picked up an earlier process with
   the same (reused) id ("15 words logged for 6"). Measure-Speech now records when it started; Get-LoggedWords takes only
   that id's lines from then on (1 s slack; the engine log is local time, as Get-Date).

## 0.24.2 (15 Dec 2026): "Powered by" once after each update; credits say what runs the voices now (Opus 5.5)

His asks (06:04): "Powered by" should show once every time the program updates; are we running a custom sherpa-onnx?
(No: its prebuilt static libraries, unmodified. With the own run, on by default since 0.24.0, the engine runs the Piper
model itself through the ONNX Runtime inside them, and espeak-ng from them; sherpa-onnx's own synthesis only with
exact-timing-off.)
1. Config `Welcome`: HKCU "Welcomed" now holds the version it was shown for (was "1"), Seen = equals App.VersionText.
2. Credit texts (About shows Does): Piper "... which the engine follows to run them"; sherpa-onnx "Supplies ONNX Runtime
   and eSpeak NG ready built for Windows, and runs the voices when exact timing is switched off". README credits and
   "how it works" step 4, THIRD-PARTY-NOTICES' sherpa-onnx row likewise.
0.24.3 (his wording): About's Coding line "Initial coding done by Anthropic's Fable 5.2. Modifications and updates by Opus 5.5. Testing and UX done by Lumoti."; README's line the same. He said push straight to main.

## 0.24.1 (15 Dec 2026, main): a comma before a voiceless hiss: said in parts (Opus 5.5)

His "fox't" (0.24.0, Rhythm below 60%: "fox", a silence, then a short "t"): "chicks on fox, fox on clocks": the next word
starts with f, and 0.23.9 skipped the "t" check for a hissing next word, so the sentence went in one go and the "t" stayed.
I offered (1) parts for such breaks, (2) a generous cut with the next word's onset kept; HE CHOSE (1).
Measured first (tools/dev/exact-timing, 197 sentences with breaks: corpus + knox.txt + a new fox/broom test text, R65 E60):
one-go sentences with a voiceless-hiss next word: Jenny 27/149, Aru 3/0/4/7: 3/62, 3/76, 2/57, 7/70 (small for Aru).
Voiced next (the, v, z) much commoner (Jenny 23, Aru 14-20) and the normal "t" check rarely trips there (Jenny 0/30,
Aru 0 0/29, Aru 7 0/26, Aru 3 4/24, one "sight, the"): so those now get the check, not a skip.
1. text.rs `is_voiceless_hiss` (f θ s ʃ h x ç); piper.rs `breaks`' flag is that now (was `is_hissing`); `one_go_cuts`
   returns Err("the next word starts with a hiss at a break") for a flagged break; the burst check runs for all others.
   `is_hissing` still serves comma_cut's endings. Unit test in `one_go_cuts_in_quiet_runs`.
2. Test-Kit: Alba "Look at the fox, she said." (word events checked) and a log check that it went in parts for that reason.
HIS LISTENING (05:53): fox right at Rhythm 65% and 100%; no "broom'd" heard again. He said push to main.
NOT addressed: "broom'd" (a voiced ending): item 2 of NEXT below, still to measure (grid of Expression/Rhythm). (not heard again in his test: low priority.)
Aru has speakers 0-11: his "Aru 12" is probably sid 11 (1-based numbering?): check if it matters.

## 0.24.0 (15 Dec 2026, branch `exact-words`, then merged): own run ON by default; new default pauses and Rhythm (Opus 5.5)

His answers (03:22): version 0.24.0; the own run ON by default ("even not perfect, way better than 22.2"); Speed & Pauses
defaults sentence 600 ms (was 500), comma 200 (was 100), paragraph 1200, Rhythm 65% (was 100) for every voice; voices'
and speakers' overrides never touched (he has none active).
1. Engine: `exact_timing_on` now true unless the file `exact-timing-off` is beside engine.log (log line "exact timing:
   switched off ..."); the old `exact-timing` file means nothing. text.rs DEFAULT_PAUSES 600/200/1200,
   DEFAULT_RHYTHM_PERCENT 65 (unit test `variation_setting` expects 0.65).
2. Config Store SentenceDefault 600, CommaDefault 200, RhythmDefault 65, the defaults note. VoiceConvert $PauseDefaults.
3. Install.ps1 `Initialize-SettingsFolder`: once, marked `"defaults_024": 1` in settings.json, a global value still
   exactly at its old default moves: sentence 500 -> 600, comma 100 -> 200 (after 0.19.13's 60 -> 100, so 60 -> 200),
   rhythm_percent 100 -> 65 (or, with no rhythm_percent, an old variation_percent of 100 -> rhythm_percent 65; with
   neither, nothing written: the engine's default is 65). A new install gets the mark too.
4. Test-Kit: no switch file made (removes any exact-timing-off); fresh settings.json 600/200, no rhythm_percent, both
   marks; restores rhythm to 65 after its tests; new check that exact-timing-off makes sherpa speak ("switched off" in
   the log); the update check now: 500/60/1300 + rhythm 100, no marks -> 600/200/1300, rhythm 65, both marks.
5. kit README: defaults, comma text (one go where clean), Rhythm 65%, the exact-timing-off file under troubleshooting.
6. Three failed branch runs on the way (all Test-Kit's first settings.json check): (a) Config's pre-install self-test left a
   settings.json (speed + pauses, no output_percent), so the install made no fresh one. Cause: the "Rhythm's value at
   100%" layout check moves the Rhythm slider 100 and back: with the old default 100 no change, with 65 a real change
   that started Config's save timer, saved on close. Fixed: `ui.StopTimers()` after it. Test-Kit now prints
   settings.json when that check fails, and accepts rhythm_percent absent or 65. Run 49460482228 passed everything:
   the off switch (sherpa said it), the old-defaults move, one go 4 / parts 1.

## NEXT for a new chat (his asks, 15 Dec 2026 03:05; item 1 built as 0.24.0, item 2 not started)

His listening of 0.23.10: Ryan HQ works now; Aru sounds good with the own run. Then:
1. MERGE exact-words into main (fast-forward; main is 0.23.6) and release, with NEW DEFAULT PAUSES: comma 200 ms
   (was 100), sentence 600 ms (was 500); paragraph stays 1200. Places: text.rs DEFAULT_PAUSES; Config.cs
   `SentenceDefault = 500, CommaDefault = 100` and the "Defaults: ... sentence 500 ms, comma 100 ms ..." note (~line
   3533); the installer's new settings.json (find where "comma_ms": 100 is written); README if it names them;
   Test-Kit line ~179 (settings.json check) and ~620 (old-default update check), maybe others assuming 100/500.
   ASK HIM FIRST: existing settings files keep the old values written in them. Move those still exactly at the old
   defaults (100 / 500) to the new ones once, with a marker, as 0.19.12/0.19.13 did for comma 60 -> 100? (He is the
   only user.) Also ask: version (0.23.11, or 0.24.0 if he counts it major), and whether the exact-timing switch
   should become ON by default now (6d's question; merging alone changes nothing for anyone without the switch file).
2. HIS FINDING: the comma "t" fix (0.23.8 cut + 0.23.9 one-go fallback) works at Expression 60% and Rhythm 60%; with
   Expression above 60%, or Rhythm below or above 60%, comma artifacts start to come back. (My 6a/0.23.8 samples and
   thresholds were all at Expression 60% and Rhythm 100%, i.e. noise_scale 0.4, noise_w 0.8 for Aru.) To do (Opus):
   measure on his Knox text (tools/dev/exact-timing knox.txt; burstcut.py, leftover.py, fallback.py; piperpy's
   Voice(name, noise_scale=0.667*E, noise_w_scale=R)) over a grid, Expression 40-100% x Rhythm 40-120%, Aru 3 and 0
   (his Aru 04/07/12 are speakers 4, 7, 12), several takes each, and find WHICH path lets the "t" through:
   (a) in parts, the burst starts BEFORE the comma mark (cut starts at the mark; at R/E 60/100 ~1 in 4 voiced endings
   already hissed in the 20 ms before it); (b) the burst lies past COMMA_CUT_REACH_MS 150 (slower rhythm, longer
   comma frames); (c) one go: a quieter burst after the pause misses the > loudest/30, zcr > 0.35 test; (d) hissing
   endings: the "t" closure shorter than a frame, so no silent frame; (e) a plosive ending left alone. Then tune
   (e.g. start the voiced cut at the last phoneme's own end when its frames turn hissy; reach scaled by length_scale
   and noise_w; a lower burst threshold) and make samples for him at his settings before building.
   HIS EXAMPLES (03:12): "fox" heard as "fox't" / "fox'd" (a HISSING ending: path (d), the s runs straight into the
   "t" with no silent 5 ms frame, so the cut never fires; or (a)/(c)), and "broom" as "broom'd" once or twice (a VOICED
   ending on m: (a), (b) or (c)). Add "fox," and "broom," sentences to the test text. HIS BEST SETTING for Aru so far:
   Rhythm 65%, Expression 60% (default); test that point first and make it the reference for samples. (Ask whether he
   wants Rhythm 65% as Aru's own setting, or the every-voice default changed.)
   HIS DETAIL (03:14): with Rhythm below 60%, "fox" is followed by a SILENCE and then a short "t". So not (d): there IS
   a silence. Likely cause, in his text: "chicks on fox, fox on clocks": the NEXT word "fox" starts with f, a hissing
   sound, and 0.23.9's one-go check skips a break whose next word starts hissing (`one_go_cuts`, `hissing_next`), so the
   sentence stays in one go, the gap goes in the silence and the "t" is kept before the next "fox". Fix idea: for a
   hissing next word don't skip the check, only leave out more of its onset (6a: an s/th can start ~60 ms inside the
   mark's frames), or tell a "t" (a short burst followed by quiet or a drop) from the next word's hiss (continuous, rising
   into the word). Check with a sentence like "on fox, fox on clocks" and one with a non-hissing next word.

## 0.23.10 (15 Dec 2026, branch `exact-words`): older Piper exports (Ryan HQ) load with the exact-timing switch on (Opus 5.5)

HIS REPORT (installing 0.23.9, his switch file on): the installer's test showed Ryan HQ (en_US-ryan-high) failing in 64-
and 32-bit, every time: SelectVoice "Cannot set voice. No matching voice is installed or the voice was disabled" (what
System.Speech says when the engine refuses SetObjectToken). Cause, reproduced here: Ryan HQ is an OLDER Piper export,
its Ceil node's output is named "w_ceil", not "/Ceil_output_0"; the own run appended an output named /Ceil_output_0
and onnxruntime refused the model ("Graph output (/Ceil_output_0) does not exist in the graph"). Switch off: fine.
Since 0.23.4 any such voice failed with the switch on. Fix: ort.rs `ceil_output_name(model)` walks the protobuf
(ModelProto graph 7 -> node 1 -> NodeProto op_type 4 == "Ceil" -> output 2); `with_ceil_output(model, name)` (lengths
now varints); `Session::piper(.., ceil: Option<&CStr>)`; `Piper.ceil` holds the name; no Ceil step -> load error
"the model has no Ceil step". Checked on the real files: Ryan "w_ceil", Jenny and Aru "/Ceil_output_0"; all three load
in onnxruntime with it added, frames x256 = audio length. Unit test `ort::tests::ceil_output_found_and_added`.
NOT tested on Windows: Ryan HQ itself (not in the Test-Kit's voices; ~120 MB to download in CI). Run 252 (49446361362) passed everything; the
Test-Kit's voices (the newer export) still load and speak with the own run in 64- and 32-bit.

## 0.23.9 (15 Dec 2026, branch `exact-words`): a comma's "t" after a clean pause no longer kept in one go (Opus 5.5)

HIS LISTENING of 0.23.8: much better than 0.22.2, but sometimes "sir" still "sir't": the comma fades, then fades back
in with the end of a hiss. Cause (leftover.py, his Knox text, Aru): a "t" is a silence THEN a burst, so in one go a
comma with a "t" passed the clean-pause test, the gap went in the silence and the burst stayed before the next word
(Aru 3: 4 of 18 one-go commas, Aru 0: 1 of 11; "sir,", "practice,"); 0.23.8's cut only runs in parts. Fix:
`one_go_cuts` now returns Result; Err("a \"t\" after the pause at a break") when, after the quiet run and before the
next word (its last 15 ms, ONE_GO_ONSET_FRAMES 3, not looked at), a 5 ms frame is > loudest/30 and crossing zero > 0.35,
unless the next word starts with a hissing sound (`is_hissing`, past stress marks; its own hiss starts in the mark's
frames). `Piper::breaks` now gives (mark start, next word start, hissing). Such a sentence is said in parts (cut there).
Log: "said in parts: a "t" after the pause at a break: ...". On 211 sentences x voices (fallback.py, and the Rust run
on the same audio): Jenny 88 one go, 1 moved to parts; Aru 3: 38 / 7; Aru 0: 44 / 9. Unit test in
`one_go_cuts_in_quiet_runs`. Also seen (not changed): in parts, ~1 in 4 of Aru's voiced endings already hiss in the
20 ms before the mark (maybe the vowel's breathy end, maybe the start of a "t"); if he still hears "sirt" after this,
look there (the cut starts at the mark). Run 250 cancelled (a Test-Kit quote error, caught by the parser after the
push). Run 251 (49441427611) passed everything; in CI no one-go sentence had a "t" (Alba: 4 one go, 1 in parts
   for no clean pause), so the new fallback has not fired on Windows; checked on Linux only (unit test, real Aru audio).

## 0.23.8 (15 Dec 2026, branch `exact-words`): the comma's "t" cut out, the comma's intonation kept (Opus 5.5)

THE reason for the 0.23 engine work (his words): Aru (and some others) end a word before a comma with a "t"/"d"/hiss
("sirt", "sird", "patience't"). He found only a full stop fixes it (";" behaves like ","), but a full stop falls
like a sentence end. Samples (tools/dev/exact-timing: stopcomma.py, burstcut.py on his Knox text knox.txt; Aru sid 3
and 0, Jenny; comma 100/300): A comma as now, B full stop, D comma with the burst cut, E = D keeping a voiced word's
fade-out. HIS VERDICT: D much better than B (keeps the comma intonation) but "sea" sounded chopped; E good (chosen).
Built (only with the own run, any part said ending in , ; or : : the split path, a final comma, a one-part sentence):
1. text.rs `ending_before(phonemes, mark)` -> `Ending` Voiced / Hissing / Plosive (the last phoneme before the mark,
   stress, length and combining marks passed over). `comma_cut(audio, mark, ending, rate)`, 5 ms frames from the mark's
   id start, up to COMMA_CUT_REACH_MS 150: Voiced: keep the fade-out and silence; cut where a frame is audible (> loudest
   /150) AND hissy (zero-crossing rate > 0.3) or > 2x the quietest so far (Aru's "sea": ~1.5% at the mark, fading,
   "t" 45-60 ms later; D cut at <= 2% and clipped it); always cut there (a faint hiss too, as E). Hissing: keep its
   hiss, cut at the first frame <= loudest/50 (the closure before a "t"), only if something audible follows. Plosive:
   untouched (its own release). `cut_after` fades COMMA_CUT_FADE_MS 10 to the cut, silence after (then the usual trim).
   `ends_in_comma(text)`. Unit test `comma_burst_cut`. Rust vs Python E on 51 real comma parts: 51/51 same cut (+/- 1).
2. piper.rs `final_mark(&Made)`: the last sentence's last , ; : (only spaces after), its id start and Ending.
   lib.rs `Model::cut_comma_burst`, called in say_sentence's parts loop before loudness; verbose log
   "NAME (speaker N): "text,": comma ending (Voiced): 221 ms cut, 0 ms after the mark kept" or "nothing cut".
3. One go is unchanged (a sentence goes in one go only where every comma has a clean quiet run; a final comma is
   said as a full stop there). Test-Kit: a check that comma endings were looked at (count, and how many cut).
   Run 249 (49436682349) passed everything first try. Only ONE comma part in CI went through it (Alba noise 0,
   "Pulling in three,": Voiced, nothing cut: Alba has no "t" there), so an actual cut has NOT run on Windows yet; the
   cut itself is checked on Linux (unit test, and 51/51 against his approved E). Aru isn't in the Test-Kit's voices.
4. NOT tested: his ears on Windows (Aru, the Reader). Plosive endings ("stack,", "tick,") are left alone: ask him if
   those still burst. Other languages: the phoneme sets are IPA, should hold, unheard.

## 0.23.7 (15 Dec 2026, branch `exact-words`, from exact-gaps): exact word events, stage 6c (Opus 5.5)

Only with the exact-timing switch on (the own run); switch off (sherpa): word events by weight exactly as before.
1. How: the words given to the voice (`said_words`: after rules and money, one_go text or each part's text) are each
   phonemized ALONE (`Piper::phonemize_word`), stress marks/spaces/marks stripped (`counts_as_phoneme`), and lined up
   against the sentence's phonemes with a plain LCS (`lcs_matches`, `align_words`; capped at 4M cells). Each word's
   start = its first matched phoneme's id start, end = its last's pad end (`Piper::phones`: (phoneme, start, end) in
   Made samples through ScaleSilence). Unplaced words (`place_words`): start where the word before ends (mostly "a",
   said alone as the letter "ay"); several in a row share the stretch to the next by weight. Python check
   (tools/dev/exact-timing/align_lcs.py, mirrors the Rust): 925/949 exact with LCS alone (= difflib), 942/949 with the
   unplaced rule; all in order.
2. Own words -> said words (`own_word_starts`): per clause when there are as many own clauses as parts (else the whole
   sentence as one); a clause with as many words each way gets each said word's start; else its words by weight over
   its said words' span. Words saying nothing ("-", `says_something`) start with the next word. Event list = the own
   clauses' words (per_part.concat(): "wait...what" gives two events, as before).
3. Both paths. One go: spans moved through the cuts, resampling and gaps (`through_pieces`), the whole sentence written
   once (`write_at`). In parts: each part's spans moved through its trim (`trim_bounds`) and resample; written as each
   part is made when own clauses = parts (streaming), else held and mapped at the end. If anything is missing
   (no spans): by weight as before (`write_words` -> `write_at`).
4. Verbose log: "NAME: exact word events, said in one go|in parts: N of M said words lined up" and
   "word events (ms in the stream): Pulling@274 | in@657 | ..." (each event's place, from out.written).
5. Tests: unit tests `words_lined_up_with_the_sentence`, `unplaced_words_between_their_neighbours`,
   `own_words_mapped_to_said_words`, `positions_through_cut_pieces`. Test.ps1 -Measure now also prints SpeakProgress
   AudioPositions (`word_ms`), the ends of the silences (`gap_ends`) and its `pid`. Test-Kit `Check-WordEvents`: SAPI's
   AudioPosition for each word against the engine's logged place, +/- 15 ms, in order: "Pulling in three, watch..."
   (Alba noise 0, comma 600: said in parts, no clean pause) and "Wait... what happened to the car" (in one go). And
   "watch" against where the sound starts again after the comma's silence (nearest to it between "three," and "the":
   run 246 found the silence split in two by a short sound, 1768 and 1843 ms; "watch" was at 1843). Run 246: SAPI and
   the log at most 1.0 ms apart. Run 247: the positions exact again, but PowerShell's event queue handed SpeakProgress
   events back OUT OF ORDER (808, 274, 657...): Test.ps1 now sorts them by CharacterPosition. Run 248 (49424168713)
   passed everything: parts sentence 9/9 and one-go sentence 6/6 within 1.0 ms of the log, in order; "watch" at 1843 ms
   = its sound's start (1843); the ellipsis x3 check 300 ms.
   Model start vs audible onset (Python, Jenny/Aru): a "w" after a pause +2..4 ms; vowels start audibly 16-60 ms BEFORE
   the model's id start (so don't check vowel onsets against audio at +/- 15).
6. NOT tested on Windows: his ears and eyes. The Reader's highlighting with the switch on (it follows SAPI word events:
   it should now move with each word, also after one-go gaps); other programs' highlighting; Aru (most sentences in
   parts); German or other languages' alignment (the CI's Thorsten lined up 2/2 and 4/4 in its log; no SAPI check);
   sentences where rules change word counts (by weight inside the clause, untested on Windows); rate/pitch changes
   (resampling moves positions in proportion; unit-tested only). Real audio: only Alba (noise 0) in CI.
   comma_ms 0 says a sentence as one part: own words mapped over the whole sentence (1:1 when counts match).

## 0.23.6 (14 Dec 2026, branch `exact-gaps`): exact gaps, stage 6b (Opus 5.5)

His listening of 6a: B (one go) better for Jenny and Alba; Aru broken in B, fine in D. Built D:
1. text.rs: `clauses` also splits after , ; : inside closing quotes/brackets (`"I don't know," he said`): a break
   now in BOTH paths (switch off too: it gets the gap in parts; before, none). `one_go_text(said, parts)` ->
   (text, `Break`s): ellipsis and dash ending a part said as ", " (Ellipsis = 3x), a comma after an abbreviation's
   dot ("e.g.,") `Break::Silent` (espeak says no mark, so no gap), a final comma said as a full stop.
   `frame_rms`, `longest_quiet`, `one_go_cuts(audio, regions, rate)`: per region (mark start -> next word start),
   the longest quiet run (5 ms frames <= loudest/50), >= 20 ms or None; cut = run less 40 ms each side (middle
   when under 80 ms). Unit tests `quoted_commas_split_clauses`, `one_go_text_and_breaks`, `one_go_cuts_in_quiet_runs`.
2. piper.rs `Piper::breaks(&Sentence)`: each , ; : (but the last) -> (mark's id start, next non-mark non-space
   phoneme's id start) in Made samples. lib.rs `Model::one_go` (own run only), `say_in_one_go` tried first by
   say_sentence when parts > 1 and the own run: None (nothing written) -> the split path, with a log line
   "said in parts: no clean pause at a break" (verbose) or "said in parts: N breaks, the voice marked M" (always).
   Loudness on the whole sentence, each piece resampled for pitch, gaps by `out.silence`; word events per piece
   when the text's clauses match (a Silent break joins its parts), else by weight over the whole (6c makes exact).
   A fallback sentence is generated twice (one go, then parts): extra time only for those (Aru ~55%).
3. Test-Kit: new check that at least one sentence was said in one go (prints the counts and lines). Run 244
   (49411068336), titled by the new description input, passed everything first try: Alba's "Wait... what
   happened to the car" in one go, ellipsis gap exactly 300 ms; Alba (noise 0) "Pulling in three, watch..."
   had no clean pause -> in parts, comma 600 -> +633 ms. Breaks and marks never differed.
   NOT tested: his ears on Windows (Reader, switch on), Aru on Windows, other languages (German voices: marks
   should match, untested), word highlighting with one go (still by weight).

## Stage 6a findings (14 Dec 2026, Opus 5.5; no engine change)

Scripts in `tools/dev/exact-timing/` (Python + a Rust helper that runs the real text.rs: `cargo build --release` in
helper/, then `helper dictionary.txt < corpus.txt > sent.jsonl`). Setup: pip sherpa-onnx==1.13.8 onnx soundfile; voices
from the sherpa tts-models release. espeak: pip's espeak-ng lacks `espeak_TextToPhonemesWithTerminator` (Piper's fork):
piperpy.py calls it in sherpa_onnx's own `_sherpa_onnx*.so`. piperpy.py's run matches sherpa (same lengths, ~2e-5).
Corpus: 213 sentences (corpus.txt + corpus2.txt), default rules on. Voices Jenny, Aru (sid 3 and 0), Alba; speeds 60/100/200%.
1. Breaks vs marks: with "..." and dashes said as ", " (one-go text), the , ; : marks match `clauses(said)` 207/213
   (en-gb and en-us alike). The rest: (a) a comma inside closing quotes (`"I don't know," he said`, `'Fine,' she`):
   espeak marks it, clauses() doesn't split (needs `, + closing quotes + space`; it gets no gap today either: a gain);
   (b) a comma straight after an abbreviation's dot ("e.g.,", "etc.,"): espeak drops it (no mark). Dropping the dot
   keeps the mark but changes the reading ("e.g," says "ee-jee", "e.g.," says "for example"), so DON'T: expect no
   mark there (`\w\.,\s`, no gap). With (a) and (b): 213/213. Mismatch anyway -> the split path + log line.
   espeak also splits sentences itself (after `?"`, "Mrs.", closing quote after a full stop: empty `^ _ $`): not breaks.
2. The comma's region (mark id start -> next word's first phoneme id, through ScaleSilence cuts): own pause median
   55-120 ms. Jenny/Alba: the region is mostly quiet (a quiet run <= loudest/50 in ~90-95%). Aru: the previous word
   runs a median ~60 ms into it and the next starts ~60 ms early (sound up to ~25% of loudest), and 30-50% have NO
   quiet run. So never blank the whole region. Method in samples.py (B): inside the region only, take the longest quiet
   run out keeping 40 ms each side (as the split way's trim_silence margin, so the silence matches today's) and put the
   gap there; no quiet run -> at the quietest 5 ms window in the region, 5 ms fades out/in. Ellipsis x3. A final comma
   ("Yes, sir,") said as a full stop. Checked: comma silences A vs B within ~5-25 ms; no extra sharp jumps (B fewer).
3. Words: espeak's space-separated words match the text's in only 148/213 sentences (417/489 clauses): it joins
   function words ("on the" -> ɒnðə, "for a" -> fəɹɐ, "I am" -> aɪˈæm) and expands numbers, money, rules, URLs, smileys.
   So 6c does NOT count words: it phonemizes each word alone and aligns (stress marks, spaces and marks stripped)
   against the sentence's phonemes (align.py, difflib): 925/949 starts exact where the truth is known, all in order,
   26 of ~1,600 words unplaced (put them between their neighbours). In Rust: a plain LCS alignment. Words are the said
   words (after rules); map own words to said words per clause, by weight where a rule changed the count.
4. Samples: Stage6aSamples.zip (passage.txt, 8 sentences: commas, dash, spaced hyphens, ellipsis, quoted commas, colon,
   final comma), Jenny / Aru sid 3 / Alba at 100% comma 100 and 300, 60% and 200% comma 100. A = 0.23.5 (split),
   B = one go with the gap placed as in 2. Loudness: one gain per pair, no apply_loudness. B also gaps quoted commas.

5. HIS LISTENING (14 Dec): B is better than A for Jenny and Alba; Aru's B is broken ("wells", "tomorrowd" "tif", "youd",
   "patienct", "practist"), A much better. Cause (diag.py): Aru's comma is a SOUND, not silence: a hiss (zero-crossing
   rate ~0.6) or a "t"-like burst inside the comma's frames; B, finding no quiet run, cut at the quietest 5 ms in the
   middle of it, leaving half each side. Tried C (remove the comma's sound, keep only voiced edges) and C2 (also always
   keep the last 40 ms): clip.py/clip2.py show words starting with s/sh/th begin INSIDE the comma's frames (all voices,
   Aru most), and for Aru the hiss and that s run together: C2 would still cut 45 of 77 such starts. Not sent.
   D (samples.py `hybrid`, sent): per sentence, one go (B's method) only when EVERY comma has a quiet run >= 20 ms
   inside its own frames; else the sentence the split way (A). rate.py, speed 100%: one go for Jenny 79%, Alba 76%,
   Aru sid 3 38%, sid 0 47% of sentences with commas. So 6b = D, if he agrees; the check costs nothing (the one-go audio
   is made anyway; a fallback sentence is made again in parts: extra time only there).

## Stage 6 plan (14 Dec 2026, he said start 6a; 6a, 6b, 6c done)

Goal: with the exact-timing switch on (the own run), each sentence is said IN ONE GO (no splitting at commas: no
"sirt" burst, no pitch/loudness restart per clause, which is what 0.23.0 wanted), with the comma gap placed at the
exact time of each break, and word events at each word's exact start. Switch off: unchanged (sherpa, split as 0.23.1).
Why it should work where 0.23.0 failed: 0.23.0 GUESSED where the voice paused from the audio; now `Sentence::id_starts`
says where the comma mark's frames are, to the frame (256 samples, ~12 ms), through ScaleSilence's cuts.
Work on a new branch `exact-gaps` from main; hand runs titled (see the top). Each step one Opus job.

6a (Python here, no repo change, like stage 1): answer before building, and make samples for him to hear.
  1. Breaks: espeak drops "..." and dashes (no mark: "Hmm... let" -> "hamlet"), so in one go they'd vanish. Replace
     each with ", " in what is said (ellipsis remembered for x3) and check that the comma/colon/semicolon marks in the
     phonemes then match `clauses(said)` one for one, on ~200 sentences (rules-added commas, money, numbers "1,000",
     abbreviations "e.g.", quotes, a final comma "Yes, sir,"). espeak may also split a sentence itself (mid "?" or "!",
     "Dr."): those are sentence ends in `Made`, not breaks; count them apart.
  2. Gap region: from the comma mark's id start to the next word's first phoneme id (skipping the mark, the space and
     the `_` pads between). How much of the previous word's sound spills into the mark's frames (keep that tail, faded,
     maybe <= 30 ms) and where the next word's sound truly starts (an onset can begin a frame or two early).
  3. Words: do espeak's space-separated phoneme words line up with the text's words (`words()`)? Per clause, how often
     the counts match (numbers, money, rules that change a word into two, hyphenated words, merged function words).
  4. WAVs for him: the same sentences as 0.23.5 says them (split) and one-go with exact gaps; Jenny, Aru (a speaker) and
     one more; comma 100 and 300 ms, speeds 60/100/200%. HE decides by listening whether 6b goes ahead.
6b (engine, `exact-gaps` 0.23.6): `Voicing::Own` gets `Model::made()` returning the `Made` (phonemes, ids, frames).
  say_sentence with the own run and comma_ms > 0: one generate for the whole sentence (lone-word respelling only when
  the WHOLE sentence is one word); breaks from the marks; each break's region replaced by exactly the set gap
  (x3 after an ellipsis, following pace), with the kept tail faded; positions scaled by the pitch shift's resample.
  If the marks don't match the breaks one for one: the 0.23.1 split path, and a log line "exact gaps: breaks don't
  match (N said, M marks)". comma_ms 0: one go, no edits (as now). Pure parts in text.rs with unit tests (mark
  positions, regions, gap placement). Test-Kit already speaks with the own run, so its millisecond gap tests and the
  ellipsis x3 test check this directly; add: no "breaks don't match" line for its texts. Look again at the ellipsis
  flake (always exactly 150 ms for 300 wanted: half; it may vanish with one-go, or show its cause).
6c (0.23.7, DONE, see its section; done per his 15 Dec spec: words phonemized alone + LCS, not espeak's words): exact word events: each word's event at its phoneme word's first id (as written, before the gap edits,
  then moved with them). Per clause: counts match -> exact; else that clause's words by weight inside the clause's
  exact span (still far better than over the whole sentence); clauses don't match -> by weight over the whole, as now.
  Test-Kit: System.Speech SpeakProgress AudioPosition for a known sentence within one frame (+-15 ms) of the expected
  start. The Reader's highlighting is what he will see change.
6d: his listening and the Reader's highlighting on Windows 10 and 11 (switch file on). Then the question for him:
  the own run ON by default (0.24.0: a major change, so the minor number goes up), with the file then turning it OFF.
  Later, optional: drop sherpa's OfflineTts altogether (one engine path; keep the static libs for onnxruntime/espeak).
Not in stage 6: lowering the Sentence pause default (his D4) and the final-comma "t" (with one go, a final comma can
  simply be said as a full stop; check in 6a whether it still bursts).

## 0.23.5 (14 Dec 2026, branch `exact-timing`): a lead-in of silence before speech (Opus 5.5)

He heard the start of the first word of a Reader reading cut off, sometimes (Jenny worst, Aru 04), with the exact-timing
switch on AND off, so not the own run. The engine wrote no silence before the first word: Piper's own leading silence
varies with Rhythm (noise_w), sometimes almost none, and an audio device/stream starting up swallows the first ms (as
TAIL_MS handles at the end). Now `speak` writes `HEAD_MS` (100 ms, text.rs) of silence first, when the call has anything
to say. Every Speak call starts 100 ms later (the Reader speaks the whole text in one call; programs that speak many
short calls get it each time: fall back to 50 ms if he finds it slow). He also confirmed (4d) the own run sounds the same.

## 0.23.4 (14 Dec 2026, branch `exact-timing`): exact timings, stage 4c, the own run speaks (Opus 5.5)

1. With the switch on (file `exact-timing` beside engine.log, read once per process), `load_model` calls
   `espeak::initialize(data_dir)` (espeak_Initialize(AUDIO_OUTPUT_SYNCHRONOUS, 0, dir, 0), once per process, Ok only on
   22050, as sherpa's InitEspeak) and `piper::Piper::load` (2 threads, same noise values); no sherpa OfflineTts is made in
   that process, so espeak is never set up twice. `Model.tts` is now `Voicing::Sherpa(OfflineTts)` or `Voicing::Own(Piper)`;
   `Model::generate(text, &GenerationConfig)` is what say_sentence calls (same speed, sid, silence_scale 0.2). The load
   log line says "own run," when it is. Switch off: exactly as before.
2. The check no longer loads a second copy: with the own run it says "Hello, world." with the voice just loaded (under
   `busy`) and still logs "own model run ok (NN-bit)", so Test-Kit's checks stand, and since Test-Kit creates the switch
   file, every test in the kit now speaks with the own run (intended).
3. Tested on Linux, own run (espeak set up by espeak::initialize, a second initialize ignored) in one process, sherpa in
   another, Jenny and Aru sid 5, 4 texts x 3 speeds: same lengths everywhere; samples within ~5e-5 (Piper's noise is
   random: sherpa alone differs that much between two runs at noise 1e-6). Oddity: the own run gave the same samples in
   two separate processes, sherpa didn't; within a process each sentence still gets fresh noise. Worth a listen in 4d
   (does a repeated sentence sound the same in a new program? It should vary as before). On Windows it does vary:
   CI's "Hello, world." with the same voice took 89 to 108 frames in different processes.
5. Run 49366157727 passed every test, first try, every voice and test speaking with the own run (log: "own run,"),
   64- and 32-bit. Load ~1.9 s (64-bit), ~2.5 s (32-bit); ~206 MB in RAM after the first load (4b's double load: ~305).
4. NEXT 4d: check on Windows (lengths/frames against sherpa at the same settings, his listening with the switch file on
   and off), then merge to main (default off). Stage 6: exact gaps/word events from `Sentence::id_starts`.

## 0.23.3 (14 Dec 2026, branch `exact-timing`): exact timings, stage 4b, the engine's own model run (Opus 5.5)

1. `src/piper.rs`: `Piper::load(model_dir, noise_scale, noise_w, threads)` makes its own onnxruntime session (model.onnx +
   `/Ceil_output_0`; the bytes freed once the session exists), reads tokens.txt and the espeak voice from voice.json,
   `sample_rate` and `n_speakers` (or Piper's `num_speakers`), and whether the 4th input is `sid` (`Session::input_names`,
   new in ort.rs: OrtApi slots 30, 36, 76, 78, read from onnxruntime_c_api.h 1.28.2; `Api::shared()` keeps one table per
   process). `generate(text, sid, speed, silence_scale)` does what sherpa's generate_with_config does: espeak sentences ->
   ids -> one run each with length_scale `(1.0f64 / speed) as f32` (1 at speed 1), sid only if the model takes one (out
   of range -> 0), each sentence through `scale_silence` (a port of GeneratedAudio::ScaleSilence; `SILENCE_SCALE` 0.2),
   joined with nothing between. It returns `Made { samples, sentences }`; each `Sentence` has its phonemes, ids, frames
   per id (pre-cut), start in `samples`, raw/cut lengths and the `Cut`s, with `position(raw)` / `id_starts()` mapping
   frame times through the cuts (for stage 6).
2. Tested on Linux (piper.rs + espeak.rs + ort.rs with the sherpa-onnx 1.13.8 crate, 1 thread, noise 1e-6): bit-exact with
   sherpa's generate_with_config on Jenny and Aru (speakers 3, 0 and 99 -> 0), speeds 1, 1.37 and 0.8, 4 texts (quotes,
   ellipsis, paragraph, ScaleSilence cuts hit). frames x256 = raw length and id_starts' end = sentence end, always.
   Unit tests `piper::tests::silence_scaled_as_sherpa`, `positions_through_cuts`.
3. The switch: the file `exact-timing` beside engine.log (%LOCALAPPDATA%\ModernVoices, like `verbose`), looked for once
   per process (`exact_timing_on`), off by default. In 4b only the once-per-process check uses it: after the first voice
   loads, it also loads that voice with Piper, says "Hello, world." and logs "exact timing check: own model run ok (64-bit):
   loaded in ..., N samples at 22050 Hz, ..." then frees it. Speech is still sherpa's. Test-Kit.ps1 creates the switch file
   and checks for "own model run ok (64-bit)" and "(32-bit)" and no "own model run: " / "own model run failed" line.
   (The engine can't be compiled here: no Windows target. CI is the first compile of lib.rs's part.) Branch builds are
   run by hand (Actions, build, Run workflow, branch exact-timing).
   Run 49359387223 passed every test, first try: both engines compiled; "own model run ok" in 64- and 32-bit, e.g. 64-bit
   loaded in ~2.0 s, "Hello, world." in ~80 ms (32-bit ~2.5 s, ~155 ms); German voices too; never failed.
4. NEXT 4c (Opus): when the switch is on, say_sentence uses `Piper::generate` instead of `generate_with_config` (same
   speed/sid; the Model holds a Piper instead of the OfflineTts), the engine calls espeak_Initialize itself (data_dir;
   espeak.rs's lock), creates no sherpa OfflineTts. Then the Test-Kit switch makes every test use the own run: intended.

## 0.23.2 (14 Dec 2026, branch `exact-timing`): exact timings, stages 1-3 done, stage 4a (Opus 5.5)

1. Stage 1 (Python, no repo change): sherpa-onnx 1.13.8's Piper ids reproduced exactly. With noise 0, our model run gave audio
   bit-exact with sherpa-onnx on 1,030 runs (200 sentences: Aru sid 3 and 0, Jenny; 30 French: Siwis). Ids: `^ _ (phoneme _)* $`
   (pad after ^ is sherpa's own; no pad after $). Phonemes: piper-phonemize's phonemize_eSpeak (espeak clause by clause, IPA,
   NFD, "(xx)" flags dropped; period/?/! add the mark, comma/colon/semicolon add mark + space, others nothing). One model run
   per espeak sentence. A closing quote after a full stop makes an empty sentence `^ _ $` (~0.3 s of near-silence).
   sherpa then runs ScaleSilence(0.2, the default; the engine's `GenerationConfig { ..Default::default() }` uses it): each run of
   |x| <= 0.01 longer than 0.2 s is cut to 20%. So /Ceil times are before that cut (stage 6: map through it, or skip it).
   Quirks (sherpa's too): an ellipsis adds no mark or space ("Hmm... let" -> "hamlet"); dashes add nothing.
2. Stage 2: the engine can call the onnxruntime inside the static libs. Both Windows packages' onnxruntime.lib (1.28.2) export
   `OrtGetApiBase` (x86: `_OrtGetApiBase@0`, stdcall: Rust `extern "system"`). `src/ort.rs` uses the OrtApi table by slot (all
   API v1 functions; slots never move). Tested on Linux in one process with the sherpa-onnx crate: bit-exact with 1 thread;
   with 2 threads up to 2.6e-6 apart (thread sums), /Ceil frames always identical, frames x256 = audio length always.
   The appended `/Ceil_output_0` output works (`ort::with_ceil_output`).
3. Stage 3: `src/espeak.rs` makes the ids with the espeak-ng inside the static libs (cdecl, `extern "C"`): 430/430 sentences
   identical to the reference (Aru, Jenny, Siwis). espeak is set up once per process by sherpa-onnx (call_once, first voice
   loaded); never call espeak_Initialize while sherpa might. espeak.rs has its own lock; sherpa's is private. NFD kept (his
   choice): it changed nothing in tests, but guarantees the match; crate `unicode-normalization` (+ `tinyvec`) added to
   THIRD-PARTY-NOTICES and licenses/MIT-rust-crates.txt.
4. Stage 4a (this build): ort.rs and espeak.rs in the engine, unused except `exact_timing_check` in lib.rs: once per process,
   after the first voice loads, the log gets "exact timing check: onnxruntime 1.28.2 (C API ok); espeak (en-gb-x-rp)
   "Hello, world." -> [...], N ids". Checks: x64 and x86 builds link (if OrtGetApiBase or the espeak functions didn't
   resolve, the DLL wouldn't link), and that log line. First build: both link, onnxruntime 1.28.2 reached in 64- and
   32-bit, but espeak crashed (access violation): the engine's voice.json (installer's Convert-PiperVoice) has `"voice"` at
   the top level, not Piper's `"espeak": {"voice"}`, so the voice was "" and espeak ran with none set. Fixed: voice_name
   reads both; phonemize refuses an empty voice or one SetVoiceByName rejects. build.yml prints the engine log when a test
   fails (the artifact can't be fetched from the container). Then run 49353164960 passed every test. Its first try failed
   one, "an ellipsis pauses three times the comma pause" (150 ms, 300 wanted); the rerun got 300 and main's 0.23.1 got 300,
   so it was a one-off. Watch for it again. The log line in CI: espeak (de) "Hello, world." -> hˈɛloː, vˈɔɾlt., 33 ids. Unit test `espeak::tests::voice_name_and_ids`. The engine can't be
   compiled in the Linux container (windows-rs), so the modules were tested there on their own.
5. NEXT, each one Opus job: 4b the engine's own model run behind a switch, off by default (own session with /Ceil, ids from
   espeak.rs, ScaleSilence port; nothing calls it yet). 4c when on, say_sentence uses it instead of generate_with_config, the
   engine calls espeak_Initialize itself and creates no sherpa OfflineTts (one model copy; the model bytes freed after the
   session is made). 4d check on Windows (sherpa's C API takes noise 0 as "default", so compare lengths/frames at the same
   settings, plus his listening), then merge. Stage 5 (32-bit) is mostly covered by 4a's x86 build; stage 6 exact gaps/events.

## 0.23.1 (14 Dec 2026): splitting at commas back (0.23.0's pause finding failed) (Opus 5.5)

1. His test of 0.23.0: pauses inside words ("bo - ks"), before the wrong word, "..." not x3, many "no pause
   found". Tested here (sherpa-onnx 1.13.8 in Python, Aru sid 3 and Jenny, 5 sentences x3): Piper makes a clear
   pause (>= 70 ms) at only ~50-70% of commas, whatever the mark (; : ... - . tried: none reliable), and stop
   closures look the same. So `say_sentence` splits again, as 0.22.2, but on what is SAID (rules and money
   applied to the whole sentence first): rule commas, dashes and ellipses (x3) get the gap. A part that is one
   lone function word is respelled too. Word events per part when the text's own clauses match, else over the
   whole (written once made). `trim_silence` restored. The 0.23.0 pause-finding fns stay in text.rs, unused.
2. NEXT (his ask, Opus in stages): exact timings. The Piper ONNX computes each phoneme's frames at node
   "/Ceil" (output "/Ceil_output_0"; Aru and Jenny checked); exposed as a graph output it sums exactly to the
   audio (x256 samples), giving each comma's (and space's) time. Plan: (1) Python here: match sherpa-onnx's
   phoneme ids exactly (compare audio with noise 0); (2) can the engine call the onnxruntime inside the static
   sherpa-onnx lib; (3) its espeak-ng; (4) engine runs the model itself behind a switch; (5) 32-bit;
   (6) gaps at the exact comma times, exact word events. Adding the output without an onnx lib: append to the
   file's bytes a ModelProto { graph { output { name: "/Ceil_output_0" } } } (protobuf merges).
   Work happens on branch `exact-timing` (made from main at 0.23.1). Stage 1 needs no repo changes (Python in
   the container: pip sherpa-onnx==1.13.8 (2.x has no espeak frontend), onnx, onnxruntime, phonemizer-fork,
   espeakng-loader; voices from github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/vits-piper-<voice>.tar.bz2).
   Branch builds: Actions, build, Run workflow, pick the branch; the kit is the run's artifact, no release
   (build.yml publishes only from main). Merge to main once stage 4 passes.

## 0.23.0 (14 Dec 2026): each sentence said in one go; comma pauses exact; dashes; lone words stressed (Opus 5.5, plan by Fable)

1. His ask: no more splitting at commas (a clause ending in a comma got a "t" burst, "sirt"; pitch and
   loudness restarted per clause; commas added by rules got no gap). lib.rs `say_sentence` (was `say_piece`)
   makes the whole sentence once (rules + money on the whole), then, when comma_ms > 0, finds the voice's own
   pause at each break of what is SAID (`clauses` on the text after rules) and makes it exactly the set gap
   (his D1: 100 ms means ~100 ms of silence; before it was ~gap + 80 ms, trim_silence kept 40 ms a side, so
   the same setting now sounds shorter). x3 after an ellipsis; gaps follow pace as before. Comma 0: the old
   path exactly (one generate, no edits). `trim_silence` deleted.
2. text.rs: `pause_points` (expected spot by weights, `split_words` splits "wait—no" at the break),
   `quiet_runs` (5 ms frames, quiet = peak <= loudest/50, min 40 ms/tempo clamped 20-60), `match_pauses`
   (in-order DP, score length - distance/8, reach max(350 ms/tempo, 1/5 sentence)), fallback
   `quietest_near` (+-150 ms/tempo, 20 ms window, only if <= loudest/8, 5 ms fades), else no gap and a log
   line "no pause found". `edit_for`/`tidy`/`set_pauses`/`moved`: the own pause shortened or lengthened
   (keeping <= 10 ms of each end). Word events: per clause stretch when the text's clauses match what is said
   and every break was a clear pause, else over the sentence; then `moved`. Engine log shows each break.
   Constants untuned on real voices: check the log ("break k: Clear/Quietest ...") at Rhythm 0/100, speeds
   60/100/200%.
3. His ask (D5): dashes get the comma gap (`dash_at`): em dash with or without spaces, "--", and en dash or
   hyphen only with a space each side; not brackets. His D3: commas/dashes rules put in get it too (README
   Comma pause text updated, a few words).
4. Lone words (not the comma work): espeak leaves ~28 function words unstressed when one is the whole
   sentence ("and" -> "anl"). `lone_word_respelling` (English voices, after rules): and->andd, the->thee,
   of->ovv ... checked with espeak-ng (phonemizer, en-us and en-gb). they->"ðay", than->"ðan" (any th-
   respelling gave θ; the letter ð gives ð and stress), their->"there". The word reported stays the original.
   CHECK on his PC that the bundled espeak-ng-data reads "ð" the same (say "they." alone).
5. Not built: lower the Sentence pause default later (his D4: sentences now start a little later, made whole).
   with_end_mark leaves a final comma ("Yes, sir," at a line end): the "t" burst can still happen there.

## 0.22.2 (14 Dec 2026): Speed & Pauses tidied; the preview text in a file (Opus 5.5)

His asks: Rhythm note "How much a voice varies its timing and how long it holds each sound."; Expression
note "How much a voice varies its pitch and tone. Values above 100% can cause wobbly or slurred sounding
speech."; "as made" -> "unmodified" (Rhythm at 100: "(default, unmodified)"; override sliders too); the
"Preview uses a new value straight away..." note under the Advanced settings box (`HeardNote`); Reset to
defaults moved below everything, on the right (its defaults line to its left; `PausesReset`), Advanced box
straight under the pauses' frame. Test checks that order and Reset's right edge on the frames'.
Value column (`OneLineValues`) now also fits "(unmodified)": Rhythm at 100 shows "100%" / "(default," /
"unmodified)", bold (`LabelWidth` measures as a label does; test checks no extra line).
Preview text: typed text was already forgotten when Config closes (never saved). New: the English text is
`C:\ProgramData\Modern Voices for Windows\Preview text.txt` (`PreviewTexts.FilePath`), made by Config with the
program's text when missing (UTF-8 with BOM), read once per run; empty = the program's own. Other
languages keep their built-in texts. Self-test: changed file shown, emptied falls back, file restored.

## 0.22.1 (14 Dec 2026): Rhythm first and 100% by default; an ellipsis pauses 3x the comma pause (Opus 5.5)

1. His ask: Rhythm default 100% (as made), Expression stays 60%; Rhythm above Expression (with the other
   timing sliders) in Speed & Pauses and the override section. Engine DEFAULT_RHYTHM_PERCENT /
   DEFAULT_EXPRESSION_PERCENT (`Vary::default_percent`); Config `Store.VariationDefault(part)`, label
   "(default, as made)" at 100 for Rhythm. Store.Parts is now { rhythm, expression }.
2. His ask: "..." read as a pause 3x the comma pause. In the engine (every program, not just the Reader):
   `text::ellipsis_at` ("…" or 3+ full stops), `sentences` no longer ends a sentence there, `clauses`
   cuts after it (and its closing quotes) when more follows, even "wait...what"; lib.rs speak: the gap
   after a piece that `ends_in_ellipsis` is comma_ms * 3. Comma pause 0: no split, no gap (before, "... "
   ended a sentence: a sentence pause). Test-Kit (0.22.2): expression and rhythm 0, the same ellipsis
   sentence at comma 100 and 200 ms: 300 +-40 ms longer (comparing with a comma version varied 243-393).

## 0.22.0 (14 Dec 2026): Voice variation split into Expression and Rhythm (Opus 5.5)

His ask, after asking what the slider does: two sliders, **Expression above Rhythm**, everywhere there was one.
- Expression scales Piper's noise_scale (intonation, colour; the one that wobbles/garbles when high);
  Rhythm scales noise_w (duration predictor: how long sounds last). Told him the split isn't perfectly clean.
- Keys: expression_percent / rhythm_percent (settings.json), own_expression_percent / own_rhythm_percent
  (a voice's own), s_own_expression_percent / s_own_rhythm_percent (a speaker's block). **Where one is not
  set, the old key at the same level (variation_percent, own_variation_percent, s_own_variation_percent)
  stands for both** (engine `text::part_percent`, Config `Store.ReadPart`, VoiceConvert Get-SpeakerSettings):
  no migration on update. Config's SetVoiceVariation/ClearVoiceVariation split an old own_variation_percent
  into both parts first (`SplitOwnVariation`), so changing one keeps the other. SetSpeaker rewrites the block
  (old key dropped).
- Engine: `Vary` enum (lib.rs has its own `Part`), `variation/own_variation/speaker_variation(info, [speaker,] part)`; load_model's key
  has both amounts. text.rs tests run standalone: `rustc --edition 2021 --test src/text.rs`.
- Config: `VariationBars["expression"|"rhythm"]`, sliders "Own expression"/"Own rhythm", per-part
  moved/stored/cleared dictionaries, `ResetOwnVariation(part)`, `VariationState(part)`. Heading "Advanced
  settings". Tests: each part saved alone, old global key read as both, voice override Expression alone,
  old own key split, speaker 35/75, Expression above Rhythm in both frames.
- VoiceConvert Set-SpeakerSettings: -Expression -Rhythm (was -Variation). Test-Kit: rhythm 0 with
  expression 100 gives the same length twice (rhythm is the timing).

## 0.21.4 (13 Dec 2026): the Reader's voice list shows a nickname with its accent (Opus 5.5)

His ask: "Storyteller (British)", not "Storyteller" (other voices were already "Alba (British)", "VCTK p239
(British)"). A nickname replaces the brackets in Windows' name, so the accent is worked out:
`MainForm.AccentOf(token)` reads the token's VoiceId (catalogue key, "#speaker" for one of several),
`AccentOfKey`: en_GB British, en_US American, else from catalogue.json (program folder, then %TEMP%'s copy)
by Config's rule (language, plus country where the catalogue has the language from several), else
CultureInfo's language name. Catalogue read once, only when a voice has a nickname. Self-test checks the
English codes, a speaker's key, and de_DE starting "German".

## 0.21.3 (13 Dec 2026): the message on hiding only once per start (Opus 5.5)

His ask: show it the first time the X hides the Reader, not again until the Reader is restarted (and never
with "Don't show this again" ticked). `noticeShown` in MainForm, set as it is shown.

## 0.21.2 (13 Dec 2026): tray menu and message, his wording (Opus 5.5)

1. Icon menu: "Keep running here when closed" renamed "Close to tray" (his words); new "Instant read copy",
   ticked in step with the window's "Instantly read on copy" box (each sets the other; the box saves it).
2. The message (his text): "Reader still running in system tray." / "Right click icon and choose Exit",
   "Don't show this again", OK, Exit Now (was "Quit the Reader"). He says "system tray" himself.
3. The message sits in the primary screen's corner by the notification area (`Program.NoticePlace`:
   working area's bottom right, 12 px in; top/left when the taskbar is there). Test checks bottom right.

## 0.21.1 (13 Dec 2026): the Reader closes to the notification area (plan by Fable, built by Opus 5.5)

His ask: a tray icon; he chose close-to-tray (X hides, Reader keeps running) with a message saying so.
Planned on Fable (PLAN-0.21.0.md, not committed), Parts 1 and 2 built together as 0.21.1 (0.21.0 not built).
His decisions: X **pauses** reading, but "Instantly read on copy" still reads copies while hidden; Ask
with no one to answer (shutdown, --quit) **keeps** the text.
1. Reader `OnFormClosing`: `ShouldHide(reason)` (UserClosing, not `exiting`, State.CloseToTray, not the
   test) -> `GoToTray()`: pause if playing, Remember, Always: text kept now, `Hide()` (never touch
   ShowInTaskbar: it recreates the handle), then the message (`Program.TrayNoticeWindow`: OK / Esc / its X
   stay, "Quit the Reader" (DialogResult.No) ends; "Don't show this again" -> State.TrayNoticeOff).
   Otherwise the old ending: Ask is asked only when a person closes (tray Exit; hidden: question centred on
   screen); Ask unattended: kept; Never with KeepText left from a hide: cleared. Tray icon removed.
2. NotifyIcon (`MakeTray`, small icon via ExtractIconEx) shown **whenever the Reader runs** (deviation
   from the plan: keeps the setting reachable without a new control on the crowded bottom line). Left
   click: `Wake()`. Menu: Open Reader (bold), Stop reading, "Keep running here when closed" (State.CloseToTray,
   default on), Exit (`ExitForGood`). Tooltip adds (reading)/(paused).
3. Signals: registered messages ModernVoicesReader.Show / .Quit, PostMessage(HWND_BROADCAST) (reaches
   hidden windows), ChangeWindowMessageFilterEx for an elevated Reader. Main: a second start with no
   other Reader window shown (hidden only) broadcasts Show and exits 0, no question; with one shown, the
   old question. Config needs no change (its watch sees the second Reader exit).
4. `--quit` (before the mutex): broadcast Quit, wait up to 8 s for other Readers to end; 0/1.
   Install.ps1 `Close-OurPrograms` runs the **kit's** Reader --quit first (an old Reader would open),
   then the old CloseMainWindow/Kill loop. Uninstall.ps1 now ends the Reader (--quit, then Kill).
5. Tests: SelfTest (TestTray hook): X hides with text kept in the box, Ask writes nothing, Show signal
   shows, only UserClosing hides, Always writes at once, Quit with Ask keeps / Never doesn't, setting off
   ends it, the message's buttons and fit (picture reader-tray-notice.png). Test-Kit (real processes,
   state.json TrayNoticeOff set then restored): opens, the X (WM_SYSCOMMAND SC_CLOSE) hides, second start ends and
   shows it, --quit ends it.
Compile-checked locally with Mono against a System.Speech stub (/tmp; not in the repo).
**WinForms reports an outside WM_CLOSE (Process.CloseMainWindow) as TaskManagerClosing**, so it ends
the Reader (first CI run #fa95324 failed on that in Test-Kit only; good for older installers' fallback).
Not covered by tests: the question at tray Exit while hidden, Windows shutdown, Explorer restarts.

## 0.20.10 (13 Dec 2026): nickname checks only at the moments they matter (Opus 5.5)

He found 0.20.9's look every second "massive overkill" for something rare; his design instead:
1. Reader: `CheckVoices()` when the window is activated (as before), when the voice list drops down
   (first thing in voiceBox.DropDown) and on the previous/next voice arrows (before StepVoice; the
   self-test's StepVoice calls are unchanged). No timer. Still not while reading, paused or saving.
2. Config: `CheckNicknames()` once when the window is activated. No timer.
Not covered by the build's tests; his to try.

## 0.20.9 (13 Dec 2026): nicknames show in the other program without a restart (Opus 5.5)

His report: with both open, a nickname set in the Reader didn't show in Config until Config was restarted,
and one set in Config didn't show in the Reader until it was restarted.
Cause: Config redrew its Voice manager list only after its own nickname change; the Reader looked again
only when its window was activated, and not then while reading/paused/saving (so not with it beside Config).
1. Reader: `CheckVoices()` (from OnActivated and a 1 s `voicesWatch` Timer started after the first
   FillVoices): `VoicesNow() != voicesSeen` -> RefreshVoices, unless loading, saving, reading or paused,
   or the list is dropped down (then the next tick, once safe).
2. Config: `CheckNicknames()` (from Activated and a 1 s `nickWatch` Timer): compares `NicknamesNow()` (the
   Nicknames key's values, sorted) with `nicknamesSeen` (set at the top of UpdateInstalledList); on a change,
   UpdateInstalledList and the same voice selected again. Not while a nickname is being typed (NickEditing).
   `Voices.OurSettings` made public for it.
Not covered by the build's tests (no test sets a nickname from the other program); his to try.

## 0.20.8 (13 Dec 2026): a note about fonts in the installer (Opus 5.5)

He has thousands of fonts installed, no font manager, and sees the same hangs in other programs (Adobe): he
agrees fonts are the cause. Told him: GDI+ builds its own font list per process (~750 ms for him every
start, ~17 s when the files are cold); no outside program can fix the per-process cost; a font manager is
the general fix; Windows 11 doesn't change it. Offered (not built): Reader kept running in the background
(Fable), Segoe UI from its file via PrivateFontCollection (Fable, may not help), a "keep fonts warm"
scheduled task (experiment).
1. Install.ps1, under "Please wait..." (voice test), only when `$interactive` (hand install; not Repair or
   Config's Apply): a yellow note that with thousands of fonts Config and the Reader can sometimes take up
   to 20 s to open, other programs too, and a font manager fixes it. Shown to everyone installing by hand,
   whatever their font count (his ask as worded; a count check was offered).
   CI's install is unattended, so the note is not seen by Test-Kit.

## 0.20.7 (13 Dec 2026): the Reader's own warm-up (Opus 5.5)

His 0.20.6 Reader-start.log, one slow start (Windows up 29 h, from the Start menu): .NET start 46 ms, "first
font and icon" 17,060 ms SLOW, every other step under 100 ms. I WRONGLY took it for the first open after the
install (he had only pasted the slow entry; the log had others): it was NOT. So the 17 s first font happens
at random times, not only after installs, and the warm-up below doesn't address it (harmless; kept). Asked
him for the whole log to compare normal starts' first-font time and how often it happens.
His whole log (8 starts, 13 Dec 06:23-10:15, from Config and the Start menu): "first font and icon" is
726-750 ms on EVERY normal start (about 3/4 of a ~1 s open), 1004 ms once (08:12, after ~1 h 50 idle),
17,060 ms once (10:15, ~2 h after the last open). Everything else identical each time. Config's 0.19.0
slow start was 17.6-18.0 s in the same step: a near-fixed ~17-18 s. Leading guess (not proven): .NET/GDI+
loads Windows' whole installed-font list for the first font of each process; 750 ms suggests many fonts
installed (he is a graphic designer), and ~17 s is that list read cold from disk / the font cache rebuilt.
Asked him for his font counts (Windows\Fonts and per-user fonts) and whether he uses a font manager.
1. `ModernVoicesReader.exe --warm` (`Program.Warm`): the Reader's fonts (Segoe UI 9-14, bold, MDL2 11),
   measured with TextRenderer and GDI+, and its icon; no window; exit 0.
2. Install.ps1 (interactive path): starts Config's and the Reader's --warm together, waits up to 90 s in all
   ("Getting Modern Voices Config and the Reader ready ...").
3. Test-Kit checks the Reader's --warm ends by itself with exit 0.
4. Reader log: the old step is split into "screen scale", "first font (Segoe UI)", "window size and icon".
If his first open after this install is still slow: the split says font or icon. If "sometimes slow" happens
again later (not after an install), it is something else: ask for those lines.

## 0.20.6 (13 Dec 2026): "Opening the Reader..." window, Reader start-up log (Opus 5.5)

His report: the Reader is sometimes slow to open, both the first open after a restart/install and at other
times, from Config and from the Start menu. He asked for a loading popup (also to stop repeat clicks
starting several Readers) and a timing log.
1. **Config, `OpenReader`**: shows `OpeningWindow("Opening the Reader...")` (borderless, palette.Input, 2 px
   TabOn edge like "Powered by", centred over Config, AppStarting pointer) BEFORE `Process.Start`, so it
   covers Windows' check too. A 150 ms Timer closes it when the new process has a main window (`Refresh`,
   `MainWindowHandle`; the Reader's "already open" question counts), has exited, or after 60 s. While
   `readerOpening` is set, Open Reader clicks do nothing (button not greyed: flat buttons grey badly).
   Self-test checks the window is made and the text fits; picture `opening-reader.png`.
   Not covered: Start menu double-starts (the Reader's mutex question already handles a second copy).
2. **Reader, `Startup` class**: marks from `Main` (Begin) through the constructor (first font/icon,
   `new SpeechSynthesizer`, Build, FillVoices with count, Restore with kept text length), window built,
   Shown, first Application.Idle (then Save). Before Main: process StartTime vs now; from Config, the click
   time comes in env `MODERNVOICES_CLICKED` (UTC ticks, cleared after reading), so the log shows Windows'
   check + process creation separately. Header: date, version, Windows uptime (to spot after-restart
   starts). Steps >= 1000 ms get "SLOW". Last 30 starts in `%AppData%\Modern Voices Reader\Reader-start.log`
   (uninstall removes that folder already). Self-test never begins it (Mark/Save are no-ops).
   Remove once the slow step is found and fixed.

## 0.20.4 (13 Dec 2026): Voice column, Preview beside the title, double-click a handle to reset (Opus 5.5)

His three asks: (1) Voice column fits "Northern English Male" (`ConfigForm.LongVoiceName`): 172 -> 180 px
at 100%, taken from Speaker, Nickname, Size in shares, none below its floor ("p999"/heading, "Add
nickname", "999 MB"/heading). (2) Speed & Pauses: Preview just after the title, 16 px like Reset after
"Modify ..." (column 2 takes the rest; "Preview with" and its list stay right). (3) Double click on a
slider's HANDLE resets that slider only: Windows' trackbar sends no double clicks, so ShadedBar counts two
WM_LBUTTONDOWNs on TBM_GETTHUMBRECT within DoubleClickTime/Size (`PressHandle`, `HandleDoubleClick`);
`WireHandleResets`: Voice Modifier speed -> maker's, Boost/Amplify -> defaults, override pauses -> 0,
override variation -> follows all voices again (`ResetOwnVariation`, `variationCleared`: saves no own
variation, clears a voice's own_variation_percent / omits the speaker's); Speed & Pauses -> Store defaults.
Disabled sliders ignore it. Output volume slider (plain TrackBar) not included. Not tried with a real mouse.
Noticed, not changed: Speed & Pauses' value "none (as said)" wraps onto two lines (dark-2.png).

## 0.20.3 (13 Dec 2026): no flashing when moving between voices (Opus 5.5)

His report after 0.20.2 (darker greys liked; light background behind sliders gone): sliders still flash
moving through the voices; holding Up/Down, the section outline flashes too. Causes: (1) Windows unselects
the old row (SelectedIndexChanged, 0 selected) before selecting the new one: UpdateInstalled greyed the
sound sliders and ungreyed them each switch. Now the 0-selected update is BeginInvoked (`emptyPending`)
and skipped if a row is selected by then; code that empties the list still calls UpdateInstalled itself.
(2) The frame (TableLayoutPanel, outline drawn in Paint, Invalidate on Resize) wasn't double buffered: now
`FramePanel` (DoubleBuffered). Test: 4 row switches, `SoundBarsGreyedCount` 0; nothing selected still
greys. Not seen on a real screen. If the outline still flashes, next step: WS_EX_COMPOSITED on the page
(buffers native children too; riskier), or SuspendLayout around the heading change.

## 0.20.1 (13 Dec 2026): no light flash on sliders in dark mode (Opus 5.5)

His report: dark, selecting VCTK p283 or Northern English male (back and forth) made Boost and Amplify
flash light before going dark, every switch. Likely cause (not reproduced: no real screen here): a
trackbar's background erase (WM_ERASEBKGND) fell to Windows' default, the trackbar class brush (light
grey), before WM_PAINT drew it dark. ShadedBar now fills its own BackColor on WM_ERASEBKGND while dark
(Fade set). Why only those rows wasn't pinned down. Self-test `ErasedTo()`: erased 32,32,32 = background
(run #208). If it still flashes, ask whether Dictation speed flashes too and whether 0.19.15 did it.

## 0.20.0 (13 Dec 2026): greyed-out sliders in dark mode faded, not redrawn (Opus 5.5)

His report: dark mode, override unticked: Sentence pause and Paragraph gap had a thicker dash at the far
left, Voice variation had stray ticks there; light mode fine. Cause: 0.19.6's ShadedBar wiped Windows'
drawing and redrew line, ticks (its own end ticks + TBM_GETTICPOS) and handle by hand; the two sets of
tick positions disagreed. Fix (his idea, "reduce opacity"; per-control opacity doesn't exist in WinForms):
ShadedBar now handles WM_PAINT itself while disabled and dark: Windows draws into a bitmap
(WM_PRINTCLIENT, a `rendering` flag lets it through), each pixel is blended to BackColor keeping
`ShadedBar.Fade` (0.4), then blitted (WM_ERASEBKGND swallowed: no flicker). DrawToBitmap gets the same.
Self-test: lightest pixel 233 -> 112 (run #207). Screenshot override-greyed-dark.png checked: ticks even.
He asked if this suits all of dark mode: told him no (text fringing, theme animations, colours with
meaning, high contrast, cost); only for dimming something Windows already draws right. He chose 0.20.0
for this build himself.

## 0.19.15 (12 Dec 2026): Voice variation back in the override section, per speaker too (Opus 5.5)

His ask: a Voice variation slider in the override section that REPLACES the all-voices one (20 = 20%),
not + / -. HIS CHOICE (asked; told him it is RAM, only while in use, nothing on disk): PER SPEAKER, with a
model copy per amount in use (this reverses Nov's "variation stays per voice").
1. Engine: `text::speaker_variation(own, speaker)`: a speaker block with s_own_pauses 1 and
   `s_own_variation_percent` -> that; block ticked without it, or s_own_pauses 0 -> None (all voices');
   no block / block silent on s_own_pauses -> the voice's `own_variation` (own_pauses 1 +
   own_variation_percent, as before). `load_model` takes the speaker; the cache key already has the amount,
   so another amount is another model (~75 MB) while in use; max_models still caps them.
2. Config: `Sliders["Own variation"]` (0-150, steps of 5) last in gapGrid; `OwnKeys` = GapKeys + it for
   the greying. Untouched it shows the all-voices value and nothing is saved; saved once it has a value or
   is moved off the all-voices one (`GlobalVariation()`). Voice rows: Store.SetVoiceVariation; speaker
   rows: SetSpeaker's new `variation` (s_own_variation_percent). Tick now reads "Override pauses and
   variation for the selected voice" (menu tooltip, kit README too). Installed voices.txt adds ", variation 20%".
   Store.ClearVoiceVariation for the self-test's tidy-up.
   BUG caught by CI run #203 and fixed before delivery: the slider showed the all-voices value as it was when
   the row was selected; changing Voice variation on Speed & Pauses then saving any override slider wrote
   that stale value as the voice's own. Now `variationMoved` / `variationStoredForRow`: saved only once it
   has its own or was moved; `FollowAllVoicesVariation` keeps an untouched row's slider on the all-voices value.
3. VoiceConvert: Get-SpeakerSettings .Variation, Set-SpeakerSettings -Variation (-1 = none). Test-Kit: Repair keeps 35.
Not heard live: a program already holding the voice needs to take it up again (Preview is a new process).

## 0.19.14 (12 Dec 2026): override sliders in 10 ms steps (Opus 5.5)

His ask: the three override sliders move only in 10 ms steps (+0, +10, +20 ...). SmallChange and
LargeChange 10 (arrows, Page Up/Down, a click on the track), and `SnapToTens` snaps a drag to the
nearest 10 in ValueChanged. Self-test: 37 snaps to 40. The all-voices sliders are unchanged (steps 50/250).

## 0.19.13 (12 Dec 2026): override pauses are + / - ms; old own pauses reset; comma 60 -> 100 (Opus 5.5)

Voices AND speakers in one build (the planned 0.19.14 is folded in: Config's speaker rows save the same
sliders, so switching only voices would have written offsets into the old absolute s_ keys).
1. Keys: a voice's own file `"pauses": { "own_pauses", "sentence_add_ms", "comma_add_ms", "paragraph_add_ms" }`;
   a speaker block `s_own_pauses`, `s_sentence_add_ms`, `s_comma_add_ms`, `s_paragraph_add_ms`. The old
   absolute voice keys (sentence_ms ... in a voice file) and s_sentence_ms ... are NOT read any more (a
   ticked old voice = offsets 0 = the all-voices pauses). settings.json keeps sentence_ms/comma_ms/paragraph_ms.
2. Engine: `text::signed` (number() refuses < 0), `Pauses::offsets`, `Pauses::plus` (clamped 0..10000),
   `speaker_pauses` reads the _add_ keys; say(): `own_pauses.map_or(global, |o| global.plus(o))`.
3. Ranges (his): sentence +-1000, comma +-500, paragraph +-1500 (`Store.*OffsetLimit`, VoiceConvert
   `$OffsetLimits`, `Test-Offsets`). Sliders step 10 / 50, ticks 250, 0 in the middle. Values:
   `FormatOffset` "+20 ms", "\u221210 ms" (minus sign), "no change". Tick KEPT (his choice).
   Installed voices.txt's Pauses line shows the offsets the same way.
4. Install.ps1 `Initialize-SettingsFolder` (every install): once, unless settings.json has
   `"pause_offsets": 1`, a saved comma of exactly 60 becomes 100 (he never picked 60; he said "go"),
   then the mark is written (a new install gets it too). `Reset-OldOwnPauses` (VoiceConvert) every time:
   a voice file's pauses block without _add_ keys -> own_pauses 0 and offsets 0; old speaker pause keys ->
   s_own_pauses 0 and offsets 0 (rest of the block kept). Files already new are untouched.
5. Tests: text.rs `pause_offsets`, lib.rs Settings tests; Config self-test (-300 / +40 / no change, ranges,
   the file's keys); Test-Kit (Alba -700 = 300 ms, +400 = 1400, -1000 = none, +600 comma refused, the old
   form ignored then reset and idempotent, p239 -700, Repair keeps -300, fresh settings.json comma 100 +
   mark, Update step: 60 without the mark -> 100).

## 0.19.12 (12 Dec 2026): default comma pause 100 ms (Opus 5.5)

HE SPLIT the pause-offsets job (see 0.19.11's NEXT JOB) into smaller Opus builds:
  0.19.12 comma default 100 ms (this); 0.19.13 voice-level + / - offsets (engine, Config, VoiceConvert,
  Test-Kit, Installed voices.txt, kit README; saved own pauses reset to 0; new key names);
  0.19.14 the same for speaker blocks (s_ keys): FOLDED INTO 0.19.13 (see its section).
Comma default 60 -> 100: engine DEFAULT_PAUSES, Config Store.CommaDefault + the defaults note,
VoiceConvert $PauseDefaults and Set-SpeakerSettings' default, kit README. A new install writes 100 to
settings.json; Reset to defaults sets 100. An existing settings.json keeps its saved value (60 stays 60):
he was asked whether to move a saved 60 to 100: done in 0.19.13. kit README's first line had lagged at
0.19.8: now 0.19.12.

## 0.19.11 (12 Dec 2026): a voice's own speed no longer changes its pauses (Opus 5.5)

HIS CHOICE: he evens out the voices' pace with each voice's Dictation speed (VCTK 71%, HFC Male 125%
sound alike), so their gaps should stay alike. Engine `say`: `pace = speed` (the program's rate x the
speed for every voice), no longer divided by the voice's length_scale. The gaps still follow the
all-voices speed and a program's rate. Piper's own short silence at a sentence's end is in the speech
and still follows the voice's speed (commas are trimmed, so fully even). Test-Kit: Alba at its own 125%
keeps the 1000 ms gap. Config's labels already used only the all-voices speed.

NEXT JOB (his, asked to do separately, in a fresh chat): the override pause sliders become + or - ms
on top of the all-voices pauses (e.g. comma 60 ms for all; one voice +20 = 80 ms, another -10 = 50 ms).
Needs: negative slider ranges, total clamped at 0, per-speaker blocks, engine, Config, VoiceConvert.ps1,
Test-Kit, Installed voices.txt, kit/README.txt. A Fable job (said so; he picks the model).
HIS DECISIONS (12 Dec 2026, asked in the 0.19.11 follow-up chat; he confirmed 0.19.11 works well):
- Saved own pauses (absolute today, voice-level and speaker blocks) are RESET TO 0 on update, not
  converted: every voice follows the all-voices pauses until he sets it again. Use NEW key names for the
  offsets (so an old absolute value is never read as an offset) and drop/ignore the old absolute keys.
- Ranges: sentence -1000..+1000, comma -500..+500, paragraph -1500..+1500 ms. Total never below 0.
- KEEP the "Override pause duration for the selected voice" tick: unticked = all-voices pauses, ticked =
  his + / - offsets apply.
- ALSO in this build: the default comma pause becomes 100 ms (was 60): engine DEFAULT_PAUSES, Config's
  defaults/Reset, a new install's settings.json, Test-Kit, kit README. Ask whether an existing install's
  saved 60 should become 100 too (not yet asked/answered).

## 0.19.10 (12 Dec 2026): Reset puts the speed back to the maker's (Opus 5.5)

HIS CHOICE: Voice Modifier's Reset sets Dictation speed to the voice's own speed as Piper made it
(`Store.MakerLengthScale`: voice.json's length_scale, 1 if none; VCTK 71%, HFC Male 125%), not 100% for
all. Amplify/Boost reset as before (MAX, 1.5x). Nothing but Piper writes length_scale into voice.json
(user speeds go to the own file, Set-VoiceSettings / Store.SetVoice).

## 0.19.9 (12 Dec 2026): slider order, Installed voices.txt layout (Opus 5.5)

1. Voice Modifier's sliders, HIS ORDER: Dictation speed, Boost, Amplify (top to bottom; kit README too).
2. Installed voices.txt, HIS LAYOUT (blank line between voices, 4-space indent):
   `1. Alba (British)     [en_GB-alba-medium]    Nickname: none    Quality: Medium`
   `    Speed: 111%    Boost: 1.5x    Amplify: MAX`
   `    Pauses: sentence +500 ms, comma +90 ms, paragraph +1200 ms` (or `Pauses: Default` without its own).
   A speaker: `Aru (British), speaker 04     [...]`. SettingsWords now returns the two lines.
3. "Some voices remembered their speed" after uninstall + reinstall (VCTK p283 71%, HFC Male 125%): NOT
   remembered. Their Piper voice.json length_scale is 1.4 and 0.8; a voice with no own file shows that.

## 0.19.7 (12 Dec 2026): the installed voices list, columns, Open Reader at the top (Opus 5.5)

1. `SaveVoiceList`: Documents\Modern Voices\Installed voices.txt (HIS CHOICE, asked first: Documents,
   with voice/speaker/quality, nicknames, settings; Config does NOT read it back, "not now"). Written at
   the end of UpdateInstalledList (opening, after applying, after renames) and in WindowClosing; not
   overwritten when no voices are installed. UTF-8 with BOM, CRLF. Each row: name (accent), speaker,
   quality, [catalogue key]; Nickname; `SettingsWords` (Amplify/Boost/Speed as the sliders show them,
   own pauses or "as for all voices"); a line with the Speed & Pauses values. Uninstall does not touch it.
   `VoiceListFile` is pointed at the test folder by the self-test (its text goes in the log).
   If Config ever runs elevated as ANOTHER account, Documents is that account's.
2. Columns: Default measured to its word (+Px(16)); the room "Windows default" took is shared by Speaker,
   Nickname, Accent. Nickname, Gender, Accent, Size (and Default, Speaker) centred, headings too.
3. Close is gone from the bottom (the object stays, for Esc via ProcessDialogKey and Busy greying).
   Open Reader is in the header (tabStrip column 2, before Windows' speech settings), Px(16) after the
   stretch; headerNeeds counts it. The bottom: message | Apply changes | Done, at the right.

## 0.19.6 (12 Dec 2026): Voice Modifier, darker greys, alignments (Opus 5.5)

1. The first tab is "Voice Modifier" (was Voice Manager; kit README too; code still says Voice manager).
   Its "Windows default" column is "Default" (a kept column order or sort naming "Windows default" is
   mapped to it). "Changes are saved straight away" is 10.5 pt.
2. Greyed out sliders, dark: `ShadedBar : TrackBar` (every AddSlider bar) paints over Windows' drawing
   after WM_PAINT when disabled and `ShadedBar.Shade` is set (ApplyTheme: 78,78,78 dark, null light):
   channel, ticks (TBM_GETTICPOS + both ends), a plain handle. Greyed names/values: `GreyedWords`
   (110,110,110 dark; Muted light). Picture override-greyed-dark.png; `DrawnShaded` checked.
3. Bottom message back to 11 pt; its words start on the preview box's left edge (the frames' line):
   AlignStatus left = frameX - barX - StatusInset. Self-test changed.
4. Progress bar: its row Px(22), margin (3, 0, 3, Px(8)): higher, 8 px above the buttons.
5. Add/Remove: the empty warning line is hidden until there is a warning; the US tick's top margin makes
   the room under the size line half what it was.
6. Speed & Pauses title line: three columns (50% | auto | 50%): title (words on the frame's left line),
   Preview button in the middle, "Preview with" + list (Px(240)) ending on the frame's right line.

## 0.19.5 (12 Dec 2026): Voice Manager rows, Speed & Pauses framed, Pronunciation tidy (Opus 5.5)

Voice Manager:
1. Every row names its voice (`ShowInstalledCells`; size still once per voice while grouped); a voice of
   one speaker has an EMPTY Speaker cell (was "n/a").
2. The override pauses always show; unticked (or no voice) they are greyed: `ShadeOwnPauses` (bars
   disabled, name and value in palette.Muted; re-applied after ApplyTheme). `OwnPausesShown` = usable,
   `OwnPausesGreyed` for the test; `PeekOwnPauses` is now a no-op.
3. `FitHeight` (on Load): the window grows to fit the first three tabs' content, capped at the working
   area, centred again. Self-test checks it.
4. Bottom message 12 pt (`StatusFont`).
Speed & Pauses (rebuilt top): title + "Preview with" line on one row (`titleLine`; the preview flow ends
on the frame's right line); room above the title doubled (page padding + its margin, added again); the
frame's top margin keeps the old title-to-Dictation-speed distance (the height "Preview with" had). The
four sliders, their notes and the "pauses get shorter" note are in `GlobalFrame` (FrameSliders, so the
same columns as the Voice manager's); Reset to defaults below it, outside; "Advanced setting" heading +
Voice variation in `AdvancedFrame`. Self-test: title words on the names' line, preview on the title's
line ending on the frame line, frames' contents, frames/names/sliders where the Voice manager's are.
Pronunciation: column "Conditions" (was Matches); list Px(14) lower; the ticks/buttons flow right-
aligned (`WordTools`); instructions (`WordHelp`) Px(20) under them, left. Self-test checks.
Installer: "  Please wait..." after "testing each voice through Windows' speech API".
(First build's pictures: the override sliders were still hidden: FillInstalled also set gapGrid.Visible,
removed. The title's room above: + Px(10) to reach double the 23 px seen from the tabs before.)

## After 0.19.4 (12 Dec 2026, no build yet; goes in the next one)

He asked whether this should be a fork of Spoken Players. Answer: no, its own repo is right (~4% of the
project's lines come from it: about 510 lines of lib.rs and log.rs; Config, Reader, installer, text.rs all
new; the upstream Inno Setup installer unused); README already says "based on" and credits f-rolf.
GPLv3 5a: lib.rs and log.rs now say they were changed from the Spoken Players engine by Lumoti, Nov-Dec
2026 (committed with [skip ci], so 0.19.4's release was not rebuilt).

## 0.19.4 (12 Dec 2026): Reader text size (Opus 5.5)

"Text size" label + `sizeChoice` dropdown right of the nickname's tick (top line columns 6, 7; the fill
column is 8, Speed 9-11). Sizes `TextSizes` 9-28 pt, default 10.5 (as before), kept as `State.TextSize`
(an old state.json without it reads 10.5). `SetTextSize` keeps the selection. Drawn by DrawSaveChoice (now
works for any dropdown via sender). The speed slider is Px(110) (was 150). Self-test: 14 pt set and kept.

## 0.19.3 (12 Dec 2026): Reader touches (Opus 5.5)

1. From the start, play/pause and stop are drawn SOLID (`Solid(b, shape)`, `PaintShape`, `SetShape`): the
   button keeps the size its MDL2 symbol gave it, its Text is "" and the shape is painted (disabled: ink
   blended 1/3 towards the back colour). AccessibleName says what it is. Without the symbol font: words as
   before. `PlayLabel` still answers E768 / E769 (the test), `ShapeOf` for the new check.
2. A click in the text while reading (or paused) STOPS (was: go on from the word clicked); the place is the
   word clicked, so Play goes on from there. Status "Stopped. Play goes on from the word clicked."
3. "Instantly read on copy" (was "Instantly read copy"; README.md and kit too).
4. The cog is on the save dropdown's line (in `underPanel`, placed by AlignLine: right edge Px(4) from the
   right, as before; centred on saveChoice). The status line keeps the height it had with the cog in it,
   so the room under the dropdown is unchanged.

## 0.19.2 (12 Dec 2026): start-up log gone, tips slower, installer note gone (Opus 5.5)

His 0.19.1 log: that install's warm-up took only 908 ms (the ~18 s doesn't happen every install), Config 1.6 s.
1. The start-up log is REMOVED (his ask): `Program.Startup` and every Mark/Save gone; `--warm` stays, logs
   nothing. Uninstall still deletes a ModernVoicesConfig-start.log left by 0.18.23-0.19.1. If slow starts
   come back, 0.19.1's commit has the marks to restore.
2. The installer's yellow note ("the first time Config or the Reader opens ... may take a while") is gone;
   the warm-up line reads "Getting Modern Voices Config ready ...". (The warm-up is Windows-level, so the
   Reader's first start benefits too.)
3. The Voice Manager list's tips wait `ListTipDelay` = 1200 ms (was tips.InitialDelay, ~500).
4. Nickname cell's tip: `NickTip` "Type nickname and press enter" (his words).

## 0.19.1 (12 Dec 2026): the list's tips right of the pointer (Opus 5.5)

His log after installing 0.19.0: the WARM-UP took the wait ("first font (Segoe UI) 18047 ms SLOW", drawn once
89 ms), and Config opened 2 s later in 1660 ms. So the cold cost is the first GDI+ Font of a process after an
install (.NET loading Windows' font list; normally ~700 ms of every start), Windows-level, paid once: the
warm-up fixes it (CI's "drawn once" 466-666 ms was CI's own cold start). Keep the warm-up.
His ask: the pointer covered the list's tips (all the H of "Hear"). `ShowListTip` puts the tip
max(Px(16), pointer width / 2) right of the pointer too (`ListTipAt`); self-test checks >= 16 px.

## 0.19.0 (12 Dec 2026): the slow first start found; warm-up (Opus 5.5)

He chose 0.19 for this build (the UI changes since 0.18.16 counted as significant). 0.18.23's log found it:
the first start after installing 0.18.24 spent 17,574 ms in "fonts" (normally ~700 ms; every other step as
usual; the next start fast). The step: Form.Font = Segoe UI 9 (the first GDI+ font: .NET loads the
installed font list), ScreenScale / WindowBounds, the other fonts, Segoe MDL2 Assets.
1. That step is split: first font (Segoe UI), screen scale and size, other Segoe UI fonts, symbol font,
   heading fonts / tooltips. Ask him for the line of the next slow start.
2. `ConfigForm --warm` (`Program.Warm`): makes and measures the same fonts with no window, logs a
   "warm-up (installer): ..." line, exits. Install.ps1 (interactive path only, just before opening Config)
   runs it hidden, waits up to 90 s ("Getting Modern Voices Config ready ..."). A GUESS that the extra time
   is Windows-level (font cache / virus scanner on the new files) and so is paid once by the warm-up; if
   his next first start is still slow, the split marks say where. The installer runs it elevated (same
   user, usually). Test-Kit runs --warm and checks the exit and the log line (its install is unattended).
   CI's warm-up line: fonts made in 17 ms, "drawn once" (TextRenderer.MeasureText, Windows' GDI text) 666 ms:
   the cost is Windows' text drawing starting up, not .NET's fonts.

## 0.18.24 (12 Dec 2026): the Voice Manager list's tooltips after a click (Opus 5.5)

He: the mouseover tips in the list don't show once a row is selected. Cause (most likely): Windows' tooltip
goes quiet after a click until the pointer leaves the control, and the list is one control. Now the list's
tips are shown by the program: `ShowListTip` (a timer of tips.InitialDelay, then `tips.Show` under the
pointer if it is still in the list), `HideListTip` on MouseDown and MouseLeave, pointerCell reset on MouseUp
(so a play button's tip becomes "Stop" on the next move). The list no longer uses SetToolTip. Self-test
(installed run): row 0 selected and a click, the pointer put on row 1's name, then its play button: both
tips shown (`ListTipShown`). Not covered: a real mouse.

## 0.18.23 (12 Dec 2026): start-up log in detail, Uninstall clears logs (Opus 5.5)

He asked what testing/development code still writes files. Told him: the engine's log (kept: errors and
model loads, Install/Config point to it), Config's start-up log (%TEMP%\ModernVoicesConfig-start.log, last
30 starts), the self-tests (only with --selftest). His start-up log showed one start of 18 s on 11 Dec
(0.18.15), all of it in "window built" (Windows to program 34 ms, voice list 75 ms); normal starts ~1.6-1.9 s,
almost all building the window. Asked him whether that was a first run after an install (unanswered).
1. `Startup.Mark` now writes each step's own time and the clock ("icon 12 ms (at 80)"), "SLOW" for 1 s or
   more; marks added: settings checked, installed voices found (Voices.InstalledIds / UsEnglishTags moved
   out of the constructor call for it), and inside the constructor: icon, fonts, header and buttons, each
   tab's build, pronunciation rules, speed/pauses/volume, voices to add listed, installed voices listed,
   summary, theme, first tab shown. When he sends a slow line: the SLOW step is the one to look at.
2. Uninstall.ps1 removes this user's %LOCALAPPDATA%\ModernVoices, AppData\LocalLow\ModernVoices,
   %TEMP%\ModernVoices, %PUBLIC%\ModernVoices (the engine log's fallbacks), the start-up log, the cached
   catalogue, modernvoices_sample_*, ModernVoicesReader-* temp files. Other Windows users' are not touched.
   Test-Kit reads the engine log BEFORE Uninstall now (shown at the end as before) and checks both logs gone.

## 0.18.22 (12 Dec 2026): play buttons, headings, bigger words (Opus 5.5)

1. Voice Manager list: the play column draws a SOLID triangle (play) or a SOLID square (stop) itself
   (`DrawSpeaker`, FillPolygon / FillRectangle; no font sign). Its heading is the speaker (MDL2 E767,
   `DrawHeadingSpeaker`; light: `e.DrawBackground()` then the sign, every other heading still Windows').
2. Resting on a Voice or Speaker cell: tooltip `NameTip`, his words "Double click or press voice's 'play'
   button to preview".
3. An empty nickname (a row with an Entry) is drawn as `NickHint` "Add nickname" in grey (Muted; a pale
   blue-white on light's focused selection). Only drawn: the cell's text stays "" (sorting, tests).
   Nickname is made as wide as the hint needs (it showed "Add nickna..." in run #168); Accent gives up the
   room. Self-test checks the width.
4. "How X sounds" is now "Modify X" (no quotes: his quotes were taken as a placeholder), in `HeadingFont`
   (Segoe UI 12 pt bold); Reset's left margin Px(16) (its auto column follows the words anyway).
5. The bottom message is `StatusFont` (11 pt). Its words' inset is `StatusInset` (`InsetFor(font)`:
   Height / 5, as NameInset), used by AlignStatus and the self-test, so it still lines up.
6. Speed & Pauses: the title (`SpeedTitle`, HeadingFont) and the "Preview with" line (`SpeedHearLine`)
   start where the sliders' names' words do (margins from sectionLeft; the title corrected for its larger
   inset). Self-test checks both, +-1.
7. "Changes are saved..." says "click the play button"; kit/README.txt updated for all of it.

## 0.18.21 (12 Dec 2026): section names back left (Opus 5.5)

He: 0.18.20's right side is correct; the names (titles) go back left to line up with the bottom message
("Nothing to change."), the sliders longer to match. `FrameSliders` keeps 0.18.20's right side and sets
the left padding so the names' words are at `SectionNudge - SectionShift` from the frames' line, where
AlignStatus puts the message's words (unchanged). "Changes are saved..." follows the names
(PauseFrame's margin + padding + 3). Self-test: names' words = message's words = the note's, +-1;
the Speed & Pauses name check dropped (that tab is not moved).

## 0.18.20 (12 Dec 2026): the Voice Manager's sections centred (Opus 5.5)

His words: everything in "How X sounds" stays arranged as it is, but centred in its box; what is below
lines up with it ("just everything needs nudging to the right"). Asked what "centred" counts: he chose the
names and the sliders together (the values sit in the right-hand room, and may come close to the line).
`FrameSliders`: the value column is `OneLineValueFit` (room for "+3000 ms" / "none added"; value labels'
MaximumSize to match, so "off (default)" and "none (as said)" take two lines, broken between words); the
right gap = `TrackInset` (Px(8), where a TrackBar's track ends inside it) + that + the right padding; the
left padding is set so the names' words are that far from the left line. `SectionNudge` = how far the left
padding moved. The sliders are ~80 px shorter than 0.18.19's (names 108 px from the left line, tracks 113 from the right on CI; a first try kept their length, and MAX and
100% broke as "MA X", "100 %": run #165, not delivered). Delivered: run #166. The bottom message and "Changes are
saved..." move right by the same. Speed & Pauses untouched (its names now SectionShift - SectionNudge
from the Voice Manager's; the self-test allows for it). Self-test: left words gap = right track gap, +-3.

## 0.18.19 (12 Dec 2026): Voice Manager touches (Opus 5.5)

1. Double-clicking a Voice Manager row plays its voice (again: stops), except on the Nickname cell (opens
   for typing) and the speaker / dot (their single click already acted): `RowDoubleClicked(item, column)`.
2. The preview box has Px(5) above its words (`Native.TextInset`, EM_SETRECT; left 4 = where Windows had
   the words). Windows resets the area on resize, font and THEME changes: `InsetPreview()` runs on
   HandleCreated (+BeginInvoke), Resize, FontChanged, VisibleChanged, the end of ApplyTheme and Shown (set
   only on Resize, it was lost: run #160 showed no gap). Self-test reads it back (EM_GETRECT: 6 for 5 on CI).
   The box is that much taller, so four lines still show. Delivered: run #164.
3. The default voice box's caption and name are 11 pt (`DefaultCaption`, `DefaultLabel`); the output slider
   (a fill column) is that much shorter; "100%" still ends on the list's right edge.
4. Everything inside the two frames moves `SectionShift` left (the width of "XX", his measure): FrameSliders
   takes it off the frames' left padding, so the lines stay and the sliders are that much longer. The
   bottom message (AlignStatus) and "Changes are saved..." move by the same. Speed & Pauses is NOT moved
   (he named only the Voice Manager's sections), so its slider names now stand SectionShift right of the
   Voice Manager's (the self-test expects that; told him, offered to match).

**Possible future Fable job: rounded corners** (his ask, 12 Dec, deferred by him). Slightly rounded corners
on all boxes and buttons, NOT the tab buttons; dropdowns may stay square. WinForms has none: every Button
owner-drawn in both themes (hover, pressed, disabled, focus cue; light is Windows-drawn today), TextBoxes and
ListViews with BorderStyle None inside a panel painting an anti-aliased rounded border (moves the outer
edges the layout checks measure), the frames (`Frame()`, painted) and `DefaultBox` (painted) easy, the
question windows' buttons too. Region clipping is jagged: avoid.

## 0.18.18 (11 Dec 2026): header symbols, volume label (Opus 5.5)

1. Windows Speech Settings is a symbol now, left of About in the header (`tabStrip` columns: tabs, fill,
   SpeechButton, About, moon). `SpeechButton` is a Label (`HeaderIcon(DrawPanes)`: four grey panes, two
   by two, drawn), tooltip "Windows Speech Settings: ...". No longer after the tabs.
2. About's i is drawn by the program (`HeaderIcon(DrawInfo)`: a ring, a dot over a stem), not MDL2 E946
   (he found its i not obviously an i). Both 26 px squares at 100%, in the label's grey (Tag "muted").
3. Output volume reads "0%" at 0 (was "0% (muted)"; the speaker shows mute); its column is "100%" wide,
   so the gap after the slider is small.

## 0.18.17 (11 Dec 2026): settings-folder bug fixed, header and Voice Manager layout (Opus 5.5)

1. **BUG from 0.18.15, fixed:** `App.SettingsFolder` was `ProgramData\<App.Name>`, and 0.18.15 renamed
   App.Name to "Modern Voices", so Config read and wrote `C:\ProgramData\Modern Voices` (nothing else reads
   it): an empty pronunciation list (he noticed), sliders / speed and pauses / output volume shown at
   defaults and saved where the engine never looks. Now `App.FolderName` ("Modern Voices for Windows").
   CI missed it: the installed self-test logged "the dictionary's 0 rules" and still passed (in 0.18.12 it
   was 37). New check: the folder's name. Rescue: `App.RescueStrayRules(App.StrayFolder)` at start
   (not in the self-test) adds rules found in the stray folder's dictionary*.txt that the real lists lack,
   then deletes those stray files (so once only). The stray folder's other files (voices\*.json,
   settings.json) are LEFT, not copied: the voices never used them, so the real values are what he heard.
   Told him he can delete C:\ProgramData\Modern Voices, and offered to carry slider changes over if he
   made some in 0.18.15/16. **Lesson: never build a path from App.Name.**
2. Tabs read "Voice Manager", "Speed & Pauses", "Pronunciation", "Add/Remove Voices" (Btn has
   UseMnemonic false, so & shows). Messages naming tabs, and kit/README.txt, use the new names.
3. "Windows Speech Settings" (`SpeechButton`) is in the header after the tabs (Px(16) gap), styled as a tab
   not chosen (ShowPage colours it; ApplyTheme skips it like the tabs). He wrote "right of the info button
   (top left)" with "a space between add remove voices and win settings": taken as after the tabs.
4. Voice Manager: list top margin = 2 x `HeaderGap` (Px(6)+3), so the tabs-to-list gap is 3x. The default
   voice box + mute + output slider (`OutLine`) moved under the list, above "Preview says:"; its right
   margin is the frames' line and `OutputValue` is right-aligned in a column as wide as "0% (muted)", so the
   value's RIGHT edge is on the list's right edge (he wrote "left of the 100% label ... left of the voices
   list": taken as the right edges; ask if wrong). The slider no longer ends where the sliders below do.
   "Preview says:" words start at the preview box's left edge; it is half-way between OutLine and the box.
   PreviewBox has Px(16) under it before the frames (they touched once OutLine moved up). The value column
   is "0% (muted)" wide, so "100%" sits ~50 px after the slider's end (told him). Delivered: run #158.

## 0.18.16 (11 Dec 2026), Voice manager list reworked (Opus 5.5)

His batch, built on Opus 5.5. Config only (no engine, installer or stored-settings change).
1. **Columns** (constants `IconColumn`=0 .. `SizeColumn`=7, headings in `ConfigForm.InstalledHeadings`): speaker
   icon (no heading), Voice, Speaker, Nickname, Gender, Accent, Windows default, Size (was "On disk"). Folder
   column gone: right-click "Open file location" (`MenuFolder`, `OpenVoiceFolder`, explorer.exe; test hook
   `OpenFolders` off + `FolderOpened`). The icon column is pinned: ColumnReordered cancels a move of it or
   to place 0; ColumnWidthChanging cancels its resize; it doesn't sort. `RestoreColumnOrder` ignores a
   saved order that doesn't name exactly the other 7 headings (so every 0.18.15 order, which has Folder,
   is let go: his new order shows). A saved VoiceSort "On disk|..." reads as unsorted.
2. **The list is always owner-drawn now** (light too: `ApplyTheme` sets OwnerDraw for InstalledList;
   `DrawHeading` uses `e.DrawDefault` in light). `DrawCell` draws the icon (`DrawSpeaker`: MDL2 E767 speaker,
   E71A stop square while `RowSpeaking(row)`) and the default dot (`DrawDot`, like the Reader's). Light
   selection: Highlight while focused, Control grey without (invalidated on Got/LostFocus).
   The default cell's text is still "yes"/"" (sorting, tests); only the dot is drawn.
3. **Clicks** (`InstalledClicked` on MouseClick; `ColumnAt` works out the column from the display order):
   icon = `PlayRow` (selects the row, `TogglePreview` by `SpokenName(row)`); dot = `DefaultRow`; Nickname
   cell of the ALREADY selected row (selection older than DoubleClickTime, `rowSelectedAt`) or a
   double-click = `BeginNickEdit`. Enter on a row plays it, F2 edits. Hand cursor + tooltips per cell
   (`InstalledPointer`). Busy blocks all three.
4. **Nickname in its cell**: `NickBox` is now a borderless-ish TextBox child of the ListView laid over the
   cell (`CellBounds`), followed by a 100 ms timer (`nickFollow`, `PlaceNickBox`; the row gone = cancel).
   Enter or losing focus saves (`EndNickEdit(true)` -> BeginInvoke -> `SetNickname(typed)`), Esc cancels
   (PreviewKeyDown makes Enter/Esc the box's, not the window's Close). Set nickname / Make default /
   Preview buttons are gone.
5. **Layout**: list font 12 pt (`voiceListFont`; Add or remove voices' list unchanged at 10), preview box
   11 pt and four of those lines tall. The list's sides are on the frames' lines (like the preview box).
   "Windows speech settings" (`SpeechButton`) on its own row under the list, right edge on the list's
   (`AlignStatus` measures and corrects). "Preview says:" half-way between that button and the box. The
   first tab still lines up with Add or remove voices' list (`ListEdgeOnScreen`), not the narrower one.
   The saved-changes note says "click the speaker beside a voice".
6. Self-test: columns, owner draw, speakers (start/stop/swap/selects, ends by itself), dot, nickname
   typed (Esc, save, clear, box over the cell), menu (Open file location), old column order ignored,
   picture voice-manager-typing-nickname.png. kit/README.txt rewritten for all of it.
Not covered by CI: real clicks on the icon / dot / nickname cell, real typing, focus loss saving, real sound.
Column widths are tight (first build overflowed into a horizontal scroll bar at 900 px): "Northern English
Male" ends in "..." by a few px; with a vertical scroll bar (more voices than CI has) Size is ~48 px wide.
Delivered as run #156 (d96d324). Not yet confirmed by him.

## Texts only (24 Nov 2026, commit [skip ci], no build)

He asked to remove false claims after a look at similar projects (piper-chromium-sapi5, Lej77's
windows-text-to-speech, willwade's SherpaOnnx SAPI5, VoiceGarden-SAPI): Piper-as-SAPI-5 is not unique,
so never claim "the only" or "the first". README, kit/README.txt and make_licences.py (VOICE-LICENCES.md
regenerated) no longer say: any Windows program, voices replace David/Zira/Hazel, over 25 languages
(it is 25 besides English), English only (kit), only bug found, every voice fine at home. The GitHub
description can't be set through the proxy: he pastes it himself.

## 0.18.15 (20 Nov 2026), delivered, not yet confirmed by him: the name

**The program is "Modern Voices"; "for Windows" only says what it is for.** His words: the repo is
modern voices for windows, but the program is technically "Modern Voices (for Windows)". So: running
text, messages, window titles, Installed apps' DisplayName and Publisher, AssemblyProduct, App.Name
(Config) and $ProductName (Install.ps1) say "Modern Voices". "(for Windows)" only in titles: README's
heading, kit/README.txt's first line, the GitHub release title. UNCHANGED on purpose (updates and
settings find them by it): every folder (Program Files, ProgramData, Start menu folder), every
registry key (HKLM/HKCU\Software\Modern Voices for Windows, the Uninstall key ModernVoicesForWindows),
$AppName in Install.ps1/Uninstall.ps1, the zip's name ModernVoicesForWindows<version>.zip, the repo,
the signing certificate's subject. Also README: "provided as it is, updated now and then" (he asked);
topic tags can't be set through the proxy (he does them on GitHub).

## 0.18.14 (19 Nov 2026), delivered, not yet confirmed by him: voice licences

Built on Opus 5.5. He asked for a Licence column and for the licence grouping to be on GitHub.
1. **Data:** `tools/voice-licences.json`, one entry per voice Config offers (medium/high, English and
   `Catalogue.Offered`; 86 at v1.0.0): group, licence as its MODEL_CARD gives it, what it was trained
   from, speakers, dataset URL. Made from the cards themselves: `.github/workflows/licences.yml`
   (workflow_dispatch only; this container can't reach Hugging Face, the runner can) runs
   `tools/dev/fetch_licences.py`, which prints every card's lines as JSON between marker lines in the
   log; dispatch it through the API (POST .../actions/workflows/licences.yml/dispatches with a
   Content-Type: application/json header), read the job log, classify. A third-party summary (Hugging
   Face PYTHAI/voaice) was used only for a first look: it is of the NEWER collection and differs.
2. **Groups** (in sorting order): Public domain, Free, give credit, Free, share alike, Non-commercial,
   Unsettled (lessac), Research only, Unclear. Anything fine-tuned from lessac, directly or through
   another voice (Thorsten Emotional, Ald, Lisa), is "Unsettled (lessac)" whatever its own licence: the
   lessac recordings' Blizzard 2013 licence is research only, no redistribution; Piper's maintainer
   leaves it to users (piper discussion #271). Checked after 0.18.14 (repo only, in the next build): the
   four Icelandic voices' dataset is Talromur 1, CC BY 4.0, so they are "Free, give credit". Still
   unknown: the training of Claude (es_MX), Tom, Aivars, Artur (neither cards nor makers' pages say);
   Artur's dataset page says CC BY 3.0, its card CC BY 4.0. Said so on the page.
3. **`tools/dev/make_licences.py`** writes `VOICE-LICENCES.md` (linked from README.md and kit/README.txt)
   and the `VoiceLicences` table in Config.cs between marker comments. Edit the JSON, run it, never
   edit the table by hand.
4. **Config:** Add or remove voices has a Licence column (sixth, before Catalogue key; sorts by group
   order, `VoiceLicences.Rank`); each row's tooltip (`ShowItemToolTips`) gives the licence and what it
   was trained from. A voice not in the table shows blank. Self-test: column 5, every listed voice
   grouped, LJSpeech high's tooltip says Public domain.
5. For his language MP3s: only public-domain voices (LJSpeech, Cori, Kristin, Norman, ...); many
   languages have no clean voice at all (told him).

## 0.18.13 (19 Nov 2026), delivered, not yet confirmed by him: per-speaker settings (job B)

Built on Fable (he asked for "just fable job"). Section 2 of "Planned next" below.
1. **File shape:** a block per speaker in the voice's OWN settings file (`voices\<folder>.json` in
   ProgramData), flat, on one line: `"speaker_<n>": { "s_peak": .., "s_boost": .., "s_length_scale": ..,
   "s_own_pauses": 0|1, "s_sentence_ms": .., "s_comma_ms": .., "s_paragraph_ms": .. }`. `<n>` is the
   model's speaker number (the token's `SpeakerId`, what the engine speaks with). The `s_` keys are
   distinct on purpose: every reader finds the FIRST match of a key, so the voice-level reads never see
   a speaker's. A speaker without a block, or a key a block leaves out, is as the voice has it: no
   migration, his VCTK settings from before still hold for every speaker until one is changed.
2. **Engine:** `text::speaker_block` / `text::speaker_pauses`, `Settings::of(info, speaker)` in lib.rs.
   `Model::settings(file, speaker)` keeps the files' joined text and a `HashMap<speaker, Settings>`,
   both thrown away when either file's time changes: so live changes work as before (re-read at each
   Speak). `s_own_pauses` 1 = the speaker's own gaps, 0 = the pauses for every voice (even if the VOICE
   has its own), absent = as the voice.
3. **Config:** `Store.GetSpeaker` / `SetSpeaker` / `ClearSpeaker`, `SpeakerSettings`;
   `ConfigForm.SpeakerNumber(row)` (the token's SpeakerId via `Voices.SpeakerId`, else the catalogue's
   `SpeakerIds`; -1 for a voice of one speaker = voice-level as before). `UpdateInstalled` lays the
   speaker's values over the voice's; `SaveSettings` writes the WHOLE block for a speaker row (all seven
   keys) and leaves the voice-level values alone. A row counts as a speaker whenever it has a speaker
   name (any model of several speakers, even with one installed). The section's heading names the
   speaker as Windows lists it ("How VCTK p239 (British) sounds"); "(all its speakers)" is gone.
4. **Reset** is unchanged code: it sets the three sliders to the defaults (100%, 1.5x, 100%), which for
   a speaker row are then saved to its block. NOT "back to the voice's values" as the plan said: the
   voice-level values can no longer be seen or changed in Config for a voice of several speakers, so
   going back to a hidden value seemed worse. Told him; `Store.ClearSpeaker` is there if he prefers it.
5. **VoiceConvert.ps1:** `Get-SpeakerSettings`, `Set-SpeakerSettings`, `Clear-SpeakerSettings` (same
   shape; used by Test-Kit). Nothing in the installer removes a block when a speaker is uninstalled
   (re-installed, it has its settings back); removing the whole voice deletes the file, as before.
6. **Tests:** engine unit tests (text.rs `speakers_own_settings`, lib.rs `Settings::of`); Config
   self-test (installed runs: the VCTK p239 row's sliders saved to its block, the voice's own and
   another speaker's block untouched, shown again when reselected, cleared); Test-Kit step "A speaker's
   own settings" (p239 at half loudness / half speed while another speaker's block and the other voices
   are untouched), p239's own sentence gap in the pauses step, and kept through Repair.
7. kit/README.txt: the Voice manager paragraph, the pauses paragraph, the settings-folder paragraph.

Not covered by CI: two speakers of one model installed side by side and heard (the tests use one
installed speaker plus a block for a speaker number that isn't installed); real sound.

## 0.18.12 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5: sections 3 and 4 of "Planned next" below, and the Reader's save question.
1. Voice variation is out of the Voice manager's override section (`OwnVariation` gone); the tick and the
   menu's tooltip read "Override pause duration for the selected voice". Variation is only on Speed and
   pauses. `Store.GetVoiceVariation` / `SetVoiceVariation` and the engine's `own_variation` are left in
   place, unused by Config (he has none saved; no clean-up, his call).
2. **Remove voice** (Voice manager right-click menu, after a separator, `MenuRemove`):
   `RemoveSelectedVoice` asks "Uninstall selected speaker?" (`RemoveWindow`, Yes / No; No is the default:
   Enter, Esc and closing change nothing; test hook `AskRemove`), then `StartApply(installed minus this
   id, UsTags)`. `Apply()` is now `Apply()` (the Add page's ticks) + `StartApply(wanted, us)` (Elevate,
   helper request, Busy). The Add page's ticks are saved as `pendingIds` (PickedIds less the removed id)
   and `pendingUs`, and put back in `ApplyFinished` (`TickAsPending`, which also writes `Speakers`), so
   anything waiting stays waiting and Apply changes is lit for it. `Current` is let go before the ticks
   are put back (else `SaveSpeakers` would write the speaker list's old ticks over them). The row below
   the removed one (else above) is selected afterwards (`selectAfter`).
3. **Reader "Save text on close"** is a dropdown now, `saveChoice` under Undo, with no label (a label and
   the dropdown didn't fit under Undo / Redo / Clear: CI run #149): "Ask to save text" / "Always save
   text" / "Never save text" (`SaveTextWords`; stored as Ask / Always / Never, `State.SaveText`; an old settings file's `SaveOnClose` false reads as Never, else
   Ask). Ask: the question as before; Yes / No with "Don't ask again" set Always / Never
   (`AnswerSaveText`); the question's X (DialogResult Cancel; its No button now returns No) keeps nothing
   and ignores the tick. Always keeps the text whatever closes the Reader (also in the self-test, which
   tests it), Never keeps nothing. `underPanel` is as tall as the dropdown needs. The dropdown draws its own rows
   (`DrawSaveChoice`, like the voice list's `DrawVoice`): Windows drew it white in dark (run #150).
4. kit/README.txt: the menu's Remove voice, the override wording, the Reader's dropdown.

Not covered by CI: a real right-click, the UAC prompt (CI is elevated), the dropdown opened by hand.

## Planned next (agreed 19 Nov 2026, NOT built)

**Sections 3 and 4 were built in 0.18.12, section 2 (job B) in 0.18.13; only section 1 (MP3s) is left,
waiting for his recordings (0.18.14 or later).** He split it: **job A on Opus 5.5** (sections 1, 3, 4: Config only, plus packaging),
**job B on Fable** (section 2: engine, Config and VoiceConvert.ps1). Either may go first,
but A is smaller; if B goes first it takes 0.18.12. Bump the version per build as usual.

**1. (Job A, Opus) Multi-speaker voice's name plays a recorded instruction (Add or remove voices).**
- He will record MP3s of a voice saying "Select the voices you want from the list below", one per
  language (English is 23.8 KB). He has not sent any yet: ask him to attach them.
- Before he records, give him the list of languages that HAVE multi-speaker voices in the catalogue (only
  those need one). Not yet worked out.
- Plan: files `choose-speakers-<lang>.mp3` (lang = `text::language_of`'s letters, e.g. en, de) shipped
  beside `ModernVoicesConfig.exe` (MediaPlayer needs a file path; `tools/Package.ps1` copies them,
  Install copies config\*). `VoiceNameClicked` (Config.cs ~4374) now returns for `Several`: instead
  play the file for the voice's language through `Sample.Play`, else the English one (my proposal, he
  didn't object; confirm). So "Play sample" reads "Stop sample" meanwhile and Apply stops it, as now.
- Told him: the same clip plays for every multi-speaker voice of a language, so it may be taken as how
  VCTK sounds; and if he records with a Piper voice (the Reader's Save as audio, MP3), pick one with a
  permissive licence. In 0.18.6 he chose "nothing" over "a phrase"; this replaces that choice.
- Self-test: VCTK's name now plays (today it checks it is silent: change that check).

**2. (Job B, Fable) Per-speaker settings in the Voice manager. BUILT in 0.18.13 (see its section).** His words: "currently, dictation speed affects all
speakers in the voice. can this be changed so each speaker can have its own dictation setting", then
"it makes sense to do boost and amp, as well as the override settings, at the same time? the voices
can vary significantly due to the nature of how they were created."
- Today every setting is per MODEL FOLDER: `voices\<folder>.json` (engine `own_file`, Config
  `App.VoiceFile`, VoiceConvert's `Get-VoiceText`), so all of VCTK's speakers share one. The token
  carries `SpeakerId` (Install.ps1 `Register-Voice`), and the engine already has `voice.speaker`.
- Scope: Amplify (peak), Boost, Dictation speed (length_scale), and the override section (own pauses:
  sentence, comma, paragraph; NOT variation). Per speaker, falling back to the voice's value where a speaker has none,
  so existing settings files need no migration and update-in-place stays safe.
- **Voice variation stays PER VOICE (his decision):** it is applied when a model is LOADED (`load_model`,
  cache key `dir|data|variation`), so per speaker would mean a second ~75 MB copy of the model. Job A
  (section 3) takes it out of the override section altogether.
- Live changes must keep working: he checked in Balabolka that a Config change is heard after Stop/Play
  with no restart (the engine re-reads the settings at each Speak by file time, `Model::settings`).
  Per-speaker values must go through the same re-read; note `Model::settings` caches ONE `Settings` per
  model, so it must become per speaker (or the per-speaker part applied on top after the read).
- A possible file shape (not decided): a `"speakers": { "<id>": { "peak": .., "boost": ..,
  "length_scale": .., "own_pauses": .., "sentence_ms": .. } }` block in the voice's own file. Beware: all
  three readers (engine `number()`, Config `Read`, VoiceConvert regexes) find the FIRST match of a key in
  the text, so a nested block with the same key names would be found by the old voice-level reads. Use
  distinct keys, or read the block out first, and keep the three readers in step.
- Config: the sliders follow the selected ROW (each speaker is a row already); "Reset" resets that
  speaker back to the voice's values. Decide with him what a voice of one speaker shows (unchanged) and
  whether a label should say "for this speaker".
- Tests: engine unit tests for the lookup; Test-Kit: two VCTK speakers at different speeds/peaks speak
  differently; Config self-test: a slider moved on one speaker leaves the other alone.

**3. (Job A, Opus) Voice variation out of the override section.** His words: "voice variation slider would
need removing from the 'overide pause' section, and the tickbox label need updating to remove
'variation'. (i think variation is ok just being in the advanced section of speed and pauses ...)"
- Remove `OwnVariation` (Config.cs ~2548, built in `BuildVoiceManager`'s gapGrid, plus wherever it is
  filled/saved/reset and the self-test's checks of it).
- Label: `OwnBox.Text` (~2540) and the menu's `MenuOverride.ToolTipText` (~2282) become "Override pause
  duration for the selected voice". Check kit/README.txt and README.md for the old wording too.
- A saved `own_variation_percent` would still be used by the engine (while `own_pauses` is 1) with no
  slider to see it. **No clean-up needed (his decision, 19 Nov):** he never saved one and no one else has
  the program. Just remove the slider; leave the engine and the files alone.
- The global "Voice variation" on Speed and pauses (Advanced setting) stays as it is.

**4. (Job A, Opus) "Remove voice" on the Voice manager's right-click menu.** His words: "right click a voice
in voice manager list should have 'remove voice' option to uninstall the selected speaker. this should
trigger a pop up: "Uninstall selected speaker?" yes should remove the voice and 'apply changes' (and ask
for admin permish if required and not yet granted) no ofc cancels."
- Menu item "Remove voice" in `BuildVoiceMenu` (`VoiceMenu`). Question window with his exact words
  "Uninstall selected speaker?", Yes / No (No, Esc and closing cancel). Build it like the other
  question windows (`AskWindow` style, themed light/dark), not a MessageBox.
- Yes: untick that speaker (a voice of one speaker: the voice; the LAST installed speaker of a voice of
  several: the voice too, so its model is removed) in `VoiceItems` / `Speakers`, then run `Apply()`, which
  already asks for the administrator's permission through `Elevate()` only if the helper isn't running.
- **Decided (his choice, 19 Nov): the removal applies only itself.** `Apply()` sends ALL ticks
  (`PickedIds`), so don't call it as it is: send the installed set minus this id (same helper request,
  progress, Busy and SetDefaultAfterApply handling), and leave any ticks pending on Add or remove voices
  as they were, still waiting for Apply changes. Make sure the Add page's ticks for OTHER voices aren't
  reset by the refresh after this apply, and that the removed speaker shows unticked there.
- After Apply, `SetDefaultAfterApply` already covers removing Windows' default voice (first voice
  becomes default). Select a neighbouring row afterwards.
- Self-test: the menu item exists; in the `--apply` run, remove the VCTK speaker the test added through
  this path (answer Yes through a test hook, as `AskAll` does) and check it is gone; No changes nothing.

## 0.18.11 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5:
1. The many-speakers question is shorter (his words): "Ticking VCTK (British) will install all 109 voices."
   then, after an empty line, "It is recommended to only select individual voices" / "from the list
   below..." (his line break kept). Buttons as before (Select all / Choose).
2. The tabs: the first tab's left edge is the lists' left edge (`TabFlow`'s left margin, worked out in
   `AlignStatus` on Shown and Resize from where InstalledList and TabButtons[0] are).
3. "Preview says:" half-way between the Preview button and the preview box: the room there was shared out
   equally (`previewGap`; the label's own top and bottom margins 0). Self-test checks both, within 1 px.

## 0.18.10 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. He corrected 0.18.9: Amplify's DEFAULT stays 100% (MAX); "off (default)" (lowercase)
only names the voice's own level, as Piper made it. `App.DefaultPeak` and `$DefaultPeak` back to 1;
Test-Kit back to expecting peak 1 (its "-1 = as Piper made it" option in Test-Speech stays, unused).
Everything else in 0.18.9 stands (the name Amplify, MAX, Boost up to 2.5x, output 50% on new installs).
Lesson: don't infer a behaviour change from a label; ask if a label seems to contradict the behaviour.

## 0.18.9 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. Loudness:
1. The per-voice "Volume" slider is now named **Amplify** (still `Sliders["Volume"]` in code and "peak" in
   voice.json). Values: 0 = "off (Default)", 10%..90%, 100% = "MAX"; steps of 10 as before.
2. (Undone in 0.18.10: off was made the default here; he wanted only the label.)
3. Boost goes up to 2.5x (`App.MaxBoost`; was 4). A voice saved higher shows (and saves, if touched) as 2.5.
   The engine and VoiceConvert.ps1 still accept up to 5 (harmless).
4. Output volume starts at 50% on a NEW install (Initialize-SettingsFolder, when settings.json is made).
   An existing settings.json keeps its value; a file without output_percent still means 100.
5. Test-Kit checks the new defaults (peak 0, output 50), then sets every voice to peak 1 and the output to
   100 before its loudness measurements (they measure against a known level).

## 0.18.8 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. Voice manager and the window's bottom line:
1. "Preview says:" (colon added) stays where it was; the preview box is on its own row under it, its sides
   on the frames' lines (`PreviewBox.Margin` = the frames' margins, set after `FrameSliders`), four lines
   tall. `previewColumn` (where the sliders' names start) is still measured from "Preview says" WITHOUT
   the colon, so the sliders didn't move.
2. English preview text (his): line 1, line 2, an EMPTY line, then "Change the 'Paragraph gap', to adjust
   the wait time before reading the next line." Every translation got the same empty line (their own
   last-line wording kept, not retranslated: told him). An empty line still gives one paragraph pause
   (`line_break_between` is a yes/no). `IsOneOfThem` also knows 0.18.7's English (`App.PreviewText0187`)
   and every text without the empty line.
3. The bottom message (`StatusLabel`): its words start on the frames' line (`AlignStatus`, on Shown and
   Resize); it fades: stays 4 s + 60 ms a character (max 15 s), fades to the bar's background over
   1.5 s (`StatusFadeTick`), then empties. Not while Busy. Self-test turns `StatusFades` off except for
   one check that it fades and goes.
4. He thought "passed its test" a typo for "it's": told him "its" is right (possessive), left it.

## 0.18.7 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. His answer to the many-speakers warning: a several-speaker voice with MORE THAN TWO
speakers, ticked by hand, asks first (`AskAllSpeakers`, after the click by BeginInvoke; window
`AllSpeakersWindow`, words `AllSpeakersWords`): it says all N speakers become N voices in every program's
list and programs can be slow to open, and recommends choosing speakers below. "Select all" ticks all;
"Choose" (default: Enter, Esc, closing) unticks the voice, selects it and focuses its speaker list. He said
"large and slow": I left out "large", as speakers share one model file (no extra download), and told him.
Self-test answers through `AskAll` (Choose, then Select all) and pictures the window
(all-speakers-question.png). Unticking by hand still unticks all, without asking.

## 0.18.6 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. Add or remove voices:
1. Clicking a voice's NAME (not its box) plays a one-speaker voice's sample (`VoiceNameClicked`, from
   AddList.MouseClick, which WinForms raises only over an item); a voice of several speakers plays nothing
   (his choice, option 3 of: first speaker's sample / a "Choose one or more voices from the list below"
   phrase / nothing). Told him: samples are Piper's own recordings (speaker_N.mp3 in each voice's folder
   on Hugging Face, cached in %TEMP% as modernvoices_sample_*), the same text per language (English: the
   rainbow passage); a voice not installed can't say anything else.
2. Ticking a several-speaker voice's own box BY HAND ticks all its speakers, unticking unticks all
   (`AllSpeakers`). By hand = `tickByHand` (MouseDown on the state image, or Space) or `PointerOnBox`
   (Windows may toggle the box before WinForms reports the press). Ticks made by code (SpeakerTicking
   ticking the voice, Apply, start) must not: they don't pass either test. Warned him: VCTK has 109
   speakers, LibriTTS ~900 (each a Windows voice): answered in 0.18.7.
3. Self-test: VCTK ticked/unticked by hand (all/none), its name silent; a one-speaker voice's name plays.

## 0.18.5 (19 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. Text only:
1. "Powered by"'s thanks (`Credit.Thanks`, also README.md's credits): "Thanks to everyone who recorded their
   voice for a research collection or audiobook, and allowed it to be used for free in software such as
   this." (his words).
2. The quality warning on Add or remove voices moved from beside "Additional languages..." (it got lost
   there) to a line of its own in brackets, under "Tick the voices to install..." above the list.
3. The first-voices note (`FirstVoicesWords`) has a second line, "(Voice quality varies. Sample before
   downloading.)", in each of its 29 languages too (Claude's translations, unchecked, like the rest).
   Careful editing that dictionary by language code: the same codes key the preview texts earlier in the
   file (a script appending by `{ "de", "` first hit those; caught and undone).

## 0.18.4 (18 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. Layout only, Voice manager:
1. The outlines of "How X sounds" and the override section are in the middle of the page (equal gap to
   the page's left and right edges; the page's padding is the same both sides). Only the lines moved
   (left, by ~11 px at 100%): `FrameSliders` gives both margins their average and moves the inner padding
   the other way, so the sliders, names and values stay put. So the words are no longer FrameGap from
   the line on both sides (more on the left now, less on the right): his choice.
2. The Windows default voice box (`DefaultBox`) starts where the frames' lines do; the speaker (mute) and
   the output volume slider moved right with it, the slider still ending where the sliders below end
   (its column fills, so it is that much shorter).
3. Self-test: the old "as far from the words on both sides" check is now "lines in the middle of the
   page" plus "default box starts at the lines".

## 0.18.3 (18 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5. His asks after 0.18.2:
1. **Voices vary in quality**: a notice near the top of README.md and kit/README.txt (some voices are
   excellent, some robotic; Modern Voices can't make a robotic one natural; play samples first), and in
   Config to the right of "Additional languages..." (`QualityNote`, grey): "Some voices sound much more
   natural than others. Play a sample before you install a voice."
2. **Not reading something**: a rule with "Say it as" empty (always worked: Config, VoiceConvert.ps1 and the
   engine all keep an empty replacement, and the engine drops the text). The list shows it as
   "(not read)" (`ConfigForm.NotRead`, `SaidAs`). Self-test adds, checks and removes a "***" rule.
3. **Pronunciation tab instructions**: one per paragraph with an empty line between (one label, \r\n\r\n):
   add (example now his 'Thx as "Thanks"'), change, not read (his placement: after "Save rule"), untick,
   Hear it, Whole words / Match capitals. The self-test still uses Niamh/Neev: "thx" is a default rule
   (chat1), so the test would edit and remove the real one.
4. **Fixed: 0.18.2 crashed at start once a sort was saved** (he hit it: NullReferenceException in the
   lists' HandleCreated handler). It sorted and read `Items[0]` while Windows was still making the list
   (rows half there: see Pitfalls). Now `ListMade` runs by BeginInvoke after the handle exists. Self-test
   opens a second window first with VoiceSort, AddSort and VoiceColumns saved (the case CI never had).
   Workaround for 0.18.2: delete HKCU\Software\Modern Voices for Windows\VoiceSort (and AddSort).

## 0.18.2 (18 Nov 2026), delivered, not yet confirmed by him: the rest of his 18 Nov batch

Built on Opus 5.5. His words in quotes.
1. **Voice manager columns** (logical order, constants `ConfigForm.VoiceColumn` .. `FolderColumn`): Voice,
   Speaker, Nickname, Accent, Gender, On disk, Windows default, Folder. The Voice column now shows the
   voice's name only (`row.Voice` = `Entry.Display`), since Accent has its own column (`Entry.Accent`, the
   same words as Add or remove voices). `InstalledRow` now carries every cell's value (Voice, Nick, Accent,
   Gender, SizeMb, IsDefault, First, Order). **Use the column constants, never a SubItems number.**
2. **Gender** ("the 1st to leave empty, then female then male"; read as: blank, Female, Male): the column
   shows what Windows has (`Voices.Gender(id)`: the 64-bit token's `Attributes\Gender`).
   `Voices.SetGender` writes both token roots and keeps the choice in HKLM `...\Genders` (by voice id; "" =
   neither chosen). Done by the helper's new third command, `gender <id64> <gender64>` (validated: GoodId,
   "", Female or Male); one permission prompt, as for a nickname. Install.ps1's `Get-ChosenGender` is read
   first in `Register-Voice`: a kept choice wins ("" = no Gender value), else the `$Genders` table as before.
   Set from the right-click menu only (no box on the page).
3. **Sorting** both lists (`RowSorter`: a column's key per row, ties keep the order as listed; numbers for
   sizes and speaker counts; Windows default sorts the default first; Quality medium then high). Click a
   heading, again to reverse. Kept in HKCU (`ListLayout`, values `VoiceSort` / `AddSort`: "Name|up").
   Arrows: Windows' own in light (`Native.SortArrows`, HDF_SORTUP/DOWN), drawn in `DrawHeading` when dark.
   Voice manager: while sorted by anything but Voice, every row shows its voice, size and folder
   (`ShowInstalledCells`); as listed or by Voice, a voice of several speakers names itself on its first row
   only, as before. Selection is kept by voice id (`SelectInstalledId`; SetNickname, SetDefaultVoice and
   SetGender use it now, as the row can move). Add or remove voices: `ApplyVoiceFilter` sorts after refilling;
   ticks are saved and put back around a sort as around a filter (`filtering` set). It has no ListView groups.
4. **Column reorder** (Voice manager only, `AllowColumnReorder`): saved on `ColumnReordered` (raised before
   the move, so the new order is worked out) as HKCU `VoiceColumns` (headings joined by "|"),
   `RestoreColumnOrder` at start. The last DISPLAYED column fills the row (`FillLast`; a column dragged
   away from the end gets its made width back, `columnWidths`). Dark rows: Windows gives the first
   column's cell as the whole row, so `DrawCell` works out its x once it has been dragged elsewhere.
5. **Right-click menu** (`VoiceMenu`, `BuildVoiceMenu`, `UpdateVoiceMenu` on Opening): Set nickname (focus to
   `NickBox`, after the menu closes), Set gender > Female / Male (ticked = current; clicking the ticked one
   clears it: "leave both blank"), Override defaults (toggles `OwnBox`, scrolls to the section when ticked),
   Make default voice (ticked and greyed when it already is). Dark look: `DarkMenuLook` /
   `DarkMenuColours` (its own tick, as Windows' is black); light: Windows' professional renderer.
6. Self-test `ListsAndGender` (columns, cells, gender set/clear in both roots and kept, menu items and
   Override, sorting both lists, column order restored), and in the `--apply` run: a chosen gender, and a
   chosen "neither", survive the installer re-registering every voice. Pictures: voice-menu-light/dark.png,
   voice-menu-gender-light/dark.png, voice-manager-sorted.png, voice-manager-nickname-first.png,
   add-sorted.png. `ListLayout.Override` keeps the test's arrangement out of the person's registry.
7. kit/README.txt (the list, the menu) and README.md's table.

Not covered by CI: a real drag of a heading (the test sets the saved order and restores it), a real
right-click (the test drives the menu's items), the UAC prompt for a gender.

**Version numbers (his rule, 18 Nov 2026):** the middle number (0.18 -> 0.19) goes up only for a major
new feature or change; everything else is 0.18.1, 0.18.2, ... Engine Cargo.toml, both AssemblyVersions
(0.19.7.0), Install.ps1 $Version and kit/README.txt's first line carry it.

## 0.18.1 (18 Nov 2026), delivered, not yet confirmed by him: the Opus half of his 18 Nov batch

He split his batch: these on Opus 5.5 first; the rest was built as 0.18.2, apart from
the ignore list, now only an idea (see Ideas discussed but not built).
1. Voice variation default 75% -> 60% (`text::DEFAULT_VARIATION_PERCENT`, `Store.VariationDefault`).
   Only saved once moved, so everyone who never moved it gets 60 with no migration.
2. Apply changes stops a sample that is playing (`Apply` calls `Sample.Stop()` first).
3. "Select voices" note in the language chosen when installing, above the English
   (`ConfigForm.FirstVoicesTranslated`, 29 languages, Claude's, unchecked; "Apply changes" kept English).
   The language is remembered by `Languages.TakeInstallChoice` as HKCU `InstallLanguage` (from 0.18.1
   installs on: earlier installs have none, so English only). Picture: select-voices-es.png.
4. Reader: triangles (U+25C0 / U+25B6, Segoe UI Symbol) left of the voice list, `StepVoice(+-1)`,
   wrapping. The "about 3:20 left" counter is gone (the progress bar stays; `Pace()` kept, now unused).

## 0.18.0 (17 Nov 2026), delivered, not yet confirmed by him

Built on Opus 5.5.
1. **GitHub README**: a new "The Reader" section (features, and his note that opening a PDF can load
   with some inaccuracies in the text), the Reader in the intro and the "What you get" table, the
   install's first windows, PdfPig / LAME (with RareWares and NAudio.Lame) and Claude's translations
   in "Standing on other people's work", `third-party/reader/` in the developers' table, the
   libraries' licences under Licence.
2. **"Select voices" note** (`FirstVoicesWindow`, words in `FirstVoicesWords`, his wording): borderless
   like "Powered by", with OK and an X (top right); Enter / Esc close it. `Program.Main` shows it
   whenever Config opens with no voice installed, after "Powered by" on the first start (both from one
   `BeginInvoke`, one after the other, over the window, which opens on Add or remove voices).
   Picture: select-voices.png.


Built on Opus 5.5 (he switched). His three points after trying 0.16:

1. **PDF bullets were read as "play button"** (an arrowhead bullet read by its sign's name). `Pdf.Tidy`
   now finds a bullet at a line's start (`Pdf.Bullet`): the signs in `BulletSigns` (dots, squares,
   diamonds, arrowheads, arrows, ticks), any Private Use Area letter (U+E000-F8FF: what a symbol
   font's letter often comes out as), a letter drawn in a Wingdings / Webdings / Symbol / Dingbats
   font (`Pdf.Pages(path, out marks)` collects them per page from PdfPig's `page.Letters`,
   `Letter.FontName`), or a dash / star with a space and words after it ("- 3 -" stays a page number).
   The bullet is dropped and the item starts a paragraph of its own (internally marked with `Item`,
   \u0001, so it is never joined to the page before). PUA and symbol-font signs inside a line become
   a space (`Unmarked`). Not handled: Courier "o" sub-bullets unless that "o" is in a symbol font;
   numbered lists are left as they are (they read fine).
2. **"Is there a way so install won't fail if the PDF/MP3 repos change?"** The install never downloaded
   anything (the kit carries the DLLs); only the BUILD did. Now the eight DLLs are in the repo,
   `third-party/reader/` (`*.dll binary` in .gitattributes), and `tools/Package.ps1` copies them,
   checking each one's SHA-256 (a table in the script). No network at build time for them any more.
3. **Frame gaps.** `FrameGap` = twice 0.15's visible gap (2 x (10 px + 3 + NameInset) = 32 px at 100%),
   both sides: the left line that far from the slider names' words, the right line that far from the
   end of the widest value text (`WidestValue` of `ValueSamples`: "none (as said)" at 100%, so for a
   "100%" row the right gap looks bigger; he asked for "the end of the percent numbers", told him).
   Done by `FrameSliders`: the value column is now just `ValueFit` wide and the frame's right margin
   takes up the rest, so the sliders still end where the output volume slider ends (text and sliders
   did not move: he said they are right). Volume's "off (as Piper made it)" is wider than the column and
   wraps onto two lines (value labels' MaximumSize). Config's test checks both gaps.


His words: "add pdf support to reader and mp3 saving". Built on Fable. Both use an outside library,
which lies beside `ModernVoicesReader.exe` (flat: the installer copies `reader\*` without subfolders) and
is in the repo since 0.17 (`third-party/reader/`; see 0.17.0 above).

1. **PDF** (`Pdf` in Reader.cs): PdfPig 0.1.8 (Apache-2.0; the net47 DLLs from the project's GitHub
   release; 0.1.8 because later versions need System.Memory and binding redirects). Loaded by
   reflection (`Assembly.LoadFrom`) so the Reader compiles and starts without it. `Pdf.Pages` gets each
   page's lines from `ContentOrderTextExtractor.GetText(page, true)` (content order; an empty line where
   the gap is over 1.7 x the type size). `Pdf.Tidy` (pure, tested without a PDF) makes paragraphs: joins
   lines, mends words hyphenated at a line's end, ends a paragraph at a sentence-ending line under 3/4
   of the longest, drops page numbers and first/last lines repeated on most pages, joins a paragraph
   over a page break. No text at all = "only pictures of pages (a scan?)"; encrypted = "locked with a
   password". PDFs may be up to 300 MB (other files 30).
   NOT handled: tables, multi-column pages whose content order is odd, footnotes, scanned PDFs (no OCR
   of a whole file; the magnifying glass is the way).
2. **MP3** (`Mp3` in Reader.cs): LAME 3.100, `libmp3lame.64.dll` / `.32.dll` (LGPL; RareWares' builds, the
   copies in Corey-M/NAudio.Lame at tag v2.1.0; they need only kernel32). Functions found with
   LoadLibrary / GetProcAddress and called through cdecl delegates. 64 kbit/s constant, mono, no VBR tag
   (so a player's length = size / rate). Save as audio offers "MP3 | WAV" (`State.AudioKind` keeps the
   last kind, mp3 first). For an MP3 the voice writes a temporary WAV in %TEMP% (`savingWav`), then
   `StartEncoding` packs it on a thread-pool thread (`encoding`, `stopEncoding`; `Saving` covers both;
   the button reads "Stop saving" throughout).
3. Credits: both in `Credit.All` (About window), README, THIRD-PARTY-NOTICES ("Beside the Reader"),
   `licenses/LGPL-2.0-lame.txt`.

**Checked here before CI:** my own code ran under mono (see below): `Pdf.Tidy`, the self-test's PDF
writer (`SelfTest.TestPdf`, read back with pypdf) and `Mp3.Encode` against Linux's libmp3lame (dlopen in
place of LoadLibrary). The container refused to RUN the downloaded PdfPig DLLs, so reading a real PDF is
tested on CI only (the Reader's self-test logs each page "as read").

## 0.15.0 (17 Nov 2026), delivered, not yet confirmed by him: his 16/17 Nov batch

He confirmed 0.14.0 "seems to be working". Built on Fable at his say.

1. **Default voice box:** reads "Default windows voice" (`ConfigForm.NoVoicesDefault`, his words) while no
   Modern Voice is installed (`UpdateDefault`). With voices installed and a Microsoft default it still
   shows the token name "(not one of these)": his words didn't cover that.
2. **Reader "Save text on close"** (`saveBox`, under Undo, placed by `AlignLine`; `State.SaveOnClose`,
   default true). Ticked: closing with text asks; unticked: no question, text not kept. The question has
   "Don't ask again" (`Program.SaveTextWindow(out tick)`), which unticks it (`AnswerSaveText`).
3. **Voice manager layout.** Two framed sections (`Frame()`, tag "frame", border painted; `SoundFrame`,
   `PauseFrame` with 16 px between). No measuring any more (`alignPreview` / `alignSaved` are gone): the
   columns are fixed numbers worked out in `BuildVoiceManager`: `previewColumn` (the "Preview says"
   label's width: the preview box, the sliders' names, the override tick and "Changes are saved" all
   start there), `labelColumn` (the widest slider name) and `valueColumn` (146 px: the value text right
   of a slider; the output volume's too, so every slider ends at the same x). `Centre(grid, inset)` gives
   a slider grid those columns. The notes under the sliders are tooltips now (`Describe`: on the slider
   and on its name; a disabled slider shows none, its name still does).
   `NameInset` (Font.Height / 5, 3 px at 100%): a label's words start that far inside it, so the sections
   sit that much to the left and the WORDS start at the preview box's edge. The CI screen is only 720
   high: `Pictures` now also takes `dark-N-lower.png`, each tab scrolled to its foot (the Voice manager's
   with the override sliders showing, `PeekOwnPauses`). Look at those too.
4. **Speed and pauses:** the same columns (`Centre(globalGrid, 0)`), everything from the sliders down
   indented by `previewColumn`; the title and "Preview with" stay at the left. Its notes stay under the
   sliders (he asked for tooltips on the Voice manager only). "Set Windows' speed to 0" moved under its
   warning (the value column is too narrow for a button now).
5. **Pronunciation:** the rules list is 390 px high (was 260).
6. **Installer language choice.** `New-LocationForm` has a dropdown: English, English (British), English
   (American), then the 29 others as "German - Deutsch" (`installer/Languages.ps1`: names and notes as
   JSON with \u escapes in a here-string, made by `tools/dev/make_languages.py`: edit the words THERE).
   Another language than English shows `New-LanguageNoteForm`: the note in that language, the English
   under it, OK / Back. The choice goes to `%ProgramData%\...\install-language.txt`
   (`Set-LanguageChoice`; also `-InstallLanguage CODE` for unattended installs); Config takes it up once
   at its next start and deletes it (`Languages.TakeInstallChoice` / `Apply`). An UPDATE does not ask
   (the first window only shows on a fresh install).
   - `Languages.English` (HKCU `English`, "0" = off) and `Languages.Show` (HKCU `Show`: the "Show" box's
     words, kept between runs now; that is how British / American sticks. Before 0.15 Show was "All
     voices" at every start: I changed that, told him).
   - `LanguageShown("en")`: on unless switched off; also on while it has a ticked voice, or while no other
     chosen language has voices in the list (so the list is never empty).
   - Additional languages has an English row first (`SetLanguages(families, english)`).
   - The 29 notes are Claude's translations, unchecked, like `PreviewTexts`.
   - The installer lists all 29 `Catalogue.Offered` languages, but the catalogue had voices (medium or
     better) for only 25 of them on 17 Nov: choosing one of the other four lists English after all (the
     never-empty rule). Told him; could be trimmed if he minds.
   - Pictures: `-PickerSelfTest` saves install-location.png and install-note-de/el/ru.png when
     `$env:MV_PICTURES` names a folder (Test-Kit sets it).

**Checking C# here (new):** `apt-get update && apt-get install -y mono-mcs libmono-system-windows-forms4.0-cil
libmono-system-web-extensions4.0-cil libmono-windowsbase4.0-cil libmono-system-xaml4.0-cil
libmono-system-io-compression4.0-cil libmono-system-io-compression-filesystem4.0-cil` gives `mcs`; with a
small file of stubs for System.Speech and `System.Windows.Media.MediaPlayer`, `mcs -langversion:5` type-checks
Config.cs and Reader.cs in seconds (it found nothing csc didn't, but saves a CI round per typo).

## 0.14.0 (16 Nov 2026), delivered, not yet confirmed by him

1. **About window** (`AboutButton`, an i glyph left of the moon; `AboutWindow()`): the projects from
   `Credit.All` (name, author, what it does, link), `Credit.Thanks`, `Credit.Coding` and
   `Credit.FromLumoti`: the last two are HIS WORDS, verbatim; don't reword.
2. **"Powered by" window** (`PoweredByWindow()`), shown once, over Config, the first time it opens
   (`Welcome.Seen`, HKCU `Welcomed`; Uninstall removes that key, so a reinstall shows it again).
   Borderless, centred text, an X top right; a click anywhere, the X or any key closes it. Shown from
   `Program.Main`'s Shown handler only (never in the self-test).
3. **A voice's own variation** (`OwnVariation`, in the override sliders on the Voice manager; the tick
   now reads "Override pause duration and variation for the selected voice"): the voice's own file's
   `own_variation_percent`, used by the engine only while `own_pauses` is 1 (`text::own_variation`,
   `load_model` reads the voice's own file first, then the global). As with the global one, a model is
   loaded with it: open programs need a restart.
4. **Reader: "Save text for next time?"** on closing with text (Yes / No; `Program.SaveTextWindow`,
   `KeepTextForNextTime`, `State.KeepText`, current.txt). Kept for one start (`RestoreKeptText`), with
   its place; closing asks again. Not asked in the self-test (`silent`) or when Windows closes it.
5. Layout: the Defaults text is level with Reset to defaults; "Changes are saved straight away" lines up
   with the sliders' notes (`alignSaved`) with 16 px above.
6. README: his "simple install" sentence (verbatim), a "Better voices for Balabolka" paragraph.

## 0.13.3 (16 Nov 2026), delivered, not yet confirmed by him

1. **Reader reads from the word clicked.** Stopped: a click sets the place and `placeClicked`; Play then
   starts at that word (`Cleaner.WordStart`), not its sentence. Reading or paused: a click (press and
   release on the same character, so a drag still selects) restarts from that word
   (`ClickedWhileReading`). A place the reading stopped at, or kept for a file, still starts at its
   sentence. `TestClick` drives both in the self-test.
2. **Voice variation** (Speed and pauses, "Advanced setting", `VariationBar`): settings.json
   `variation_percent`, 0 to 150, default 75 (`Store.VariationDefault`, engine `text::variation`). The
   engine multiplies the model's noise_scale / noise_w by it when it LOADS a model (`load_model`; the
   model cache key includes it), so a change is heard when a program next takes up a voice: Preview at
   once (new process), open programs after a restart. Only written to the file once it differs.
   Reset to defaults puts it back to 75.
3. README: simple install (no registry edits, no manual downloads), Balabolka's pitch control works.
4. Everything listed under 0.13.2 below (it was never built on its own; 0.13.3 was the first build).

## 0.13.2 (16 Nov 2026): built and delivered as part of 0.13.3

His asks, and what was written:
1. Installer: a yellow note before "testing each voice through Windows' speech API" that the first start
   of Config or the Reader after installing may take a while.
2. Busy pointer while starting: `Application.UseWaitCursor` on from Main until the form's Shown, in
   Config and the Reader. (Can't cover the wait before the program runs at all, Windows' check: told him.)
3. Add or remove voices: Show + Additional languages at the top; the instruction line under them (12 px
   above), then the list.
4. Speed and pauses: full stop after the dictation speed line; Reset to defaults line 18 px lower.
5. Voice manager: one note under each slider (Volume, Boost, Dictation speed, via `AddNote(soundGrid)`);
   only "Changes are saved straight away: press Preview to hear them." at the bottom.
6. Preview text in the voice's language: `PreviewTexts` (English = his new wording, verbatim; one
   translation per `Catalogue.Offered` language, written by Claude, unchecked; 'Paragraph gap' kept in
   English as the window says it). The box switches language when a voice is selected, unless the text
   was typed over (`IsOneOfThem`, which also knows the pre-0.13.2 English text, `App.OldPreviewText`).
   The Speed tab's Preview uses the chosen voice's language the same way (`languageOfVoice`).
7. README: other languages (interface English, translations unchecked, less tested, no ready-made
   rules, how to find and share the dictionary files in C:\ProgramData\Modern Voices for Windows),
   how it was made (£18, one month of Claude Pro, can't afford to maintain), the first-start hang as
   the one known bug, testing (Windows 10; once on Windows 11), Balabolka, free and open source, and
   the star line reworded ("if you star this one, star that one too").

## 0.13.1 (16 Nov 2026), delivered, not yet confirmed by him: the rest of his 16 Nov batch

1. **Preview box** lines up with the sliders: `alignPreview` sets the "Preview says" column to whatever
   width puts the box's left edge on the Volume slider's (measured after layout; the self-test checks the
   x positions are equal). The gap above it is doubled (+Px(9) top margin).
2. **Mute:** the speaker beside the output volume (`MuteIcon`) is clickable: `ToggleMute` sets 0 and
   back to the value before (`unmutedVolume`, not kept between runs: 100 if opened muted). `ShowMute`
   swaps the glyph (E767 speaker / E74F muted). The value reads "0% (muted)".
3. "Override pause duration for the selected voice" (was Modify).
4. **Open Reader** moved to the bottom strip, left of Close (header now tabs + moon only). **Apply
   changes** shows only on Add or remove voices (`ShowPage`), with Done.
5. **Descriptions rewritten plainly** on every tab, in tooltips, the languages window, the speaker list
   label, and kit/README.txt; World of Warcraft removed from Config, installer messages and the README.
   The line under each pause shows only when the speed isn't 100%: "At 150% speed you hear about 500 ms."
6. **Comma pause default 60 ms** (`Store.CommaDefault`, engine `DEFAULT_PAUSES`, VoiceConvert
   `PauseDefaults`). Only applies where nothing is saved: a fresh install, or Reset to defaults.
   Existing installs keep their saved comma value (told him).
7. Dictation speed's line is his exact words.

Self-test note: a test that moves the output slider must `StopTimers()` and delete a settings file it
created, or the installer later finds settings.json and skips writing its defaults (broke run #105).

## 0.13.0 (16 Nov 2026), delivered, not yet confirmed by him: other languages

His ask: Windows' language table for every language; an "Additional languages" button with a tick list
(easy European languages only); ticked languages join Add or remove voices and the "Show" dropdown;
pronunciation lists per language, used by that language's voices; a way to switch a list off.

- **Engine:** a voice's language is the letters before `_` in its model folder (`text::language_of`,
  kept in `Voice.language`). Rules: `dictionary.txt` for English, `dictionary-<lang>.txt` for others
  (`text::dictionary_file`). A line `#off` anywhere in a list switches the whole list off. `money()`
  (pounds/dollars said the English way) runs for English voices only.
- **Installer:** `Get-Catalogue` returns every language (objects have `Family`); `$Lcids` covers all of
  Piper's language codes (unknown: 409); `-UsEnglishTags` only touches English voices; a fresh install's
  default voices are still English. `Set-Dictionary ... $true` writes `#off`; `Add-DefaultRules` keeps it.
- **Accent** (the word in brackets in a voice's name) is worked out the same way in Install.ps1
  (`Get-Catalogue`) and Config (`Catalogue.Parse`): British/American; else the language's English name,
  plus ", Country" when the catalogue has that language from several countries ("Spanish, Mexico").
  Keep the two in step or names will differ between Config and Windows.
- **Config:** `Catalogue.Offered` is the list of languages offered (European, left to right, spaces
  between words; Cyrillic and Greek included; no Arabic/Persian/Hebrew/Chinese etc.). `Languages.Enabled`
  (HKCU `Languages`, space-separated; `Override` for the self-test). `LanguageShown(family)`: English,
  enabled, or has a ticked voice (installed voices are never hidden). `FillLanguageChoices` fills both
  "Show" (`LanguageChoice` items; the first four are as before) and the Pronunciation tab's "Rules for".
  `LanguagesDialog` builds the tick window (`ChooseLanguages` shows it; `SetLanguages` applies).
  Pronunciation: `wordFamily`, `App.DictionaryFor`, "Use these rules" (`WordListOnBox`) writes `#off`.
- **Where I departed from his words (told him):** he asked for a button opening a window of pronunciation
  lists to enable/disable; I put a "Rules for" dropdown and a "Use these rules" tick on the tab instead,
  since a selector is needed anyway to say which list is shown. Default rules exist for English only:
  no invented lists for languages neither of us can check.
- **Tests:** engine unit tests (language_of, #off); Config self-test (German chosen/unchosen, its rules
  file, pictures languages.png and german.png); Test-Kit installs de_DE-thorsten-medium, checks Language
  407, that it speaks, and that a German rule changes German speech only.
- **A flaky Reader test:** run #102 failed "Pause keeps the reading" / "Stop keeps the place (0)" with no
  Reader change; the next run passed. If it recurs, look at the timing around `PauseOrResume` in the
  Reader's self-test before suspecting the engine.
- **Not done / ideas:** Preview text and "Hear it" are English whatever the voice; Reader untouched; no
  default rules for other languages; sentence/pause handling untested by ear in any other language.

## 0.12.7 (16 Nov 2026), delivered, not yet confirmed by him

1. **Header line taken out, spacing kept.** `headerLine` stays as a 1 px spacer painted the page colour
   (no Tag); `Palette.Line` is gone.
2. **Play sample stops a sample playing.** `Sample.Playing` / `Sample.Check()` (a sample that played to
   its end is let go: a 200 ms WinForms timer compares `MediaPlayer.Position` with `NaturalDuration`, so
   no reliance on WPF events). The button reads "Stop sample" while one plays (`PlayButton`, minimum
   width fits both words). Clicking a speaker's name still plays (restarts); only the button toggles.
3. **Add or remove voices columns:** Voice, Speakers, Accent, Quality, Download, Catalogue key.
4. **Sliders level with their labels:** `Lower` drops a slider Px(13) (was 10); Speed and pauses' sliders
   are lowered too now (they weren't at all). Screenshots: label middle and slider line at the same y on
   both tabs.

## 0.12.6 (15 Nov 2026), delivered, not yet confirmed by him

He confirmed the 0.12.5 first-start fix ("it opened quicker"). The Reader had the same fix already.

1. **Header bar (Config).** `tabStrip` (tabs | stretch | Open Reader | moon) has bottom padding equal to
   the old gap (Px(6)+3, less the line), then `headerLine` (1 px Panel; black until 0.12.7, now a page-coloured
   spacer) docked Top under it. Docking order matters: `pageHost`, then `headerLine`, then
   `tabStrip` are added in that order. Pages and their scroll bars start below the line. The Voice
   manager's page has no top padding and `InstalledList` no top margin, so list top = scroll bar top =
   just under the line (self-test checks this; use the list's outer edge, `PointToScreen(Point.Empty)`
   is inside its 2 px border). Other tabs keep their 6 px top padding (text first).
2. **Tabs:** 1 px border. Not selected: `Palette.Tab` fill (dark 64,64,64), `TabEdge` border, `TabText`.
   Selected: `Input` fill, `TabOn` border (near white in dark), bold. Set in `ShowPage`.
3. **Open Reader** (`ReaderButton`, `OpenReader`): starts `reader\ModernVoicesReader.exe`; the Reader's
   own "already running" question handles a second copy. The window's minimum width is now worked out
   from the header (733 px at 100%), so the gap after the last tab never closes.
4. **Bigger lists:** ListViews use `listFont` (10 pt; `listBold` for installed voices) and a
   `StateImageList` from `Boxes.Images(Px(16))`; dark rows (`DrawCell`) draw the same `Boxes.Draw`.
   The speakers' list is `BigCheckList` (a CheckedListBox that draws its own rows: 12 pt, 19 px boxes;
   `TextLeft` is where a name starts, used by `SpeakerMouseDown`); its column width fits the longest
   name shown (`UpdateSelection`).
5. **Reader opens on Windows' default voice** (`StartVoiceIndex`): the default (HKCU DefaultTokenId, else
   `synth.Voice.Id`), else the voice used last time, else the first. This replaces "the voice used last".

## 0.12.5 (15 Nov 2026), delivered, not yet confirmed by him

His words: "config hangs for a long time before opening the 1st time it runs after the install. add a
'done' button next to the 'apply changes' button in add remove voices, which will open the voice manager
tab. reduce the height of the 'list of voices box' in add/remove by 40%. add a dropdown menu above voices
list, so you can select all voices, english only, american only (this would also be used later if/when
adding multi language support). increase the height of the 'speakers preview list box' by 100%."

1. **Slow first start (a likely cause fixed, NOT reproduced).** Config's own start is under a second on
   the build machine (self-test notes "window built in N ms; Windows took N ms to start the program"),
   so the wait is Windows', before the program runs. Likely cause: a kit unzipped from a download has the
   "from the internet" mark (Zone.Identifier) on every file, `Copy-Item` keeps it, and Windows checks a
   marked program (SmartScreen / Defender's cloud check) the first time it starts. `Install-Engine` now
   runs `Unblock-File` over config, reader, engine and installer folders. Test-Kit marks the kit's exes
   (after the kit's own Config test: `Start-Process` on a marked exe waits for ever at Windows' "Open
   file?" box, which hung run #94 for 25 min) and checks the installed ones aren't marked.
   **If he says it's still slow:** ask for `%TEMP%\ModernVoicesConfig-start.log` (`Program.Startup`: one
   line per start, last 30: "Windows to program N ms, voice list read at, window built at, window shown
   at"). A big first number = Windows/antivirus (next idea: nothing we control but Defender's scan of a
   new exe; could try ngen, or not re-signing unchanged exes); big later numbers = our code.
2. **Done button** (`DoneButton`, bottom strip between Apply changes and Close; visible on page 3 only,
   set in `ShowPage`; disabled while applying): `ShowPage(0)`. It does not apply anything.
3. **"Show" dropdown** (`VoiceFilterBox`: All voices / English only / American only / British only; I
   added British only unasked, told him; All voices at every start, not saved). `VoiceItems` is the
   master list of rows; `AddList` shows those `FilterShows` lets through (`ApplyVoiceFilter`; flag
   `filtering` mutes the list's events meanwhile). **Anything that reads what is ticked must use
   `VoiceItems`, never `AddList.Items`** (hidden rows keep their ticks; reading the list would make Apply
   remove hidden voices). `Catalogue.Parse` still keeps English only, so "All voices" = "English only"
   until other languages are let in; `FilterShows` goes by `Entry.Code`.
4. **Heights:** the voice list and the speaker list share the tab's spare height 42% / 58% (both Percent
   rows of `addGrid`). At the default window: voices 266 -> 150 px (-44%), speakers 110 -> 212 px (+93%).
   The intro line was shortened to one line to make the room.

## 0.12.4 (15 Nov 2026), delivered, not yet confirmed by him

His words: "in the add remove voices tab: if a voice only has 1 speaker put the name of that speaker in
the play sample box below. same as the voices with multiple speakers. add a 'only show selected speakers'
toggle for the play sample box ... default this setting to off."

1. **One-speaker voices list their speaker** (`ConfigForm.UpdateSelection`, `OnlySpeaker`). The name is
   `Entry.FirstSpeaker`, else `Catalogue.PrettyName(Entry.Name)` (single-speaker Piper voices have an
   empty `speaker_id_map`, so in practice it's the voice's pretty name, e.g. "Alba"). Its box MIRRORS the
   voice's own tick both ways: `SpeakerTicking` sets the AddList tick for a one-speaker voice and returns;
   `AddList.ItemChecked` re-fills the speaker box (BeginInvoke `UpdateSelection`) when the selected voice
   is one-speaker or the filter is on. Nothing is written to `Speakers` for it (`SaveSpeakers` still returns
   for `!Several`). Clicking the name plays the sample (speaker 0) as before.
2. **"Only show selected speakers"** (`OnlyTickedBox`, between Play sample and the speaker label; off at
   every start, not saved). On: only ticked speakers listed; a ticked multi-speaker voice with none ticked
   shows its `FirstSpeaker` ticked (that's what gets installed; `SaveSpeakers` then stores it explicitly,
   same `PickedIds`); an unticked voice with none ticked shows an empty box and a label saying so.
   Unticking a speaker while filtered leaves it listed (unticked) until the next refresh, so a misclick
   can be undone; ticking/unticking the voice itself refreshes.
3. **Start menu ordering attempts removed** (`Register-Program`): no sleeps, no remake block, no program
   file stamping. Windows' "Recently added" order is not by entry creation time nor by the program's file
   date (three builds tried). Idea dropped; don't try again unless he asks.

SelfTest has new checks for both features (filter off at start; filtered count; one-speaker name, mirror
both ways, nothing in `Speakers`; filter hides an unticked one-speaker voice).

**Confirmed by him on 15 Nov:** the 0.12.2 loudness fix works. Not yet commented on: the 0.12.1 slider
alignment, Reset position, shorter voice list, and the reduced variation (`VARIATION` 0.75).

## What it is

A private project for Lumoti (GitHub: Lumotiverse). It is not published for others. It adds modern,
offline Piper voices (English only for now) to Windows as SAPI 5 voices, for any program that speaks
with Windows' voices but can't use Narrator's natural voices. It must keep working in World of Warcraft
(WoW Forever, with Lumoti's TTS Enhanced addon), though WoW isn't the focus. It has four parts:

| Part | What | Language | Where |
|---|---|---|---|
| Engine | The SAPI 5 TTS engine DLL (x64 and x86) that programs load. It speaks through sherpa-onnx and applies loudness, pauses, speed and the pronunciation dictionary. | Rust | `engine/` |
| Installer | Installs, updates in place, repairs, registers voices, downloads and converts them. Also does the work behind Config's Apply changes. | PowerShell 5.1 | `installer/Install.ps1` (plus `VoiceConvert.ps1`, `Test.ps1`, `Nickname.ps1`, `Ocr.ps1`, `Uninstall.ps1`) |
| Modern Voices Config | The settings window: Voice manager, Speed and pauses, Pronunciation, Add or remove voices. A program of its own since 0.11.0 (it was a PowerShell window inside Install.ps1 before). | C# 5 + WinForms (csc.exe, .NET Framework 4) | `config/Config.cs`, `config/Build.ps1`, `config/app.manifest` |
| Modern Voices: Reader | A small app that reads pasted or copied text, files and screen regions. It has play/pause/stop, time left, saves as WAV, and remembers its place per file. | C# 5 (built with Windows' own `csc.exe`, .NET Framework 4) | `reader/Reader.cs`, `reader/Build.ps1` |

The user-facing documentation is `kit/README.txt`, and it is accurate for 0.12.0. Read it to see what
each feature does.

## Lumoti's standing rules

- **Before any build request, say whether it needs Fable (complicated: new features, engine work,
  multi-part changes) or Opus 5.5 (simple and safe changes to working code)**, so he can switch model
  first. If he's already on the right one, say so and proceed.
- The version number goes in the filename of every build he downloads: `ModernVoicesForWindows0.12.0.zip`.
- Every build must update in place (since 0.9.6): the new kit's Install.cmd run over the installed version
  keeps voices, settings, nicknames and pronunciations, with no uninstall and no re-download. If a build
  changes where or how any of those are stored, it must carry the old ones over. Test-Kit has an 'Update' step.
- The GitHub `README.md` must not mention World of Warcraft; it credits the Spoken Players voicepack engine,
  says Claude wrote all the code, and keeps Lumoti's two lines ("All work ... Claude.ai" / "Code provided by ...").
- Icons: the speech bubble with the speaker (the Reader's exe icon) is the program's default icon
  (Installed apps, the Reader); the bubble with the cog (`manager.ico`) is Modern Voices Config's only;
  the bubble with the double-ended wrench (`repair.ico`) is for Repair, Test and Uninstall in the Start
  menu. All three are drawn by `tools/make_icons.py` (`python3 tools/make_icons.py preview.png` also
  writes a preview sheet).
- Discuss before executing when he asks for that; otherwise build straight away.
- Bump the version in all three places: `engine/Cargo.toml`, `$Version` in `installer/Install.ps1`, and
  the first line of `kit/README.txt`. The `AssemblyVersion` in `reader/Reader.cs` and `config/Config.cs`
  is stamped at build from Cargo.toml, but keep both in step.
- He likes direct pushback and honesty about what wasn't tested. Report what the test machine did NOT
  cover (real mouse, real audio, real clipboard, taskbar).
- He's British. He's a trained graphic designer, so he notices alignment and spacing.

## How a build works

There's no way to build for Windows locally. Everything goes through GitHub Actions
(`.github/workflows/build.yml`), triggered by pushing to `main`:

1. `engine-x64` builds and runs `cargo test`. `engine-x86` builds the 32-bit DLL (continue-on-error;
   its sherpa libraries come from `tools/Get-SherpaX86.ps1`). `reader` compiles the Reader with
   `reader/Build.ps1`. `config` first parse-checks every `.ps1` and runs `scopescan.ps1` over
   `installer/` (either failing stops the build), then compiles Config with `config/Build.ps1`. It is the
   quickest job (about a minute): look at its log first for compile errors.
2. `package` signs the DLLs and the Reader and Config exes with a throwaway self-signed certificate (the private
   key is deleted after signing; the installer trusts the `.cer`, because WoW only loads signed
   engines). It then zips the kit (`tools/Package.ps1`).
3. It then runs `tools/Test-Kit.ps1` end to end on the Windows runner, which:
   - installs to `C:\MV Test` with real voices from Hugging Face;
   - speaks through System.Speech and checks loudness, live settings and speed;
   - measures pause gaps to the millisecond;
   - checks the pronunciation dictionary changes speech;
   - runs Config's own test three times (`ModernVoicesConfig.exe --selftest DIR [--pictures] [--apply]`:
     from the kit before installing, installed, and with pictures plus a real Apply changes through the
     window that adds a VCTK speaker and downloads en_GB-alan-medium, then removes both; it also speaks
     with a voice from a second copy of the exe to a memory stream, `--speak-check`, as CI has no sound
     device); `Install.ps1 -PickerSelfTest` now only tests the
     "where to install" screen;
   - runs the Reader's own test (`ModernVoicesReader.exe --selftest DIR`);
   - repairs, then uninstalls.
4. If everything passes, it publishes GitHub release `v<version>` with `ModernVoicesForWindows<version>.zip`
   and `ui-screens.zip` (PNG screenshots of every window, light and dark).

A run takes about 8 minutes. Always look at the screenshots before handing a build over: they have
caught several layout bugs.

To deliver a build: download the release asset through the API
(`Accept: application/octet-stream`; artifact blobs are blocked here), then send it with SendUserFile.

## Tools for working in this container (`tools/dev/`)

The repo is cloned at `/home/claude/modern-voices-for-windows`, with the remote `origin` on `main`. In a
new session, attach it with add_repo (Lumotiverse/modern-voices-for-windows) and clone it.

- **`ci.sh status | log JOBID [N] | wait`**: GitHub Actions status, logs and wait. It unsets `GH_TOKEN`,
  because the proxy injects auth for api.github.com.
- **`setup-check.sh DIR`**: builds a Linux type-check of the engine as if for Windows (patched
  windows-rs crates plus `rustc-wrap.sh`). Copy `engine/src/*.rs` into `DIR/src/`, then run
  `RUSTC_WRAPPER=$PWD/rustc-wrap.sh DOCS_RS=1 cargo check --release --all-targets` there. It catches
  type errors before a 5-minute CI round.
- **Engine unit tests:** run `rustc --edition 2024 --test engine/src/text.rs -o /tmp/t && /tmp/t`. All
  pure logic lives in `text.rs` (sentences, pauses, loudness, tidy-up, dictionary).
- **PowerShell checks:** the CI `config` job does both of these on every push (since 0.11.0), so pwsh
  here is optional. (In the 0.11.0 session the container refused the pwsh download; CI was enough.)
  - Parse-check each script with `[System.Management.Automation.Language.Parser]::ParseFile`.
  - `scopescan.ps1 FILE` finds variable names that differ only by case in one scope. PowerShell treats
    those as the same variable, and this has caused real bugs several times (`$here`/`$Here`,
    `$own`/`$Own`, ...).
- **`cscheck.ps1 FILE.cs`** (needs pwsh): a syntax check at C# 5 level (uses the Roslyn DLLs that ship
  with pwsh). It does not catch type errors; the CI `reader` and `config` jobs do, in about a minute.
- **`tools/make_icons.py`** (Pillow) regenerates `reader/reader.ico`, `installer/manager.ico` and `installer/repair.ico`.

## Pitfalls learned the hard way

**PowerShell and WinForms**
- Event handlers run after the function that made them has returned, so they can't see its locals. Keep
  window state in `$script:Ui`.
- `@(@(a,b))` flattens; use `@(,@(...))`. Single-quoted strings can't contain `\"`; use `` `" `` in
  double-quoted ones.
- In ListView event handlers `$sender` can be null; fall back to `$this`.
- A blocking dialog freezes a headless CI run, so tests run under time limits and
  `Application.ThreadException` is wired to exit with the error in self-test mode.
- `SetWindowTheme(..., $null)` passes an empty string, not null. Use `[NullString]::Value`.

**The engine**
- sherpa-onnx's C API treats a value of exactly 0 as "not set" (noise 0 gave its 0.667 default). The
  engine clamps noise to a minimum of 0.001.
- Speed has three layers: the program's SAPI rate (3^(rate/10)), times the global `speed_percent` in
  `settings.json`, divided by each voice's `length_scale` in `voice.json`. Pause gaps are divided by the
  same combined speed.
- Settings files (`settings.json`, `voice.json`, `dictionary.txt`) are re-read whenever their
  modification time changes, so changes apply live.
- Pronunciation rules change only what is spoken. Word-boundary events still report the original text.

**Config (C#, `config/Config.cs`)**
- Same compiler and rules as the Reader (C# 5, pure ASCII, `\uXXXX` for symbols).
- While Windows makes a ListView's own window (when its tab is first shown), it raises ItemChecked for
  every ticked row with the rows half there (`Items` can hold nulls, `Checked` reads wrong). Ticks count
  only once the list is in `listsReady` (set by a BeginInvoke from HandleCreated). The pronunciation
  rules live in `wordRules`, so saving never reads the ListView.
- A ListView has no selection until its window exists: `SelectedItems` is empty before that, and
  SelectedIndexChanged fires when the window is made. Lists on tabs not yet opened have no window (the
  self-test touches `.Handle`).
- `Control.Visible` and `Enabled` read false while a parent is hidden or disabled: test them with the
  right tab showing.
- Preview speaks in a second copy of the exe (`--speak <base64 voice> <base64 text>`), so the engine is
  never loaded into the window's process (Apply changes may delete a voice's files).
- It runs unelevated (manifest `asInvoker`, since 0.12.0). The administrator's part (nickname, Apply
  changes) is a second copy, `--helper PIPE PID`, started with the `runas` verb at first need and kept
  until the window closes: `Elevated` (window side, owns the pipe) and `Helper` (elevated side). Lines over
  the pipe: `nick <id64> <nick64> <display64>` or `apply <0|1 US tags> <ids64>` one way; `say <line64>` and
  `done <code> [message64]` back. Both ends check the other's process id (GetNamedPipeClient/ServerProcessId),
  the helper also that the window is the same exe, and it validates ids against a pattern. Since 0.18.2 a
  third: `gender <id64> <gender64>`. Keep it to those.
- On CI everything is already elevated with UAC off, so `runas` starts the helper with no prompt: the
  pipe path is tested, the UAC prompt itself never is.
- It is DPI-aware (the PowerShell window was not: Windows stretched it, so `Px()` scaling at 125% and
  above is new and not yet seen by Lumoti).
- `Store` in Config.cs, `VoiceConvert.ps1` and the engine all read the settings folder's files: keep the
  three in step.

**The Reader (C#)**
- It is compiled by Windows' csc 4.x, so only C# 5: no `$""`, `?.`, `=>` members or `nameof`.
- Keep the source pure ASCII. Write symbols as `\uXXXX` escapes. A literal `▶` or `•` in the file was
  garbled once at build.
- Button symbols come from the Segoe MDL2 Assets font (E768 play, E769 pause, E71A stop, E892 restart,
  E721 magnifier, E767 volume, E7A7/E7A6 undo/redo, E73E tick, E713 cog; Config's moon is E708), with
  word labels as a fallback.
- Local variable names inside a lambda must not repeat one in the enclosing method (CS0136): this broke
  a build once.
- System.Speech caches voice names per process; read names from the registry when they can change.
- A WinForms ComboBox's dropped list is a separate window: reach it with `GetComboBoxInfo`.

**Other**
- Icons must store their small sizes as BMP, not PNG. Windows ignored the PNG small sizes, so the taskbar
  and Start menu showed no icon. `make_icons.py` does this.
- Piper's output varies slightly between runs, so tests compare with tolerances, and gap tests set
  noise to (almost) 0.

## Current state (0.13.0)

Everything above works and is tested on the CI Windows machine. Lumoti uses it daily and sends UI tweaks
one batch at a time; every batch so far is done and delivered. He installs each build over the last
(update in place works in practice). Where things live, for the features added since 0.9.4:

**Engine (`engine/src/text.rs`, `lib.rs`)**
- `with_end_mark` adds a full stop to an unmarked sentence end (the voice clipped a last word without
  one); `TAIL_MS` of silence follows a Speak call's last word.
- `money` says sums aloud ("£150" as "150 pounds", "£1.50" as "1 pound 50", "$3.5m" as "3.5 million
  dollars"), applied after the pronunciation dictionary.

**Settings folder (0.12.0)**
- `%ProgramData%\Modern Voices\` (0.25.4; was ...\Modern Voices for Windows): `settings.json` (speed_percent, pauses, output_percent),
  `dictionary.txt`, `voices\<voice folder name>.json` (a voice's own loudness, length_scale, pauses). The
  installer makes it and grants Users Modify (`Initialize-SettingsFolder`), and moves settings.json and
  dictionary.txt there from the program folder of an older install. Uninstall deletes it.
- A voice's own file is read IN FRONT of its voice.json (engine `Model::settings`, `Store.VoiceText`,
  `Get-VoiceText`: the texts are joined, and the key search finds the first). voice.json keeps the
  defaults from conversion, and the settings of an install from before 0.12.0, so nothing per-voice
  needed migrating. Removing a voice deletes its own file.
- The engine finds all of it from the token's `SettingsFile` (now the ProgramData path): dictionary.txt
  beside it, `voices\` beside it (`own_file`).
- Why ProgramData and not per-user: the engine runs in any process and user, and the installer runs
  elevated (possibly as another account). The cost: any user of the PC can change them. They are only
  numbers and pronunciation text, parsed in Rust and clamped; voice.json (which feeds sherpa/espeak) is
  NOT user-writable.

**Volume and output volume (0.12.0)**
- Per-voice Volume slider is 0 to 100% again (0.12.1). 0.12.0 let it go to 200% (`peak` to 2, a soft
  limiter above full): Lumoti said it "sounds horrid", so it is gone, engine and all. A voice file left
  with a peak above 1 is read as 1. Don't offer it again.
- Output volume: `output_percent` 0 to 100 in settings.json, for every voice. The engine applies it in
  `Output::write`, which now sends audio in 1024-sample pieces and re-reads the setting (a file stat)
  for each, ramping between levels: it changes mid-sentence, after whatever SAPI has buffered. Config's
  slider (Voice manager, beside the default-voice box) saves 60 ms after the last movement. Programs
  that take the audio to a buffer and play it later only get it per utterance.
- SAPI's own volume (`GetVolume`, SPVES_VOLUME) is still read once per Speak call.

**Config (0.12.0)**
- `config/ModernVoicesConfig.exe`, installed to `<app>\config\`. The Start menu entry, `Modern Voices
  Config.cmd`, Installed apps' Modify and the Reader's cog all start the exe. One instance (mutex): a
  second start brings the first to the front. No permission prompt to open; one prompt at the first
  nickname or Apply changes, then none until the window is closed (see the helper, under Pitfalls).
- It opens from `<app>\catalogue.json` (the installer downloads it at install, update and Apply), so
  opening needs no internet; without that file it downloads the list itself (to %TEMP%).
- Apply changes: the helper runs `Install.ps1 -ExactVoices -Unattended -NoPause -Progress [-Voices a,b]
  [-UsEnglishTags]` hidden and relays its lines (status line; `##progress N` moves the bar). Exit 0 =
  done, 2 = a voice failed its test, else the last `Stopped:` line is shown.
- After Apply (`SetDefaultAfterApply`, Lumoti's rule): if Windows' default voice is not an installed
  Modern Voice, and voices were added (or the default was a Modern Voice just removed), the first voice
  of the list becomes the default (HKCU, done by the unelevated window, so it is the right user's).
  The unattended installer does not do this.
- Preview buttons toggle (`TogglePreview`): pressed while their voice speaks they stop it; with another
  speaking, that stops and theirs starts. The label reads Stop meanwhile (`UpdatePreviewButtons`; width
  kept by `KeepWidth`). All three Stop buttons are gone (Voice manager, Speed and pauses, Hear it).
  Lumoti asked for the Voice manager's; the other two were changed to match.
- Voice manager row order: Preview, Make default voice, nickname box, Set nickname; Windows speech
  settings at the right. Under "Preview says": the default voice in a bordered box (`defaultBox`, tag
  "box", border drawn in Paint), then the speaker symbol (E767) and the output volume slider.
- Install.cmd (fresh install or update) runs Install.ps1 in a console, then starts the installed Config
  through explorer.exe (so that it is NOT elevated) and the console closes. The console is no longer
  moved or resized.
- Window 900 x 1000 at 100%, centred, capped to the screen.

**Installer (`installer/Install.ps1`)**
- Update in place: `$updating` in the main flow, `Close-OurPrograms` (closes the Reader, Config, and a
  pre-0.11 PowerShell Config window), `Remove-Leftovers`.
- Icons: `Get-AppIcon` (the speaker) for Installed apps; Config's exe carries the cog (`manager.ico`,
  embedded at build); Repair, Test and Uninstall in the Start menu have the double-ended wrench (`repair.ico`).
- Start menu: Modern Voices Config, Modern Voices Repair, Modern Voices Test, Uninstall (plus the Reader).
- `Loading program...` is printed by Install.cmd before PowerShell starts (env `MV_LOADING_SAID`).
- Default pronunciation rules: `$DefaultRuleSets` / `Add-DefaultRules` add each named set once (registry
  value `RuleSets`), never overwriting, re-adding or re-ticking a rule the person changed or removed.
  Sets: `smileys1`, `chat1` (rn, np, wp, lf installed unticked, at Lumoti's say), `trade1`, all from his
  old TTS Enhanced addon. Game-instance abbreviations deliberately left out. A changed or extra default
  rule needs a NEW set name.
- Apply changes is greyed out while the ticks match what is installed (`UpdateApply` in Config.cs, 300 ms timer).

**Reader (0.12.0)**
- Read screen asks first (`Program.ScreenWarningWindow`, built by `AskWindow` like the already-running
  prompt): Yes, Cancel, "Do not display this warning again" (`State.ScreenWarningOff`, saved on Yes).

**Nicknames from the Reader (`installer/Nickname.ps1`)**
- One-shot: `-Token <ModernVoices_...> -Nick64 <base64 UTF-8>`; exit 0 done, 2 refused, 3 name taken.
- Staying: `-Serve <pipe> -OwnerPid -OwnerSid`. Started elevated (one UAC prompt) at the Reader's first
  nickname; serves `"<token> <nick64>"` lines on a named pipe whose ACL admits only the Reader's user;
  can only rename a Modern Voice; exits when the Reader's process is gone or on `quit`. The Reader
  (`AskNickHelper`) falls back to the one-shot script if the helper doesn't answer.

**Reader (`reader/Reader.cs`)**
- Top row: voice list, Voice label, nickname box ("Change nickname" cue banner) and square tick, Speed.
  The box and tick are as tall as the list.
- Voice list: owner-drawn with a radio dot per row (filled = Windows' default voice). Clicking a dot sets
  the default and keeps the list open; clicking a name chooses the voice. Two routes in: `DotList` (a
  NativeWindow on the dropped list) and `VoiceChosen` (a row chosen with the pointer on its dot counts as
  a dot click). The "Set Windows default voice" tooltip is a `TipWindow` driven by a timer watching the
  pointer. Lumoti confirmed the dots work.
- Voice names are read from the registry (`NameNow`), because System.Speech keeps the names it saw at
  start-up for the life of the process; System.Speech's own name is kept as `VoiceChoice.Spoken` for
  `SelectVoice`. The chosen voice is saved by token id. `RefreshVoices` runs after a nickname and when the
  window is activated and `VoicesNow` differs.
- Button row: restart, play, stop | Open a file, Paste and read, magnifying glass (E721, read a screen
  area), Save as audio | volume (E767 speaker + slider, `State.Volume`) | undo, redo (E7A7, E7A6), Clear.
- Volume (0.10.6): the slider sets the Reader process's audio-session volume with `waveOutSetVolume(0, ...)`
  (`ApplyVolume`), heard at once; `synth.Volume` stays 100 for playback. Setting `synth.Volume` mid-read
  did nothing because the engine reads `GetVolume` once per Speak call (`lib.rs`, `speak`). Save as audio
  still uses `saver.Volume`. Engine-side fix (honour `SPVES_VOLUME` mid-Speak, for all programs) not done.
- Play after the end (0.10.6): `Play` starts from 0 when `finished`; `StartAt` with nothing readable left
  from the place (blank lines after the last sentence) starts from 0 instead of saying "end of the text".
- Row under the buttons is a Panel placed by `AlignLine`: progress bar as wide as restart+play, the time
  after it, "Instantly read copy" under Paste and read, "Don't read links" under Save as audio (it still
  leaves out code and symbols; the tooltip says so).
- Progress bar shows what is LEFT: mirrored ProgressBar, full at the start, emptying towards the right,
  empty once finished (`finished` flag). It and the time left follow the reading position, which a click
  in the text moves (see below).
- Status line: messages fade five seconds after they appear (`Status`, `FadeStatus`).
- Undo/redo: ten steps (`NoteChange`, `StepBack`); Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z, the right-click menu.
- The box starts empty each run. A second Reader asks first (`AnotherWanted`; Cancel focuses the open one).
- Copied HTML is read as UTF-8 bytes (`CopiedHtml`), not via `Clipboard.GetText(Html)`, which decoded it in
  the ANSI code page and turned curly quotes and ellipses into mojibake.
- The cog (E713, bottom right) opens Config; the Reader follows Config's moon (registry `Theme`).
- Least window width 950.

**Known behaviour Lumoti noticed (0.10.5), not yet decided:** clicking in the text moves the reading
position (by design: Play starts from the caret), so the bar and the time left jump to show what's left
from there, even when he only clicked to type. He called it an "unintended feature". Ask whether he wants
it kept, or the bar and time to change only while reading.

**Start menu "Recently added" (0.12.1 to 0.12.3, dropped in 0.12.4):** Windows 10 listed Test, Repair,
Config, Reader whatever order or dates the installer gave. All the ordering code is gone.

**0.12.2 (his feedback on 0.12.1): "every now and again it says one of the lines really loud".**
Cause, measured (sherpa-onnx in Python here: `pip install sherpa-onnx==1.12.40`, models from the
k2-fsa/sherpa-onnx `tts-models` GitHub release; 2.x wheels have no espeak): the per-line PEAK
normalisation that `apply_loudness` had from the start (as Piper's own program does). The models' raw
output is even line to line (sd about 1 dB), but a line's one loudest moment is not: a line without a
stray peak ("No.", "Hello there.", many short ones) came out up to 8 dB louder than the rest (Northern
English Male: -13.5 to -5.2 dB). Now `apply_loudness` scales by `text::speech_level` (rms of the louder
half of 1024-sample stretches) times `CREST` 4.2, and `ease`s what would pass the peak under it: the
spread is under 1.5 dB on three voices, typical loudness as before or 1 dB more. A line's peak is no
longer exactly the Volume (Test-Kit checks 0.6 to 1 of it). Not confirmed by ear.

**0.12.1 (his feedback on 0.12.0):** Volume back to 100% max. Voice manager: slider bars lowered by
`Px(10)` (`ConfigForm.Lower`: the TrackBar is made that much shorter and given that top margin, so rows
keep their height and labels don't move; the output bar's line is level with the middle of the default
voice box), Reset sits right of the "How <voice> sounds" label, voice list 240 high (was 300; he wrote
"font list box", taken as the voice list). Engine: `VARIATION` 0.75 multiplies noise_scale and noise_w at
model load (he found Piper's variation "a little bit strong"; 0.75 is a guess, unheard). Not confirmed by him: all of it.

**Not yet confirmed on his machine (0.12.0):** the UAC prompt appearing once (first nickname or Apply) and
not again; Config opening unelevated after Install.cmd (the explorer.exe hand-off); the output volume
changing mid-sentence and how long the lag is; the new Voice manager layout;
the Reader's Read screen warning; a second Windows account using the settings folder.

**Not yet confirmed on his machine (0.11.0):** everything about the C# Config on a real screen: its look
next to the old window (text is drawn by GDI now, and it is DPI-aware), Play sample and Preview (CI has no
sound device), a real voice download through Apply changes with the progress bar moving (CI only added a
speaker of a model already there), the update from 0.10.11 closing nothing it shouldn't, Windows 11.

**Not yet confirmed on his machine (older):** the cog opening Config; the icon in the taskbar and Start menu;
pasting from real browsers keeping paragraphs and bullets; the volume slider changing live (0.10.6); the greyed Apply button's
look in dark mode.

## Ideas discussed but not built (only when Lumoti asks)

- **Pronunciation "ignore list": not wanted** (18 Nov 2026). He uses an ordinary rule instead: "***" said
  as "," (or with "Say it as" left empty, which drops it; the engine allows an empty replacement). Note,
  told him (until 0.23.0) that commas rules put in got no Comma pause. Since 0.23.0 they do: rules are
  applied to the whole sentence first and the pauses are found in what is said.

- **Accurate time-left countdown:** run the text through the voice silently in the background and
  measure the real length. Also remember each voice's measured pace for the initial estimate. Agreed in
  principle (the estimate said 1:27 where the real audio was 1:22); Opus-sized.
- **Old .doc support** in the Reader (PDF and MP3 were done in 0.16.0).
- **Repair and Test as buttons inside Config** instead of Start menu entries (offered; he kept them).
- **A "save text to a file" button** in the Reader (it replaced the removed read-later list; Lumoti saves
  files himself for now).
- **More TTS Enhanced features:** ask Lumoti for the addon's source (TTSEnhanced0.36.1) if needed. Pauses and the pronunciation dictionary are done.
  Raid-icon stripping was left out as WoW-only.
- Ruled out by Lumoti: a browser extension, double right-click or double Ctrl+C triggers, LM Studio
  integration (for now), and a tray icon.
