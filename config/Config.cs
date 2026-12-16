// Modern Voices Config - the settings window of Modern Voices: the installed voices and how
// each sounds (Voice manager), speed and pauses for every voice, pronunciation rules, and the voices to
// add or remove. Part of Modern Voices. GPL-3.0-or-later.
//
// Written for the C# compiler that is part of Windows' .NET Framework 4 (C# 5), so that it builds with
// nothing installed. Keep the source pure ASCII (symbols as \uXXXX).
//
// It runs without administrator rights. What it changes itself: the settings folder's files (settings.json,
// dictionary.txt, each voice's own settings: see Store) and Windows' default voice. Two things are the
// administrator's: a voice's nickname (its name in Windows' list) and installing or removing voices (the
// installer's work: installer\Install.ps1 with the voices ticked). For those it starts a second copy of
// itself as administrator (--helper: Windows asks for permission, once), which stays until the window
// closes and does only those two things, as asked over a pipe (see Elevated and Helper).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Modern Voices Config")]
[assembly: System.Reflection.AssemblyProduct("Modern Voices")]
[assembly: System.Reflection.AssemblyVersion("0.26.18.0")]

namespace ModernVoicesConfig
{
    static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool MoveFileEx(string from, string to, int flags);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindowAsync(IntPtr hwnd, int show);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint processId);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint processId);

        // A list's column headings: the little arrow that says which column it is sorted by.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct HDITEM
        {
            public int mask, cxy;
            public IntPtr pszText, hbm;
            public int cchTextMax, fmt;
            public IntPtr lParam;
            public int iImage, iOrder;
            public uint type;
            public IntPtr pvFilter;
            public uint state;
        }
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        static extern IntPtr SendRect(IntPtr hwnd, int message, IntPtr wParam, ref Rect lParam);
        // A multi-line text box's words kept that far inside its top and left (EM_SETRECT). Windows puts the
        // area back whenever the box is resized, so it is set again then.
        public static void TextInset(TextBox box, int top, int left)
        {
            if (!box.IsHandleCreated) { return; }
            Rect area = new Rect();
            area.Left = left; area.Top = top; area.Right = box.ClientSize.Width; area.Bottom = box.ClientSize.Height;
            SendRect(box.Handle, 0xB3, IntPtr.Zero, ref area);
        }
        public static int TextTop(TextBox box)
        {
            Rect area = new Rect();
            SendRect(box.Handle, 0xB2, IntPtr.Zero, ref area);      // EM_GETRECT
            return area.Top;
        }
        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        public static extern IntPtr SendHeaderItem(IntPtr hwnd, int message, IntPtr index, ref HDITEM item);
        const int LVM_GETHEADER = 0x101F, HDM_GETITEMW = 0x120B, HDM_SETITEMW = 0x120C, HDI_FORMAT = 0x4, HDF_SORTDOWN = 0x200, HDF_SORTUP = 0x400;
        // column: the one sorted by (-1: none), down: Z to A.
        public static void SortArrows(ListView view, int column, bool down)
        {
            if (!view.IsHandleCreated) { return; }
            IntPtr header = SendMessage(view.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
            if (header == IntPtr.Zero) { return; }
            for (int i = 0; i < view.Columns.Count; i++)
            {
                HDITEM item = new HDITEM();
                item.mask = HDI_FORMAT;
                if (SendHeaderItem(header, HDM_GETITEMW, new IntPtr(i), ref item) == IntPtr.Zero) { continue; }
                item.fmt &= ~(HDF_SORTDOWN | HDF_SORTUP);
                if (i == column) { item.fmt |= down ? HDF_SORTDOWN : HDF_SORTUP; }
                SendHeaderItem(header, HDM_SETITEMW, new IntPtr(i), ref item);
            }
        }

        // (0.24.4) The Reader is told that its settings file was changed here (sent to every window: a hidden
        // Reader gets it too).
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    }

    // ---------------------------------------------------------------- the Settings page's switches (0.24.4)

    // The engine's switches: files beside its log (%LOCALAPPDATA%\ModernVoices, where log.rs puts it): "verbose"
    // logs every spoken line; "MV-Speech-OFF" (0.24.5, his name) has voices made by sherpa-onnx (legacy voice
    // generation), not MV-Speech. The engine looks for "verbose" at each line, for "MV-Speech-OFF" once per program.
    public static class EngineSwitches
    {
        public const string Verbose = "verbose";
        public const string Legacy = "MV-Speech-OFF";
        public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModernVoices");

        public static bool IsOn(string name)
        {
            try { return File.Exists(Path.Combine(Folder, name)); } catch (Exception) { return false; }
        }

        // Turns a switch on or off; null when done, else what went wrong.
        public static string Set(string name, bool on)
        {
            try
            {
                string file = Path.Combine(Folder, name);
                if (on)
                {
                    Directory.CreateDirectory(Folder);
                    if (!File.Exists(file)) { File.WriteAllText(file, "Made by Modern Voices Config's Settings page.\r\n"); }
                }
                else if (File.Exists(file)) { File.Delete(file); }
                return null;
            }
            catch (Exception e) { return e.Message; }
        }
    }

    // The Reader's settings (its state.json, %APPDATA%\Modern Voices Reader), read and changed here. Only the
    // values changed are written; the rest of the file is kept as it is. A Reader that is running is told
    // (ModernVoicesReader.Settings) and takes the new values from the file, so that it doesn't save its old
    // ones over them. Defaults: as the Reader's State class has them.
    public static class ReaderSettings
    {
        public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Modern Voices Reader");
        public static string StateFile { get { return Path.Combine(Folder, "state.json"); } }
        public static readonly string[] SaveModes = { "Ask", "Always", "Never" };
        public static readonly string[] SaveWords = { "Ask to save text", "Always save text", "Never save text" };      // (the Reader's own words)
        static readonly uint changedMessage = Native.RegisterWindowMessage("ModernVoicesReader.Settings");

        static Dictionary<string, object> Load()
        {
            try
            {
                if (File.Exists(StateFile))
                {
                    Dictionary<string, object> read = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(StateFile, Encoding.UTF8)) as Dictionary<string, object>;
                    if (read != null) { return read; }
                }
            }
            catch (Exception) { }
            return new Dictionary<string, object>();
        }

        public static bool Flag(string name, bool otherwise)
        {
            object value;
            return Load().TryGetValue(name, out value) && value is bool ? (bool)value : otherwise;
        }

        // (0.26.9) A setting that is a list of texts (none when it isn't set).
        public static List<string> Texts(string name)
        {
            List<string> all = new List<string>();
            object value;
            if (Load().TryGetValue(name, out value) && value is System.Collections.IEnumerable && !(value is string))
            {
                foreach (object o in (System.Collections.IEnumerable)value) { if (o is string) { all.Add((string)o); } }
            }
            return all;
        }

        // (0.26.6) A setting that is text (otherwise when it isn't set).
        public static string Text(string name, string otherwise)
        {
            object value;
            string text = Load().TryGetValue(name, out value) ? value as string : null;
            return string.IsNullOrEmpty(text) ? otherwise : text;
        }

        // (0.26.6) A colour typed as #rrggbb (or #rgb, or without the #), as "#rrggbb" in small letters; null if it isn't one.
        public static string HexColour(string typed)
        {
            string h = (typed ?? "").Trim().TrimStart('#').ToLowerInvariant();
            if (h.Length == 3) { h = new string(new char[] { h[0], h[0], h[1], h[1], h[2], h[2] }); }
            if (h.Length != 6) { return null; }
            foreach (char c in h) { if (!Uri.IsHexDigit(c)) { return null; } }
            return "#" + h;
        }

        // "Ask", "Always" or "Never" (Ask unless set).
        public static string SaveMode
        {
            get
            {
                Dictionary<string, object> all = Load();
                object value;
                string mode = all.TryGetValue("SaveText", out value) ? value as string : null;
                return Array.IndexOf(SaveModes, mode) >= 0 ? mode : "Ask";
            }
        }

        // Writes these values into the file (made if there is none), then tells a running Reader. Null when
        // done, else what went wrong.
        public static string Set(Dictionary<string, object> values)
        {
            try
            {
                Dictionary<string, object> all = Load();
                foreach (KeyValuePair<string, object> pair in values) { all[pair.Key] = pair.Value; }
                Directory.CreateDirectory(Folder);
                File.WriteAllText(StateFile + ".writing", new JavaScriptSerializer().Serialize(all), Encoding.UTF8);
                if (File.Exists(StateFile)) { File.Delete(StateFile); }
                File.Move(StateFile + ".writing", StateFile);
            }
            catch (Exception e) { return e.Message; }
            if (changedMessage != 0) { try { Native.PostMessage((IntPtr)0xFFFF, changedMessage, IntPtr.Zero, IntPtr.Zero); } catch (Exception) { } }
            return null;
        }

        public static string Set(string name, object value)
        {
            Dictionary<string, object> one = new Dictionary<string, object>();
            one[name] = value;
            return Set(one);
        }
    }

    // ---------------------------------------------------------------- where the program is

    public static class App
    {
        public const string Name = "Modern Voices";      // (the program's name; since 0.25.5 its registry keys' and Start menu folder's too)
        // (0.25.4, his ask) The settings folder's name: C:\ProgramData\Modern Voices (was "Modern Voices for Windows";
        // the installer moves it once). The installer and VoiceConvert.ps1 name it the same; the engine is told
        // where by each voice's token (SettingsFile).
        public const string FolderName = "Modern Voices";
        public const string BaseUrl = "https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0";   // v1.0.0: the voices as tested
        public const double DefaultPeak = 1;      // Amplify at MAX ("off (default)" names the voice's own level, as Piper made it)
        public const double MaxBoost = 2.5;       // Boost's most (4 until 0.18.9)
        public const double DefaultBoost = 1.5;
        public static string PreviewText { get { return PreviewTexts.For("en"); } }

        public static string Folder, VoiceRoot, SettingsFolder, SettingsFile, DictionaryFile, Installer;

        public static string VersionText
        {
            get
            {
                System.Version v = typeof(App).Assembly.GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        // The installed program's folder (Installed apps' entry says), else the folder this program is in
        // (the kit, before installing).
        public static void Find()
        {
            string folder = null;
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows"))
                {
                    string location = key == null ? null : key.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(location) && Directory.Exists(Path.Combine(location, "engine"))) { folder = location.TrimEnd('\\'); }
                }
            }
            catch (Exception) { }
            if (folder == null) { folder = Path.GetDirectoryName(Path.GetDirectoryName(Application.ExecutablePath)); }
            Folder = folder;
            VoiceRoot = Path.Combine(folder, "voices");
            Installer = Path.Combine(folder, "installer");
            // The settings people change are kept apart from the program, in a folder of the PC's own that
            // every user of it may write to (the installer makes it so): changing them needs no administrator.
            SettingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), FolderName);
            SettingsFile = Path.Combine(SettingsFolder, "settings.json");
            DictionaryFile = Path.Combine(SettingsFolder, "dictionary.txt");
        }
        // The file of a language's pronunciation rules (as the engine names them): dictionary.txt for
        // English, dictionary-de.txt for German.
        public static string DictionaryFor(string family)
        {
            return string.IsNullOrEmpty(family) || family == "en" ? DictionaryFile : Path.Combine(SettingsFolder, "dictionary-" + family + ".txt");
        }

        // A voice's own settings file, for its folder: voices\<the folder's name>.json in the settings folder.
        public static string VoiceFile(string dir)
        {
            return Path.Combine(Path.Combine(SettingsFolder, "voices"), Path.GetFileName(dir.TrimEnd('\\')) + ".json");
        }
    }

    // ---------------------------------------------------------------- the catalogue of voices

    // One voice of the catalogue (one model): its speakers by name, in the model's own order.
    public class Entry
    {
        public string Key, Name, Display, Code, Accent, Quality, Onnx;
        public string Family, Language;     // "de" and "German" (from the catalogue)
        public int SizeMb;
        public List<string> SpeakerNames = new List<string>();
        public Dictionary<string, int> SpeakerIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public bool Several { get { return SpeakerNames.Count > 1; } }
        public string FirstSpeaker { get { return SpeakerNames.Count > 0 ? SpeakerNames[0] : null; } }
    }

    // What each voice's licence allows, grouped (VOICE-LICENCES.md on GitHub explains the groups): the
    // group, the licence its page in the Piper collection gives, and what it was trained from.
    public static class VoiceLicences
    {
        // ---- voice licences (made by tools/dev/make_licences.py from tools/voice-licences.json: edit there)
        public static readonly string[] Groups = { "Public domain", "Free, give credit", "Free, share alike", "Non-commercial", "Unsettled (lessac)", "Research only", "Unclear" };
        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
            { "ca_ES-upc_ona-medium", new string[] { "Unsettled (lessac)", "CC BY-SA 3.0 ES", "lessac" } },
            { "cs_CZ-jirka-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "cy_GB-bu_tts-medium", new string[] { "Unsettled (lessac)", "CC BY", "lessac" } },
            { "cy_GB-gwryw_gogleddol-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "da_DK-talesyntese-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "de_DE-mls-medium", new string[] { "Free, give credit", "CC BY 4.0", "nothing (from scratch)" } },
            { "de_DE-thorsten-high", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "de_DE-thorsten-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "de_DE-thorsten_emotional-medium", new string[] { "Unsettled (lessac)", "CC0", "German Thorsten (itself from lessac)" } },
            { "en_GB-alan-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "en_GB-alba-medium", new string[] { "Unsettled (lessac)", "CC BY 4.0", "lessac" } },
            { "en_GB-aru-medium", new string[] { "Unsettled (lessac)", "CC BY 4.0", "lessac" } },
            { "en_GB-cori-high", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_GB-cori-medium", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_GB-jenny_dioco-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "en_GB-northern_english_male-medium", new string[] { "Unsettled (lessac)", "CC BY-SA 4.0", "lessac" } },
            { "en_GB-semaine-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "en_GB-vctk-medium", new string[] { "Unsettled (lessac)", "CC BY 4.0", "lessac" } },
            { "en_US-amy-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "en_US-arctic-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "en_US-bryce-medium", new string[] { "Public domain", "Public domain", "an unreleased voice its card does not name" } },
            { "en_US-hfc_female-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "en_US-hfc_male-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "en_US-joe-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "en_US-john-medium", new string[] { "Public domain", "Public domain", "Kristin (public domain)" } },
            { "en_US-kristin-medium", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_US-kusal-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "en_US-l2arctic-medium", new string[] { "Unsettled (lessac)", "CC BY-NC 4.0", "lessac" } },
            { "en_US-lessac-high", new string[] { "Research only", "Blizzard 2013 lessac licence (research only)", "its own recordings (scratch)" } },
            { "en_US-lessac-medium", new string[] { "Research only", "Blizzard 2013 lessac licence (research only)", "its own recordings (scratch)" } },
            { "en_US-libritts-high", new string[] { "Free, give credit", "CC BY 4.0", "nothing (from scratch)" } },
            { "en_US-libritts_r-medium", new string[] { "Unsettled (lessac)", "CC BY 4.0", "lessac" } },
            { "en_US-ljspeech-high", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_US-ljspeech-medium", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_US-norman-medium", new string[] { "Public domain", "Public domain", "nothing (from scratch)" } },
            { "en_US-reza_ibrahim-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "en_US-ryan-high", new string[] { "Non-commercial", "CC BY-NC-SA 4.0", "nothing (from scratch)" } },
            { "en_US-ryan-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "en_US-sam-medium", new string[] { "Unsettled (lessac)", "Apache 2.0", "lessac" } },
            { "es_AR-daniela-high", new string[] { "Unsettled (lessac)", "CC BY-SA 4.0", "lessac" } },
            { "es_ES-davefx-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "es_ES-sharvard-medium", new string[] { "Unsettled (lessac)", "CC BY 3.0", "lessac" } },
            { "es_MX-ald-medium", new string[] { "Unsettled (lessac)", "Unlicense", "Spanish Davefx (itself from lessac)" } },
            { "es_MX-claude-high", new string[] { "Free, give credit", "Apache 2.0", "not stated (its card and its maker's page do not say)" } },
            { "fi_FI-harri-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "fr_FR-mls-medium", new string[] { "Free, give credit", "CC BY 4.0", "nothing (from scratch)" } },
            { "fr_FR-siwis-medium", new string[] { "Unsettled (lessac)", "CC BY 4.0", "lessac" } },
            { "fr_FR-tom-medium", new string[] { "Free, share alike", "AGPLv3", "not stated (its card and its maker's page do not say)" } },
            { "fr_FR-upmc-medium", new string[] { "Unsettled (lessac)", "CC BY-SA 4.0", "lessac" } },
            { "hu_HU-anna-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "hu_HU-berta-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "hu_HU-imre-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "is_IS-bui-medium", new string[] { "Free, give credit", "CC BY 4.0 (its dataset, Talr\u00f3mur 1; the card says \"See URL\")", "nothing (from scratch)" } },
            { "is_IS-salka-medium", new string[] { "Free, give credit", "CC BY 4.0 (its dataset, Talr\u00f3mur 1; the card says \"See URL\")", "nothing (from scratch)" } },
            { "is_IS-steinn-medium", new string[] { "Free, give credit", "CC BY 4.0 (its dataset, Talr\u00f3mur 1; the card says \"See URL\")", "nothing (from scratch)" } },
            { "is_IS-ugla-medium", new string[] { "Free, give credit", "CC BY 4.0 (its dataset, Talr\u00f3mur 1; the card says \"See URL\")", "nothing (from scratch)" } },
            { "it_IT-paola-medium", new string[] { "Unsettled (lessac)", "not stated (see its dataset)", "lessac" } },
            { "lb_LU-marylux-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "lv_LV-aivars-medium", new string[] { "Public domain", "CC0", "not stated on its card" } },
            { "nl_BE-nathalie-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "nl_BE-rdh-medium", new string[] { "Public domain", "CC0", "nothing (from scratch)" } },
            { "nl_NL-mls-medium", new string[] { "Free, give credit", "CC BY 4.0", "nothing (from scratch)" } },
            { "nl_NL-pim-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "nl_NL-ronnie-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "no_NO-talesyntese-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pl_PL-darkman-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pl_PL-gosia-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pl_PL-mc_speech-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pt_BR-cadu-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pt_BR-faber-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pt_BR-jeff-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "pt_PT-tug\u00e3o-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "ro_RO-mihai-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "ru_RU-denis-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "ru_RU-dmitri-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "ru_RU-irina-medium", new string[] { "Unsettled (lessac)", "unknown", "lessac" } },
            { "ru_RU-ruslan-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "sk_SK-lili-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "sl_SI-artur-medium", new string[] { "Free, give credit", "CC BY 4.0", "not stated on its card" } },
            { "sr_RS-serbski_institut-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "sv_SE-lisa-medium", new string[] { "Unsettled (lessac)", "none given", "Norwegian Talesyntese (itself from lessac)" } },
            { "sv_SE-nst-medium", new string[] { "Public domain", "CC0", "nothing (from scratch)" } },
            { "tr_TR-dfki-medium", new string[] { "Unsettled (lessac)", "CC BY-NC-SA 4.0", "lessac" } },
            { "tr_TR-fahrettin-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "tr_TR-fettah-medium", new string[] { "Unsettled (lessac)", "CC0", "lessac" } },
            { "uk_UA-ukrainian_tts-medium", new string[] { "Public domain", "CC0", "nothing (from scratch)" } },
        };
        // ---- end of voice licences

        // A voice's group ("" when not in the table: a voice the table was made without).
        public static string Group(string key)
        {
            string[] row;
            return key != null && Table.TryGetValue(key, out row) ? row[0] : "";
        }
        // Where a group comes in the column's sorting (as the groups are listed; unknown last).
        public static int Rank(string key)
        {
            int at = Array.IndexOf(Groups, Group(key));
            return at < 0 ? Groups.Length : at;
        }
        // What the pointer over a voice shows: its licence and what it was trained from.
        public static string Tip(string key)
        {
            string[] row;
            if (key == null || !Table.TryGetValue(key, out row)) { return "Licence: see the voice's page in the Piper collection."; }
            return "Licence on its page: " + row[1] + "\r\nTrained from: " + row[2] + "\r\nMore: VOICE-LICENCES.md on the program's GitHub page.";
        }
        public static int Count { get { return Table.Count; } }
    }

    class QuickClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest request = base.GetWebRequest(address);
            if (request != null) { request.Timeout = 20000; }
            return request;
        }
    }

    public static class Catalogue
    {
        static readonly Dictionary<string, string> PrettyNames = new Dictionary<string, string> {
            { "hfc_female", "HFC Female" }, { "hfc_male", "HFC Male" }, { "l2arctic", "L2 Arctic" }, { "libritts", "LibriTTS" },
            { "libritts_r", "LibriTTS-R" }, { "ljspeech", "LJ Speech" }, { "vctk", "VCTK" }, { "jenny_dioco", "Jenny" } };

        // The languages offered beside English ("Additional languages"): European ones written left to
        // right with spaces between words, which the engine's handling of sentences, pauses and words fits.
        // Not offered: languages written right to left or without spaces (Arabic, Persian, Chinese), and
        // the others not looked at yet. (The installer itself installs a voice of any language it is given.)
        public static readonly string[] Offered = { "bg", "ca", "cs", "cy", "da", "de", "el", "es", "eu", "fi", "fr", "gl", "hu", "is", "it",
            "lb", "lv", "nl", "no", "pl", "pt", "ro", "ru", "sk", "sl", "sr", "sv", "tr", "uk" };

        public static string PrettyName(string name)
        {
            string pretty;
            if (PrettyNames.TryGetValue(name, out pretty)) { return pretty; }
            List<string> parts = new List<string>();
            foreach (string part in name.Split('_'))
            {
                if (part.Length > 0) { parts.Add(part.Substring(0, 1).ToUpper() + part.Substring(1)); }
            }
            return string.Join(" ", parts.ToArray());
        }

        // Downloads to path (through a .part file).
        public static void Download(string url, string path)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;      // TLS 1.2
            string part = path + ".part";
            using (QuickClient client = new QuickClient())
            {
                client.Headers.Add("User-Agent", "ModernVoicesForWindows/" + App.VersionText);
                client.DownloadFile(url, part);
            }
            if (File.Exists(path)) { File.Delete(path); }
            File.Move(part, path);
        }

        static object Value(object dictionary, string key)
        {
            Dictionary<string, object> d = dictionary as Dictionary<string, object>;
            object found;
            if (d != null && d.TryGetValue(key, out found)) { return found; }
            return null;
        }

        // The voices of medium or high quality, English and the languages offered: English first, then by
        // language, accent and name. The list is the installer's
        // (catalogue.json in the program's folder, downloaded when it installs or updates); without it,
        // downloaded now. 'problem' says what went wrong, when something did.
        public static List<Entry> Load(out string problem)
        {
            problem = null;
            List<string> places = new List<string>();
            places.Add(Path.Combine(App.Folder, "catalogue.json"));
            places.Add(Path.Combine(Path.GetTempPath(), "modernvoices_catalogue.json"));
            foreach (string place in places)
            {
                try
                {
                    if (File.Exists(place))
                    {
                        List<Entry> read = Parse(File.ReadAllText(place, new UTF8Encoding(false)));
                        if (read.Count > 0) { return read; }
                    }
                }
                catch (Exception) { }
            }
            places.Reverse();      // (the program's folder is the administrator's to write to: tried last)
            foreach (string place in places)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(place));
                    Download(App.BaseUrl + "/voices.json", place);
                    List<Entry> fetched = Parse(File.ReadAllText(place, new UTF8Encoding(false)));
                    problem = null;
                    return fetched;
                }
                catch (Exception e) { problem = "Could not download the voice list from Hugging Face: " + e.Message; }
            }
            return new List<Entry>();
        }

        public static List<Entry> Parse(string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 100;
            Dictionary<string, object> all = serializer.DeserializeObject(json) as Dictionary<string, object>;
            List<Entry> list = new List<Entry>();
            if (all == null) { return list; }
            // (A language the catalogue has from several countries: its voices say which, as the installer's do.)
            Dictionary<string, HashSet<string>> codesOf = new Dictionary<string, HashSet<string>>();
            foreach (KeyValuePair<string, object> pair in all)
            {
                object language = Value(pair.Value, "language");
                string itsFamily = Convert.ToString(Value(language, "family"), CultureInfo.InvariantCulture);
                if (!codesOf.ContainsKey(itsFamily)) { codesOf[itsFamily] = new HashSet<string>(); }
                codesOf[itsFamily].Add(Convert.ToString(Value(language, "code"), CultureInfo.InvariantCulture));
            }
            foreach (KeyValuePair<string, object> pair in all)
            {
                object language = Value(pair.Value, "language");
                string family = Convert.ToString(Value(language, "family"), CultureInfo.InvariantCulture);
                if (family != "en" && Array.IndexOf(Offered, family) < 0) { continue; }
                string quality = Value(pair.Value, "quality") as string;
                if (quality != "medium" && quality != "high") { continue; }
                Dictionary<string, object> files = Value(pair.Value, "files") as Dictionary<string, object>;
                if (files == null) { continue; }
                string onnx = null, config = null;
                foreach (string path in files.Keys)
                {
                    if (path.EndsWith(".onnx", StringComparison.Ordinal)) { onnx = path; }
                    else if (path.EndsWith(".onnx.json", StringComparison.Ordinal)) { config = path; }
                }
                if (onnx == null || config == null) { continue; }
                Entry entry = new Entry();
                entry.Key = pair.Key;
                entry.Name = Convert.ToString(Value(pair.Value, "name"), CultureInfo.InvariantCulture);
                entry.Code = Convert.ToString(Value(language, "code"), CultureInfo.InvariantCulture);
                entry.Quality = quality;
                entry.Onnx = onnx;
                entry.Display = PrettyName(entry.Name) + (quality == "high" ? " HQ" : "");
                entry.Family = family;
                entry.Language = Convert.ToString(Value(language, "name_english"), CultureInfo.InvariantCulture);
                if (entry.Language.Length == 0) { entry.Language = entry.Code; }
                string country = Convert.ToString(Value(language, "country_english"), CultureInfo.InvariantCulture);
                entry.Accent = entry.Code == "en_GB" ? "British" : entry.Code == "en_US" ? "American"
                    : codesOf[family].Count > 1 && country.Length > 0 ? entry.Language + ", " + country : entry.Language;
                entry.SizeMb = (int)Math.Round(Convert.ToDouble(Value(Value(files, onnx), "size_bytes"), CultureInfo.InvariantCulture) / 1048576.0);
                Dictionary<string, object> map = Value(pair.Value, "speaker_id_map") as Dictionary<string, object>;
                if (map != null && map.Count > 0)
                {
                    List<KeyValuePair<string, int>> speakers = new List<KeyValuePair<string, int>>();
                    foreach (KeyValuePair<string, object> speaker in map)
                    {
                        speakers.Add(new KeyValuePair<string, int>(speaker.Key, Convert.ToInt32(speaker.Value, CultureInfo.InvariantCulture)));
                    }
                    speakers.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return a.Value.CompareTo(b.Value); });
                    foreach (KeyValuePair<string, int> speaker in speakers)
                    {
                        if (entry.SpeakerIds.ContainsKey(speaker.Key)) { continue; }
                        entry.SpeakerNames.Add(speaker.Key);
                        entry.SpeakerIds[speaker.Key] = speaker.Value;
                    }
                }
                list.Add(entry);
            }
            list.Sort(delegate(Entry a, Entry b)
            {
                int order = (a.Family == "en" ? 0 : 1).CompareTo(b.Family == "en" ? 0 : 1);
                if (order == 0) { order = string.Compare(a.Language, b.Language, StringComparison.CurrentCultureIgnoreCase); }
                if (order == 0) { order = string.Compare(a.Accent, b.Accent, StringComparison.CurrentCultureIgnoreCase); }
                if (order == 0) { order = string.Compare(a.Display, b.Display, StringComparison.CurrentCultureIgnoreCase); }
                if (order == 0) { order = string.CompareOrdinal(a.Key, b.Key); }
                return order;
            });
            return list;
        }
    }

    // ---------------------------------------------------------------- the voices as Windows has them

    public static class Voices
    {
        const string Tokens64 = @"SOFTWARE\Microsoft\Speech\Voices\Tokens";
        const string Tokens32 = @"SOFTWARE\WOW6432Node\Microsoft\Speech\Voices\Tokens";
        public const string OurSettings = @"SOFTWARE\Modern Voices";
        const string UserSpeech = @"Software\Microsoft\Speech\Voices";

        // A voice id is a catalogue key, or key#speaker for one speaker of a multi-speaker voice.
        public static string KeyOf(string id)
        {
            int at = id.IndexOf('#');
            return at < 0 ? id : id.Substring(0, at);
        }
        public static string SpeakerOf(string id)
        {
            int at = id.IndexOf('#');
            return at < 0 ? null : id.Substring(at + 1);
        }
        public static string IdOf(string key, string speaker)
        {
            return string.IsNullOrEmpty(speaker) ? key : key + "#" + speaker;
        }

        public static string TokenName(string id)
        {
            return Regex.Replace("ModernVoices_" + id.Replace("#", "_s"), @"[^A-Za-z0-9_\-]", "_");
        }

        // The ids installed now (from the tokens for 64-bit programs).
        public static List<string> InstalledIds()
        {
            List<string> ids = new List<string>();
            try
            {
                using (RegistryKey tokens = Registry.LocalMachine.OpenSubKey(Tokens64))
                {
                    if (tokens == null) { return ids; }
                    foreach (string name in tokens.GetSubKeyNames())
                    {
                        using (RegistryKey token = tokens.OpenSubKey(name))
                        {
                            if (token == null) { continue; }
                            object ours = token.GetValue("ModernVoice");
                            string id = token.GetValue("VoiceId") as string;
                            if (ours is int && (int)ours == 1 && !string.IsNullOrEmpty(id)) { ids.Add(id); }
                        }
                    }
                }
            }
            catch (Exception) { }
            return ids;
        }

        // The names Windows has for this program's voices (what Preview asks for).
        public static List<string> OurNames()
        {
            List<string> names = new List<string>();
            try
            {
                using (RegistryKey tokens = Registry.LocalMachine.OpenSubKey(Tokens64))
                {
                    if (tokens == null) { return names; }
                    foreach (string name in tokens.GetSubKeyNames())
                    {
                        if (!name.StartsWith("ModernVoices_", StringComparison.OrdinalIgnoreCase)) { continue; }
                        using (RegistryKey token = tokens.OpenSubKey(name))
                        {
                            string shown = token == null ? null : token.GetValue("") as string;
                            if (shown != null) { names.Add(shown); }
                        }
                    }
                }
            }
            catch (Exception) { }
            return names;
        }

        public static bool UsEnglishTags
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(OurSettings))
                    {
                        object value = key == null ? null : key.GetValue("UsEnglishTags");
                        return value is int && (int)value == 1;
                    }
                }
                catch (Exception) { return false; }
            }
        }

        // A nickname of your own for a voice, shown in brackets in its name in place of its accent ("VCTK
        // p262 (Irish Female)"): kept by voice id under the program's settings key.
        public static string Nickname(string id)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(OurSettings + @"\Nicknames"))
                {
                    string value = key == null ? null : key.GetValue(id) as string;
                    return value ?? "";
                }
            }
            catch (Exception) { return ""; }
        }

        // The name a voice would have with a nickname (none: its accent).
        public static string FormatName(Entry entry, string speaker, string nick)
        {
            string what = string.IsNullOrEmpty(nick) ? entry.Accent : nick;
            if (!string.IsNullOrEmpty(speaker)) { return entry.Display + " " + speaker + " (" + what + ")"; }
            return entry.Display + " (" + what + ")";
        }

        // The name programs see for a voice.
        public static string DisplayName(Entry entry, string speaker)
        {
            return FormatName(entry, speaker, Nickname(IdOf(entry.Key, speaker)));
        }

        // Sets (or, empty, removes) a voice's nickname and renames it where Windows lists it, for 64- and
        // 32-bit programs, to the name given. The administrator's to do: the helper's part (see Helper).
        public static void SetNickname(string id, string nick, string display)
        {
            bool found = false;
            foreach (string root in new string[] { Tokens64, Tokens32 })
            {
                using (RegistryKey token = Registry.LocalMachine.OpenSubKey(root + "\\" + TokenName(id), true))
                {
                    if (token == null) { continue; }
                    found = true;
                    token.SetValue("", display);
                    using (RegistryKey attributes = token.CreateSubKey("Attributes")) { attributes.SetValue("Name", display); }
                }
            }
            if (!found) { throw new InvalidOperationException("That voice is not installed."); }
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(OurSettings + @"\Nicknames"))
            {
                if (!string.IsNullOrEmpty(nick)) { key.SetValue(id, nick); }
                else { key.DeleteValue(id, false); }
            }
        }

        // A voice's gender as Windows has it (SAPI's Gender attribute, which programs that pick a voice by
        // gender go by): "Female", "Male", or "" (none given).
        // The model's number of a voice's speaker, as Windows has it (the token's SpeakerId, what the engine
        // speaks with); -1 when nothing says.
        public static int SpeakerId(string id)
        {
            try
            {
                using (RegistryKey token = Registry.LocalMachine.OpenSubKey(Tokens64 + "\\" + TokenName(id)))
                {
                    object value = token == null ? null : token.GetValue("SpeakerId");
                    return value is int ? (int)value : -1;
                }
            }
            catch (Exception) { return -1; }
        }
        public static string Gender(string id)
        {
            try
            {
                using (RegistryKey attributes = Registry.LocalMachine.OpenSubKey(Tokens64 + "\\" + TokenName(id) + @"\Attributes"))
                {
                    string value = attributes == null ? null : attributes.GetValue("Gender") as string;
                    return NormalGender(value);
                }
            }
            catch (Exception) { return ""; }
        }
        public static string NormalGender(string value)
        {
            if (string.Equals(value, "Female", StringComparison.OrdinalIgnoreCase)) { return "Female"; }
            if (string.Equals(value, "Male", StringComparison.OrdinalIgnoreCase)) { return "Male"; }
            return "";
        }

        // Sets (or, empty, removes) a voice's gender where Windows lists it, for 64- and 32-bit programs, and
        // keeps the choice (an empty one too) under the program's settings key, so that Repair and updates
        // give the voice the same. The administrator's to do: the helper's part (see Helper).
        public static void SetGender(string id, string gender)
        {
            gender = NormalGender(gender);
            bool found = false;
            foreach (string root in new string[] { Tokens64, Tokens32 })
            {
                using (RegistryKey token = Registry.LocalMachine.OpenSubKey(root + "\\" + TokenName(id), true))
                {
                    if (token == null) { continue; }
                    found = true;
                    using (RegistryKey attributes = token.CreateSubKey("Attributes"))
                    {
                        if (gender.Length > 0) { attributes.SetValue("Gender", gender); } else { attributes.DeleteValue("Gender", false); }
                    }
                }
            }
            if (!found) { throw new InvalidOperationException("That voice is not installed."); }
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(OurSettings + @"\Genders")) { key.SetValue(id, gender); }
        }

        // SAPI's default voice (what sapi.cpl sets): a token's name, kept for the Windows user.
        public static string DefaultToken
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserSpeech))
                    {
                        string id = key == null ? null : key.GetValue("DefaultTokenId") as string;
                        if (string.IsNullOrEmpty(id)) { return ""; }
                        return id.Substring(id.LastIndexOf('\\') + 1);
                    }
                }
                catch (Exception) { return ""; }
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserSpeech))
                {
                    key.SetValue("DefaultTokenId", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\" + value);
                }
            }
        }
        public static string DefaultTokenId
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserSpeech)) { return key == null ? null : key.GetValue("DefaultTokenId") as string; }
                }
                catch (Exception) { return null; }
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserSpeech))
                {
                    if (value == null) { key.DeleteValue("DefaultTokenId", false); } else { key.SetValue("DefaultTokenId", value); }
                }
            }
        }

        // Windows' own default speech speed (its Speech settings, sapi.cpl: -10 to 10, per user): null when
        // it has never been set. Programs that leave the speed to Windows add it on top of the speed set here.
        public static int? WindowsRateStored
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserSpeech))
                    {
                        object value = key == null ? null : key.GetValue("DefaultTTSRate");
                        if (value is int) { return (int)value; }
                    }
                }
                catch (Exception) { }
                return null;
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserSpeech))
                {
                    if (value == null) { key.DeleteValue("DefaultTTSRate", false); }
                    else { key.SetValue("DefaultTTSRate", value.Value, RegistryValueKind.DWord); }
                }
            }
        }
        public static int WindowsRate { get { return WindowsRateStored ?? 0; } }
    }

    // ---------------------------------------------------------------- the settings files

    public class VoiceSettings { public double? Peak, Boost, LengthScale, Pitch; }
    public class Pauses { public bool Own, Stored; public double Sentence, Comma, Paragraph; }
    // What a speaker's own block sets (null where it says nothing: as the voice has it); Stored: it has one.
    public class SpeakerSettings { public bool Stored; public bool? Own; public double? Peak, Boost, LengthScale, Pitch, Sentence, Comma, Paragraph, Expression, Rhythm; }
    // (0.24.8) Voices: the ids of the voices a rule is for, with commas between ("" or null: every voice).
    public class Rule { public bool On, Whole, Case; public string From, To, Voices; }

    // The files the engine reads while speaking (a change takes effect from the next thing said), all in
    // the settings folder: settings.json (speed, pauses and output volume for every voice), dictionary.txt
    // (pronunciation) and voices\<voice folder's name>.json, a voice's own settings (loudness, speed, its
    // own pauses). A voice's voice.json, in its folder (the installer's), has them as the voice was
    // installed: what its own file sets comes first. Each
    // file is written to a new one that then replaces the old, so the engine never reads half a file. The
    // installer's VoiceConvert.ps1 and the engine read them the same way: keep the three in step.
    public static class Store
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        const string Number = @"(-?\d+(?:\.\d+)?)";
        public const int SentenceLimit = 2000, CommaLimit = 1000, ParagraphLimit = 3000;
        public const int SentenceDefault = 600, CommaDefault = 200, ParagraphDefault = 1200;      // (0.24.0, his ask: were 500 and 100)
        public const int SpeedDefault = 100;
        // (0.19.13) A voice's or speaker's own pauses are offsets, + or - ms on the pauses for every voice,
        // each from -limit to +limit (the total is never below 0: the engine's text::Pauses::plus).
        public const int SentenceOffsetLimit = 1000, CommaOffsetLimit = 500, ParagraphOffsetLimit = 1500;
        public const double MaxPeak = 1;

        static string Format(double number) { return number.ToString("0.###", CultureInfo.InvariantCulture); }

        static void Replace(string path, string text)
        {
            string temp = path + ".writing";
            File.WriteAllText(temp, text, Utf8);
            Swap(temp, path);
        }
        static void Swap(string temp, string path)
        {
            if (!Native.MoveFileEx(temp, path, 1 | 8))      // replace the existing file, written through
            {
                int error = Marshal.GetLastWin32Error();
                try { File.Delete(temp); } catch (Exception) { }
                throw new IOException("Windows would not write " + path + " (error " + error + ").");
            }
        }

        static string ReadAll(string path) { return File.Exists(path) ? File.ReadAllText(path, Utf8) : ""; }
        // A settings file's text, to change (an empty one when there is none yet, its folder made).
        static string ToChange(string path)
        {
            if (File.Exists(path)) { return File.ReadAllText(path, Utf8).Replace("\r\n", "\n"); }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return "{\n}\n";
        }
        // Text with a block added before its last brace.
        static string WithBlock(string text, string block)
        {
            string body = text.Substring(0, text.LastIndexOf('}')).TrimEnd();
            return body + (body.EndsWith("{", StringComparison.Ordinal) ? "\n  " : ",\n  ") + block + "\n}\n";
        }

        static double? Read(string text, string key)
        {
            Match m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*" + Number);
            if (!m.Success) { return null; }
            return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // A voice's settings as text: its own file's, then its voice.json's (a search finds the first).
        static string VoiceText(string dir)
        {
            return ReadAll(App.VoiceFile(dir)) + "\n" + ReadAll(Path.Combine(dir, "voice.json"));
        }

        // What is set for a voice, by its folder (null where nothing says); null when it has no voice.json.
        public static VoiceSettings GetVoice(string dir)
        {
            if (!File.Exists(Path.Combine(dir, "voice.json"))) { return null; }
            string text = VoiceText(dir);
            VoiceSettings s = new VoiceSettings();
            s.Peak = Read(text, "peak"); s.Boost = Read(text, "boost"); s.LengthScale = Read(text, "length_scale");
            s.Pitch = Read(text, "pitch_semitones");
            return s;
        }

        // (0.19.10) The speed a voice's maker set (its voice.json's length_scale, 1 when it says none): what
        // Reset puts its Dictation speed back to. VCTK's is 1.4 (71%), HFC Male's 0.8 (125%), most 1 (100%).
        public static double MakerLengthScale(string dir)
        {
            double? scale = Read(ReadAll(Path.Combine(dir, "voice.json")), "length_scale");
            return scale.HasValue && scale.Value >= 0.3 && scale.Value <= 4 ? scale.Value : 1.0;
        }

        static void CheckVoice(double peak, double boost, double lengthScale)
        {
            if (peak < 0 || peak > MaxPeak) { throw new ArgumentException("peak must be from 0 to " + Format(MaxPeak) + " (it is " + Format(peak) + ")."); }
            if (boost < 1 || boost > 5) { throw new ArgumentException("boost must be from 1 to 5 (it is " + Format(boost) + ")."); }
            if (lengthScale < 0.3 || lengthScale > 4) { throw new ArgumentException("length_scale must be from 0.3 to 4 (it is " + Format(lengthScale) + ")."); }
        }
        // (0.25.0, his ask) A voice's own pitch: semitones up (or, below 0, down) on what a program asks for, its speed kept.
        public const double PitchLimit = 6;
        static void CheckPitch(double pitch)
        {
            if (Math.Abs(pitch) > PitchLimit) { throw new ArgumentException("pitch must be from -" + Format(PitchLimit) + " to +" + Format(PitchLimit) + " semitones (it is " + Format(pitch) + ")."); }
        }

        // Records a voice's loudness, speed and (0.25.0) pitch in its own settings file.
        public static void SetVoice(string dir, double peak, double boost, double lengthScale, double pitch = 0)
        {
            CheckVoice(peak, boost, lengthScale);
            CheckPitch(pitch);
            string path = App.VoiceFile(dir);
            string text = ToChange(path);
            string block = "\"loudness\": {\n    \"peak\": " + Format(peak) + ",\n    \"boost\": " + Format(boost) + "\n  }";
            Match existing = Regex.Match(text, "\"loudness\"\\s*:\\s*\\{[^}]*\\}");
            text = existing.Success ? text.Substring(0, existing.Index) + block + text.Substring(existing.Index + existing.Length) : WithBlock(text, block);
            Match speed = Regex.Match(text, "\"length_scale\"\\s*:\\s*" + Number);
            if (speed.Success)
            {
                Group g = speed.Groups[1];
                text = text.Substring(0, g.Index) + Format(lengthScale) + text.Substring(g.Index + g.Length);
            }
            else { text = WithBlock(text, "\"inference\": {\n    \"length_scale\": " + Format(lengthScale) + "\n  }"); }
            Match tone = Regex.Match(text, "\"pitch_semitones\"\\s*:\\s*" + Number);
            if (tone.Success)
            {
                Group g = tone.Groups[1];
                text = text.Substring(0, g.Index) + Format(pitch) + text.Substring(g.Index + g.Length);
            }
            else { text = WithBlock(text, "\"pitch\": {\n    \"pitch_semitones\": " + Format(pitch) + "\n  }"); }
            Replace(path, text);
        }

        // The pauses a settings text sets: Own (its own_pauses), Stored (it has any), and the three in
        // milliseconds (the defaults where it says nothing).
        static Pauses PausesOf(string text)
        {
            Pauses p = new Pauses();
            p.Own = (Read(text, "own_pauses") ?? 0) >= 1;
            p.Stored = Regex.IsMatch(text, "\"pauses\"\\s*:");
            p.Sentence = Read(text, "sentence_ms") ?? SentenceDefault;
            p.Comma = Read(text, "comma_ms") ?? CommaDefault;
            p.Paragraph = Read(text, "paragraph_ms") ?? ParagraphDefault;
            return p;
        }
        public static Pauses GetPauses(string path) { return PausesOf(ReadAll(path)); }
        // (0.19.13) A voice's own pause offsets: Own (own_pauses), Stored (it has a pauses block), and the
        // three offsets (sentence_add_ms, comma_add_ms, paragraph_add_ms; 0 where it says nothing).
        public static Pauses GetVoicePauses(string dir)
        {
            string text = VoiceText(dir);
            Pauses p = new Pauses();
            p.Own = (Read(text, "own_pauses") ?? 0) >= 1;
            p.Stored = Regex.IsMatch(text, "\"pauses\"\\s*:");
            p.Sentence = Read(text, "sentence_add_ms") ?? 0;
            p.Comma = Read(text, "comma_add_ms") ?? 0;
            p.Paragraph = Read(text, "paragraph_add_ms") ?? 0;
            return p;
        }

        static void CheckPauses(double sentence, double comma, double paragraph)
        {
            if (sentence < 0 || sentence > SentenceLimit) { throw new ArgumentException("The sentence gap must be from 0 to " + SentenceLimit + " ms (it is " + Format(sentence) + ")."); }
            if (comma < 0 || comma > CommaLimit) { throw new ArgumentException("The comma gap must be from 0 to " + CommaLimit + " ms (it is " + Format(comma) + ")."); }
            if (paragraph < 0 || paragraph > ParagraphLimit) { throw new ArgumentException("The paragraph gap must be from 0 to " + ParagraphLimit + " ms (it is " + Format(paragraph) + ")."); }
        }

        static void CheckOffsets(double sentence, double comma, double paragraph)
        {
            if (Math.Abs(sentence) > SentenceOffsetLimit) { throw new ArgumentException("The sentence offset must be from -" + SentenceOffsetLimit + " to +" + SentenceOffsetLimit + " ms (it is " + Format(sentence) + ")."); }
            if (Math.Abs(comma) > CommaOffsetLimit) { throw new ArgumentException("The comma offset must be from -" + CommaOffsetLimit + " to +" + CommaOffsetLimit + " ms (it is " + Format(comma) + ")."); }
            if (Math.Abs(paragraph) > ParagraphOffsetLimit) { throw new ArgumentException("The paragraph offset must be from -" + ParagraphOffsetLimit + " to +" + ParagraphOffsetLimit + " ms (it is " + Format(paragraph) + ")."); }
        }

        // Puts a "pauses" block in a settings file (made if missing), in place of the one there.
        static void SetPausesBlock(string path, string block)
        {
            string text = ToChange(path);
            Match existing = Regex.Match(text, "\"pauses\"\\s*:\\s*\\{[^}]*\\}");
            text = existing.Success ? text.Substring(0, existing.Index) + block + text.Substring(existing.Index + existing.Length) : WithBlock(text, block);
            Replace(path, text);
        }

        static string PausesBlock(double sentence, double comma, double paragraph, bool? own)
        {
            string ownLine = own.HasValue ? "\n    \"own_pauses\": " + (own.Value ? "1" : "0") + "," : "";
            return "\"pauses\": {" + ownLine + "\n    \"sentence_ms\": " + Format(sentence) + ",\n    \"comma_ms\": " + Format(comma) +
                ",\n    \"paragraph_ms\": " + Format(paragraph) + "\n  }";
        }

        // The pauses for every voice without its own: settings.json.
        public static void SetGlobalPauses(string path, double sentence, double comma, double paragraph)
        {
            CheckPauses(sentence, comma, paragraph);
            SetPausesBlock(path, PausesBlock(sentence, comma, paragraph, null));
        }

        // A voice's own pause offsets, + or - ms on the pauses for every voice (own true) or not (the pauses
        // for every voice as they are; its offsets are kept for next time).
        public static void SetVoicePauses(string dir, bool own, double sentence, double comma, double paragraph)
        {
            CheckOffsets(sentence, comma, paragraph);
            SetPausesBlock(App.VoiceFile(dir), "\"pauses\": {\n    \"own_pauses\": " + (own ? "1" : "0") + ",\n    \"sentence_add_ms\": " + Format(sentence) +
                ",\n    \"comma_add_ms\": " + Format(comma) + ",\n    \"paragraph_add_ms\": " + Format(paragraph) + "\n  }");
        }

        // ---- A speaker's own settings (a voice of several speakers; since 0.18.13): a block
        // "speaker_<number>": { ... } in the voice's own settings file. The number is the model's (the
        // token's SpeakerId). Its keys are the voice's own with s_ in front (s_peak, s_boost,
        // s_length_scale, s_own_pauses, s_sentence_add_ms, s_comma_add_ms, s_paragraph_add_ms: offsets
        // since 0.19.13), so that a search for a
        // voice's key never finds a speaker's. A speaker without a block, or whatever a block leaves out,
        // is as the voice has it (so settings from before 0.18.13 still hold for every speaker until one
        // is changed). The engine (text::speaker_block) and VoiceConvert.ps1 read it the same way.
        static string SpeakerPattern(int number) { return "\"speaker_" + number + "\"\\s*:\\s*\\{([^}]*)\\}"; }

        public static SpeakerSettings GetSpeaker(string dir, int number)
        {
            SpeakerSettings s = new SpeakerSettings();
            Match block = Regex.Match(VoiceText(dir), SpeakerPattern(number));
            if (!block.Success) { return s; }
            string text = block.Groups[1].Value;
            s.Stored = true;
            s.Peak = Read(text, "s_peak"); s.Boost = Read(text, "s_boost"); s.LengthScale = Read(text, "s_length_scale");
            s.Pitch = Read(text, "s_pitch_semitones");
            double? own = Read(text, "s_own_pauses");
            if (own.HasValue) { s.Own = own.Value >= 1; }
            s.Sentence = Read(text, "s_sentence_add_ms"); s.Comma = Read(text, "s_comma_add_ms"); s.Paragraph = Read(text, "s_paragraph_add_ms");
            s.Expression = ReadPart(text, "s_own_", "expression");      // (0.19.15; two since 0.22.0)
            s.Rhythm = ReadPart(text, "s_own_", "rhythm");
            return s;
        }

        // Records everything a speaker has of its own: loudness, speed, and its pauses (own true: its own;
        // false: those for every voice apply, its values kept for next time).
        public static void SetSpeaker(string dir, int number, double peak, double boost, double lengthScale, bool own, double sentence, double comma, double paragraph,
            double? expression = null, double? rhythm = null, double pitch = 0)
        {
            CheckPitch(pitch);
            foreach (double? amount in new double?[] { expression, rhythm })
            {
                if (amount.HasValue && (amount.Value < 0 || amount.Value > VariationLimit)) { throw new ArgumentException("expression and rhythm must be 0 to " + VariationLimit + "% (got " + Format(amount.Value) + ")"); }
            }
            if (number < 0) { throw new ArgumentException("no speaker number"); }
            CheckVoice(peak, boost, lengthScale);
            CheckOffsets(sentence, comma, paragraph);
            string path = App.VoiceFile(dir);
            string text = ToChange(path);
            string block = "\"speaker_" + number + "\": { \"s_peak\": " + Format(peak) + ", \"s_boost\": " + Format(boost) + ", \"s_length_scale\": " + Format(lengthScale) +
                ", \"s_pitch_semitones\": " + Format(pitch) + ", \"s_own_pauses\": " + (own ? "1" : "0") + ", \"s_sentence_add_ms\": " + Format(sentence) + ", \"s_comma_add_ms\": " + Format(comma) +
                ", \"s_paragraph_add_ms\": " + Format(paragraph) +
                (expression.HasValue ? ", \"s_own_expression_percent\": " + Format(expression.Value) : "") +
                (rhythm.HasValue ? ", \"s_own_rhythm_percent\": " + Format(rhythm.Value) : "") + " }";
            Match existing = Regex.Match(text, SpeakerPattern(number));
            text = existing.Success ? text.Substring(0, existing.Index) + block + text.Substring(existing.Index + existing.Length) : WithBlock(text, block);
            Replace(path, text);
        }

        // Takes a speaker's block out: it is as the voice has it again.
        public static void ClearSpeaker(string dir, int number)
        {
            string path = App.VoiceFile(dir);
            if (!File.Exists(path)) { return; }
            string text = ToChange(path);
            Match existing = Regex.Match(text, ",\\s*" + SpeakerPattern(number));
            if (!existing.Success) { existing = Regex.Match(text, SpeakerPattern(number) + "\\s*,?"); }
            if (!existing.Success) { return; }
            Replace(path, text.Substring(0, existing.Index) + text.Substring(existing.Index + existing.Length));
        }

        // A number of settings.json's own, by its key: set, or added first.
        static void SetGlobalNumber(string path, string key, double number)
        {
            string text = ToChange(path);
            string line = "\"" + key + "\": " + Format(number);
            Match existing = Regex.Match(text, "\"" + key + "\"\\s*:\\s*" + Number);
            if (existing.Success)
            {
                text = text.Substring(0, existing.Index) + line + text.Substring(existing.Index + existing.Length);
            }
            else
            {
                int start = text.IndexOf('{') + 1;
                string rest = text.Substring(start).TrimStart();
                text = text.Substring(0, start) + "\n  " + line + (rest.StartsWith("}", StringComparison.Ordinal) ? "\n" : ",\n  ") + rest;
            }
            Replace(path, text);
        }

        // The speed every voice speaks at before a program's rate, in % (settings.json's speed_percent).
        public static double GetGlobalSpeed(string path)
        {
            double? found = Read(ReadAll(path), "speed_percent");
            if (!found.HasValue) { return SpeedDefault; }
            return Math.Max(25, Math.Min(200, found.Value));
        }
        public static void SetGlobalSpeed(string path, double percent)
        {
            if (percent < 25 || percent > 200) { throw new ArgumentException("speed must be 25 to 200% (got " + Format(percent) + ")"); }
            SetGlobalNumber(path, "speed_percent", percent);
        }

        // How much of Piper's own variation the voices use, in % (100 is Piper's own; 60 unless set). The
        // engine loads a voice with it. (0.22.0, his ask) In two parts: "expression" (Piper's noise_scale: the
        // sound, its intonation) and "rhythm" (noise_w: how long each sound lasts), keys expression_percent and
        // rhythm_percent (a voice's own_..., a speaker's s_own_...), as the engine reads them (text::variation).
        // (0.22.1, his ask) Rhythm listed first (it is timing, beside the pauses), its default 100% (as made);
        // Expression's 60%.
        public static readonly string[] Parts = { "rhythm", "expression" };
        public const int ExpressionDefault = 60, RhythmDefault = 65, VariationLimit = 150;      // (0.24.0, his ask: Rhythm was 100)
        public static int VariationDefault(string part) { return part == "rhythm" ? RhythmDefault : ExpressionDefault; }
        static double? ReadPart(string text, string prefix, string part)
        {
            return Read(text, prefix + part + "_percent");
        }
        static void CheckAmount(double percent)
        {
            if (percent < 0 || percent > VariationLimit) { throw new ArgumentException("expression and rhythm must be 0 to " + VariationLimit + "% (got " + Format(percent) + ")"); }
        }
        public static double GetVariation(string path, string part)
        {
            double? found = ReadPart(ReadAll(path), "", part);
            if (!found.HasValue) { return VariationDefault(part); }
            return Math.Max(0, Math.Min(VariationLimit, found.Value));
        }
        public static void SetVariation(string path, string part, double percent)
        {
            CheckAmount(percent);
            SetGlobalNumber(path, part + "_percent", percent);
        }

        // A voice's own (its own settings file's own_expression_percent / own_rhythm_percent; null: none set),
        // used by the engine while the voice overrides the settings for every voice (its own pauses' tick).
        public static double? GetVoiceVariation(string dir, string part)
        {
            double? found = ReadPart(ReadAll(App.VoiceFile(dir)), "own_", part);
            if (!found.HasValue) { return null; }
            return Math.Max(0, Math.Min(VariationLimit, found.Value));
        }
        public static void SetVoiceVariation(string dir, string part, double percent)
        {
            CheckAmount(percent);
            SetGlobalNumber(App.VoiceFile(dir), "own_" + part + "_percent", percent);
        }
        // (0.19.15) Takes a voice's own out: it follows the one for all voices again.
        public static void ClearVoiceVariation(string dir, string part)
        {
            string path = App.VoiceFile(dir);
            if (!File.Exists(path)) { return; }
            RemoveKey(path, "own_" + part + "_percent");
        }
        static void RemoveKey(string path, string key)
        {
            string text = ToChange(path);
            string cleared = Regex.Replace(text, "\"" + key + "\"\\s*:\\s*" + Number + "\\s*,?\\s*", "");
            if (cleared != text) { Replace(path, cleared); }
        }

        // The output volume: how loud every voice comes out, of what its own settings make, in %
        // (settings.json's output_percent: 100 unless turned down, 0 for silence). The engine looks at it
        // as speech goes out, so it is heard while a voice is speaking.
        public static double GetOutput(string path)
        {
            double? found = Read(ReadAll(path), "output_percent");
            if (!found.HasValue) { return 100; }
            return Math.Max(0, Math.Min(100, found.Value));
        }
        public static void SetOutput(string path, double percent)
        {
            if (percent < 0 || percent > 100) { throw new ArgumentException("the output volume must be 0 to 100% (got " + Format(percent) + ")"); }
            SetGlobalNumber(path, "output_percent", percent);
        }

        // The pronunciation dictionary for every voice: a rule a line, tab-separated: on (1 or 0), whole
        // words only (w) or parts of words too (p), capitals matched (c) or not (i), the word or phrase,
        // what it is said as, and (0.24.8) the voices it is for (ids with commas; none: every voice).
        public static List<Rule> GetDictionary(string path)
        {
            List<Rule> rules = new List<Rule>();
            if (!File.Exists(path)) { return rules; }
            foreach (string line in File.ReadAllLines(path, Utf8))
            {
                string[] parts = line.Split('\t');
                if (parts.Length < 5 || (parts[0] != "0" && parts[0] != "1")) { continue; }
                Rule rule = new Rule();
                rule.On = parts[0] == "1"; rule.Whole = parts[1] != "p"; rule.Case = parts[2] == "c"; rule.From = parts[3]; rule.To = parts[4];
                rule.Voices = parts.Length > 5 ? parts[5].Trim() : "";
                rules.Add(rule);
            }
            return rules;
        }
        // Whether a list of rules is switched off as a whole (a line "#off": its rules are kept, none is used).
        public static bool DictionaryOff(string path)
        {
            if (!File.Exists(path)) { return false; }
            foreach (string line in File.ReadAllLines(path, Utf8)) { if (line.Trim() == "#off") { return true; } }
            return false;
        }
        public static void SetDictionary(string path, IEnumerable<Rule> rules, bool off = false)
        {
            List<string> lines = new List<string>();
            lines.Add("# Modern Voices - pronunciation dictionary: on, whole words (w) or parts too (p), capitals matched (c) or not (i), said, as");
            if (off) { lines.Add("#off"); }
            foreach (Rule rule in rules)
            {
                string from = Regex.Replace(rule.From ?? "", @"[\t\r\n]+", " ").Trim();
                string to = Regex.Replace(rule.To ?? "", @"[\t\r\n]+", " ").Trim();
                if (from.Length == 0) { continue; }
                string voices = Regex.Replace(rule.Voices ?? "", @"[\t\r\n]+", "").Trim();
                lines.Add((rule.On ? "1" : "0") + "\t" + (rule.Whole ? "w" : "p") + "\t" + (rule.Case ? "c" : "i") + "\t" + from + "\t" + to +
                    (voices.Length > 0 ? "\t" + voices : ""));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".writing";
            File.WriteAllLines(temp, lines.ToArray(), Utf8);
            Swap(temp, path);
        }
    }

    // ---------------------------------------------------------------- colours (light and dark)

    public class Palette
    {
        public bool Dark;
        public Color Back, Raised, Input, Text, Muted, Warn, Border, Tab, Selected;
        // The tabs' buttons: one not selected (its fill is Tab) has TabEdge around it and TabText on it;
        // the selected one (filled as the lists are) has TabOn around it. Line: under the header.
        public Color TabEdge, TabText, TabOn;
    }

    // Light or dark: as last chosen with the moon (kept for the Windows user and shared with the Reader);
    // dark until light is chosen.
    // The additional languages chosen (their voices are listed on Add or remove voices): the person's
    // own choice, kept as the theme is.
    // The text the preview speaks before any is typed: the same words in each language offered (commas, full
    // stops and lines where they are, so the pauses can be heard), in the voice's own language. The
    // translations are Claude's, not checked by a speaker of each; 'Paragraph gap' is left in English, as
    // the window names it so.
    public static class PreviewTexts
    {
        public static readonly Dictionary<string, string> ByLanguage = new Dictionary<string, string>
        {
            { "en", "Speaking a preview of the selected voice, to hear how natural it sounds.\r\n" +
                "You can change the volume, dictation speed, and 'pause' values, to modify each voice to your liking.\r\n\r\n" +      // (0.25.3, his wording: was "each voice sound")
                "Change the 'Paragraph gap', to adjust the wait time before reading the next line." },
            { "bg", "Това е преглед на избрания глас, за да чуете колко естествено звучи.\r\n" +
                "Можете да промените силата на звука, скоростта на диктовка, и стойностите за 'пауза', за да настроите звученето на всеки глас по ваш вкус.\r\n\r\n" +
                "Променете 'Paragraph gap', за да настроите времето за изчакване преди началото на нов абзац." },
            { "ca", "Aquesta és una previsualització de la veu seleccionada, per escoltar com de natural sona.\r\n" +
                "Podeu canviar el volum, la velocitat de dictat, i els valors de 'pausa', per ajustar el so de cada veu al vostre gust.\r\n\r\n" +
                "Canvieu el 'Paragraph gap', per ajustar el temps d'espera abans que comenci un paràgraf nou." },
            { "cs", "Toto je ukázka vybraného hlasu, abyste slyšeli, jak přirozeně zní.\r\n" +
                "Můžete změnit hlasitost, rychlost diktování, a hodnoty 'pauzy', abyste zvuk každého hlasu upravili podle svých představ.\r\n\r\n" +
                "Změňte 'Paragraph gap', abyste upravili čekací dobu před začátkem nového odstavce." },
            { "cy", "Dyma ragolwg o'r llais a ddewiswyd, i glywed pa mor naturiol mae'n swnio.\r\n" +
                "Gallwch newid lefel y sain, cyflymder arddweud, a gwerthoedd 'saib', i addasu sain pob llais at eich dant.\r\n\r\n" +
                "Newidiwch y 'Paragraph gap', i addasu'r amser aros cyn i baragraff newydd ddechrau." },
            { "da", "Dette er en forhåndsvisning af den valgte stemme, så du kan høre, hvor naturlig den lyder.\r\n" +
                "Du kan ændre lydstyrken, dikteringshastigheden, og 'pause'-værdierne, for at tilpasse hver stemmes lyd efter din smag.\r\n\r\n" +
                "Skift 'Paragraph gap', for at justere ventetiden, før et nyt afsnit begynder." },
            { "de", "Hier hören Sie eine Vorschau der ausgewählten Stimme, damit Sie hören, wie natürlich sie klingt.\r\n" +
                "Sie können die Lautstärke, die Diktiergeschwindigkeit, und die 'Pausen'-Werte ändern, um den Klang jeder Stimme nach Ihren Wünschen anzupassen.\r\n\r\n" +
                "Ändern Sie den 'Paragraph gap', um die Wartezeit vor einem neuen Absatz einzustellen." },
            { "el", "Αυτή είναι μια προεπισκόπηση της επιλεγμένης φωνής, για να ακούσετε πόσο φυσικά ακούγεται.\r\n" +
                "Μπορείτε να αλλάξετε την ένταση, την ταχύτητα υπαγόρευσης, και τις τιμές 'παύσης', για να προσαρμόσετε τον ήχο κάθε φωνής όπως σας αρέσει.\r\n\r\n" +
                "Αλλάξτε το 'Paragraph gap', για να ρυθμίσετε τον χρόνο αναμονής πριν ξεκινήσει μια νέα παράγραφος." },
            { "es", "Esta es una vista previa de la voz seleccionada, para escuchar lo natural que suena.\r\n" +
                "Puede cambiar el volumen, la velocidad de dictado, y los valores de 'pausa', para ajustar el sonido de cada voz a su gusto.\r\n\r\n" +
                "Cambie el 'Paragraph gap', para ajustar el tiempo de espera antes de que empiece un nuevo párrafo." },
            { "eu", "Hau hautatutako ahotsaren aurrebista bat da, zein natural entzuten den entzuteko.\r\n" +
                "Bolumena, diktaketa-abiadura, eta 'eten' balioak alda ditzakezu, ahots bakoitzaren soinua zure gustura egokitzeko.\r\n\r\n" +
                "Aldatu 'Paragraph gap', paragrafo berri bat hasi aurreko itxaronaldia doitzeko." },
            { "fi", "Tämä on valitun äänen esikatselu, jotta kuulet, kuinka luonnolliselta se kuulostaa.\r\n" +
                "Voit muuttaa äänenvoimakkuutta, sanelunopeutta, ja 'tauko'-arvoja, säätääksesi jokaisen äänen mieleiseksesi.\r\n\r\n" +
                "Muuta 'Paragraph gap' -arvoa, säätääksesi odotusaikaa ennen uuden kappaleen alkua." },
            { "fr", "Voici un aperçu de la voix sélectionnée, pour entendre à quel point elle semble naturelle.\r\n" +
                "Vous pouvez modifier le volume, la vitesse de dictée, et les valeurs de 'pause', pour adapter le son de chaque voix à votre goût.\r\n\r\n" +
                "Modifiez le 'Paragraph gap', pour régler le temps d'attente avant le début d'un nouveau paragraphe." },
            { "gl", "Esta é unha vista previa da voz seleccionada, para escoitar o natural que soa.\r\n" +
                "Pode cambiar o volume, a velocidade de ditado, e os valores de 'pausa', para axustar o son de cada voz ao seu gusto.\r\n\r\n" +
                "Cambie o 'Paragraph gap', para axustar o tempo de espera antes de que comece un novo parágrafo." },
            { "hu", "Ez a kiválasztott hang előnézete, hogy meghallja, milyen természetesen szól.\r\n" +
                "Módosíthatja a hangerőt, a diktálási sebességet, és a 'szünet' értékeit, hogy minden hang hangzását ízlése szerint alakítsa.\r\n\r\n" +
                "Módosítsa a 'Paragraph gap' értékét, hogy beállítsa a várakozási időt egy új bekezdés kezdete előtt." },
            { "is", "Þetta er sýnishorn af valinni rödd, svo þú heyrir hversu eðlileg hún hljómar.\r\n" +
                "Þú getur breytt hljóðstyrk, upplestrarhraða, og 'hlé'-gildum, til að laga hljóm hverrar raddar að þínum smekk.\r\n\r\n" +
                "Breyttu 'Paragraph gap', til að stilla biðtímann áður en ný málsgrein hefst." },
            { "it", "Questa è un'anteprima della voce selezionata, per sentire quanto suona naturale.\r\n" +
                "Puoi modificare il volume, la velocità di dettatura, e i valori di 'pausa', per regolare il suono di ogni voce come preferisci.\r\n\r\n" +
                "Cambia il 'Paragraph gap', per regolare l'attesa prima che inizi un nuovo paragrafo." },
            { "lb", "Dëst ass eng Virschau vun der gewielter Stëmm, fir ze héieren, wéi natierlech se klénkt.\r\n" +
                "Dir kënnt de Volume, d'Diktéiergeschwindegkeet, an d'Wäerter vun der 'Paus' änneren, fir de Klang vun all Stëmm no Ärem Goût unzepassen.\r\n\r\n" +
                "Ännert de 'Paragraph gap', fir d'Waardezäit virun engem neien Abschnitt unzepassen." },
            { "lv", "Šis ir izvēlētās balss priekšskatījums, lai dzirdētu, cik dabiski tā skan.\r\n" +
                "Varat mainīt skaļumu, diktēšanas ātrumu, un 'pauzes' vērtības, lai pielāgotu katras balss skanējumu pēc savas gaumes.\r\n\r\n" +
                "Mainiet 'Paragraph gap', lai pielāgotu gaidīšanas laiku pirms jaunas rindkopas sākuma." },
            { "nl", "Dit is een voorbeeld van de geselecteerde stem, om te horen hoe natuurlijk die klinkt.\r\n" +
                "Je kunt het volume, de dicteersnelheid, en de 'pauze'-waarden wijzigen, om het geluid van elke stem naar wens aan te passen.\r\n\r\n" +
                "Wijzig de 'Paragraph gap', om de wachttijd voor een nieuwe alinea in te stellen." },
            { "no", "Dette er en forhåndsvisning av den valgte stemmen, så du kan høre hvor naturlig den høres ut.\r\n" +
                "Du kan endre volumet, dikteringshastigheten, og 'pause'-verdiene, for å tilpasse lyden til hver stemme etter ønske.\r\n\r\n" +
                "Endre 'Paragraph gap', for å justere ventetiden før et nytt avsnitt begynner." },
            { "pl", "To jest podgląd wybranego głosu, aby usłyszeć, jak naturalnie brzmi.\r\n" +
                "Możesz zmienić głośność, szybkość dyktowania, oraz wartości 'pauzy', aby dostosować brzmienie każdego głosu do swoich upodobań.\r\n\r\n" +
                "Zmień 'Paragraph gap', aby dostosować czas oczekiwania przed rozpoczęciem nowego akapitu." },
            { "pt", "Esta é uma amostra da voz selecionada, para ouvir quão natural ela soa.\r\n" +
                "Pode alterar o volume, a velocidade de ditado, e os valores de 'pausa', para ajustar o som de cada voz ao seu gosto.\r\n\r\n" +
                "Altere o 'Paragraph gap', para ajustar o tempo de espera antes do início de um novo parágrafo." },
            { "ro", "Aceasta este o previzualizare a vocii selectate, pentru a auzi cât de natural sună.\r\n" +
                "Puteți modifica volumul, viteza de dictare, și valorile de 'pauză', pentru a ajusta sunetul fiecărei voci după preferințe.\r\n\r\n" +
                "Modificați 'Paragraph gap', pentru a ajusta timpul de așteptare înainte de începerea unui paragraf nou." },
            { "ru", "Это предварительное прослушивание выбранного голоса, чтобы услышать, насколько естественно он звучит.\r\n" +
                "Вы можете изменить громкость, скорость диктовки, и значения 'пауз', чтобы настроить звучание каждого голоса по своему вкусу.\r\n\r\n" +
                "Измените 'Paragraph gap', чтобы настроить время ожидания перед началом нового абзаца." },
            { "sk", "Toto je ukážka vybraného hlasu, aby ste počuli, ako prirodzene znie.\r\n" +
                "Môžete zmeniť hlasitosť, rýchlosť diktovania, a hodnoty 'pauzy', aby ste zvuk každého hlasu upravili podľa svojich predstáv.\r\n\r\n" +
                "Zmeňte 'Paragraph gap', aby ste upravili čas čakania pred začiatkom nového odseku." },
            { "sl", "To je predogled izbranega glasu, da slišite, kako naravno zveni.\r\n" +
                "Spremenite lahko glasnost, hitrost narekovanja, in vrednosti 'premora', da zvok vsakega glasu prilagodite svojemu okusu.\r\n\r\n" +
                "Spremenite 'Paragraph gap', da prilagodite čas čakanja pred začetkom novega odstavka." },
            { "sr", "Ово је преглед изабраног гласа, да бисте чули колико природно звучи.\r\n" +
                "Можете да промените јачину звука, брзину диктирања, и вредности 'паузе', да бисте прилагодили звук сваког гласа по свом укусу.\r\n\r\n" +
                "Промените 'Paragraph gap', да бисте подесили време чекања пре почетка новог пасуса." },
            { "sv", "Det här är en förhandsvisning av den valda rösten, så att du hör hur naturlig den låter.\r\n" +
                "Du kan ändra volymen, dikteringshastigheten, och 'paus'-värdena, för att anpassa varje röst efter din smak.\r\n\r\n" +
                "Ändra 'Paragraph gap', för att justera väntetiden innan ett nytt stycke börjar." },
            { "tr", "Bu, seçilen sesin bir önizlemesidir, ne kadar doğal duyulduğunu dinlemeniz için.\r\n" +
                "Her sesi beğeninize göre ayarlamak için ses düzeyini, dikte hızını, ve 'duraklama' değerlerini değiştirebilirsiniz.\r\n\r\n" +
                "Yeni bir paragraf başlamadan önceki bekleme süresini ayarlamak için, 'Paragraph gap' değerini değiştirin." },
            { "uk", "Це попереднє прослуховування вибраного голосу, щоб почути, наскільки природно він звучить.\r\n" +
                "Ви можете змінити гучність, швидкість диктування, і значення 'пауз', щоб налаштувати звучання кожного голосу на свій смак.\r\n\r\n" +
                "Змініть 'Paragraph gap', щоб налаштувати час очікування перед початком нового абзацу." },
        };
        // (0.22.2, his ask) The English preview text is kept in a file anyone can change with Notepad: "Preview
        // text.txt" in the settings folder (C:\ProgramData\...), made with the program's own text when missing.
        // Config starts with it each time it opens; what is typed in the box is forgotten when Config closes.
        // (Other languages keep their own texts.) Emptied, the program's own text is used.
        public const string FileName = "Preview text.txt";
        public static string FilePath { get { return Path.Combine(App.SettingsFolder ?? "", FileName); } }
        static string english;
        public static string English
        {
            get
            {
                if (english != null) { return english; }
                english = ByLanguage["en"];
                try
                {
                    if (File.Exists(FilePath))
                    {
                        string read = File.ReadAllText(FilePath, Encoding.UTF8).Trim();
                        if (read.Length > 0) { english = read.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n"); }
                    }
                    else if (!string.IsNullOrEmpty(App.SettingsFolder))
                    {
                        Directory.CreateDirectory(App.SettingsFolder);
                        File.WriteAllText(FilePath, ByLanguage["en"] + "\r\n", new UTF8Encoding(true));
                    }
                }
                catch (Exception) { }
                return english;
            }
        }
        public static void Reload() { english = null; }      // (the self-test)
        // A language's preview text (English, the file's, for one without).
        public static string For(string family)
        {
            string text;
            if (family == null || family == "en" || !ByLanguage.TryGetValue(family, out text)) { return English; }
            return text;
        }
        // Whether a text is one of these, as given (not typed over): it can be swapped for another language's.
        public static bool IsOneOfThem(string text)
        {
            string plain = Plain(text);
            if (plain.Length == 0) { return true; }
            if (Plain(English) == plain) { return true; }
            foreach (string known in ByLanguage.Values) { if (Plain(known) == plain) { return true; } }
            return false;
        }
        static string Plain(string text) { return (text ?? "").Replace("\r", "").Trim(); }
        // A voice's language from its folder's name (en_GB-alba-medium: "en").
        public static string LanguageOfKey(string key)
        {
            int mark = (key ?? "").IndexOfAny(new char[] { '_', '-' });
            return mark > 0 ? key.Substring(0, mark).ToLowerInvariant() : "en";
        }
    }

    // Which languages' voices Add or remove voices lists (kept for the person at the PC): the additional
    // languages chosen, whether English is listed, and what the "Show" box was on. A fresh install's
    // language choice (the installer's first window) sets them once.
    public static class Languages
    {
        const string OurKey = @"Software\Modern Voices";
        public static string Override;      // (the build's test: its own choices, the person's left alone)
        static bool englishInTest = true;
        static string showInTest = "";
        public const string AllVoices = "All voices", BritishOnly = "British only", AmericanOnly = "American only";

        static string Kept(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(OurKey)) { return key == null ? null : key.GetValue(name) as string; }
            }
            catch (Exception) { return null; }
        }
        static void Keep(string name, string value)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(OurKey)) { key.SetValue(name, value); }
            }
            catch (Exception) { }
        }

        public static List<string> Enabled
        {
            get
            {
                string value = Override ?? Kept("Languages");
                List<string> list = new List<string>();
                foreach (string family in (value ?? "").Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (family != "en" && !list.Contains(family)) { list.Add(family); }
                }
                return list;
            }
            set
            {
                string text = string.Join(" ", value.ToArray());
                if (Override != null) { Override = text; return; }
                Keep("Languages", text);
            }
        }

        // English's voices listed (as they are unless switched off: the installer's language choice, or the
        // Additional languages window). The window lists them all the same while no other language is.
        public static bool English
        {
            get { return Override != null ? englishInTest : Kept("English") != "0"; }
            set { if (Override != null) { englishInTest = value; } else { Keep("English", value ? "1" : "0"); } }
        }

        // What the "Show" box was on (its words), for the next start: "" for all voices.
        public static string Show
        {
            get { return Override != null ? showInTest : (Kept("Show") ?? ""); }
            set { if (Override != null) { showInTest = value ?? ""; } else { Keep("Show", value ?? ""); } }
        }

        // The installer's language choice, taken up: "en" (all English voices), "en_GB" or "en_US" (English,
        // with Show on British or American), or another language offered (that one listed and English not).
        public static bool Apply(string choice)
        {
            choice = (choice ?? "").Trim();
            if (choice == "en") { English = true; Show = ""; return true; }
            if (choice == "en_GB") { English = true; Show = BritishOnly; return true; }
            if (choice == "en_US") { English = true; Show = AmericanOnly; return true; }
            if (Array.IndexOf(Catalogue.Offered, choice) < 0) { return false; }
            List<string> enabled = Enabled;
            if (!enabled.Contains(choice)) { enabled.Add(choice); }
            Enabled = enabled;
            English = false; Show = "";
            return true;
        }

        // The language chosen when installing ("" before 0.18.1, or for an install that chose none): the
        // "select voices" note is shown in it too.
        static string installInTest = "";
        public static string InstallLanguage
        {
            get { return Override != null ? installInTest : (Kept("InstallLanguage") ?? ""); }
            set { if (Override != null) { installInTest = value ?? ""; } else { Keep("InstallLanguage", value ?? ""); } }
        }

        // The choice the installer left (a fresh install's first window), taken up the first time the
        // program opens after it: install-language.txt in the settings folder, deleted once read. (The
        // installer runs as an administrator, perhaps another account: it can't set this person's own.)
        public const string ChoiceFile = "install-language.txt";
        public static void TakeInstallChoice()
        {
            try
            {
                string file = Path.Combine(App.SettingsFolder, ChoiceFile);
                if (!File.Exists(file)) { return; }
                string stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString(CultureInfo.InvariantCulture);
                string choice = File.ReadAllText(file);
                try { File.Delete(file); } catch (Exception) { }
                // (Should the file not go, it is still taken up only once.)
                if (Kept("InstallChoice") == stamp) { return; }
                Keep("InstallChoice", stamp);
                if (Apply(choice)) { InstallLanguage = choice.Trim(); }
            }
            catch (Exception) { }
        }
    }

    // How the lists were arranged last time, for the next start (kept for the Windows user, as the theme is):
    // the Voice manager's column order ("VoiceColumns": the columns' names, left to right) and each list's
    // sorting ("VoiceSort", "AddSort": a column's name and "up" or "down"; none: as listed). The build's test
    // keeps its own here and leaves the person's alone.
    public static class ListLayout
    {
        const string OurKey = @"Software\Modern Voices";
        public static Dictionary<string, string> Override;

        public static string Get(string name)
        {
            if (Override != null) { string held; return Override.TryGetValue(name, out held) ? held : ""; }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(OurKey)) { return (key == null ? null : key.GetValue(name) as string) ?? ""; }
            }
            catch (Exception) { return ""; }
        }
        public static void Set(string name, string value)
        {
            if (Override != null) { Override[name] = value ?? ""; return; }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(OurKey)) { key.SetValue(name, value ?? ""); }
            }
            catch (Exception) { }
        }
    }

    // The "Powered by" window is shown the first time Modern Voices Config opens: whether it has been
    // (kept with the theme; uninstalling removes it, so a new install shows the window again).
    // (0.24.2, his ask) And again once after each update: "Welcomed" holds the version it was last shown for
    // (it was "1"; any value but this version shows it).
    public static class Welcome
    {
        const string OurKey = @"Software\Modern Voices";
        public static bool Seen
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(OurKey)) { return key != null && Convert.ToString(key.GetValue("Welcomed")) == App.VersionText; }
                }
                catch (Exception) { return true; }
            }
            set
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(OurKey)) { key.SetValue("Welcomed", value ? App.VersionText : "0"); }
                }
                catch (Exception) { }
            }
        }
    }

    // The work this program is put together from: what each is called here, whose it is, what it does
    // here, and where it lives.
    public class Credit
    {
        public string Name, By, Does, Link;
        public Credit(string name, string by, string does, string link) { Name = name; By = by; Does = does; Link = link; }
        public static readonly Credit[] All = {
            new Credit("Spoken Players Engine", "f-rolf", "The Windows speech engine this program's engine is based on.", "https://github.com/f-rolf/spoken-players-voicepack"),
            new Credit("Piper (Neural Voices)", "Michael Hansen and contributors", "The voices, and the way of making them, which the engine follows to run them.", "https://github.com/rhasspy/piper"),
            new Credit("eSpeak NG", "Jonathan Duddington, Reece H. Dunn and contributors", "Works out how words are pronounced.", "https://github.com/espeak-ng/espeak-ng"),
            new Credit("sherpa-onnx", "Xiaomi Corporation and the k2-fsa contributors", "Supplies ONNX Runtime and eSpeak NG ready built for Windows, and runs the voices when legacy voice generation is chosen in Settings.", "https://github.com/k2-fsa/sherpa-onnx"),
            new Credit("ONNX Runtime", "Microsoft Corporation", "Runs the voices' models.", "https://github.com/microsoft/onnxruntime"),
            new Credit("PdfPig", "UglyToad and contributors", "Reads the text of PDFs in the Reader.", "https://github.com/UglyToad/PdfPig"),
            new Credit("LAME", "The LAME Project", "Makes the Reader's MP3 files.", "https://lame.sourceforge.io") };
        // (0.24.7, his ask) MV-Speech, in About under sherpa-onnx: this program's own, so no author or link.
        public const string MVSpeechName = "MV-Speech";
        public const string MVSpeech = "Modern Voices' own way of running the voices, used unless legacy voice generation is chosen in Settings. " +
            "It knows exactly when each sound starts, so pauses fall in the right place and word highlighting is exact.";
        public const string Thanks = "Thanks to everyone who recorded their voice for a research collection or audiobook, and allowed it to be used for free in software such as this.";
        public const string Home = "https://github.com/Lumotiverse/modern-voices-for-windows";
        public const string Coding = "Initial coding done by Anthropic's Fable 5.2. Modifications and updates by Opus 5.5. Testing and UX done by Lumoti.";      // (0.24.3, his wording)
        public const string FromLumoti = "I hope anyone who uses this software finds it useful. It was only made possible by the incredible effort of the " +
            "projects and people listed above, and also their generosity in publishing as open source. If you benefit from this program please show them " +
            "your love and support.\r\n\r\nCompassion, acceptance and understanding are the answer. Reject hate. Kindness is free! <3";
    }

    // A choice of the "Show" box (and of the Pronunciation tab's "Rules for"): the voices of a language
    // (Family; null: any) and of one of its countries (Code; null: any).
    public class LanguageChoice
    {
        public string Text, Family, Code;
        public LanguageChoice(string text, string family, string code) { Text = text; Family = family; Code = code; }
        public override string ToString() { return Text; }
    }

    public static class Theme
    {
        const string OurKey = @"Software\Modern Voices";
        public static string Override;      // (the build's test: "light" or "dark", whatever is chosen)

        public static string Choice
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(OurKey))
                    {
                        string value = key == null ? null : key.GetValue("Theme") as string;
                        if (value == "light" || value == "dark") { return value; }
                    }
                }
                catch (Exception) { }
                return "auto";
            }
            set
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(OurKey)) { key.SetValue("Theme", value); }
                }
                catch (Exception) { }
            }
        }

        public static bool IsDark()
        {
            return (Override ?? Choice) != "light";
        }

        public static Palette Get(bool dark)
        {
            Palette p = new Palette();
            p.Dark = dark;
            if (dark)
            {
                p.Back = Color.FromArgb(32, 32, 32); p.Raised = Color.FromArgb(51, 51, 51); p.Input = Color.FromArgb(24, 24, 24);
                p.Text = Color.FromArgb(240, 240, 240); p.Muted = Color.FromArgb(160, 160, 160); p.Warn = Color.FromArgb(255, 128, 128);
                p.Border = Color.FromArgb(90, 90, 90); p.Tab = Color.FromArgb(64, 64, 64); p.Selected = Color.FromArgb(0, 84, 153);
                p.TabEdge = Color.FromArgb(112, 112, 112); p.TabText = Color.FromArgb(205, 205, 205); p.TabOn = Color.FromArgb(240, 240, 240);
            }
            else
            {
                p.Back = SystemColors.Control; p.Raised = SystemColors.Control; p.Input = SystemColors.Window;
                p.Text = SystemColors.ControlText; p.Muted = Color.DimGray; p.Warn = Color.Firebrick;
                p.Border = SystemColors.ControlDark; p.Tab = Color.FromArgb(222, 222, 222); p.Selected = SystemColors.Highlight;
                p.TabEdge = Color.FromArgb(172, 172, 172); p.TabText = Color.FromArgb(64, 64, 64); p.TabOn = Color.FromArgb(96, 96, 96);
            }
            return p;
        }
    }

    // ---------------------------------------------------------------- the window

    // The tick boxes of the lists, drawn by the program so that they can be larger than Windows' own:
    // a white box with a grey edge; ticked, blue with a white tick.
    public static class Boxes
    {
        public static void Draw(Graphics g, Rectangle r, bool ticked)
        {
            System.Drawing.Drawing2D.SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            Rectangle edge = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (SolidBrush fill = new SolidBrush(ticked ? Color.FromArgb(0, 103, 192) : Color.White)) { g.FillRectangle(fill, edge); }
            using (Pen line = new Pen(ticked ? Color.FromArgb(0, 84, 153) : Color.FromArgb(96, 96, 96))) { g.DrawRectangle(line, edge); }
            if (ticked)
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float w = r.Width, h = r.Height;
                using (Pen tick = new Pen(Color.White, Math.Max(1.6f, w / 8f)))
                {
                    tick.StartCap = System.Drawing.Drawing2D.LineCap.Round; tick.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    tick.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                    g.DrawLines(tick, new PointF[] { new PointF(r.X + w * 0.24f, r.Y + h * 0.52f), new PointF(r.X + w * 0.42f, r.Y + h * 0.70f),
                        new PointF(r.X + w * 0.76f, r.Y + h * 0.30f) });
                }
            }
            g.SmoothingMode = was;
        }
        // Not ticked (0) and ticked (1), for a list with tick boxes.
        public static ImageList Images(int size)
        {
            ImageList images = new ImageList();
            images.ColorDepth = ColorDepth.Depth32Bit;
            images.ImageSize = new Size(size, size);
            for (int i = 0; i < 2; i++)
            {
                Bitmap picture = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(picture)) { g.Clear(Color.Transparent); Draw(g, new Rectangle(0, 0, size, size), i == 1); }
                images.Images.Add(picture);
            }
            return images;
        }
    }

    // The speakers' list: larger words and tick boxes than Windows gives a list of this kind (it draws its own rows).
    public class BigCheckList : CheckedListBox
    {
        public int BoxSize = 16, RowGap = 6;
        public Color SelectedBack = SystemColors.Highlight, SelectedText = SystemColors.HighlightText;
        public override int ItemHeight { get { return Math.Max(Font.Height, BoxSize) + RowGap; } set { } }
        // Where a row's words start, from its left edge.
        public int TextLeft { get { return 3 + BoxSize + 5; } }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) { using (SolidBrush fill = new SolidBrush(BackColor)) { e.Graphics.FillRectangle(fill, e.Bounds); } return; }
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush fill = new SolidBrush(selected ? SelectedBack : BackColor)) { e.Graphics.FillRectangle(fill, e.Bounds); }
            Rectangle box = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + (e.Bounds.Height - BoxSize) / 2, BoxSize, BoxSize);
            Boxes.Draw(e.Graphics, box, GetItemChecked(e.Index));
            Rectangle words = new Rectangle(e.Bounds.X + TextLeft, e.Bounds.Y, Math.Max(0, e.Bounds.Width - TextLeft - 2), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(Items[e.Index]), Font, words, selected ? SelectedText : ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // (0.20.0) A slider that, greyed out (disabled) while the window is dark, is faded towards the window's
    // background: Windows draws it, into a picture, as usual, then each pixel is moved part of the way to the
    // background colour (as if the slider were see-through), and that is put on screen. Its line, ticks and
    // handle stay exactly where Windows puts them (0.19.6 to 0.19.15 drew them again by hand, and some ticks
    // came out doubled or in the wrong place). Enabled, or light: Windows' own drawing, untouched.
    public class ShadedBar : TrackBar
    {
        public static double? Fade;            // how much of Windows' drawing is kept (0.3: 30%); null: light, untouched
        [StructLayout(LayoutKind.Sequential)] struct PAINTSTRUCT
        {
            public IntPtr hdc; public int fErase; public int Left, Top, Right, Bottom; public int fRestore, fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
        }
        [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
        [DllImport("user32.dll")] static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_PRINTCLIENT = 0x0318, PRF_CLIENT = 0x4, PRF_ERASEBKGND = 0x8;
        public bool DrawnShaded;               // (for the build's test: the last paint was the faded one)
        public int BrightestBefore, BrightestAfter;   // (for the build's test: the lightest pixel, Windows' and faded)
        bool rendering;                        // (while Windows draws into the picture: its own drawing only)
        // (0.20.4) A double click on the handle: Reset for this slider alone (set by the window). Windows'
        // sliders don't report double clicks, so two presses on the handle close enough in time and place count.
        public event EventHandler HandleDoubleClick;
        int lastDownAt; Point lastDownWhere; bool lastDownOnHandle;
        const int WM_LBUTTONDOWN = 0x0201, TBM_GETTHUMBRECT = 0x0419;
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);
        public Rectangle HandleBounds
        {
            get { RECT r = new RECT(); SendMessage(Handle, TBM_GETTHUMBRECT, IntPtr.Zero, ref r); return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); }
        }
        // True when it was the second press of a double click (the slider was reset).
        public bool PressHandle(Point where)      // (a press at a point; the window's and the build's test's)
        {
            bool onHandle = HandleBounds.Contains(where);
            int now = Environment.TickCount;
            Size room = SystemInformation.DoubleClickSize;
            bool twice = onHandle && lastDownOnHandle && unchecked(now - lastDownAt) <= SystemInformation.DoubleClickTime &&
                Math.Abs(where.X - lastDownWhere.X) <= room.Width && Math.Abs(where.Y - lastDownWhere.Y) <= room.Height;
            lastDownAt = now; lastDownWhere = where; lastDownOnHandle = onHandle && !twice;
            if (twice && HandleDoubleClick != null) { HandleDoubleClick(this, EventArgs.Empty); }
            return twice;
        }
        // (0.25.2, for the build's test) A real click at a point, as the mouse sends it (down, then up).
        public void ClickAt(Point where)
        {
            IntPtr at = (IntPtr)((where.Y << 16) | (where.X & 0xFFFF));
            SendMessage(Handle, WM_LBUTTONDOWN, (IntPtr)1, at);
            SendMessage(Handle, 0x0202, IntPtr.Zero, at);
        }
        bool Shaded { get { return !Enabled && Fade.HasValue && IsHandleCreated && !rendering; } }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_PAINT && Shaded)
            {
                PAINTSTRUCT ps;
                IntPtr dc = BeginPaint(Handle, out ps);
                try
                {
                    using (Bitmap faded = Render())
                    using (Graphics g = Graphics.FromHdc(dc)) { if (faded != null) { g.DrawImage(faded, 0, 0, faded.Width, faded.Height); } }
                }
                catch (Exception) { }
                finally { EndPaint(Handle, ref ps); }
                return;
            }
            if (m.Msg == WM_ERASEBKGND && Shaded) { m.Result = (IntPtr)1; return; }      // (the picture covers it all: no flicker)
            // (0.20.1) Dark, a slider is erased to the window's background, not Windows' light grey for
            // sliders (its class brush): that showed as a flash of light before each repaint, e.g. Boost and
            // Amplify when some rows were selected.
            if (m.Msg == WM_ERASEBKGND && Fade.HasValue && m.WParam != IntPtr.Zero)
            {
                try
                {
                    using (Graphics g = Graphics.FromHdc(m.WParam)) using (SolidBrush back = new SolidBrush(BackColor)) { g.FillRectangle(back, ClientRectangle); }
                    m.Result = (IntPtr)1;
                    return;
                }
                catch (Exception) { }
            }
            if (m.Msg == WM_PRINTCLIENT && Shaded && m.WParam != IntPtr.Zero)
            {
                // Into a picture (DrawToBitmap, the screenshots): the faded drawing likewise.
                try
                {
                    using (Bitmap faded = Render())
                    using (Graphics g = Graphics.FromHdc(m.WParam)) { if (faded != null) { g.DrawImage(faded, 0, 0, faded.Width, faded.Height); } }
                    m.Result = IntPtr.Zero;
                    return;
                }
                catch (Exception) { }
            }
            if (m.Msg == WM_PAINT) { DrawnShaded = false; }
            if ((m.Msg == WM_LBUTTONDOWN || m.Msg == 0x0203) && Enabled)      // (and WM_LBUTTONDBLCLK, should Windows send one)
            {
                int xy = unchecked((int)(long)m.LParam);
                // (0.25.2, his find) The press that resets is not passed on: Windows took it as a click on the track
                // beside the handle (now moved to its default) and stepped the slider towards it, so a reset
                // came out a step off (Boost 2.0x, not 1.5x).
                if (PressHandle(new Point((short)(xy & 0xFFFF), (short)((xy >> 16) & 0xFFFF)))) { m.Result = IntPtr.Zero; return; }
            }
            base.WndProc(ref m);
        }
        // (For the build's test: the colour the slider is erased to before it is painted.)
        public Color ErasedTo()
        {
            using (Bitmap picture = new Bitmap(8, 8, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.Clear(Color.Magenta);
                    IntPtr dc = g.GetHdc();
                    try { SendMessage(Handle, WM_ERASEBKGND, dc, IntPtr.Zero); } finally { g.ReleaseHdc(dc); }
                }
                return picture.GetPixel(4, 4);
            }
        }
        // Windows' own drawing of the slider, faded towards its background.
        Bitmap Render()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) { return null; }
            Bitmap picture = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            Color back = BackColor;
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.Clear(back);
                IntPtr dc = g.GetHdc();
                rendering = true;
                try { SendMessage(Handle, WM_PRINTCLIENT, dc, (IntPtr)(PRF_CLIENT | PRF_ERASEBKGND)); }
                finally { rendering = false; g.ReleaseHdc(dc); }
            }
            double keep = Math.Max(0.0, Math.Min(1.0, Fade.Value));
            BitmapData data = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int count = Math.Abs(data.Stride) * h;
                byte[] px = new byte[count];
                Marshal.Copy(data.Scan0, px, 0, count);
                int before = 0, after = 0;
                for (int y = 0; y < h; y++)
                {
                    int row = y * data.Stride;
                    for (int x = 0; x < w; x++)
                    {
                        int i = row + x * 4;      // blue, green, red, alpha
                        before = Math.Max(before, (px[i] + px[i + 1] + px[i + 2]) / 3);
                        px[i] = (byte)Math.Round(back.B + (px[i] - back.B) * keep);
                        px[i + 1] = (byte)Math.Round(back.G + (px[i + 1] - back.G) * keep);
                        px[i + 2] = (byte)Math.Round(back.R + (px[i + 2] - back.R) * keep);
                        px[i + 3] = 255;
                        after = Math.Max(after, (px[i] + px[i + 1] + px[i + 2]) / 3);
                    }
                }
                Marshal.Copy(px, 0, data.Scan0, count);
                BrightestBefore = before; BrightestAfter = after;
            }
            finally { picture.UnlockBits(data); }
            DrawnShaded = true;
            return picture;
        }
    }

    // (0.20.3) A framed section's panel, drawn off screen then shown at once, so its line doesn't flash as it
    // is redrawn (e.g. as the heading "Modify ..." changes with each voice).
    public class FramePanel : TableLayoutPanel
    {
        public FramePanel() { DoubleBuffered = true; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }
        public bool Buffered { get { return DoubleBuffered; } }
    }

    public class Slider
    {
        public TrackBar Bar;
        public Label Name, Value, Example;
    }

    // A row of the Voice manager's list: a voice (model) or one of its installed speakers.
    public class InstalledRow
    {
        public string Key, Dir, Title, Speaker;
        public bool Shared;
        public Entry Entry;
        // What its cells show (and are sorted by): the voice, its nickname, accent and gender, its size, and
        // whether it is Windows' default. Order: its place in the list as installed (the order with no
        // sorting); First: the voice's first row (a voice of several speakers shows its name, size and
        // folder on that row only, while its rows stand together).
        public string Voice, Nick, Accent, Gender;
        public long SizeMb;
        public bool IsDefault, First;
        public int Order;
    }

    // Sorts a list by a column (Column -1: as listed), A to Z or (Down) Z to A, by what each row's Key gives
    // for that column: words, or numbers where the column holds sizes and counts. Rows that come out the
    // same keep the order they are listed in.
    public class RowSorter : System.Collections.IComparer
    {
        public delegate IComparable KeyOf(ListViewItem item, int column);
        public delegate int OrderOf(ListViewItem item);
        public int Column = -1;
        public bool Down;
        public KeyOf Key;
        public OrderOf Order;
        public string[] Names;      // the columns' names (what is kept for the next start)

        public int Compare(object x, object y)
        {
            ListViewItem a = (ListViewItem)x, b = (ListViewItem)y;
            int c = 0;
            if (Column >= 0)
            {
                IComparable ka = Key(a, Column), kb = Key(b, Column);
                string sa = ka as string, sb = kb as string;
                if (sa != null && sb != null) { c = string.Compare(sa, sb, StringComparison.CurrentCultureIgnoreCase); }
                else if (ka != null && kb != null) { c = ka.CompareTo(kb); }
                if (Down) { c = -c; }
            }
            if (c == 0) { c = Order(a).CompareTo(Order(b)); }
            return c;
        }

        // "Accent up": the column's name and which way; "" for as listed.
        public string Saved
        {
            get { return Column < 0 || Column >= Names.Length ? "" : Names[Column] + "|" + (Down ? "down" : "up"); }
            set
            {
                Column = -1; Down = false;
                string[] parts = (value ?? "").Split('|');
                if (parts.Length != 2) { return; }
                Column = Array.IndexOf(Names, parts[0]);
                Down = parts[1] == "down";
            }
        }
    }

    // The look of a right-click menu when the window is dark (light: Windows' own).
    public class DarkMenuColours : ProfessionalColorTable
    {
        readonly Palette p;
        public DarkMenuColours(Palette palette) { p = palette; UseSystemColors = false; }
        public override Color ToolStripDropDownBackground { get { return p.Raised; } }
        public override Color ImageMarginGradientBegin { get { return p.Raised; } }
        public override Color ImageMarginGradientMiddle { get { return p.Raised; } }
        public override Color ImageMarginGradientEnd { get { return p.Raised; } }
        public override Color MenuBorder { get { return p.Border; } }
        public override Color MenuItemBorder { get { return p.Selected; } }
        public override Color MenuItemSelected { get { return p.Selected; } }
        public override Color MenuItemSelectedGradientBegin { get { return p.Selected; } }
        public override Color MenuItemSelectedGradientEnd { get { return p.Selected; } }
        public override Color MenuItemPressedGradientBegin { get { return p.Selected; } }
        public override Color MenuItemPressedGradientEnd { get { return p.Selected; } }
        public override Color CheckBackground { get { return p.Raised; } }
        public override Color CheckSelectedBackground { get { return p.Selected; } }
        public override Color CheckPressedBackground { get { return p.Selected; } }
        public override Color SeparatorDark { get { return p.Border; } }
        public override Color SeparatorLight { get { return p.Border; } }
    }
    public class DarkMenuLook : ToolStripProfessionalRenderer
    {
        readonly Palette p;
        public DarkMenuLook(Palette palette) : base(new DarkMenuColours(palette)) { p = palette; RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? p.Text : p.Muted;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = p.Text;
            base.OnRenderArrow(e);
        }
        // A tick drawn in the text's colour (Windows' own is black, unseen on a dark menu).
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            System.Drawing.Drawing2D.SmoothingMode was = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float w = r.Width, h = r.Height;
            using (Pen tick = new Pen(e.Item.Enabled ? p.Text : p.Muted, Math.Max(1.6f, w / 9f)))
            {
                tick.StartCap = System.Drawing.Drawing2D.LineCap.Round; tick.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                tick.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                e.Graphics.DrawLines(tick, new PointF[] { new PointF(r.X + w * 0.22f, r.Y + h * 0.52f), new PointF(r.X + w * 0.42f, r.Y + h * 0.72f),
                    new PointF(r.X + w * 0.78f, r.Y + h * 0.30f) });
            }
            e.Graphics.SmoothingMode = was;
        }
    }

    // (0.24.8, his ask) Which voices a pronunciation rule is for. It looks like the window's other lists (a
    // list of one line, its summary), but a click or F4 opens a menu of voices instead: All voices at the top,
    // then each installed voice, each with a dot, filled when chosen. Any number can be chosen; the menu
    // stays open while choosing. Choosing a voice clears All voices; choosing All voices clears the voices;
    // none left chosen is All voices again. Chosen: the ids, with commas between ("" for all voices).
    public class VoicePicker : ComboBox
    {
        public const string AllVoices = "All voices";
        public readonly ContextMenuStrip Menu = new ContextMenuStrip();
        public Func<List<KeyValuePair<string, string>>> Offered;      // (id, name shown), asked each time it opens
        public event EventHandler ChosenChanged;
        public int DotSize = 16;
        public Color DotColour = SystemColors.ControlText;
        readonly List<string> chosen = new List<string>();
        readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        DateTime closedAt = DateTime.MinValue;

        public VoicePicker()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            Items.Add(AllVoices);
            SelectedIndex = 0;
            Menu.ShowCheckMargin = false; Menu.ShowImageMargin = true;
            // A click on a voice chooses it and leaves the menu open, for the next.
            Menu.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) { e.Cancel = true; return; }
                closedAt = DateTime.Now;
            };
        }

        // The ids in a list of them ("a, b": two; "" or null: none).
        public static List<string> Split(string ids)
        {
            List<string> list = new List<string>();
            foreach (string id in (ids ?? "").Split(','))
            {
                string one = id.Trim();
                if (one.Length > 0 && !list.Exists(delegate(string had) { return string.Equals(had, one, StringComparison.OrdinalIgnoreCase); })) { list.Add(one); }
            }
            return list;
        }
        // Whether two lists of ids name the same voices (in any order).
        public static bool Same(string a, string b)
        {
            List<string> x = Split(a), y = Split(b);
            if (x.Count != y.Count) { return false; }
            foreach (string id in x) { if (!y.Exists(delegate(string other) { return string.Equals(other, id, StringComparison.OrdinalIgnoreCase); })) { return false; } }
            return true;
        }

        public string Chosen
        {
            get { return string.Join(",", chosen.ToArray()); }
            set { chosen.Clear(); chosen.AddRange(Split(value)); LearnNames(); Summarise(); }
        }
        // The names of the voices offered now (for the line shown when closed).
        void LearnNames()
        {
            names.Clear();
            if (Offered == null) { return; }
            foreach (KeyValuePair<string, string> voice in Offered()) { names[voice.Key] = voice.Value; }
        }

        // Chooses or unchooses a voice (null: All voices), as a click in the menu does.
        public void Toggle(string id)
        {
            if (id == null) { chosen.Clear(); }
            else
            {
                int at = chosen.FindIndex(delegate(string had) { return string.Equals(had, id, StringComparison.OrdinalIgnoreCase); });
                if (at >= 0) { chosen.RemoveAt(at); } else { chosen.Add(id); }
            }
            foreach (ToolStripItem item in Menu.Items)
            {
                if (item is ToolStripSeparator) { continue; }
                string its = item.Tag as string;
                item.Image = Dot(its == null ? chosen.Count == 0 : chosen.Exists(delegate(string had) { return string.Equals(had, its, StringComparison.OrdinalIgnoreCase); }));
            }
            Summarise();
            if (ChosenChanged != null) { ChosenChanged(this, EventArgs.Empty); }
        }

        // The menu, made afresh: All voices, then the voices offered, then any chosen voice not offered now.
        public void Open()
        {
            if (!Enabled || (DateTime.Now - closedAt).TotalMilliseconds < 200) { return; }      // (a click that closed it is not one that opens it)
            names.Clear();
            foreach (ToolStripItem old in Menu.Items) { if (old.Image != null) { old.Image.Dispose(); } }
            Menu.Items.Clear();
            Menu.ImageScalingSize = new Size(DotSize, DotSize);
            Menu.Items.Add(Item(null, AllVoices));
            List<KeyValuePair<string, string>> offered = Offered != null ? Offered() : new List<KeyValuePair<string, string>>();
            if (offered.Count > 0 || chosen.Count > 0) { Menu.Items.Add(new ToolStripSeparator()); }
            foreach (KeyValuePair<string, string> voice in offered) { names[voice.Key] = voice.Value; Menu.Items.Add(Item(voice.Key, voice.Value)); }
            foreach (string id in chosen) { if (!names.ContainsKey(id)) { Menu.Items.Add(Item(id, id + " (not installed)")); } }
            Menu.MinimumSize = new Size(Width, 0);
            Menu.Show(this, new Point(0, Height));
        }
        ToolStripMenuItem Item(string id, string text)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Tag = id;
            item.ImageScaling = ToolStripItemImageScaling.None;
            item.Image = Dot(id == null ? chosen.Count == 0 : chosen.Exists(delegate(string had) { return string.Equals(had, id, StringComparison.OrdinalIgnoreCase); }));
            item.Click += delegate { Toggle(id); };
            return item;
        }
        // A dot: a ring, filled in the middle when chosen.
        Bitmap Dot(bool on)
        {
            Bitmap picture = new Bitmap(DotSize, DotSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float edge = Math.Max(1.2f, DotSize / 12f), inset = DotSize * 0.14f;
                using (Pen ring = new Pen(DotColour, edge)) { g.DrawEllipse(ring, inset, inset, DotSize - 2 * inset - 1, DotSize - 2 * inset - 1); }
                if (on)
                {
                    float inner = DotSize * 0.33f;
                    using (SolidBrush fill = new SolidBrush(DotColour)) { g.FillEllipse(fill, inner, inner, DotSize - 2 * inner - 1, DotSize - 2 * inner - 1); }
                }
            }
            return picture;
        }
        // The line shown when closed: All voices, the voices' names if they fit, else how many.
        void Summarise()
        {
            string text = AllVoices;
            if (chosen.Count > 0)
            {
                List<string> shown = new List<string>();
                foreach (string id in chosen) { string name; shown.Add(names.TryGetValue(id, out name) ? Short(name) : id); }
                text = string.Join(", ", shown.ToArray());
                if (chosen.Count > 1 && TextRenderer.MeasureText(text, Font).Width > Width - SystemInformation.VerticalScrollBarWidth - 8) { text = chosen.Count + " voices"; }
            }
            if (Convert.ToString(Items[0]) != text) { Items[0] = text; }
            if (SelectedIndex != 0) { SelectedIndex = 0; }
        }
        // A name without its bracket ("Alba (Scottish Female)": "Alba").
        static string Short(string name)
        {
            int bracket = name.LastIndexOf(" (", StringComparison.Ordinal);
            return bracket > 0 ? name.Substring(0, bracket) : name;
        }

        // Its own list never drops down: a click, F4, Alt+Down, Space or Enter opens the menu.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0201 || m.Msg == 0x0203) { Focus(); Open(); return; }      // WM_LBUTTONDOWN, WM_LBUTTONDBLCLK
            base.WndProc(ref m);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            bool opens = e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up));
            if (opens || e.KeyCode == Keys.Down || e.KeyCode == Keys.Up || e.KeyCode == Keys.PageDown || e.KeyCode == Keys.PageUp ||
                e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                if (opens) { Open(); }
                return;
            }
            base.OnKeyDown(e);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (Items.Count > 0) { Summarise(); } }
    }

    // The voice (speaker) of the row selected in the Voice manager: its token and the name programs see.
    public class CurrentVoice
    {
        public string Token, Voice, Id, Speaker;
    }

    public class ConfigForm : Form
    {
        // (0.26.8, his ask) Play and stop as the Reader has them: the Voice Modifier's Play/Stop button, and the selected row's.
        public static readonly Color PlayGreen = Color.FromArgb(6, 176, 37), StopRed = Color.FromArgb(224, 0, 0);
        // What the window knows.
        public List<Entry> CatalogueList;
        public Dictionary<string, Entry> ByKey = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        public List<string> Installed;                      // the voice ids installed
        public List<string> InstalledKeys = new List<string>();
        public bool UsTags, Filling, Busy;
        public Dictionary<string, string> Speakers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // a voice's ticked speakers: "p225, p239"
        public Entry Current;                               // the voice selected on Add or remove voices
        public InstalledRow CurrentInstalled;               // the row selected on the Voice manager
        bool nameClick;
        bool tickByHand;      // (a voice's box in Add or remove voices clicked, or Space pressed on it, just now)
        float scale = 1f;
        Font boldFont, listFont, listBold, speakerFont, voiceListFont, symbolFont;
        Panel headerLine;
        public Button ReaderButton, PlayButton;
        public Label MuteIcon, AboutButton, SpeechButton, DefaultCaption;
        public Label SettingsButton;                        // (0.24.4) the cog in the header
        public const int SettingsPage = 4;                  // (0.24.4) Pages[4]: Settings, with no tab of its own
        int lastTab;                                        // the tab open before Settings (the cog goes back to it)
        public Label SavedNote;
        public FlowLayoutPanel DefaultBox;
        public Label PreviewLabel;
        int previewGap;      // Windows' default voice, in its box
        public TableLayoutPanel SoundFrame, PauseFrame, GlobalGrid, AdvancedGrid, GlobalFrame, AdvancedFrame;
        public Label HeardNote;            // (0.22.2) under the Advanced settings box
        public Button PausesReset;         // (0.22.2) Speed and pauses' Reset to defaults: below everything, on the right
        public Label DefaultsNote;         // (its words, to its left)
        public TableLayoutPanel WordTools;     // Pronunciation's ticks and voices list (0.24.8: under "Word or phrase")
        public TableLayoutPanel WordButtons;   // (0.24.8) its four buttons, across the "Say it as" box
        public Label WordFromLabel;            // (0.24.8) "Word or phrase", which the ticks line up with
        public VoicePicker WordVoices;         // (0.24.8) the voices a rule is for
        public Label WordHelp;                 // and the instructions under them      // the framed sections, and the Speed tab's sliders
        public TableLayoutPanel OutLine;
        public int NameInset;
        public Font HeadingFont, StatusFont;
        public Label SpeedTitle;                // Speed & Pauses' title (0.18.22: larger, in line with the sliders' names)
        public FlowLayoutPanel SpeedHearLine;   // its "Preview with" line, in line with them too
        // How far inside a label its words start, for a label of this font (as NameInset is for the window's).
        public static int InsetFor(Font font) { return Math.Max(1, (int)Math.Round(font.Height / 5.0)); }
        public int StatusInset { get { return StatusLabel != null ? InsetFor(StatusLabel.Font) : NameInset; } }
        int labelColumn, valueColumn, previewColumn;      // the sliders' columns, the same on both tabs
        // Each installed voice's language, by the name programs see (for the preview text in its language).
        readonly Dictionary<string, string> languageOfVoice = new Dictionary<string, string>();
        int unmutedVolume = 100;            // the output volume to go back to when unmuted
        Palette palette;
        bool? shownDark;
        public int PageIndex;
        Process previewProcess;
        // (0.25.1) beside the preview box, stacked. (0.26.7, his ask) Up (the voice above in the list), Play/Stop, Down.
        public Button PreviewUp, PreviewPlay, PreviewDown;
        public Panel PreviewButtons;
        public TableLayoutPanel PreviewRow;                 // (0.25.1) the box and its buttons
        string talking;                                     // what a Preview is saying now: the voice's name ("hear:" + it for Hear it)
        public static string SpeakHow = "--speak";          // (the build's test has it speak to nowhere)
        readonly object applyLock = new object();
        List<string> applyHad = new List<string>();         // the voices installed when Apply changes was pressed
        string applyDefault = "";                           // and Windows' default voice (its token) then
        public List<string> ApplyLines = new List<string>();
        public int ProgressSeen;                            // (the furthest the bar has been: the build's test)
        bool applyUsTags;
        readonly HashSet<Control> scrollHooked = new HashSet<Control>();
        readonly HashSet<ListView> listsReady = new HashSet<ListView>();
        List<Rule> wordRules = new List<Rule>();            // the pronunciation rules, in the list's order

        // Its controls.
        public List<Panel> Pages = new List<Panel>();
        public List<Button> TabButtons = new List<Button>();
        FlowLayoutPanel TabFlow;
        Panel pageHost;
        TableLayoutPanel tabStrip, gapGrid, addGrid;
        public Label ThemeButton, StatusLabel, DefaultLabel, SoundLabel, SizeLabel, WarnLabel, SpeakerLabel, RateWarn, SpeedValue;
        public ProgressBar Progress;
        public Button ApplyButton, CloseButton, ResetButton, GlobalPreview, RateReset, WordSave, WordRemove;
        public ListView InstalledList, WordList, AddList;
        // The Voice manager list's columns (their places as made; the person may drag them into another order,
        // all but the speaker, which stays at the far left). Since 0.18.16: no Folder column (the right-click
        // menu opens it), On disk is Size, Gender before Accent.
        public const string LongVoiceName = "Northern English Male";      // (0.20.4: the Voice column fits it in full)
        public const int IconColumn = 0, VoiceColumn = 1, SpeakerColumn = 2, NickColumn = 3, GenderColumn = 4, AccentColumn = 5, DefaultColumn = 6, SizeColumn = 7;
        public static readonly string[] InstalledHeadings = { "", "Voice", "Speaker", "Nickname", "Gender", "Accent", "Default", "Size" };      // ("Windows default" until 0.19.6)
        public RowSorter InstalledSorter, AddSorter;
        readonly Dictionary<ListView, RowSorter> sorters = new Dictionary<ListView, RowSorter>();
        readonly Dictionary<ColumnHeader, int> columnWidths = new Dictionary<ColumnHeader, int>();      // as made (a column no longer last goes back to it)
        readonly Dictionary<ListView, ColumnHeader> filledColumn = new Dictionary<ListView, ColumnHeader>();
        readonly HashSet<ListView> firstMade = new HashSet<ListView>();
        readonly Dictionary<ListViewItem, int> addOrder = new Dictionary<ListViewItem, int>();          // Add or remove voices' rows as listed
        // The Voice manager list's right-click menu.
        public ContextMenuStrip VoiceMenu;
        public ToolStripMenuItem MenuNickname, MenuGender, MenuFemale, MenuMale, MenuOverride, MenuDefault, MenuFolder, MenuRemove;
        public BigCheckList SpeakerList;
        public TextBox NickBox, PreviewBox, WordFrom, WordTo;
        public CheckBox OwnBox, UsBox, WordWhole, WordCase, OnlyTickedBox;
        // Every voice of the catalogue as a row, shown or not: the list shows those the "Show" box lets
        // through, and a row keeps its tick while it is not shown. What is ticked is always read from here.
        public readonly List<ListViewItem> VoiceItems = new List<ListViewItem>();
        public ComboBox VoiceFilterBox;
        bool filtering;                                     // the list is being refilled for the "Show" box
        public Button LanguagesButton;
        public Label QualityNote;      // (the voices vary in quality: hear them first)
        public ComboBox WordLanguageBox;                    // whose rules the Pronunciation tab lists
        public CheckBox WordListOnBox;                      // that list in use, or switched off as a whole
        string wordFamily = "en";
        public Button DoneButton;
        public ComboBox PreviewVoiceBox;
        public TrackBar SpeedBar;
        // Speed and pauses, Advanced: how much Piper varies each saying, Rhythm above Expression (one Voice
        // variation before 0.22.0); keyed by Store.Parts.
        public Dictionary<string, TrackBar> VariationBars = new Dictionary<string, TrackBar>();
        public Dictionary<string, Label> VariationValues = new Dictionary<string, Label>();
        static string PartName(string part) { return part == "expression" ? "Expression" : "Rhythm"; }
        static string OwnKey(string part) { return "Own " + part; }
        public static string OwnKeyOf(string part) { return OwnKey(part); }      // (for the build's test)
        public Dictionary<string, Slider> Sliders = new Dictionary<string, Slider>();
        public Dictionary<string, Slider> GlobalBars = new Dictionary<string, Slider>();
        Timer saveTimer, globalTimer, applyTimer, outputTimer;
        public TrackBar OutputBar;
        public Label OutputValue;
        public Button HearButton;
        ToolTip tips = new ToolTip();
        static readonly string[] GapKeys = { "Sentence gap", "Comma gap", "Paragraph gap" };
        // (0.19.15) The override section's sliders: the pauses and the voice's own variation.
        static readonly string[] OwnKeys = { "Sentence gap", "Comma gap", "Paragraph gap", "Own rhythm", "Own expression" };
        // (0.19.15) Whether the selected row has a variation of its own saved, or its slider was moved since
        // it was selected: until then it shows (and follows) the one for all voices, and saves nothing.
        // (0.22.0) Each part (Store.Parts) apart.
        Dictionary<string, bool> variationMoved = new Dictionary<string, bool> { { "expression", false }, { "rhythm", false } };
        Dictionary<string, bool> variationStoredForRow = new Dictionary<string, bool> { { "expression", false }, { "rhythm", false } };
        public string VariationState(string part) { return part + ": slider " + Sliders[OwnKey(part)].Bar.Value + ", all voices " + VariationBars[part].Value + ", moved " + variationMoved[part] + ", own saved " + variationStoredForRow[part] + ", row " + (CurrentInstalled != null ? CurrentInstalled.Key : "none"); }

        // Where the window opens, and its size: centred on the main screen, 900 x 1000 at 100% scaling (scaled
        // up with the display), never larger than the screen. (The installer puts its console there first.)
        public static float ScreenScale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { return Math.Max(1f, g.DpiX / 96f); }
        }
        public static Rectangle WindowBounds(float scale)
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min((int)Math.Round(900 * scale), area.Width);
            int h = Math.Min((int)Math.Round(1000 * scale), area.Height);
            return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        int Px(double n) { return (int)Math.Round(n * scale); }

        // Esc closes the window, as the Close button did (not while changes are being applied).
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape && CloseButton != null && CloseButton.Enabled) { Close(); return true; }
            return base.ProcessDialogKey(keyData);
        }

        // (0.19.5) As it opens, the window is made tall enough for the Voice manager, Speed & Pauses and
        // Pronunciation tabs to show all they have without a scroll bar, as far as the screen allows; then
        // centred again. Made smaller by hand, a tab scrolls as before.
        public void FitHeight()
        {
            int need = 0;
            for (int i = 0; i < Pages.Count && i < 3; i++)
            {
                if (Pages[i].Controls.Count == 0) { continue; }
                Control inside = Pages[i].Controls[0];
                need = Math.Max(need, inside.PreferredSize.Height + inside.Margin.Vertical - Pages[0].ClientSize.Height);
            }
            if (need <= 0) { return; }
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int height = Math.Min(area.Height, Height + need + Px(2));
            Bounds = new Rectangle(Left, area.Y + (area.Height - height) / 2, Width, height);
        }

        // ---- the window's building blocks. Rows are laid out by what is in them (grids that size
        // themselves), so text and sliders can't overlap whatever the display's text size.

        // Text that wraps to the width it is given.
        // A small symbol at the right of the header, drawn by the program in the label's own (grey) colour.
        Label HeaderIcon(PaintEventHandler draw)
        {
            Label l = Words("", true);
            l.AutoSize = false; l.Size = new Size(Px(26), Px(26));
            l.Dock = DockStyle.None; l.Anchor = AnchorStyles.Right; l.Cursor = Cursors.Hand;
            l.Paint += draw;
            return l;
        }
        // About: a ring with an i in it (a dot over a stem, drawn, so it reads as an i at this size).
        void DrawInfo(object sender, PaintEventArgs e)
        {
            Label l = (Label)sender;
            Graphics g = e.Graphics;
            System.Drawing.Drawing2D.SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float size = Px(20), x = (l.Width - size) / 2f, y = (l.Height - size) / 2f, mid = l.Width / 2f, middle = l.Height / 2f;
            using (Pen ring = new Pen(l.ForeColor, Math.Max(1.2f, Px(15) / 10f))) { g.DrawEllipse(ring, x, y, size, size); }
            using (SolidBrush ink = new SolidBrush(l.ForeColor))
            {
                float dot = Math.Max(2.5f, Px(30) / 10f), stem = Math.Max(2f, Px(24) / 10f);
                g.FillEllipse(ink, mid - dot / 2f, middle - Px(6) - dot / 2f, dot, dot);
                g.FillRectangle(ink, mid - stem / 2f, middle - Px(2), stem, Px(8));
            }
            g.SmoothingMode = was;
        }
        // Windows Speech Settings: four panes, two by two.
        void DrawPanes(object sender, PaintEventArgs e)
        {
            Label l = (Label)sender;
            int pane = Px(8), gap = Math.Max(1, Px(2)), whole = pane * 2 + gap;
            int x = (l.Width - whole) / 2, y = (l.Height - whole) / 2;
            using (SolidBrush ink = new SolidBrush(l.ForeColor))
            {
                e.Graphics.FillRectangle(ink, x, y, pane, pane);
                e.Graphics.FillRectangle(ink, x + pane + gap, y, pane, pane);
                e.Graphics.FillRectangle(ink, x, y + pane + gap, pane, pane);
                e.Graphics.FillRectangle(ink, x + pane + gap, y + pane + gap, pane, pane);
            }
        }
        Label Words(string text, bool grey = false, bool bold = false)
        {
            Label l = new Label();
            l.AutoSize = true; l.Dock = DockStyle.Fill; l.Text = text; l.UseMnemonic = false;
            l.Margin = new Padding(3, Px(3), 3, Px(3));
            if (grey) { l.ForeColor = Color.DimGray; l.Tag = "muted"; }
            if (bold) { l.Font = boldFont; }
            return l;
        }
        Label Beside(string text)      // a label at the left of a row of controls
        {
            Label l = Words(text);
            l.Dock = DockStyle.None; l.Anchor = AnchorStyles.Left;
            return l;
        }

        Button Btn(string text)
        {
            Button b = new Button();
            b.Text = text; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.UseMnemonic = false;
            b.Padding = new Padding(Px(8), Px(2), Px(8), Px(2));
            b.Anchor = AnchorStyles.Left;
            return b;
        }

        // A button whose words change (Preview to Stop and back) keeps the width it has now, so nothing beside it moves.
        static void KeepWidth(Button b)
        {
            b.MinimumSize = new Size(b.PreferredSize.Width, 0);
        }

        // A tab's rows, each the tab's width, top to bottom; the tab scrolls when they don't fit.
        TableLayoutPanel Rows(Panel tab)
        {
            TableLayoutPanel g = new TableLayoutPanel();
            g.ColumnCount = 1;
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink; g.Dock = DockStyle.Top;
            g.Padding = new Padding(Px(6));
            tab.Controls.Add(g);
            return g;
        }

        // The next row of a page: as tall as the control needs, or (fill) taking the room left over.
        static void Row(TableLayoutPanel grid, Control control, bool fill = false)
        {
            grid.RowCount++;
            grid.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(control, 0, grid.RowCount - 1);
        }

        // One row of controls side by side: each column fits its control ("auto") or stretches ("fill").
        static TableLayoutPanel Line(params string[] columns)
        {
            TableLayoutPanel g = new TableLayoutPanel();
            g.ColumnCount = columns.Length; g.RowCount = 1;
            foreach (string kind in columns)
            {
                g.ColumnStyles.Add(kind == "fill" ? new ColumnStyle(SizeType.Percent, 100f) : new ColumnStyle(SizeType.AutoSize));
            }
            g.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink; g.Dock = DockStyle.Fill;
            g.Margin = new Padding(0);
            return g;
        }

        // Controls one after another, onto the next line when they don't fit.
        static FlowLayoutPanel Flow()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink; f.Dock = DockStyle.Fill; f.WrapContents = true;
            f.Margin = new Padding(0);
            return f;
        }

        // Sliders: name | slider | value, a row each (and notes under a slider, in its column).
        static int GridRow(TableLayoutPanel grid)
        {
            if (grid.Controls.Count > 0) { grid.RowCount++; grid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); }
            return grid.RowCount - 1;
        }
        // A slider's own line sits near the top of its control, above the middle of the words beside it.
        // Lowered: the control is shorter by as much as it is moved down, so its row is as tall as before
        // and the words stay where they were, with the slider's line level with their middle.
        void Lower(TrackBar bar)
        {
            int drop = Px(13);
            bar.AutoSize = false;
            bar.Height = Math.Max(Px(24), bar.PreferredSize.Height - drop);
            bar.Margin = new Padding(0, drop, 0, 0);
        }
        Slider AddSlider(TableLayoutPanel grid, string title, int min, int max, int small, int large, int tick, bool lowered = false)
        {
            int row = GridRow(grid);
            Label label = Beside(title);
            TrackBar bar = new ShadedBar();
            bar.Maximum = max; bar.Minimum = min; bar.SmallChange = small; bar.LargeChange = large; bar.TickFrequency = tick;
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0);
            if (lowered) { Lower(bar); }
            // The mouse wheel over a slider scrolls the tab, not the slider (it moves by dragging, clicking or the arrow keys).
            bar.MouseWheel += SliderWheel;
            Label value = Beside("");
            value.MinimumSize = new Size(Px(150), 0);
            grid.Controls.Add(label, 0, row); grid.Controls.Add(bar, 1, row); grid.Controls.Add(value, 2, row);
            Slider s = new Slider();
            s.Bar = bar; s.Value = value; s.Name = label;
            return s;
        }
        static void SnapToTens(TrackBar bar)
        {
            bar.ValueChanged += delegate
            {
                int snapped = Math.Max(bar.Minimum, Math.Min(bar.Maximum, (int)(Math.Round(bar.Value / 10.0, MidpointRounding.AwayFromZero) * 10)));
                if (snapped != bar.Value) { bar.Value = snapped; }
            };
        }
        static void AddNote(TableLayoutPanel grid, Control note)
        {
            int row = GridRow(grid);
            grid.Controls.Add(note, 1, row);
        }
        // A slider's description, shown when the pointer rests on the slider or on its name.
        void Describe(Slider slider, string text)
        {
            tips.SetToolTip(slider.Bar, text);
            tips.SetToolTip(slider.Name, text);
        }
        // A section with a line drawn around it: its rows, top to bottom.
        TableLayoutPanel Frame()
        {
            TableLayoutPanel frame = new FramePanel();
            frame.ColumnCount = 1;
            frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            frame.AutoSize = true; frame.AutoSizeMode = AutoSizeMode.GrowAndShrink; frame.Dock = DockStyle.Fill;
            frame.Padding = new Padding(FramePad, Px(8), FramePad, Px(10));      // (FramePad: see there)
            frame.Tag = "frame";
            frame.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (palette == null) { return; }
                using (Pen edge = new Pen(palette.Border)) { e.Graphics.DrawRectangle(edge, 0, 0, frame.Width - 1, frame.Height - 1); }
            };
            frame.Resize += delegate { frame.Invalidate(); };
            return frame;
        }
        // A frame's line is FrameGap from the words inside it: from the sliders' names on its left, and from
        // the end of the widest value (ValueFit) on its right. Inside the line, FramePad: the gap less the
        // label's own margin and the room before its words.
        public int FrameGap { get { return 2 * (Px(10) + 3 + NameInset); } }
        int FramePad { get { return FrameGap - 3 - NameInset; } }
        // The value column of a framed section: the widest value its sliders show.
        public static readonly string[] ValueSamples = { "MAX", "off (default)", "150%", "200%", "2.5x", "none", "+3000 ms", "\u22121500 ms", "none added", "no change", "none (as said)" };
        public string WidestValue
        {
            get
            {
                string widest = "";
                foreach (string sample in ValueSamples) { if (TextRenderer.MeasureText(sample, Font).Width > TextRenderer.MeasureText(widest, Font).Width) { widest = sample; } }
                return widest;
            }
        }
        // (A value label as wide as the widest value needs, and its margins.)
        int ValueLabelWidth
        {
            get { using (Label sample = new Label()) { sample.AutoSize = true; sample.Font = Font; sample.UseMnemonic = false; sample.Text = WidestValue; return sample.PreferredSize.Width; } }
        }
        int ValueFit { get { return 6 + ValueLabelWidth; } }
        static int LabelWidth(string text, Font font)
        {
            using (Label sample = new Label()) { sample.AutoSize = true; sample.Font = font; sample.UseMnemonic = false; sample.Text = text; return sample.PreferredSize.Width; }
        }
        // (0.18.20) The value column of a framed section: room for the widest value that stays on one line.
        // (0.22.2) And "(unmodified)": Rhythm's and Expression's "100% (default, unmodified)", a line each.
        public static readonly string[] OneLineValues = { "MAX", "150%", "200%", "2.5x", "+3000 ms", "\u22121500 ms", "none added", "no change", "(unmodified)", "unmodified)" };
        int OneLineValueFit
        {
            get
            {
                int widest = 0;
                foreach (string sample in OneLineValues)
                {
                    using (Label l = new Label()) { l.AutoSize = true; l.Font = Font; l.UseMnemonic = false; l.Text = sample; widest = Math.Max(widest, l.PreferredSize.Width); }
                }
                return 6 + widest + 2;
            }
        }
        // Inside the frame's right line: what is left of FrameGap after the widest value's words end (its
        // label's right margin, and the room after its words inside the label).
        int FramePadRight
        {
            get
            {
                int words = TextRenderer.MeasureText(WidestValue, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                return Math.Max(0, FrameGap - 3 - (ValueLabelWidth - NameInset - words));
            }
        }
        // A framed section of sliders: its columns, and its place (the sliders end where the output volume
        // slider does, so the frame stops FramePad after the value column, and its line FrameGap after the
        // widest value's end).
        // How far the sections' insides (and the message at the bottom) stand left of where they were up to
        // 0.18.18: two capital letters' width, his measure ("XX").
        public int SectionShift { get { return TextRenderer.MeasureText("XX", Font, Size.Empty, TextFormatFlags.NoPadding).Width; } }
        // (0.18.20) How far right of that they then moved, so that the names and sliders are centred in their
        // frames (worked out in FrameSliders); and where a slider's track ends inside its control.
        public int SectionNudge;
        public int TrackInset { get { return Px(8); } }
        void FrameSliders(TableLayoutPanel frame, TableLayoutPanel grid, int sectionLeft, int top)
        {
            grid.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, labelColumn);
            grid.ColumnStyles[2] = new ColumnStyle(SizeType.Absolute, ValueFit);
            foreach (Control c in grid.Controls)
            {
                if (grid.GetColumn(c) == 2 && c is Label) { c.MinimumSize = Size.Empty; c.MaximumSize = new Size(ValueLabelWidth, 0); }
            }
            // The frame's line is in the middle of the page (as far from its left edge as from its right),
            // while what is inside it stays where it was: the line moves by 'shift', the room inside it the
            // other way. (His ask in 0.18.4; until then the line was FrameGap from the words on both sides.)
            int left = sectionLeft - FramePad, right = Math.Max(0, valueColumn - FramePadRight - ValueFit);
            int margin = (left + right) / 2, shift = left - margin;
            // (0.18.19) What is inside moves SectionShift to the left of that (the line stays): the sliders are
            // that much longer.
            int padLeft = Math.Max(0, FramePad + shift - SectionShift), padRight = Math.Max(0, FramePadRight - shift);
            // (0.18.20) Then the names and sliders together, as they are, are centred in the frame: as far from
            // the left line to the names' words as from the sliders' ends (their tracks, TrackInset inside the
            // control) to the right line. Everything moves right by SectionNudge; the value column gives up that
            // much (a long value, such as "none (as said)", may then take two lines).
            // The value column keeps room for a value on one line ("+3000 ms", "none added"); the two long
            // ones ("off (default)", "none (as said)") take two lines, broken between words. The sliders are
            // that much shorter than in 0.18.19 (the first 0.18.20 kept them, and MAX broke as "MA X").
            int valueRoom = OneLineValueFit;
            int rightGap = TrackInset + valueRoom + padRight;
            int newLeft = Math.Max(0, rightGap - 3 - NameInset);
            SectionNudge = newLeft - padLeft;
            grid.ColumnStyles[2] = new ColumnStyle(SizeType.Absolute, valueRoom);
            foreach (Control c in grid.Controls)
            {
                if (grid.GetColumn(c) == 2 && c is Label) { c.MaximumSize = new Size(valueRoom - 6, 0); }
            }
            // (0.18.21) The right side stays so; the names' words go back left, to where the bottom message's
            // words are (that line: SectionNudge - SectionShift from the frames' line); the sliders grow.
            int wordsLeft = SectionNudge - SectionShift;
            frame.Padding = new Padding(Math.Max(0, wordsLeft - 3 - NameInset), frame.Padding.Top, padRight, frame.Padding.Bottom);
            frame.Margin = new Padding(margin, top, margin, 0);
        }
        // The sliders of both tabs stand in one column, in the middle of the window: their names start where
        // the Voice manager's preview box starts, and the sliders end where its output volume slider ends.
        // A grid of sliders is given those columns ('inset': what its section's frame already takes up).
        void Centre(TableLayoutPanel grid, int inset)
        {
            grid.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, labelColumn);
            grid.ColumnStyles[2] = new ColumnStyle(SizeType.Absolute, Math.Max(Px(40), valueColumn - inset));
            foreach (Control c in grid.Controls)
            {
                if (grid.GetColumn(c) == 2 && c is Label) { c.MinimumSize = Size.Empty; }
            }
        }
        void SliderWheel(object sender, MouseEventArgs e)
        {
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) { handled.Handled = true; }
            // Scrolls the tab the slider is on, as the mouse wheel would.
            Control at = ((Control)sender).Parent;
            while (at != null && (at.Tag as string) != "page") { at = at.Parent; }
            Panel tab = at as Panel;
            if (tab == null || !tab.VerticalScroll.Visible) { return; }
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines <= 0) { lines = 3; }
            int step = (int)Math.Round(e.Delta / 120.0 * lines * tab.Font.Height);
            int y = Math.Max(0, Math.Min(tab.VerticalScroll.Maximum, -tab.AutoScrollPosition.Y - step));
            tab.AutoScrollPosition = new Point(0, y);
        }

        ListView NewList(bool boxes)
        {
            ListView v = new ListView();
            v.View = View.Details; v.CheckBoxes = boxes; v.FullRowSelect = true; v.HideSelection = false;
            v.MultiSelect = false; v.Dock = DockStyle.Fill;
            v.Font = listFont;
            if (boxes) { v.StateImageList = Boxes.Images(Px(16)); }
            // While Windows makes a list's own window (when its tab is first shown), it reports every ticked
            // row as if it had just been ticked, with the rows only half there: ticks count as the person's
            // only once that is over.
            v.HandleCreated += delegate(object made, EventArgs e)
            {
                ListView ready = (ListView)made;
                try { ready.BeginInvoke(new MethodInvoker(delegate { listsReady.Add(ready); })); } catch (Exception) { }
            };
            v.HandleDestroyed += delegate(object gone, EventArgs e) { listsReady.Remove((ListView)gone); };
            return v;
        }

        // ---- building the window

        public ConfigForm(List<Entry> catalogue, List<string> installed, bool usTags)
        {
            CatalogueList = catalogue;
            Installed = new List<string>(installed);
            UsTags = usTags;
            foreach (Entry known in catalogue) { ByKey[known.Key] = known; }

            Text = "Modern Voices Config " + App.VersionText;
            try
            {
                string cog = Path.Combine(App.Installer, "manager.ico");
                Icon = File.Exists(cog) ? new Icon(cog) : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception) { }
            // (The first Font of a process: just after an install, Windows can take ~18 s over it once. The
            // installer's warm-up, Program.Warm, takes that wait: see there.)
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.None;
            // Sizes here are for a display at 100%; one scaled up (125%, 150%, ...) gets them scaled with its
            // text. The window never opens larger than the screen, and a tab that doesn't fit scrolls.
            scale = ScreenScale();
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(Px(600), area.Width), Math.Min(Px(400), area.Height));
            StartPosition = FormStartPosition.Manual;
            Bounds = WindowBounds(scale);
            Padding = new Padding(Px(8));
            boldFont = new Font(Font, FontStyle.Bold);
            // The lists' words are a size larger than the rest (and their tick boxes: see Boxes); the speakers' larger still.
            listFont = new Font("Segoe UI", 10f);
            listBold = new Font(listFont, FontStyle.Bold);
            speakerFont = new Font("Segoe UI", 12f);
            // The Voice manager's list larger still (0.18.16), and its speakers (Segoe MDL2 Assets, as Windows 10 has it).
            voiceListFont = new Font("Segoe UI", 12f);
            symbolFont = new Font("Segoe MDL2 Assets", 11f);
            HeadingFont = new Font("Segoe UI", 12f, FontStyle.Bold);
            SectionFont = new Font("Segoe UI", 11f, FontStyle.Bold);       // (0.26.8) Settings' Voices and Reader      // (the sections' headings, 0.18.22)
            StatusFont = new Font("Segoe UI", 11f);                       // (the message at the bottom: 11 pt since 0.18.22; 12 in 0.19.5 only)
            tips.AutoPopDelay = 20000;

            // The tabs: a button each and a page each (drawn by the program, so that they can be dark too).
            pageHost = new Panel();
            pageHost.Dock = DockStyle.Fill;
            Controls.Add(pageHost);
            // The strip across the top: the tabs' buttons at the left and, at the far right, the moon.
            // Under it, a gap (as there was between the tabs and the first list): together a header. The
            // pages, and their scroll bars, start below it. (0.12.6 drew a line at its foot; taken out in 0.12.7.)
            headerLine = new Panel();
            headerLine.Dock = DockStyle.Top; headerLine.Height = Math.Max(1, Px(1));     // (no longer drawn: it keeps the header's spacing)
            Controls.Add(headerLine);
            tabStrip = Line("auto", "fill", "auto", "auto", "auto", "auto", "auto");       // tabs, a stretch, Open Reader (0.19.7), Settings (0.24.4), Windows speech settings, About, the moon
            tabStrip.Dock = DockStyle.Top;
            tabStrip.Padding = new Padding(0, 0, 0, HeaderGap - headerLine.Height);
            Controls.Add(tabStrip);
            FlowLayoutPanel tabFlow = Flow();
            tabFlow.WrapContents = false;
            TabFlow = tabFlow;      // (its left: the lists' left edge, AlignEdges)
            tabStrip.Controls.Add(tabFlow, 0, 0);
            string[] titles = { "Voice Modifier", "Speed & Pauses", "Pronunciation", "Add/Remove Voices" };      // (the first was Voice Manager until 0.19.6)
            for (int i = 0; i < titles.Length; i++)
            {
                Panel tab = new Panel();
                tab.Dock = DockStyle.Fill; tab.AutoScroll = true; tab.Tag = "page"; tab.Visible = false;
                pageHost.Controls.Add(tab);
                Pages.Add(tab);
                Button tabButton = Btn(titles[i]);
                tabButton.FlatStyle = FlatStyle.Flat; tabButton.FlatAppearance.BorderSize = 1; tabButton.TabStop = false;
                tabButton.Margin = new Padding(0, 0, Px(2), 0);
                int index = i;
                tabButton.Click += delegate { ShowPage(index); };
                tabFlow.Controls.Add(tabButton);
                TabButtons.Add(tabButton);
            }
            // (0.24.4) Settings: a page of its own with no tab, opened by the cog in the header.
            {
                Panel settingsTab = new Panel();
                settingsTab.Dock = DockStyle.Fill; settingsTab.AutoScroll = true; settingsTab.Tag = "page"; settingsTab.Visible = false;
                pageHost.Controls.Add(settingsTab);
                Pages.Add(settingsTab);
            }

            // A moon to click (no button around it), in grey at the right of the strip, its right edge over the
            // right edge of the lists below (the pages' 6 px of padding): dark to light and back (the choice is
            // shared with the Reader).
            ThemeButton = Words("Dark", true);
            ThemeButton.Dock = DockStyle.None; ThemeButton.Anchor = AnchorStyles.Right; ThemeButton.Cursor = Cursors.Hand;
            ThemeButton.Margin = new Padding(Px(4), 0, Px(6), 0);
            Font moon = new Font("Segoe MDL2 Assets", 15f);
            if (moon.Name == "Segoe MDL2 Assets") { ThemeButton.Font = moon; ThemeButton.Text = "\uE708"; }      // Windows' own symbols
            tips.SetToolTip(ThemeButton, "Dark or light (here and in the Reader)");
            ThemeButton.Click += delegate { Theme.Choice = Theme.IsDark() ? "light" : "dark"; ApplyTheme(); };
            // About, left of the moon.
            // (Drawn by the program, in the moon's grey: a ring with a plain i in it, clearer than the font's.)
            AboutButton = HeaderIcon(DrawInfo);
            AboutButton.Margin = new Padding(Px(4), 0, Px(8), 0);
            tips.SetToolTip(AboutButton, "About Modern Voices, and the projects it is made from");
            AboutButton.Click += delegate { using (Form about = AboutWindow()) { about.ShowDialog(this); } };
            // Windows' speech settings (sapi.cpl), left of About: four panes, as Windows' own mark.
            SpeechButton = HeaderIcon(DrawPanes);
            SpeechButton.Margin = new Padding(Px(4), 0, Px(6), 0);
            tips.SetToolTip(SpeechButton, "Windows Speech Settings: Windows' own default voice and speech speed");
            SpeechButton.Click += delegate
            {
                try { Process.Start(Path.Combine(Environment.SystemDirectory, @"Speech\SpeechUX\sapi.cpl")); }
                catch (Exception e) { StatusLabel.Text = "Windows' speech settings did not open: " + e.Message; }
            };
            // (0.24.4, his ask) Settings: a cog as the Reader's (Windows' own symbol, the moon's size and grey),
            // left of Windows' speech settings, Open Reader moved left to make room. It opens the Settings
            // page; clicked there, back to the tab that was open.
            SettingsButton = Words("Settings", true);
            SettingsButton.Dock = DockStyle.None; SettingsButton.Anchor = AnchorStyles.Right; SettingsButton.Cursor = Cursors.Hand;
            SettingsButton.Margin = new Padding(Px(4), 0, Px(6), 0);
            Font cogFont = new Font("Segoe MDL2 Assets", 15f);
            if (cogFont.Name == "Segoe MDL2 Assets") { SettingsButton.Font = cogFont; SettingsButton.Text = ""; }
            tips.SetToolTip(SettingsButton, "Settings: the voice engine, and the Reader's options");
            SettingsButton.Click += delegate { ShowPage(PageIndex == SettingsPage ? lastTab : SettingsPage); };
            tabStrip.Controls.Add(ThemeButton, 6, 0);
            tabStrip.Controls.Add(AboutButton, 5, 0);
            tabStrip.Controls.Add(SpeechButton, 4, 0);
            tabStrip.Controls.Add(SettingsButton, 3, 0);
            // (0.19.7) Open Reader: up here, left of Windows' speech settings, a gap after the tabs (it was at
            // the bottom, beside Close, which has gone: the window's own X closes it, and Esc).
            ReaderButton = Btn("Open Reader");
            ReaderButton.Anchor = AnchorStyles.Right;
            ReaderButton.Margin = new Padding(Px(16), 0, Px(6), 0);
            tips.SetToolTip(ReaderButton, "Opens Modern Voices: Reader");
            ReaderButton.Click += delegate { OpenReader(); };
            tabStrip.Controls.Add(ReaderButton, 2, 0);
            // (The window is never narrower than its header needs, the selected tab's bold words included, and
            // a gap before the moon.)
            int headerNeeds = Px(24) + ThemeButton.PreferredSize.Width + ThemeButton.Margin.Horizontal + AboutButton.Width + AboutButton.Margin.Horizontal;
            foreach (Button tabButton in TabButtons)
            {
                Font plain = tabButton.Font;
                tabButton.Font = boldFont;
                headerNeeds += tabButton.PreferredSize.Width + tabButton.Margin.Horizontal;
                tabButton.Font = plain;
            }
            headerNeeds += SpeechButton.Width + SpeechButton.Margin.Horizontal + ReaderButton.PreferredSize.Width + ReaderButton.Margin.Horizontal;
            headerNeeds += SettingsButton.PreferredSize.Width + SettingsButton.Margin.Horizontal;
            headerNeeds += Padding.Horizontal + (Width - ClientSize.Width) + Px(4);
            MinimumSize = new Size(Math.Min(Math.Max(MinimumSize.Width, headerNeeds), area.Width), MinimumSize.Height);

            // The bottom of the window: progress while applying changes, what is happening; Apply changes and
            // Done (on Add or remove voices only), Open Reader and Close.
            TableLayoutPanel bottom = Line("fill", "auto", "auto");
            bottom.Dock = DockStyle.Bottom;
            bottom.RowStyles.Clear();
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(22)));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bottom.RowCount = 2;
            Progress = new ProgressBar();
            Progress.Dock = DockStyle.Fill; Progress.Visible = false;
            // (0.19.6) Higher, with room under it before the buttons (it was on their row's top).
            Progress.Margin = new Padding(3, 0, 3, Px(8));
            bottom.Controls.Add(Progress, 0, 0);
            bottom.SetColumnSpan(Progress, 3);
            StatusLabel = Words("", true);
            StatusLabel.Font = StatusFont;
            StatusLabel.MinimumSize = new Size(0, Px(34));
            // Each message stays a while (longer for a longer one), then fades away; not while changes are
            // being applied (its progress stays). Its left: the Voice manager's frames' line (AlignStatus).
            statusFade = new Timer();
            statusFade.Interval = 50;
            statusFade.Tick += StatusFadeTick;
            StatusLabel.TextChanged += delegate
            {
                if (!settingPreviewLine) { previewLine = false; }      // (another message takes the line's place)
                if (clearingStatus) { return; }
                statusFade.Stop();
                if (palette != null) { StatusLabel.ForeColor = palette.Muted; }
                if (StatusLabel.Text.Length == 0 || !StatusFades) { return; }
                statusShownAt = DateTime.UtcNow;
                statusStay = Math.Min(15000, 4000 + 60 * StatusLabel.Text.Length);
                statusFade.Start();
            };
            ApplyButton = Btn("Apply changes");
            CloseButton = Btn("Close");
            // Done (on Add or remove voices only): back to the Voice manager.
            DoneButton = Btn("Done");
            DoneButton.Visible = false;
            DoneButton.Click += delegate { if (!Busy) { ShowPage(0); } };
            bottom.Controls.Add(StatusLabel, 0, 1); bottom.Controls.Add(ApplyButton, 1, 1); bottom.Controls.Add(DoneButton, 2, 1);
            // (Close is no longer shown, 0.19.7: kept, greyed while changes are applied, for Esc.)
            Controls.Add(bottom);
            CloseButton.Click += delegate { Close(); };

            BuildVoiceManager(Pages[0]);
            BuildSpeedAndPauses(Pages[1]);
            BuildPronunciation(Pages[2]);
            BuildAddOrRemove(Pages[3]);
            BuildSettings(Pages[SettingsPage]);

            saveTimer = new Timer();
            saveTimer.Interval = 350;
            saveTimer.Tick += delegate { saveTimer.Stop(); SaveSettings(); };
            globalTimer = new Timer();
            globalTimer.Interval = 350;
            globalTimer.Tick += delegate { globalTimer.Stop(); SaveGlobalSettings(); };
            // Apply changes is greyed out while there is nothing to apply (looked at a few times a second:
            // ticks change in several places).
            applyTimer = new Timer();
            applyTimer.Interval = 300;
            applyTimer.Tick += delegate { UpdateApply(); };

            // The output volume is saved almost as it moves: it is heard while a voice is speaking.
            outputTimer = new Timer();
            outputTimer.Interval = 60;
            outputTimer.Tick += delegate { outputTimer.Stop(); SaveOutput(); };

            // Sliders save as they move (a moment after the last movement).
            foreach (Slider s in Sliders.Values)
            {
                s.Bar.Enabled = false;
                s.Bar.ValueChanged += delegate { UpdateSliderLabels(); if (!Filling) { saveTimer.Stop(); saveTimer.Start(); } };
            }
            SpeedBar.ValueChanged += GlobalBarMoved;
            foreach (Slider s in GlobalBars.Values) { s.Bar.ValueChanged += GlobalBarMoved; }
            WireHandleResets();

            UpdateWordList();
            ApplyButton.Click += delegate { Apply(); };
            // In front of whatever started it (else it can open behind, unseen).
            TopMost = true;
            Load += delegate { FitHeight(); };
            Shown += delegate { Activate(); TopMost = false; applyTimer.Start(); AlignStatus(); InsetPreview(); };
            Resize += delegate { if (IsHandleCreated) { AlignStatus(); } };
            FormClosing += WindowClosing;
            FormClosed += delegate { applyTimer.Stop(); };
            SetGlobalBars(Store.GetPauses(App.SettingsFile), Store.GetGlobalSpeed(App.SettingsFile));
            UpdateOutput();
            UpdateWindowsRate();
            UpdateAddLayout();
            UpdateInstalledList();
            UpdateSummary();
            UpdateApply();
            foreach (ListView view in new ListView[] { InstalledList, AddList, WordList })
            {
                DarkHeader(view);
                // The last column takes the width left over (so that no strip of plain heading shows beside it).
                foreach (ColumnHeader column in view.Columns) { columnWidths[column] = column.Width; }
                FillLast(view);
                view.Resize += ListResized;
            }
            // (The sort arrow in a heading, once Windows has made the list.)
            // (A list sorted before Windows made it is sorted again once it is made: after, not while Windows
            // makes it, when its rows are only half there. The Voice manager's first row is then the one
            // selected, as it would be.)
            foreach (ListView view in new ListView[] { InstalledList, AddList })
            {
                view.HandleCreated += delegate(object made, EventArgs e)
                {
                    ListView list = (ListView)made;
                    try { BeginInvoke((MethodInvoker)delegate { ListMade(list); }); } catch (Exception) { }
                };
            }
            ApplyTheme();
            // Windows' speed can be changed in its Speech settings, and the theme in the Reader, while the
            // window is open: looked at again whenever it comes to the front.
            // (0.20.9, his report) Nicknames given in the Reader while this window is open: looked for when it
            // comes to the front (0.20.10, his design: once, then, in place of every second), and the Voice
            // manager's list redrawn when they have changed.
            // (0.24.4) The Settings page's values too, if it is open: the Reader may have changed its own.
            Activated += delegate { UpdateWindowsRate(); UpdateOutput(); ApplyTheme(); CheckNicknames(); if (PageIndex == SettingsPage) { UpdateSettings(); } };
            ShowPage(InstalledList.Items.Count == 0 ? 3 : 0);
        }

        void ListMade(ListView list)
        {
            if (list.IsDisposed || !list.IsHandleCreated) { return; }
            RowSorter sorter = sorters[list];
            if (sorter.Column >= 0)
            {
                bool was = filtering;
                filtering = true;
                try { list.Sort(); } finally { filtering = was; }
                if (list == InstalledList) { ShowInstalledCells(); }
                if (list == InstalledList && firstMade.Add(list) && list.Items.Count > 0 && list.Items[0] != null && !list.Items[0].Selected)
                {
                    SelectInstalledId(null);
                }
            }
            ShowSortArrow(list);
        }

        // ---- the message at the bottom: its place, and how it fades
        public Palette Palette { get { return palette; } }
        public static bool StatusFades = true;      // (the build's test turns it off, but where it tries it)
        public const int StatusFadeMs = 1500;
        Timer statusFade;
        DateTime statusShownAt;
        int statusStay;
        bool clearingStatus;
        void StatusFadeTick(object sender, EventArgs e)
        {
            if (palette == null) { statusFade.Stop(); return; }
            if (Busy || previewLine) { statusShownAt = DateTime.UtcNow; StatusLabel.ForeColor = palette.Muted; return; }      // (kept while busy, or the preview's line)
            double past = (DateTime.UtcNow - statusShownAt).TotalMilliseconds - statusStay;
            if (past < 0) { return; }
            if (past >= StatusFadeMs)
            {
                statusFade.Stop();
                clearingStatus = true;
                try { StatusLabel.Text = ""; } finally { clearingStatus = false; }
                StatusLabel.ForeColor = palette.Muted;
                return;
            }
            // From its colour to the background's, a little each step.
            double f = past / StatusFadeMs;
            Color from = palette.Muted, to = StatusLabel.Parent != null ? StatusLabel.Parent.BackColor : palette.Back;
            StatusLabel.ForeColor = Color.FromArgb((int)(from.R + (to.R - from.R) * f), (int)(from.G + (to.G - from.G) * f), (int)(from.B + (to.B - from.B) * f));
        }
        // (For the build's test: the message's time to stay, made short.)
        public void StatusStayFor(int milliseconds) { statusStay = milliseconds; statusShownAt = DateTime.UtcNow; statusFade.Start(); }
        // The message's words start on the line of the Voice manager's frames; the first tab's left edge is
        // the lists' left edge.
        public void AlignStatus()
        {
            try
            {
                // "Preview says:" evened out between the default voice's line and the box, as measured (its row
                // can come out a little taller than the label).
                if (PreviewLabel != null && OutLine != null && PreviewBox != null)
                {
                    int buttonBottom = PointToClient(OutLine.PointToScreen(new Point(0, OutLine.Height))).Y;
                    int labelTop = PointToClient(PreviewLabel.PointToScreen(Point.Empty)).Y;
                    int labelBottom = labelTop + PreviewLabel.Height;
                    int boxTop = PointToClient(PreviewBox.PointToScreen(Point.Empty)).Y;
                    int off = (boxTop - labelBottom) - (labelTop - buttonBottom);
                    int top = PreviewRow.Margin.Top - off;
                    if (off != 0 && top >= 0) { PreviewRow.Margin = new Padding(PreviewRow.Margin.Left, top, PreviewRow.Margin.Right, PreviewRow.Margin.Bottom); }
                }
                if (TabFlow != null && voicePage != null && TabButtons.Count > 0)
                {
                    // (Where the lists start: Add or remove voices' list, and the Voice manager's up to 0.18.15.
                    // The Voice manager's is narrower now, its sides on the frames' lines.)
                    int listX = PointToClient(new Point(ListEdgeOnScreen(), 0)).X;
                    int tabX = PointToClient(TabButtons[0].PointToScreen(Point.Empty)).X;
                    int shift = TabFlow.Margin.Left + listX - tabX;
                    if (shift >= 0 && shift != TabFlow.Margin.Left) { TabFlow.Margin = new Padding(shift, TabFlow.Margin.Top, TabFlow.Margin.Right, TabFlow.Margin.Bottom); }
                }
                Control bar = StatusLabel.Parent;
                if (bar == null || SoundFrame == null || SoundFrame.Parent == null) { return; }
                int frameX = PointToClient(Pages[0].PointToScreen(Point.Empty)).X + SoundFrame.Parent.Padding.Left + SoundFrame.Margin.Left;
                int barX = PointToClient(bar.PointToScreen(Point.Empty)).X + bar.Padding.Left;
                // (A label's words start a little inside it: NameInset.)
                // (0.19.6) Its words start on the preview box's left edge (the frames' line), his ask.
                int left = Math.Max(0, frameX - barX - StatusInset);
                if (StatusLabel.Margin.Left != left) { StatusLabel.Margin = new Padding(left, StatusLabel.Margin.Top, StatusLabel.Margin.Right, StatusLabel.Margin.Bottom); }
            }
            catch (Exception) { }
        }

        void ListResized(object sender, EventArgs e)
        {
            ListView resized = sender as ListView;
            if (resized != null && resized.Columns.Count > 0) { FillLast(resized); }
        }

        // The columns as they stand, left to right.
        static List<ColumnHeader> ColumnOrder(ListView view)
        {
            List<ColumnHeader> order = new List<ColumnHeader>();
            foreach (ColumnHeader column in view.Columns) { order.Add(column); }
            order.Sort(delegate(ColumnHeader a, ColumnHeader b) { return a.DisplayIndex.CompareTo(b.DisplayIndex); });
            return order;
        }
        // The column at the right takes the width left over; one that was there before and has been dragged
        // elsewhere gets its own width back.
        void FillLast(ListView view)
        {
            List<ColumnHeader> order = ColumnOrder(view);
            if (order.Count == 0) { return; }
            ColumnHeader last = order[order.Count - 1], before;
            int width;
            if (filledColumn.TryGetValue(view, out before) && before != last && columnWidths.TryGetValue(before, out width)) { before.Width = width; }
            filledColumn[view] = last;
            last.Width = -2;
        }
        // The Voice manager's columns in the order they were left in last time, the speakers' first. An
        // order kept by 0.18.15 or before (it has Folder and On disk) is let go: the columns are as made.
        public void RestoreColumnOrder()
        {
            string[] names = ListLayout.Get("VoiceColumns").Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            List<ColumnHeader> wanted = new List<ColumnHeader>();
            foreach (string name in names)
            {
                foreach (ColumnHeader column in InstalledList.Columns)
                {
                    if (column.Index != IconColumn && column.Text == name && !wanted.Contains(column)) { wanted.Add(column); break; }
                }
            }
            if (wanted.Count != names.Length || wanted.Count != InstalledList.Columns.Count - 1) { return; }
            InstalledList.Columns[IconColumn].DisplayIndex = 0;
            int place = 1;
            foreach (ColumnHeader column in wanted) { column.DisplayIndex = place++; }
        }

        // The Voice manager list sorted by a column (that column again: the other way), kept for next time.
        public void SortInstalled(int column)
        {
            if (InstalledSorter.Column == column) { InstalledSorter.Down = !InstalledSorter.Down; }
            else { InstalledSorter.Column = column; InstalledSorter.Down = false; }
            ListLayout.Set("VoiceSort", InstalledSorter.Saved);
            string id = SelectedInstalledId();
            InstalledList.BeginUpdate();
            try { InstalledList.Sort(); ShowInstalledCells(); }
            finally { InstalledList.EndUpdate(); }
            ShowSortArrow(InstalledList);
            SelectInstalledId(id);
        }
        // Both lists as listed, unsorted (the build's test puts them back so).
        public void SortInstalledAsListed()
        {
            InstalledSorter.Column = -1; InstalledSorter.Down = false;
            ListLayout.Set("VoiceSort", "");
            string id = SelectedInstalledId();
            InstalledList.BeginUpdate();
            try { InstalledList.Sort(); ShowInstalledCells(); }
            finally { InstalledList.EndUpdate(); }
            ShowSortArrow(InstalledList);
            SelectInstalledId(id);
        }
        public void SortAddAsListed()
        {
            AddSorter.Column = -1; AddSorter.Down = false;
            ResortAdd();
        }
        public void FillLastColumn(ListView view) { FillLast(view); }

        // Add or remove voices' list sorted the same way (its "Show" box and ticks are as they were).
        public void SortAdd(int column)
        {
            if (AddSorter.Column == column) { AddSorter.Down = !AddSorter.Down; }
            else { AddSorter.Column = column; AddSorter.Down = false; }
            ResortAdd();
        }
        void ResortAdd()
        {
            ListLayout.Set("AddSort", AddSorter.Saved);
            ListViewItem selected = AddList.SelectedItems.Count > 0 ? AddList.SelectedItems[0] : null;
            Dictionary<ListViewItem, bool> ticks = new Dictionary<ListViewItem, bool>();
            foreach (ListViewItem item in VoiceItems) { ticks[item] = item.Checked; }
            filtering = true;
            AddList.BeginUpdate();
            try
            {
                AddList.Sort();
                foreach (ListViewItem item in VoiceItems) { if (item.Checked != ticks[item]) { item.Checked = ticks[item]; } }
            }
            finally { AddList.EndUpdate(); filtering = false; }
            if (selected != null && selected.ListView == AddList) { selected.EnsureVisible(); }
            ShowSortArrow(AddList);
        }
        void ShowSortArrow(ListView view)
        {
            RowSorter sorter;
            if (!sorters.TryGetValue(view, out sorter)) { return; }
            try { Native.SortArrows(view, sorter.Column, sorter.Down); } catch (Exception) { }
            if (view.IsHandleCreated && view.OwnerDraw) { view.Invalidate(); }
        }

        // What the Voice manager list sorts each column by.
        static IComparable InstalledKey(ListViewItem item, int column)
        {
            InstalledRow row = (InstalledRow)item.Tag;
            switch (column)
            {
                case VoiceColumn: return row.Voice;
                case SpeakerColumn: return row.Speaker ?? "";
                case NickColumn: return row.Nick;
                case AccentColumn: return row.Accent;
                case GenderColumn: return row.Gender;
                case SizeColumn: return row.SizeMb;
                case DefaultColumn: return row.IsDefault ? 0 : 1;      // (the default first)
                default: return row.Order;
            }
        }
        // And Add or remove voices' list.
        static IComparable AddKey(ListViewItem item, int column)
        {
            Entry v = (Entry)item.Tag;
            switch (column)
            {
                case 0: return v.Display;
                case 1: return Math.Max(1, v.SpeakerNames.Count);
                case 2: return v.Accent;
                case 3: return v.Quality == "high" ? 1 : 0;      // (medium, then high)
                case 4: return v.SizeMb;
                case 5: return VoiceLicences.Rank(v.Key);      // (as the groups are listed: public domain first)
                default: return v.Key;
            }
        }

        // The Voice manager's cells. Every row names its voice (0.19.5, his ask: a voice of several speakers
        // used to name itself on its first row only while its rows stood together). Its size, one file for
        // all its speakers, is still shown once while they stand together (as installed, or sorted by voice).
        void ShowInstalledCells()
        {
            bool grouped = InstalledSorter.Column < 0 || InstalledSorter.Column == VoiceColumn;
            foreach (ListViewItem item in InstalledList.Items)
            {
                InstalledRow row = (InstalledRow)item.Tag;
                bool all = row.First || !grouped;
                SetCell(item, VoiceColumn, row.Voice);
                SetCell(item, SizeColumn, all ? row.SizeMb + " MB" : "");
            }
        }
        static void SetCell(ListViewItem item, int column, string text)
        {
            if (item.SubItems[column].Text != text) { item.SubItems[column].Text = text; }
        }

        // ---- the Voice manager list's right-click menu

        void BuildVoiceMenu()
        {
            VoiceMenu = new ContextMenuStrip();
            MenuNickname = new ToolStripMenuItem("Set nickname");
            MenuGender = new ToolStripMenuItem("Set gender");
            MenuFemale = new ToolStripMenuItem("Female");
            MenuMale = new ToolStripMenuItem("Male");
            MenuGender.DropDownItems.Add(MenuFemale); MenuGender.DropDownItems.Add(MenuMale);
            MenuGender.ToolTipText = "Click the ticked one again to leave both blank.";
            MenuOverride = new ToolStripMenuItem("Override defaults");
            MenuOverride.ToolTipText = "Override pauses and variation for the selected voice";
            MenuDefault = new ToolStripMenuItem("Make default voice");
            MenuFolder = new ToolStripMenuItem("Open file location");
            MenuFolder.ToolTipText = "Opens the voice's folder in File Explorer.";
            MenuRemove = new ToolStripMenuItem("Remove voice");
            MenuRemove.ToolTipText = "Uninstalls the selected speaker.";
            VoiceMenu.Items.Add(MenuNickname); VoiceMenu.Items.Add(MenuGender); VoiceMenu.Items.Add(MenuOverride); VoiceMenu.Items.Add(MenuDefault);
            VoiceMenu.Items.Add(MenuFolder);
            VoiceMenu.Items.Add(new ToolStripSeparator());
            VoiceMenu.Items.Add(MenuRemove);
            VoiceMenu.ShowItemToolTips = true;
            MenuGender.DropDown.ShowItemToolTips = true;
            InstalledList.ContextMenuStrip = VoiceMenu;
            // A right click selects the row under the pointer (Windows does), and the menu is its voice's.
            VoiceMenu.Opening += delegate(object sender, CancelEventArgs e)
            {
                if (Busy || InstalledList.SelectedItems.Count == 0) { e.Cancel = true; return; }
                if (CurrentInstalled != InstalledList.SelectedItems[0].Tag) { UpdateInstalled(); }
                UpdateVoiceMenu();
            };
            // (After the menu has closed: it gives the focus back to the list as it goes.)
            MenuNickname.Click += delegate { BeginInvoke((MethodInvoker)delegate { BeginNickEdit(); }); };
            MenuFolder.Click += delegate { OpenVoiceFolder(); };
            MenuFemale.Click += delegate { SetGender(MenuFemale.Checked ? "" : "Female"); };
            MenuMale.Click += delegate { SetGender(MenuMale.Checked ? "" : "Male"); };
            MenuOverride.Click += delegate
            {
                if (!OwnBox.Enabled) { return; }
                OwnBox.Checked = !OwnBox.Checked;
                if (OwnBox.Checked) { BeginInvoke((MethodInvoker)delegate { Pages[0].ScrollControlIntoView(PauseFrame); }); }
            };
            MenuDefault.Click += delegate { SetDefaultVoice(); };
            // (After the menu has closed: the question is a window of its own.)
            MenuRemove.Click += delegate { BeginInvoke((MethodInvoker)delegate { RemoveSelectedVoice(); }); };
        }
        // The menu's ticks: the selected voice's gender, override and whether it is the default.
        public void UpdateVoiceMenu()
        {
            InstalledRow row = CurrentInstalled;
            bool on = row != null;
            CurrentVoice voice = GetCurrentVoice();
            string gender = voice != null ? Voices.Gender(voice.Id) : "";
            MenuNickname.Enabled = on && row.Entry != null;
            MenuGender.Enabled = on;
            MenuFemale.Checked = gender == "Female"; MenuMale.Checked = gender == "Male";
            MenuOverride.Enabled = on && OwnBox.Enabled;
            MenuOverride.Checked = on && OwnBox.Checked;
            bool isDefault = voice != null && string.Equals(Voices.DefaultToken, voice.Token, StringComparison.OrdinalIgnoreCase);
            MenuDefault.Checked = isDefault;
            MenuDefault.Enabled = on && !isDefault;
            MenuFolder.Enabled = on && Directory.Exists(row.Dir);
            MenuRemove.Enabled = on && voice != null && !Busy;
        }
        void ThemeMenu()
        {
            if (VoiceMenu == null) { return; }
            ToolStripRenderer look = palette.Dark ? (ToolStripRenderer)new DarkMenuLook(palette) : new ToolStripProfessionalRenderer();
            VoiceMenu.Renderer = look;
            MenuGender.DropDown.Renderer = look;
            VoiceMenu.Font = Font;
            MenuGender.DropDown.Font = Font;
            if (WordVoices != null)
            {
                WordVoices.Menu.Renderer = palette.Dark ? (ToolStripRenderer)new DarkMenuLook(palette) : new ToolStripProfessionalRenderer();
                WordVoices.Menu.Font = Font;
                WordVoices.DotColour = palette.Text;
            }
        }

        // Gives the selected row's voice a gender where Windows lists it: "Female", "Male" or "" (neither).
        // Programs that choose a voice by gender go by it. The administrator's to do (see Elevate).
        public void SetGender(string gender)
        {
            CurrentVoice voice = GetCurrentVoice();
            if (voice == null) { return; }
            if (Voices.Gender(voice.Id) == gender) { return; }
            if (!Elevate()) { return; }
            try
            {
                Answer answer = Elevated.Ask("gender " + B64.To(voice.Id) + " " + B64.To(gender), null);
                if (answer.Code != 0) { throw new InvalidOperationException(answer.Message ?? "it was refused."); }
            }
            catch (Exception e) { MessageBox.Show(this, "Could not set the voice's gender: " + e.Message, App.Name); return; }
            UpdateInstalledList();
            SelectInstalledId(voice.Id);
            StatusLabel.Text = voice.Voice + (gender.Length > 0 ? " is now " + gender.ToLowerInvariant() + " to Windows." : " has no gender given to Windows now.") +
                " Restart programs that were open to see it.";
        }

        TableLayoutPanel voicePage;
        int previewTextTop;
        public void InsetPreview() { if (PreviewBox != null) { Native.TextInset(PreviewBox, previewTextTop, 4); } }      // (left 4: where Windows had the words before)
        // (For the build's test: where the preview box's words start, from its top, as Windows has it now.)
        public int PreviewTextTop() { return Native.TextTop(PreviewBox); }
        public int PreviewTextTopWanted { get { return previewTextTop; } }
        // The gap under the tabs (the header's foot), as it has been since 0.12.6.
        public int HeaderGap { get { return Px(6) + 3; } }
        // Where the lists' left edges are in their pages (Add or remove voices'; the first tab starts there).
        public int ListEdge { get { return voicePage != null ? voicePage.Padding.Left + 3 : 0; } }
        // (Inside a list's border, where its rows start: the first tab's left edge.)
        public int ListEdgeOnScreen() { return voicePage.PointToScreen(Point.Empty).X + ListEdge + SystemInformation.Border3DSize.Width; }

        void BuildVoiceManager(Panel tab)
        {
            TableLayoutPanel page = Rows(tab);
            voicePage = page;
            // (The list's top is the page's top, right under the header's line, where the page's scroll bar starts.)
            page.Padding = new Padding(Px(6), 0, Px(6), Px(6));
            InstalledList = NewList(false);
            InstalledList.Font = voiceListFont;
            // (Three times the header's gap under the tabs: twice that again above the list. Its sides: the
            // frames' lines, once they are made.)
            InstalledList.Margin = new Padding(3, HeaderGap * 2, 3, 3);
            InstalledList.Height = Px(240);
            InstalledList.MinimumSize = new Size(0, Px(240));
            // Each column as wide as given, or as its heading needs at this size.
            // (Kept tight, so that the columns fit the list's width with a scroll bar beside them, at the
            // window's usual width; Size, the last, takes what is left.)
            int[] widths = { Px(30), Px(172), Px(60), Px(115), Px(60), Px(90), Px(80), Px(60) };
            // (0.19.7) "Default" (was "Windows default") needs far less room: the room it gave up goes to
            // Speaker, Nickname and Accent, a third each.
            int defaultWas = TextRenderer.MeasureText("Windows default", voiceListFont).Width + Px(10);
            widths[DefaultColumn] = TextRenderer.MeasureText(InstalledHeadings[DefaultColumn], voiceListFont).Width + Px(16);
            int freed = Math.Max(0, defaultWas - widths[DefaultColumn]);
            widths[SpeakerColumn] += freed / 3; widths[NickColumn] += freed / 3; widths[AccentColumn] += freed - 2 * (freed / 3);
            // (0.18.22) Nickname as wide as "Add nickname" needs, in full; Accent gives up the room (down to
            // what its heading needs), so the rest stay as they were.
            int hintNeeds = TextRenderer.MeasureText(NickHint, voiceListFont).Width + Px(12);
            if (hintNeeds > widths[NickColumn])
            {
                int accentNeeds = TextRenderer.MeasureText(InstalledHeadings[AccentColumn], voiceListFont).Width + Px(10);
                int taken = Math.Min(hintNeeds - widths[NickColumn], Math.Max(0, widths[AccentColumn] - accentNeeds));
                widths[NickColumn] = hintNeeds; widths[AccentColumn] -= taken;
            }
            // (0.20.4, his ask) Voice wide enough for "Northern English Male" in full; Speaker, Nickname and
            // Size give up the room, a share each, none below what it needs ("Add nickname" stays whole).
            int voiceNeeds = TextRenderer.MeasureText(LongVoiceName, voiceListFont).Width + Px(14);
            if (voiceNeeds > widths[VoiceColumn])
            {
                int[] givers = { SpeakerColumn, NickColumn, SizeColumn };
                int[] floors = {
                    Math.Max(TextRenderer.MeasureText(InstalledHeadings[SpeakerColumn], voiceListFont).Width, TextRenderer.MeasureText("p999", voiceListFont).Width) + Px(14),
                    hintNeeds,
                    Math.Max(TextRenderer.MeasureText(InstalledHeadings[SizeColumn], voiceListFont).Width, TextRenderer.MeasureText("999 MB", voiceListFont).Width) + Px(14) };
                int wanted = voiceNeeds - widths[VoiceColumn];
                for (int round = 0; round < 3 && wanted > 0; round++)
                {
                    int left = 0;
                    for (int g = 0; g < givers.Length; g++) { if (widths[givers[g]] > floors[g]) { left++; } }
                    if (left == 0) { break; }
                    int share = Math.Max(1, (wanted + left - 1) / left);
                    for (int g = 0; g < givers.Length && wanted > 0; g++)
                    {
                        int give = Math.Min(Math.Min(share, wanted), Math.Max(0, widths[givers[g]] - floors[g]));
                        widths[givers[g]] -= give; widths[VoiceColumn] += give; wanted -= give;
                    }
                }
            }
            for (int c = 0; c < InstalledHeadings.Length; c++)
            {
                int needs = c == IconColumn ? 0 : TextRenderer.MeasureText(InstalledHeadings[c], voiceListFont).Width + Px(10);
                InstalledList.Columns.Add(InstalledHeadings[c], Math.Max(widths[c], needs));
            }
            InstalledList.Columns[IconColumn].TextAlign = HorizontalAlignment.Center;
            InstalledList.Columns[SpeakerColumn].TextAlign = HorizontalAlignment.Center;
            InstalledList.Columns[DefaultColumn].TextAlign = HorizontalAlignment.Center;
            // (0.19.7) Nickname, Gender, Accent and Size centred too, headings and all.
            foreach (int centred in new int[] { NickColumn, GenderColumn, AccentColumn, SizeColumn }) { InstalledList.Columns[centred].TextAlign = HorizontalAlignment.Center; }
            Row(page, InstalledList);
            // Its columns can be dragged into another order (kept for next time), and it sorts by the column
            // whose heading is clicked (clicked again, the other way; kept too). The speakers' column stays
            // at the far left, as wide as it is, and doesn't sort.
            InstalledList.AllowColumnReorder = true;
            InstalledSorter = new RowSorter();
            InstalledSorter.Names = InstalledHeadings;
            InstalledSorter.Key = InstalledKey;
            InstalledSorter.Order = delegate(ListViewItem item) { return ((InstalledRow)item.Tag).Order; };
            InstalledSorter.Saved = ListLayout.Get("VoiceSort");
            if (InstalledSorter.Column == IconColumn) { InstalledSorter.Column = -1; }
            sorters[InstalledList] = InstalledSorter;
            InstalledList.ListViewItemSorter = InstalledSorter;
            RestoreColumnOrder();
            InstalledList.ColumnClick += delegate(object sender, ColumnClickEventArgs e) { if (e.Column != IconColumn) { SortInstalled(e.Column); } };
            InstalledList.ColumnReordered += delegate(object sender, ColumnReorderedEventArgs e)
            {
                if (e.Header.Index == IconColumn || e.NewDisplayIndex == 0) { e.Cancel = true; return; }
                // (Raised before the columns move: the new order is worked out from where this one goes.)
                List<ColumnHeader> order = ColumnOrder(InstalledList);
                order.Remove(e.Header);
                order.Insert(Math.Max(0, Math.Min(order.Count, e.NewDisplayIndex)), e.Header);
                List<string> names = new List<string>();
                foreach (ColumnHeader column in order) { if (column.Index != IconColumn) { names.Add(column.Text); } }
                ListLayout.Set("VoiceColumns", string.Join("|", names.ToArray()));
                BeginInvoke((MethodInvoker)delegate { FillLast(InstalledList); });
            };
            InstalledList.ColumnWidthChanging += delegate(object sender, ColumnWidthChangingEventArgs e)
            {
                if (e.ColumnIndex == IconColumn) { e.Cancel = true; e.NewWidth = InstalledList.Columns[IconColumn].Width; }
            };
            // A row's speaker plays it, its dot makes it Windows' default voice, and its nickname is typed in
            // its cell (see the list's mouse and keys).
            InstalledList.MouseClick += InstalledClicked;
            InstalledList.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                ListViewHitTestInfo hit = InstalledList.HitTest(e.Location);
                if (e.Button != MouseButtons.Left || hit.Item == null) { return; }
                RowDoubleClicked(hit.Item, ColumnAt(InstalledList, hit.Item, e.X));
            };
            InstalledList.MouseMove += InstalledPointer;
            InstalledList.MouseLeave += delegate { InstalledList.Cursor = Cursors.Default; pointerCell = -1; listTip = ""; HideListTip(); };
            // (A click hides the tip; the next movement, even in the same cell, shows it again: its words may
            // have changed, a play button now a stop.)
            InstalledList.MouseDown += delegate { listTip = ""; HideListTip(); };
            InstalledList.MouseUp += delegate { pointerCell = -1; };
            InstalledList.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F2) { e.Handled = true; BeginNickEdit(); }
                else if (e.KeyCode == Keys.Enter && InstalledList.SelectedItems.Count > 0) { e.Handled = true; e.SuppressKeyPress = true; PlayRow(InstalledList.SelectedItems[0]); }
            };
            // (Enter is the list's, not the window's.)
            InstalledList.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e) { if (e.KeyCode == Keys.Enter) { e.IsInputKey = true; } };
            // (Selected rows are drawn in the selection's colour while the list has the focus, grey without.)
            InstalledList.GotFocus += delegate { InstalledList.Invalidate(); };
            InstalledList.LostFocus += delegate { InstalledList.Invalidate(); };
            BuildNickEditor();
            BuildVoiceMenu();


            // "Preview says:" where it was, and under it the box, as wide as the sections' frames below (its
            // sides on their lines, set once they are made), four lines showing.
            TableLayoutPanel previewLine = Line("auto", "fill");
            Label previewLabel = Words("Preview says");
            previewLabel.Dock = DockStyle.None; previewLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            PreviewBox = new TextBox();
            // Several lines (Enter starts a new one: a paragraph pause), four showing, in larger words (0.18.16).
            PreviewBox.Font = new Font("Segoe UI", 11f);
            int fourLines = PreviewBox.Font.Height * 4 + Px(18);
            PreviewBox.Multiline = true; PreviewBox.AcceptsReturn = true; PreviewBox.WordWrap = true; PreviewBox.ScrollBars = ScrollBars.Vertical;
            PreviewBox.Text = App.PreviewText; PreviewBox.Dock = DockStyle.Fill;
            // (0.18.19) A small gap above the words, inside the box (four lines still showing).
            int textTop = Px(5);
            fourLines += textTop;
            PreviewBox.MinimumSize = new Size(0, fourLines);
            PreviewBox.Height = fourLines;
            previewTextTop = textTop;
            // (Windows puts the words' area back on a resize, a font or a theme change: it is set again after
            // each, and once the window is up.)
            PreviewBox.HandleCreated += delegate { InsetPreview(); try { BeginInvoke((MethodInvoker)InsetPreview); } catch (Exception) { } };
            PreviewBox.Resize += delegate { InsetPreview(); };
            PreviewBox.FontChanged += delegate { InsetPreview(); };
            PreviewBox.VisibleChanged += delegate { InsetPreview(); };
            previewLine.Controls.Add(previewLabel, 0, 0);
            // The label half-way between the default voice's line above and the box below: the room there
            // was (0.18.8), shared out the same above it as below.
            int room = 3 + Px(9) + 3 + 3 + Px(4);
            previewGap = room / 2;
            previewLabel.Margin = new Padding(previewLabel.Margin.Left, 0, previewLabel.Margin.Right, 0);
            previewLine.Margin = new Padding(previewLine.Margin.Left, previewGap, previewLine.Margin.Right, 0);
            PreviewLabel = previewLabel;
            // (The sliders' names start where the box did, beside the label, up to 0.18.7: the same column,
            // measured without the colon, so that they stay where they are; and measured here, the label
            // in the window, in its font.)
            previewColumn = previewLabel.PreferredSize.Width + previewLabel.Margin.Horizontal;
            previewLabel.Text = "Preview says:";
            // (A label's words start a little inside it: the sections are set that much to the left, so
            // that the words themselves, not their labels, start at the preview box's edge.)
            // (3 px at 100%, seen in the pictures: it grows with the text. Measuring it with TextRenderer gave 0.)
            NameInset = Math.Max(1, (int)Math.Round(Font.Height / 5.0));
            int sectionLeft = previewColumn - NameInset;
            labelColumn = 0;
            foreach (string sliderName in new string[] { "Amplify", "Boost", "Dictation speed", "Pitch", "Sentence pause", "Comma pause", "Paragraph gap", "Expression", "Rhythm" })
            {
                labelColumn = Math.Max(labelColumn, TextRenderer.MeasureText(sliderName, Font).Width);
            }
            labelColumn += 6 + Px(10);
            valueColumn = Px(146);

            // Windows' default voice, in a box of its own; beside it the output volume, for every voice. Under
            // the list since 0.18.16's next build, the value's right edge on the list's (the frames' line).
            TableLayoutPanel outLine = Line("auto", "auto", "fill", "auto");
            OutLine = outLine;
            outLine.ColumnStyles[3] = new ColumnStyle(SizeType.Absolute, TextRenderer.MeasureText("100%", Font).Width + Px(8));
            outLine.Margin = new Padding(0, Px(12), 0, 0);      // (its right: the frames' line, once they are made)
            FlowLayoutPanel defaultBox = Flow();
            defaultBox.WrapContents = false; defaultBox.Dock = DockStyle.None; defaultBox.Anchor = AnchorStyles.Left; defaultBox.Tag = "box";
            defaultBox.Padding = new Padding(Px(8), Px(5), Px(8), Px(5));
            defaultBox.Margin = new Padding(3, 0, Px(18), 0);      // (its left: the frames' line, once they are made)
            DefaultBox = defaultBox;
            defaultBox.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (palette == null) { return; }
                using (Pen edge = new Pen(palette.Border)) { e.Graphics.DrawRectangle(edge, 0, 0, defaultBox.Width - 1, defaultBox.Height - 1); }
            };
            defaultBox.Resize += delegate { defaultBox.Invalidate(); };
            Label defaultCaption = Beside("Windows default voice");
            defaultCaption.ForeColor = Color.DimGray; defaultCaption.Tag = "muted";
            // (Larger since 0.18.19; the output slider beside it is that much shorter.)
            defaultCaption.Font = new Font("Segoe UI", 11f);
            DefaultLabel = Beside("");
            DefaultLabel.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            DefaultCaption = defaultCaption;
            defaultBox.Controls.Add(defaultCaption); defaultBox.Controls.Add(DefaultLabel);
            Label outputIcon = Beside("Output volume");
            Font symbols = new Font("Segoe MDL2 Assets", 13f);
            bool hasSymbols = symbols.Name == "Segoe MDL2 Assets";
            if (hasSymbols) { outputIcon.Font = symbols; outputIcon.Text = "\uE767"; }      // a speaker
            // The speaker mutes the output volume, and clicked again puts it back as it was.
            outputIcon.Cursor = Cursors.Hand;
            MuteIcon = outputIcon;
            outputIcon.Click += delegate { ToggleMute(); };
            OutputBar = new TrackBar();
            OutputBar.Maximum = 100; OutputBar.Minimum = 0; OutputBar.SmallChange = 5; OutputBar.LargeChange = 10; OutputBar.TickFrequency = 10;
            OutputBar.Value = 100;
            OutputBar.Dock = DockStyle.Fill;
            OutputBar.Margin = new Padding(0);
            Lower(OutputBar);
            OutputBar.MouseWheel += SliderWheel;
            OutputValue = Beside("100%");
            OutputValue.Anchor = AnchorStyles.Right; OutputValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            OutputValue.Margin = new Padding(0, OutputValue.Margin.Top, 0, OutputValue.Margin.Bottom);
            string outputTip = "The volume of all these voices, in every program. It changes straight away, even mid-sentence.";
            tips.SetToolTip(outputIcon, "Mute or unmute all these voices");
            tips.SetToolTip(OutputBar, outputTip);
            outLine.Controls.Add(defaultBox, 0, 0); outLine.Controls.Add(outputIcon, 1, 0); outLine.Controls.Add(OutputBar, 2, 0); outLine.Controls.Add(OutputValue, 3, 0);
            Row(page, outLine);
            // Then "Preview says:" and the box.
            Row(page, previewLine);
            // (0.25.1, his ask) The box a little narrower, its right edge where the output volume's track ends; in
            // the room that leaves, three square buttons, one above the other, their tops and bottoms on the box's,
            // their right edges on the frames' line. (0.26.7, his ask: no more pausing, which slowed the preview's start)
            // Up arrow: the voice above in the list; Play/Stop; down arrow: the voice below (as the arrow keys in the list).
            PreviewRow = Line("fill", "auto");
            PreviewBox.Margin = new Padding(0, 0, Px(24), 0);
            PreviewButtons = new Panel();
            PreviewButtons.Margin = new Padding(0); PreviewButtons.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            PreviewUp = SquareButton("\uE74A", "Up", "Select the voice above in the list");
            PreviewPlay = SquareButton("\uE768", "Play", "Play the preview with the selected voice (press again to stop)");
            PreviewDown = SquareButton("\uE74B", "Down", "Select the voice below in the list");
            PreviewButtons.Controls.Add(PreviewUp); PreviewButtons.Controls.Add(PreviewPlay); PreviewButtons.Controls.Add(PreviewDown);
            PreviewUp.Click += delegate { StepInstalled(-1); };
            PreviewPlay.Click += delegate { PlayOrStopPreview(); };
            // (0.26.8, his ask) Drawn as the Reader's: a green triangle, a red square while it speaks.
            if (PreviewPlay.Tag == null)
            {
                PreviewPlay.Text = "";
                PreviewPlay.Paint += delegate(object sender, PaintEventArgs e) { DrawSpeaker(e.Graphics, PreviewPlay.ClientRectangle, PreviewTalking, PreviewTalking ? StopRed : PlayGreen); };
            }
            PreviewDown.Click += delegate { StepInstalled(1); };
            PreviewRow.Controls.Add(PreviewBox, 0, 0); PreviewRow.Controls.Add(PreviewButtons, 1, 0);
            EventHandler placeButtons = delegate { PlacePreviewButtons(); };
            PreviewBox.SizeChanged += placeButtons; PreviewBox.LocationChanged += placeButtons; PreviewBox.VisibleChanged += placeButtons;
            OutputBar.SizeChanged += placeButtons; OutputBar.LocationChanged += placeButtons;
            Row(page, PreviewRow);
            OutputBar.ValueChanged += delegate
            {
                OutputValue.Text = OutputBar.Value + "%";      // (0%: the speaker shows it is muted)
                ShowMute();
                if (!Filling) { outputTimer.Stop(); outputTimer.Start(); }
            };

            // How the selected voice sounds: a framed section, in the middle of the window.
            TableLayoutPanel soundLine = Line("auto", "auto", "fill");
            SoundLabel = Words("Select a voice above to set how it sounds.", false, true);
            SoundLabel.Dock = DockStyle.None; SoundLabel.Anchor = AnchorStyles.Left;
            SoundLabel.Font = HeadingFont;      // (larger since 0.18.22, "Modify X")
            ResetButton = Btn("Reset");
            ResetButton.Enabled = false;
            // (Its column follows the heading's words, so the larger heading moves it right; a little more room too.)
            ResetButton.Margin = new Padding(Px(16), ResetButton.Margin.Top, ResetButton.Margin.Right, ResetButton.Margin.Bottom);
            soundLine.Controls.Add(SoundLabel, 0, 0); soundLine.Controls.Add(ResetButton, 1, 0);
            TableLayoutPanel soundGrid = Line("auto", "fill", "auto");
            // (Named Amplify since 0.18.9; still "Volume" in Sliders, and peak in the voice's file.)
            // (0.19.9, his order: Dictation speed, Boost, Amplify.)
            Sliders["Speed"] = AddSlider(soundGrid, "Dictation speed", 25, 200, 1, 5, 25, true);
            // (0.25.0, his ask) Pitch, under Dictation speed: in half semitones (the bar's value is twice the semitones).
            Sliders["Pitch"] = AddSlider(soundGrid, "Pitch", -(int)(Store.PitchLimit * 2), (int)(Store.PitchLimit * 2), 1, 2, 2, true);
            Sliders["Boost"] = AddSlider(soundGrid, "Boost", 10, (int)(App.MaxBoost * 10), 1, 5, 5, true);
            Sliders["Volume"] = AddSlider(soundGrid, "Amplify", 0, (int)(Store.MaxPeak * 100), 10, 10, 10, true);
            // (What each does is said when the pointer rests on the slider or its name.)
            Describe(Sliders["Volume"], "Makes this voice louder: its loudest moments are raised to this level (MAX: as loud as speech goes). Off leaves it as Piper made it.");
            Describe(Sliders["Boost"], "Makes the voice's quieter parts louder.");
            Describe(Sliders["Speed"], "Makes this voice faster or slower than the others.\r\nThe speed for all voices is on the Speed & Pauses tab.");
            Describe(Sliders["Pitch"], "Makes this voice higher or lower, without changing its speed.\r\nEach step is half a semitone (a semitone is one note on a piano). " +
                "Large changes can make a voice sound less natural.");
            SoundFrame = Frame();
            FrameSliders(SoundFrame, soundGrid, sectionLeft, 0);
            Row(SoundFrame, soundLine);
            Row(SoundFrame, soundGrid);
            Row(page, SoundFrame);

            // Its own pauses: a framed section too, with room above it. (0.19.15) And its own Voice variation, in
            // place of the one for all voices (not added on); a speaker its own too: the engine then loads
            // another copy of the model (~75 MB, while in use) for each amount in use at once.
            OwnBox = new CheckBox();
            OwnBox.Text = "Override pauses and variation for the selected voice";
            OwnBox.AutoSize = true; OwnBox.Enabled = false; OwnBox.Checked = false;
            OwnBox.Margin = new Padding(3 + NameInset, 3, 3, 3);      // (its box, not its words, starts at that edge)
            gapGrid = Line("auto", "fill", "auto");
            // (0.19.13) + or - ms on the pauses for all voices (Speed & Pauses), 0 in the middle.
            Sliders["Sentence gap"] = AddSlider(gapGrid, "Sentence pause", -Store.SentenceOffsetLimit, Store.SentenceOffsetLimit, 10, 10, 250, true);
            Sliders["Comma gap"] = AddSlider(gapGrid, "Comma pause", -Store.CommaOffsetLimit, Store.CommaOffsetLimit, 10, 10, 250, true);
            Sliders["Paragraph gap"] = AddSlider(gapGrid, "Paragraph gap", -Store.ParagraphOffsetLimit, Store.ParagraphOffsetLimit, 10, 10, 250, true);
            // (0.19.14, his ask) They move in steps of 10 ms only: arrow keys, Page Up/Down and a click on the
            // track move 10; a drag snaps to the nearest 10.
            foreach (string k in GapKeys) { SnapToTens(Sliders[k].Bar); }
            Describe(Sliders["Sentence gap"], "Longer or shorter than the sentence pause for all voices, for this voice.");
            Describe(Sliders["Comma gap"], "Longer or shorter than the comma pause for all voices, for this voice.");
            Describe(Sliders["Paragraph gap"], "Longer or shorter than the paragraph gap for all voices, for this voice.");
            // (0.22.0) Its own Rhythm and Expression (0.22.1: Rhythm first), in place of those for all voices.
            Sliders["Own rhythm"] = AddSlider(gapGrid, "Rhythm", 0, Store.VariationLimit, 5, 5, 25, true);
            Describe(Sliders["Own rhythm"], "How much this voice varies its timing each time it speaks, in place of the Rhythm for all voices.\r\n" +
                "Preview uses it straight away. Programs that already have the voice open use it after you restart them.");
            Sliders["Own expression"] = AddSlider(gapGrid, "Expression", 0, Store.VariationLimit, 5, 5, 25, true);
            Describe(Sliders["Own expression"], "How much this voice varies its tone each time it speaks, in place of the Expression for all voices.\r\n" +
                "Preview uses it straight away. Programs that already have the voice open use it after you restart them.");
            foreach (string p in Store.Parts)
            {
                string part = p;
                TrackBar own = Sliders[OwnKey(part)].Bar;
                own.ValueChanged += delegate
                {
                    int snapped = Math.Max(0, Math.Min(Store.VariationLimit, (int)(Math.Round(own.Value / 5.0, MidpointRounding.AwayFromZero) * 5)));
                    if (own.Value != snapped) { own.Value = snapped; }
                    if (!Filling) { variationMoved[part] = true; }
                };
            }
            PauseFrame = Frame();
            FrameSliders(PauseFrame, gapGrid, sectionLeft, Px(16));
            // The default voice's box starts where the frames' lines do; the speaker and the output volume
            // slider move with it (the slider still ends where the sliders below end).
            DefaultBox.Margin = new Padding(PauseFrame.Margin.Left, 0, DefaultBox.Margin.Right, 0);
            // The list and the preview box too, both sides on the frames' lines (the list since 0.18.16).
            InstalledList.Margin = new Padding(PauseFrame.Margin.Left, InstalledList.Margin.Top, PauseFrame.Margin.Right, InstalledList.Margin.Bottom);
            OutLine.Margin = new Padding(0, OutLine.Margin.Top, PauseFrame.Margin.Right, 0);
            // "Preview says:" starts where the box does (its words, NameInset inside the label, on the box's edge).
            previewLabel.Margin = new Padding(Math.Max(0, PauseFrame.Margin.Left - NameInset - previewLine.Margin.Left), 0, previewLabel.Margin.Right, 0);
            PreviewRow.Margin = new Padding(PauseFrame.Margin.Left, room - previewGap, PauseFrame.Margin.Right, Px(16));      // (room under it, before the frames: 0.18.17)
            Row(PauseFrame, OwnBox);
            Row(PauseFrame, gapGrid);
            Row(page, PauseFrame);
            // Volume moves in tens only (0, 10, ... 100): dragged, it snaps to the nearest.
            Sliders["Volume"].Bar.ValueChanged += delegate
            {
                TrackBar volume = Sliders["Volume"].Bar;
                int snapped = (int)(Math.Round(volume.Value / 10.0, MidpointRounding.AwayFromZero) * 10);
                if (volume.Value != snapped) { volume.Value = snapped; }
            };
            // Under the sections, starting where the sliders' names do, with room above.
            SavedNote = Words("Changes are saved straight away: click the play button beside a voice to hear them.", true);
            SavedNote.Font = new Font("Segoe UI", 10.5f);      // (larger since 0.19.6)
            SavedNote.Margin = new Padding(PauseFrame.Margin.Left + PauseFrame.Padding.Left + 3, Px(16), SavedNote.Margin.Right, SavedNote.Margin.Bottom);      // (with the sections' insides)
            Row(page, SavedNote);

            // (0.20.3) Moving to another row, Windows first unselects the old one (nothing selected), then
            // selects the new one: the sliders were greyed out and back each time, so they flashed. Now
            // "nothing selected" waits until Windows has finished, and is skipped if a row is selected by then.
            InstalledList.SelectedIndexChanged += delegate
            {
                if (InstalledList.SelectedItems.Count > 0) { UpdateInstalled(); return; }
                if (emptyPending || !IsHandleCreated) { if (!IsHandleCreated) { UpdateInstalled(); } return; }
                emptyPending = true;
                BeginInvoke((MethodInvoker)delegate
                {
                    emptyPending = false;
                    if (!IsDisposed && InstalledList.SelectedItems.Count == 0) { UpdateInstalled(); }
                });
            };
            ResetButton.Click += delegate { ResetSettings(); };
            OwnBox.CheckedChanged += delegate { UpdateOwnPauses(); };
        }

        void BuildSpeedAndPauses(Panel tab)
        {
            TableLayoutPanel page = Rows(tab);
            // (0.19.5) The title, larger, with "Preview with" on its line, at the right (ending on the frames'
            // line); twice the room above it there was. The sliders are framed as the Voice manager's are, in
            // the same columns: the four at the top in one frame, Reset outside it, the advanced setting in
            // another. The title's words start where the sliders' names' words do.
            SpeedTitle = Words("Speed and pauses for all voices", false, true);
            SpeedTitle.Font = HeadingFont;
            SpeedTitle.Dock = DockStyle.None; SpeedTitle.Anchor = AnchorStyles.Left;
            FlowLayoutPanel hearLine = Flow();
            hearLine.WrapContents = false; hearLine.Dock = DockStyle.None; hearLine.Anchor = AnchorStyles.Right;
            SpeedHearLine = hearLine;
            PreviewVoiceBox = new ComboBox();
            PreviewVoiceBox.DropDownStyle = ComboBoxStyle.DropDownList; PreviewVoiceBox.Width = Px(240); PreviewVoiceBox.Anchor = AnchorStyles.Left;
            PreviewVoiceBox.Margin = new Padding(PreviewVoiceBox.Margin.Left, PreviewVoiceBox.Margin.Top, 0, PreviewVoiceBox.Margin.Bottom);
            GlobalPreview = Btn("Preview");
            GlobalPreview.Enabled = false;
            GlobalPreview.Anchor = AnchorStyles.None;
            hearLine.Controls.Add(Beside("Preview with")); hearLine.Controls.Add(PreviewVoiceBox);
            KeepWidth(GlobalPreview);
            // (0.20.4, his ask) The title at the left with the Preview button just after it (as Reset follows
            // "Modify ..." on the Voice Modifier), "Preview with" and its list at the right (was: the button
            // in the middle, 0.19.6).
            TableLayoutPanel titleLine = Line("auto", "auto", "auto");
            titleLine.ColumnStyles[2] = new ColumnStyle(SizeType.Percent, 100f);
            GlobalPreview.Anchor = AnchorStyles.Left;
            GlobalPreview.Margin = new Padding(Px(16), GlobalPreview.Margin.Top, GlobalPreview.Margin.Right, GlobalPreview.Margin.Bottom);
            titleLine.Controls.Add(SpeedTitle, 0, 0); titleLine.Controls.Add(GlobalPreview, 1, 0); titleLine.Controls.Add(hearLine, 2, 0);
            Row(page, titleLine);
            // (How far the title's line was from Dictation speed's before 0.19.5: "Preview with" stood between them.)
            int hearRoom = Math.Max(hearLine.PreferredSize.Height + hearLine.Margin.Vertical, GlobalPreview.PreferredSize.Height + GlobalPreview.Margin.Vertical);

            TableLayoutPanel globalGrid = Line("auto", "fill", "auto");
            Slider speed = AddSlider(globalGrid, "Dictation speed", 25, 200, 5, 25, 25, true);
            SpeedBar = speed.Bar; SpeedValue = speed.Value;
            SpeedValue.Font = boldFont;
            AddNote(globalGrid, Words("Change how fast all voices speak. You can then adjust each voice individually in Voice Modifier, to account for any differences.", true));
            RateWarn = Words("");
            RateWarn.ForeColor = Color.Firebrick; RateWarn.Tag = "warn";
            AddNote(globalGrid, RateWarn);
            RateReset = Btn("Set Windows' speed to 0");
            RateReset.Visible = false;
            AddNote(globalGrid, RateReset);
            string[][] specs = {
                new string[] { "Sentence gap", "Sentence pause", "Extra silence after each sentence." },
                new string[] { "Comma gap", "Comma pause", "Extra silence at each comma, semicolon and colon." },
                new string[] { "Paragraph gap", "Paragraph gap", "Extra silence when a new line or paragraph starts." } };
            int[] limits = { Store.SentenceLimit, Store.CommaLimit, Store.ParagraphLimit };
            for (int i = 0; i < specs.Length; i++)
            {
                Slider gap = AddSlider(globalGrid, specs[i][1], 0, limits[i], 50, 250, 250, true);
                gap.Value.Font = boldFont;
                AddNote(globalGrid, Words(specs[i][2], true));
                gap.Example = Words("");
                AddNote(globalGrid, gap.Example);
                GlobalBars[specs[i][0]] = gap;
            }
            AddNote(globalGrid, Words("Pauses get shorter when speech is faster and longer when it is slower. A long comma pause can make sentences " +
                "sound a little less smooth.", true));
            int sectionLeft = previewColumn - NameInset;
            GlobalFrame = Frame();
            FrameSliders(GlobalFrame, globalGrid, sectionLeft, 0);
            GlobalGrid = globalGrid;
            Row(GlobalFrame, globalGrid);
            Row(page, GlobalFrame);
            // The title's line: (0.19.6) its words start on the frame's left line, "Preview with" and its list end
            // on its right line, the button half-way between them; above it twice the room it had (0.19.5); below
            // it, the room "Preview with" took.
            int titleInset = InsetFor(SpeedTitle.Font);
            int titleAbove = page.Padding.Top + SpeedTitle.Margin.Top;
            SpeedTitle.Margin = new Padding(0, SpeedTitle.Margin.Top, SpeedTitle.Margin.Right, SpeedTitle.Margin.Bottom);
            hearLine.Margin = new Padding(0, 0, titleInset, 0);
            int titleRow = Math.Max(SpeedTitle.PreferredSize.Height + SpeedTitle.Margin.Vertical, hearRoom);
            int titleBelow = (titleRow - SpeedTitle.PreferredSize.Height - SpeedTitle.Margin.Vertical) / 2;
            // (titleAbove is the room inside the page; above the page there is as much again, about Px(10) on
            // screen, measured in 0.19.5's pictures: 23 px from the tabs to the title's words before.)
            titleLine.Margin = new Padding(Math.Max(0, GlobalFrame.Margin.Left - titleInset), titleAbove + Px(10), Math.Max(0, GlobalFrame.Margin.Right - titleInset), 0);
            GlobalFrame.Margin = new Padding(GlobalFrame.Margin.Left, Math.Max(0, hearRoom - titleBelow - GlobalFrame.Padding.Top), GlobalFrame.Margin.Right, 0);
            // Advanced: how much the voices vary from one saying to the next; framed, its heading inside.
            Label advanced = Words("Advanced settings", false, true);
            TableLayoutPanel advancedGrid = Line("auto", "fill", "auto");
            // (0.22.0, his ask) Voice variation in two; (0.22.1) Rhythm above Expression, with the other timing.
            Dictionary<string, Slider> partSliders = new Dictionary<string, Slider>();
            partSliders["rhythm"] = AddSlider(advancedGrid, "Rhythm", 0, Store.VariationLimit, 5, 25, 25, true);
            AddNote(advancedGrid, Words("How much a voice varies its timing and how long it holds each sound.", true));
            partSliders["expression"] = AddSlider(advancedGrid, "Expression", 0, Store.VariationLimit, 5, 25, 25, true);
            AddNote(advancedGrid, Words("How much a voice varies its pitch and tone. Values above 100% can cause wobbly or slurred sounding speech.", true));
            AdvancedFrame = Frame();
            FrameSliders(AdvancedFrame, advancedGrid, sectionLeft, Px(22));
            // (0.22.2, his ask) Straight under the pauses' frame; under it the note on when a change is heard,
            // then Reset to defaults, on the right, below everything.
            AdvancedFrame.Margin = new Padding(AdvancedFrame.Margin.Left, Px(14), AdvancedFrame.Margin.Right, AdvancedFrame.Margin.Bottom);
            AdvancedGrid = advancedGrid;
            Row(AdvancedFrame, advanced);
            Row(AdvancedFrame, advancedGrid);
            Row(page, AdvancedFrame);
            Label heardNote = Words("Preview uses a new value straight away. Programs that are already open use it after you restart them.", true);
            TableLayoutPanel resetLine = Line("fill", "auto");
            resetLine.Margin = new Padding(AdvancedFrame.Margin.Left, Px(14), AdvancedFrame.Margin.Right, resetLine.Margin.Bottom);
            Button pausesReset = Btn("Reset to defaults");
            pausesReset.Margin = new Padding(Px(12), pausesReset.Margin.Top, 0, pausesReset.Margin.Bottom);
            // (Its words level with the button's: in the middle of the row's height.)
            Label defaultsNote = Words("Defaults: speed 100%, sentence 600 ms, comma 200 ms, paragraph 1200 ms, rhythm 65%, expression 60%. Changes are saved straight away.", true);
            defaultsNote.Dock = DockStyle.None; defaultsNote.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            defaultsNote.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            resetLine.Controls.Add(defaultsNote, 0, 0);
            resetLine.Controls.Add(pausesReset, 1, 0);
            PausesReset = pausesReset;
            // (Its words start where the defaults line's do.)
            heardNote.Margin = new Padding(resetLine.Margin.Left + resetLine.Padding.Left + defaultsNote.Margin.Left, Px(8), AdvancedFrame.Margin.Right, 0);
            HeardNote = heardNote;
            DefaultsNote = defaultsNote;
            Row(page, heardNote);
            Row(page, resetLine);
            foreach (string p in Store.Parts)
            {
                string part = p;
                Slider slider = partSliders[part];
                TrackBar bar = slider.Bar;
                VariationBars[part] = bar;
                VariationValues[part] = slider.Value;
                slider.Value.Font = boldFont;
                EventHandler shown = delegate
                {
                    int percent = bar.Value;
                    int byDefault = Store.VariationDefault(part);
                    string words = percent == byDefault ? (percent == 100 ? "(default, unmodified)" : "(default)") : percent == 100 ? "(unmodified)" : percent == 0 ? "(none)" : "";
                    // (0.22.2) The words in brackets on a line of their own; "(default, unmodified)", too wide for the
                    // value column, on two, broken after its comma (bold while its longest line fits, else plain).
                    // (Measured as a label measures itself, padding and all, against the room the label is given.)
                    int room = slider.Value.MaximumSize.Width > 0 ? slider.Value.MaximumSize.Width : ValueLabelWidth;
                    bool oneLine = LabelWidth(words, boldFont) <= room;
                    string bracketed = oneLine ? words : words.Replace(", ", ",\r\n");
                    bool boldFits = true;
                    foreach (string line in bracketed.Split(new string[] { "\r\n" }, StringSplitOptions.None)) { if (LabelWidth(line, boldFont) > room) { boldFits = false; } }
                    slider.Value.Text = percent + "%" + (bracketed.Length > 0 ? "\r\n" + bracketed : "");
                    slider.Value.Font = boldFits ? boldFont : Font;
                };
                Filling = true;
                try { bar.Value = Clamp(Math.Round(Store.GetVariation(App.SettingsFile, part) / 5.0) * 5, 0, Store.VariationLimit); }
                catch (Exception) { bar.Value = Store.VariationDefault(part); }
                finally { Filling = false; }
                shown(null, EventArgs.Empty);
                bar.ValueChanged += delegate
                {
                    int snapped = (int)(Math.Round(bar.Value / 5.0, MidpointRounding.AwayFromZero) * 5);
                    if (bar.Value != snapped) { bar.Value = snapped; return; }
                    shown(null, EventArgs.Empty);
                    FollowAllVoicesVariation(part);
                    if (!Filling) { globalTimer.Stop(); globalTimer.Start(); }
                };
            }

            GlobalPreview.Click += delegate { string chosen = PreviewVoiceBox.SelectedItem as string; if (!string.IsNullOrEmpty(chosen)) { TogglePreview(chosen, chosen, null); } };
            PreviewVoiceBox.SelectedIndexChanged += delegate { UpdatePreviewButtons(); };
            pausesReset.Click += delegate { ResetGlobalPauses(); };
            RateReset.Click += delegate { Voices.WindowsRateStored = 0; UpdateWindowsRate(); };
        }

        void BuildPronunciation(Panel tab)
        {
            TableLayoutPanel page = Rows(tab);
            Row(page, Words("Words and names said your way, in every program that uses these voices", false, true));
            // Each language has its own rules: its voices use them, and no other language's.
            TableLayoutPanel rulesLine = Line("auto", "auto", "auto", "fill");
            WordLanguageBox = new ComboBox();
            WordLanguageBox.DropDownStyle = ComboBoxStyle.DropDownList; WordLanguageBox.Width = Px(200); WordLanguageBox.Anchor = AnchorStyles.Left;
            WordListOnBox = new CheckBox();
            WordListOnBox.Text = "Use these rules"; WordListOnBox.AutoSize = true; WordListOnBox.Checked = true;
            WordListOnBox.Anchor = AnchorStyles.Left; WordListOnBox.Margin = new Padding(Px(12), 0, Px(12), 0);
            Label rulesNote = Words("Each voice uses the rules for its own language. Untick to turn this whole list off.", true);
            rulesNote.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            rulesLine.Controls.Add(Beside("Rules for"), 0, 0); rulesLine.Controls.Add(WordLanguageBox, 1, 0);
            rulesLine.Controls.Add(WordListOnBox, 2, 0); rulesLine.Controls.Add(rulesNote, 3, 0);
            Row(page, rulesLine);
            WordLanguageBox.SelectedIndexChanged += delegate
            {
                LanguageChoice rulesFor = WordLanguageBox.SelectedItem as LanguageChoice;
                if (fillingChoices || rulesFor == null || rulesFor.Family == wordFamily) { return; }
                wordFamily = rulesFor.Family;
                UpdateWordList();
            };
            WordListOnBox.CheckedChanged += delegate { if (!Filling) { SaveWords(); } };
            WordList = NewList(true);
            WordList.Height = Px(390);
            WordList.MinimumSize = new Size(0, Px(390));
            WordList.Columns.Add("Word or phrase (ticked: in use)", Px(230));
            WordList.Columns.Add("Said as", Px(220));
            WordList.Columns.Add("Applies to", Px(180));      // (0.24.8) all voices, or the ones chosen; (0.25.0) before Conditions
            WordList.Columns.Add("Conditions", Px(200));      // (named Matches until 0.19.5)
            // (0.19.5) More room above the list.
            WordList.Margin = new Padding(WordList.Margin.Left, Px(14), WordList.Margin.Right, WordList.Margin.Bottom);
            Row(page, WordList);
            TableLayoutPanel wordLine = Line("auto", "fill", "auto", "fill");
            WordFrom = new TextBox();
            WordFrom.Dock = DockStyle.Fill; WordFrom.MaxLength = 200;
            WordTo = new TextBox();
            WordTo.Dock = DockStyle.Fill; WordTo.MaxLength = 200;
            WordFromLabel = Beside("Word or phrase");
            wordLine.Controls.Add(WordFromLabel, 0, 0); wordLine.Controls.Add(WordFrom, 1, 0);
            wordLine.Controls.Add(Beside("Say it as"), 2, 0); wordLine.Controls.Add(WordTo, 3, 0);
            // (0.24.8, his layout) A second row in the same grid, so it lines up with the boxes above: the ticks
            // from where "Word or phrase" starts, the voices list in the room after them, and the four buttons,
            // of one width, across the "Say it as" box (their outer edges where its edges are).
            wordLine.RowCount = 2; wordLine.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            WordWhole = new CheckBox();
            WordWhole.Text = "Whole words only"; WordWhole.AutoSize = true; WordWhole.Checked = true; WordWhole.Anchor = AnchorStyles.Left;
            WordCase = new CheckBox();
            WordCase.Text = "Match capitals"; WordCase.AutoSize = true; WordCase.Anchor = AnchorStyles.Left;
            WordVoices = new VoicePicker();
            WordVoices.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            WordVoices.Margin = new Padding(Px(12), 3, Px(9), 3);
            WordVoices.DotSize = Px(16);
            WordVoices.Offered = OfferedVoices;
            TableLayoutPanel wordTools = Line("auto", "auto", "fill");
            wordTools.Margin = new Padding(0, Px(4), 0, 0);
            wordTools.Controls.Add(WordWhole, 0, 0); wordTools.Controls.Add(WordCase, 1, 0); wordTools.Controls.Add(WordVoices, 2, 0);
            wordLine.Controls.Add(wordTools, 0, 1);
            wordLine.SetColumnSpan(wordTools, 3);
            WordSave = Btn("Add rule");
            Button wordNew = Btn("New rule");
            WordRemove = Btn("Remove");
            HearButton = Btn("Hear it");
            WordRemove.Enabled = false;
            TableLayoutPanel wordButtons = Line("fill", "fill", "fill", "fill");
            wordButtons.Margin = new Padding(0, Px(4), 0, 0);
            int place = 0;
            foreach (Button button in new Button[] { WordSave, wordNew, WordRemove, HearButton })
            {
                // (Each a quarter of the box's width, whatever its words: "Save rule" and "Stop" change nothing.)
                int high = button.PreferredSize.Height;
                button.AutoSize = false; button.Dock = DockStyle.Fill; button.MinimumSize = new Size(0, high); button.Height = high;
                wordButtons.Controls.Add(button, place++, 0);
            }
            wordLine.Controls.Add(wordButtons, 3, 1);
            Row(page, wordLine);
            // (Their outer edges are put exactly where the box's are, whatever margins Windows gives each: 0.24.8's
            // first build had them 2 px to the left.)
            EventHandler align = delegate { AlignWordButtons(); };
            WordTo.SizeChanged += align; WordTo.LocationChanged += align; wordButtons.SizeChanged += align; wordButtons.LocationChanged += align;
            WordTools = wordTools;
            WordButtons = wordButtons;
            // One instruction a paragraph, with an empty line between them, so that each can be read on its own.
            Label wordHelp = Words("To add a rule, type a word and how it should sound (for example Thx as \"Thanks\"), then press Add rule.\r\n\r\n" +
                "To change a rule, select it, edit it and press Save rule.\r\n\r\n" +
                "A rule works for all voices, or only for the voices you choose in the list next to the ticks. You can choose several; " +
                "choosing All voices clears the rest.\r\n\r\n" +
                "To have something not read at all, type it as the word or phrase and leave \"Say it as\" empty, then press Add rule " +
                "(for example *** is then skipped).\r\n\r\n" +
                "Untick a rule to turn it off.\r\n\r\n" +
                "Hear it plays your spelling, so you can try it first.\r\n\r\n" +
                "Whole words only: \"cat\" won't change \"catalogue\". Match capitals: \"US\" won't change \"us\".", true);
            wordHelp.Margin = new Padding(wordHelp.Margin.Left, Px(20), wordHelp.Margin.Right, wordHelp.Margin.Bottom);
            WordHelp = wordHelp;
            Row(page, wordHelp);

            WordList.SelectedIndexChanged += delegate { UpdateWordFields(); };
            WordList.ItemChecked += WordTicked;
            WordSave.Click += delegate { SaveWord(); };
            wordNew.Click += delegate { ClearWordFields(); };
            WordRemove.Click += delegate { RemoveWord(); };
            HearButton.Click += delegate { HearWord(); };
        }

        void BuildAddOrRemove(Panel tab)
        {
            // The list takes the room there is; the tab scrolls below a minimum.
            addGrid = new TableLayoutPanel();
            addGrid.ColumnCount = 1;
            addGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            addGrid.Padding = new Padding(Px(6));
            addGrid.Location = new Point(0, 0);
            tab.Controls.Add(addGrid);
            // Which voices the list shows (what it was on last time). The additional languages chosen have
            // their voices in the list, and a choice here each.
            TableLayoutPanel filterLine = Line("auto", "auto", "auto", "fill");
            VoiceFilterBox = new ComboBox();
            VoiceFilterBox.DropDownStyle = ComboBoxStyle.DropDownList; VoiceFilterBox.Width = Px(200); VoiceFilterBox.Anchor = AnchorStyles.Left;
            LanguagesButton = Btn("Additional languages...");
            LanguagesButton.Anchor = AnchorStyles.Left; LanguagesButton.Margin = new Padding(Px(12), 0, 0, 0);
            LanguagesButton.Click += delegate { ChooseLanguages(); };
            filterLine.Controls.Add(Beside("Show"), 0, 0); filterLine.Controls.Add(VoiceFilterBox, 1, 0); filterLine.Controls.Add(LanguagesButton, 2, 0);
            Row(addGrid, filterLine);
            // The instructions under them, with room above.
            Label addHow = Words("Tick the voices to install and untick the ones to remove, then press Apply changes.");
            addHow.Margin = new Padding(addHow.Margin.Left, Px(12), addHow.Margin.Right, 0);
            Row(addGrid, addHow);
            // On a line of its own under them: the voices vary in quality, so hear them first.
            QualityNote = Words("(Some voices sound much more natural than others. Play a sample before you install a voice.)", true);
            QualityNote.Margin = new Padding(QualityNote.Margin.Left, Px(2), QualityNote.Margin.Right, Px(4));
            Row(addGrid, QualityNote);
            AddList = NewList(true);
            AddList.Columns.Add("Voice", Px(220));
            AddList.Columns.Add("Speakers", Px(105));
            AddList.Columns.Add("Accent or language", Px(150));
            AddList.Columns.Add("Quality", Px(75));
            AddList.Columns.Add("Download", Px(90));
            AddList.Columns.Add("Licence", Px(150));
            AddList.Columns.Add("Catalogue key", Px(220));
            AddList.ShowItemToolTips = true;      // (a voice's licence and what it was trained from)
            Dictionary<string, List<string>> speakersOf = SpeakersInstalled(null);
            foreach (KeyValuePair<string, List<string>> had in speakersOf)
            {
                if (had.Value.Count > 0) { Speakers[had.Key] = string.Join(", ", had.Value.ToArray()); }
            }
            foreach (Entry v in CatalogueList)
            {
                ListViewItem item = new ListViewItem(v.Display);
                item.SubItems.Add(v.Several ? v.SpeakerNames.Count + " speakers" : "1");
                item.SubItems.Add(v.Accent);
                item.SubItems.Add(v.Quality);
                item.SubItems.Add(v.SizeMb + " MB");
                item.SubItems.Add(VoiceLicences.Group(v.Key));
                item.SubItems.Add(v.Key);
                item.ToolTipText = VoiceLicences.Tip(v.Key);
                item.Tag = v;
                item.Checked = speakersOf.ContainsKey(v.Key);
                if (item.Checked) { item.Font = listBold; }
                VoiceItems.Add(item);
            }
            // It sorts by the column whose heading is clicked, as the Voice manager's does (kept for next time).
            for (int i = 0; i < VoiceItems.Count; i++) { addOrder[VoiceItems[i]] = i; }
            AddSorter = new RowSorter();
            AddSorter.Names = new string[] { "Voice", "Speakers", "Accent or language", "Quality", "Download", "Licence", "Catalogue key" };
            AddSorter.Key = AddKey;
            AddSorter.Order = delegate(ListViewItem item) { int at; return addOrder.TryGetValue(item, out at) ? at : int.MaxValue; };
            AddSorter.Saved = ListLayout.Get("AddSort");
            sorters[AddList] = AddSorter;
            AddList.ListViewItemSorter = AddSorter;
            AddList.ColumnClick += delegate(object sender, ColumnClickEventArgs e) { SortAdd(e.Column); };
            FillLanguageChoices();
            // "Show" starts on what it was on last time (or what the installer's language choice set), if that is still a choice.
            LanguageChoice showFirst = null;
            string showWas = Languages.Show;
            fillingChoices = true;
            try
            {
                foreach (object choice in VoiceFilterBox.Items) { if (showWas.Length > 0 && choice.ToString() == showWas) { VoiceFilterBox.SelectedItem = choice; showFirst = choice as LanguageChoice; } }
            }
            finally { fillingChoices = false; }
            foreach (ListViewItem item in VoiceItems)
            {
                Entry listed = (Entry)item.Tag;
                if (FilterShows(showFirst, listed) && LanguageShown(listed.Family)) { AddList.Items.Add(item); }
            }
            AddList.Sort();
            // (The Pronunciation tab lists the rules of the first language there is: English, unless it is not listed.)
            LanguageChoice rulesFirst = WordLanguageBox.SelectedItem as LanguageChoice;
            if (rulesFirst != null) { wordFamily = rulesFirst.Family; }
            // The room left over is shared by the two lists: the voices' two fifths, the speakers' three.
            Row(addGrid, AddList, true);
            addGrid.RowStyles[addGrid.RowCount - 1] = new RowStyle(SizeType.Percent, 42f);
            TableLayoutPanel playLine = Line("auto", "auto", "fill");
            Button play = Btn("Play sample");
            play.MinimumSize = new Size(Math.Max(play.PreferredSize.Width, TextRenderer.MeasureText("Stop sample", play.Font).Width + Px(24)), 0);
            // Off at every start (not remembered): lists only the ticked speakers, to find the installed ones.
            OnlyTickedBox = new CheckBox();
            OnlyTickedBox.Text = "Only show selected speakers";
            OnlyTickedBox.AutoSize = true; OnlyTickedBox.Checked = false;
            OnlyTickedBox.Anchor = AnchorStyles.Left;
            SpeakerLabel = Words("Select a voice to see its speakers: click a name to hear it, tick its box to install it.");
            // All three centred on the row's middle, so the words line up whether the label takes one line or two.
            play.Anchor = AnchorStyles.Left; SpeakerLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            playLine.Controls.Add(play, 0, 0); playLine.Controls.Add(OnlyTickedBox, 1, 0); playLine.Controls.Add(SpeakerLabel, 2, 0);
            Row(addGrid, playLine);
            SpeakerList = new BigCheckList();
            SpeakerList.Font = speakerFont; SpeakerList.BoxSize = Px(19); SpeakerList.RowGap = Px(6);
            SpeakerList.MultiColumn = true; SpeakerList.ColumnWidth = Px(120); SpeakerList.CheckOnClick = true;
            SpeakerList.IntegralHeight = false; SpeakerList.Enabled = false;
            SpeakerList.Dock = DockStyle.Fill;
            SpeakerList.MinimumSize = new Size(0, Px(110));
            Row(addGrid, SpeakerList, true);
            addGrid.RowStyles[addGrid.RowCount - 1] = new RowStyle(SizeType.Percent, 58f);
            SizeLabel = Words("");
            Row(addGrid, SizeLabel);
            WarnLabel = Words("");
            WarnLabel.ForeColor = Color.Firebrick; WarnLabel.Tag = "warn";
            Row(addGrid, WarnLabel);
            UsBox = new CheckBox();
            UsBox.Text = "Also list British voices as US English (for programs that only show US voices)";
            UsBox.AutoSize = true; UsBox.Checked = UsTags;
            // (0.19.6) The tick and the words under it move up: half the room there was under the size line.
            // An empty warning took a line of its own: it now shows only when there is a warning, and the
            // tick's top margin makes up the rest of the half.
            int usGapWas = SizeLabel.Margin.Bottom + WarnLabel.Margin.Vertical + Font.Height + UsBox.Margin.Top;
            UsBox.Margin = new Padding(UsBox.Margin.Left, Math.Max(0, usGapWas / 2 - SizeLabel.Margin.Bottom), UsBox.Margin.Right, UsBox.Margin.Bottom);
            WarnLabel.Visible = false;
            WarnLabel.TextChanged += delegate { WarnLabel.Visible = WarnLabel.Text.Length > 0; };
            Row(addGrid, UsBox);
            Row(addGrid, Words("Extra speakers of a voice take no extra space. Medium and high quality versions of a voice are separate " +
                "downloads. Some programs open more slowly when many voices are installed, so install only the ones you use.", true));

            AddList.SelectedIndexChanged += delegate { if (!filtering) { UpdateSelection(); } };
            // A click on a voice's box (or Space) ticks it by hand: a voice of several speakers then has all
            // its speakers ticked, or none. A click on its name plays a one-speaker voice's sample; a voice of
            // several plays nothing (its speakers below are clicked to hear them).
            AddList.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                ListViewHitTestInfo hit = AddList.HitTest(e.Location);
                tickByHand = e.Button == MouseButtons.Left && hit.Item != null && hit.Location == ListViewHitTestLocations.StateImage;
            };
            AddList.MouseUp += delegate { BeginInvoke((MethodInvoker)delegate { tickByHand = false; }); };
            AddList.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Space) { tickByHand = true; } };
            AddList.KeyUp += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Space) { BeginInvoke((MethodInvoker)delegate { tickByHand = false; }); } };
            AddList.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) { return; }
                ListViewHitTestInfo hit = AddList.HitTest(e.Location);
                if (hit.Item != null && hit.Location != ListViewHitTestLocations.StateImage)
                {
                    ListViewItem clicked = hit.Item;
                    BeginInvoke((MethodInvoker)delegate { VoiceNameClicked(clicked); });
                }
            };
            AddList.ItemChecked += delegate(object sender, ItemCheckedEventArgs e)
            {
                if (Filling || filtering || !listsReady.Contains(AddList)) { return; }
                if (e.Item != null && ((Entry)e.Item.Tag).Several && (tickByHand || PointerOnBox(e.Item)))
                {
                    // Ticked: with more than two speakers, asked first (after the click, not inside it).
                    ListViewItem ticked = e.Item;
                    if (ticked.Checked && ((Entry)ticked.Tag).SpeakerNames.Count > 2) { BeginInvoke((MethodInvoker)delegate { AskAllSpeakers(ticked); }); }
                    else { AllSpeakers(ticked, ticked.Checked); }
                }
                UpdateSummary();
                // The selected voice's speaker box follows its tick: a one-speaker voice's box is the voice's own
                // tick, and the filtered list gains or loses the voice's speakers. After the event, not inside it.
                if (e.Item != null && AddList.SelectedItems.Count > 0 && AddList.SelectedItems[0] == e.Item &&
                    (OnlyTickedBox.Checked || !((Entry)e.Item.Tag).Several))
                {
                    BeginInvoke((MethodInvoker)delegate { UpdateSelection(); });
                }
            };
            OnlyTickedBox.CheckedChanged += delegate { UpdateSelection(); };
            VoiceFilterBox.SelectedIndexChanged += delegate
            {
                if (fillingChoices) { return; }
                // (Kept for the next start.)
                LanguageChoice shown = VoiceFilterBox.SelectedItem as LanguageChoice;
                Languages.Show = shown == null || shown.Text == Languages.AllVoices ? "" : shown.Text;
                ApplyVoiceFilter();
            };
            // A click on a speaker's name only selects it (to play its sample); its box is what ticks it.
            SpeakerList.MouseDown += SpeakerMouseDown;
            SpeakerList.MouseUp += delegate { nameClick = false; };
            SpeakerList.ItemCheck += SpeakerTicking;
            // Play sample stops a sample still playing (its words say so meanwhile); else it plays one.
            play.Click += delegate
            {
                if (Sample.Playing) { Sample.Stop(); } else { PlaySample(); }
                play.Text = Sample.Playing ? "Stop sample" : "Play sample";
            };
            PlayButton = play;
            Timer sampleWatch = new Timer();
            sampleWatch.Interval = 200;
            sampleWatch.Tick += delegate
            {
                Sample.Check();
                string words = Sample.Playing ? "Stop sample" : "Play sample";
                if (play.Text != words) { play.Text = words; }
            };
            sampleWatch.Start();
            // Selecting a speaker plays its sample (Play sample plays it again, or a voice with one speaker).
            SpeakerList.SelectedIndexChanged += delegate { if (!Filling && SpeakerList.SelectedIndex >= 0) { PlaySample(); } };
            tab.Resize += delegate { UpdateAddLayout(); };
            tab.ClientSizeChanged += delegate { UpdateAddLayout(); };
        }

        // Whether the "Show" box's choice lets a voice through.
        public static bool FilterShows(LanguageChoice choice, Entry v)
        {
            if (choice == null) { return true; }
            return (choice.Family == null || v.Family == choice.Family) && (choice.Code == null || v.Code == choice.Code);
        }
        // Whether a language's voices are listed: one that is chosen (English is unless switched off, another
        // when it is one of the additional languages), or has a voice ticked (an installed one, say: never
        // hidden). English is listed too while nothing else is: the list is never empty.
        public bool LanguageShown(string family)
        {
            List<string> chosen = Languages.Enabled;
            if (family == "en")
            {
                if (Languages.English) { return true; }
                bool another = false;
                foreach (Entry v in CatalogueList) { if (v.Family != "en" && chosen.Contains(v.Family)) { another = true; break; } }
                if (!another) { return true; }
            }
            else if (chosen.Contains(family)) { return true; }
            foreach (ListViewItem item in VoiceItems) { if (item.Checked && ((Entry)item.Tag).Family == family) { return true; } }
            return false;
        }
        // The catalogue's languages beside English, each with its name, in name order.
        public List<KeyValuePair<string, string>> OtherLanguages()
        {
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            foreach (Entry v in CatalogueList)
            {
                if (v.Family == "en") { continue; }
                bool had = false;
                foreach (KeyValuePair<string, string> pair in found) { if (pair.Key == v.Family) { had = true; } }
                if (!had) { found.Add(new KeyValuePair<string, string>(v.Family, v.Language)); }
            }
            found.Sort(delegate(KeyValuePair<string, string> x, KeyValuePair<string, string> y) { return string.Compare(x.Value, y.Value, StringComparison.CurrentCultureIgnoreCase); });
            return found;
        }
        // The choices of the "Show" box and of the Pronunciation tab's "Rules for": English's, and one for
        // each other language listed. What was chosen stays chosen if it is still there (else the first).
        bool fillingChoices;
        public void FillLanguageChoices()
        {
            fillingChoices = true;
            try
            {
                List<LanguageChoice> shows = new List<LanguageChoice>();
                shows.Add(new LanguageChoice(Languages.AllVoices, null, null));
                List<LanguageChoice> rules = new List<LanguageChoice>();
                if (LanguageShown("en"))
                {
                    shows.Add(new LanguageChoice("English only", "en", null));
                    shows.Add(new LanguageChoice(Languages.AmericanOnly, "en", "en_US"));
                    shows.Add(new LanguageChoice(Languages.BritishOnly, "en", "en_GB"));
                    rules.Add(new LanguageChoice("English", "en", null));
                }
                foreach (KeyValuePair<string, string> language in OtherLanguages())
                {
                    if (!LanguageShown(language.Key)) { continue; }
                    shows.Add(new LanguageChoice(language.Value + " only", language.Key, null));
                    rules.Add(new LanguageChoice(language.Value, language.Key, null));
                }
                if (rules.Count == 0) { rules.Add(new LanguageChoice("English", "en", null)); }
                Refill(VoiceFilterBox, shows);
                if (WordLanguageBox != null) { Refill(WordLanguageBox, rules); }
            }
            finally { fillingChoices = false; }
        }
        static void Refill(ComboBox box, List<LanguageChoice> choices)
        {
            string was = box.SelectedItem == null ? null : box.SelectedItem.ToString();
            box.BeginUpdate();
            box.Items.Clear();
            int chosen = 0;
            for (int i = 0; i < choices.Count; i++)
            {
                box.Items.Add(choices[i]);
                if (choices[i].Text == was) { chosen = i; }
            }
            box.SelectedIndex = chosen;
            box.EndUpdate();
        }
        // The additional languages are set (kept for next time): the lists and their choices follow.
        public void SetLanguages(List<string> families, bool? english = null)
        {
            Languages.Enabled = families;
            if (english.HasValue) { Languages.English = english.Value; }
            LanguagesChanged();
        }
        void LanguagesChanged()
        {
            FillLanguageChoices();
            ApplyVoiceFilter();
            LanguageChoice rulesFor = WordLanguageBox.SelectedItem as LanguageChoice;
            if (rulesFor != null && rulesFor.Family != wordFamily) { wordFamily = rulesFor.Family; UpdateWordList(); }
        }
        // The "Additional languages" window: the catalogue's other languages, each with a box. A language
        // with a voice ticked on Add or remove voices (an installed one, say) is listed whatever is chosen
        // here, and says so. 'list' gets its list (a row's language is 'families' at the same place).
        public Form LanguagesDialog(out CheckedListBox list, out List<string> families)
        {
            Form dialog = new Form();
            dialog.Text = "Additional languages"; dialog.Font = Font; dialog.Icon = Icon;
            dialog.FormBorderStyle = FormBorderStyle.FixedDialog; dialog.MaximizeBox = false; dialog.MinimizeBox = false;
            dialog.StartPosition = FormStartPosition.CenterParent; dialog.ShowInTaskbar = false;
            dialog.ClientSize = new Size(Px(440), Px(520)); dialog.Padding = new Padding(Px(10));
            TableLayoutPanel rows = new TableLayoutPanel();
            rows.Dock = DockStyle.Fill; rows.ColumnCount = 1;
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            dialog.Controls.Add(rows);
            Row(rows, Words("Tick the languages whose voices you want listed on Add/Remove Voices."));
            BigCheckList boxes = new BigCheckList();
            boxes.Font = listFont; boxes.BoxSize = Px(16); boxes.RowGap = Px(6);
            boxes.CheckOnClick = true; boxes.IntegralHeight = false; boxes.Dock = DockStyle.Fill;
            boxes.SelectedBack = palette.Selected; boxes.SelectedText = palette.Dark ? palette.Text : SystemColors.HighlightText;
            families = new List<string>();
            List<string> chosen = Languages.Enabled;
            List<int> kept = new List<int>();
            // English first (it can be unticked while another language is ticked), then the others by name.
            List<KeyValuePair<string, string>> offered = new List<KeyValuePair<string, string>>();
            offered.Add(new KeyValuePair<string, string>("en", "English"));
            offered.AddRange(OtherLanguages());
            foreach (KeyValuePair<string, string> language in offered)
            {
                int voices = 0;
                bool ticked = false;
                foreach (ListViewItem item in VoiceItems)
                {
                    if (((Entry)item.Tag).Family != language.Key) { continue; }
                    voices++;
                    if (item.Checked) { ticked = true; }
                }
                if (ticked) { kept.Add(families.Count); }
                families.Add(language.Key);
                boxes.Items.Add(language.Value + " (" + voices + (voices == 1 ? " voice" : " voices") + (ticked ? ", some ticked: stays listed)" : ")"),
                    ticked || (language.Key == "en" ? LanguageShown("en") : chosen.Contains(language.Key)));
            }
            boxes.ItemCheck += delegate(object sender, ItemCheckEventArgs e) { if (kept.Contains(e.Index)) { e.NewValue = CheckState.Checked; } };
            Row(rows, boxes, true);
            Row(rows, Words("This program itself stays in English. Each language has its own pronunciation rules on the Pronunciation tab. " +
                "Voices in other languages have been tested much less than the English ones. With nothing ticked, English is listed.", true));
            FlowLayoutPanel buttons = Flow();
            buttons.FlowDirection = FlowDirection.RightToLeft; buttons.Dock = DockStyle.Fill;
            Button cancel = Btn("Cancel");
            Button ok = Btn("OK");
            ok.DialogResult = DialogResult.OK; cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
            Row(rows, buttons);
            dialog.AcceptButton = ok; dialog.CancelButton = cancel;
            ThemeOn(rows, palette);
            dialog.BackColor = palette.Back; dialog.ForeColor = palette.Text;
            list = boxes;
            return dialog;
        }
        void ChooseLanguages()
        {
            CheckedListBox list;
            List<string> families;
            using (Form dialog = LanguagesDialog(out list, out families))
            {
                if (families.Count <= 1) { StatusLabel.Text = "The voice list has no other languages (it could not be read)."; return; }
                if (dialog.ShowDialog(this) != DialogResult.OK) { return; }
                List<string> chosen = new List<string>();
                for (int i = 0; i < families.Count; i++) { if (list.GetItemChecked(i)) { chosen.Add(families[i]); } }
                bool english = chosen.Remove("en");
                SetLanguages(chosen, english);
            }
        }
        // The list shows the voices the "Show" box lets through. Rows not shown keep their ticks, and the
        // voice selected stays selected if it is still shown.
        public void ApplyVoiceFilter()
        {
            LanguageChoice filter = VoiceFilterBox.SelectedItem as LanguageChoice;
            ListViewItem selected = AddList.SelectedItems.Count > 0 ? AddList.SelectedItems[0] : null;
            // (A row's tick is remembered apart from the list, in case Windows' list loses it on the way out or in.)
            Dictionary<ListViewItem, bool> ticks = new Dictionary<ListViewItem, bool>();
            foreach (ListViewItem item in VoiceItems) { ticks[item] = item.Checked; }
            SaveSpeakers();
            filtering = true;
            AddList.BeginUpdate();
            try
            {
                AddList.Items.Clear();
                foreach (ListViewItem item in VoiceItems)
                {
                    Entry voice = (Entry)item.Tag;
                    if (FilterShows(filter, voice) && LanguageShown(voice.Family)) { AddList.Items.Add(item); }
                }
                AddList.Sort();      // (in the order chosen by clicking a heading)
                foreach (ListViewItem item in VoiceItems)
                {
                    if (item.Checked != ticks[item]) { item.Checked = ticks[item]; }
                }
                if (selected != null && selected.ListView == AddList) { selected.Selected = true; selected.EnsureVisible(); }
            }
            finally { AddList.EndUpdate(); filtering = false; }
            UpdateSelection();
            UpdateSummary();
        }

        void SpeakerMouseDown(object sender, MouseEventArgs e)
        {
            int index = SpeakerList.IndexFromPoint(e.Location);
            nameClick = index >= 0 && (e.X - SpeakerList.GetItemRectangle(index).Left) > SpeakerList.TextLeft - 2;
        }
        void SpeakerTicking(object sender, ItemCheckEventArgs e)
        {
            if (nameClick) { e.NewValue = e.CurrentValue; return; }
            if (Filling || AddList.SelectedItems.Count == 0) { return; }
            ListViewItem voice = AddList.SelectedItems[0];
            // A one-speaker voice: its speaker's box is the voice's own tick, both ways (nothing goes in Speakers).
            if (!((Entry)voice.Tag).Several) { voice.Checked = e.NewValue == CheckState.Checked; return; }
            if (e.NewValue == CheckState.Checked) { voice.Checked = true; }
        }

        // The installed speakers of each installed voice (none for a voice with one), in the order installed.
        // 'order', when given, gets the voices' keys in that order.
        Dictionary<string, List<string>> SpeakersInstalled(List<string> order)
        {
            Dictionary<string, List<string>> speakersOf = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in Installed)
            {
                string key = Voices.KeyOf(id);
                string speaker = Voices.SpeakerOf(id);
                if (!speakersOf.ContainsKey(key))
                {
                    speakersOf[key] = new List<string>();
                    if (order != null) { order.Add(key); }
                }
                if (speaker != null) { speakersOf[key].Add(speaker); }
            }
            return speakersOf;
        }

        // The Add or remove tab's rows: the tab's size, but no shorter than they need (the tab then scrolls).
        void UpdateAddLayout()
        {
            if (addGrid == null) { return; }
            Panel tab = Pages[3];
            Size wanted = new Size(tab.ClientSize.Width, Math.Max(tab.ClientSize.Height, Px(520)));
            if (addGrid.Size != wanted) { addGrid.Size = wanted; }
        }

        // ---- light and dark

        // Dark or light scroll bars (and list lines) for a control. Its window is not made for this: one not
        // made yet gets them when Windows makes it.
        void ScrollTheme(Control c)
        {
            if (c.IsHandleCreated)
            {
                try { Native.SetWindowTheme(c.Handle, palette.Dark ? "DarkMode_Explorer" : "Explorer", null); } catch (Exception) { }
            }
            else if (scrollHooked.Add(c))
            {
                c.HandleCreated += delegate(object made, EventArgs e) { ScrollTheme((Control)made); };
            }
        }

        void ThemeOn(Control c, Palette p)
        {
            Button button = c as Button;
            if (button != null)
            {
                if (TabButtons.Contains(button)) { }      // a tab's button: ShowPage colours those
                else if (p.Dark)
                {
                    button.FlatStyle = FlatStyle.Flat; button.BackColor = p.Raised; button.ForeColor = p.Text;
                    button.FlatAppearance.BorderColor = p.Border;
                }
                else { button.FlatStyle = FlatStyle.Standard; button.ForeColor = p.Text; button.UseVisualStyleBackColor = true; }
            }
            else if (c is TextBox || c is ListView || c is ListBox)
            {
                c.BackColor = p.Input; c.ForeColor = p.Text;
                ListView view = c as ListView;
                // (The Voice manager's list is always drawn by the program: its speakers and dots.)
                if (view != null) { view.OwnerDraw = p.Dark || view == InstalledList; }
                ScrollTheme(c);
            }
            else if (c is ComboBox)
            {
                ((ComboBox)c).FlatStyle = p.Dark ? FlatStyle.Flat : FlatStyle.Standard;
                c.BackColor = p.Input; c.ForeColor = p.Text;
            }
            else if (c is Label)
            {
                string kind = c.Tag as string;
                c.ForeColor = kind == "muted" ? p.Muted : kind == "warn" ? p.Warn : p.Text;
            }
            else if (c is CheckBox) { c.ForeColor = p.Text; }
            else if (c is TrackBar) { c.BackColor = p.Back; }
            else if (c is ProgressBar) { }
            else
            {
                c.BackColor = (c.Tag as string) == "box" ? p.Input : p.Back;
                c.ForeColor = p.Text;
                if ((c.Tag as string) == "page") { ScrollTheme(c); }      // a page's own scroll bar
            }
            foreach (Control child in c.Controls) { ThemeOn(child, p); }
        }

        // Makes the window light or dark as chosen (nothing to do when it already is).
        public void ApplyTheme()
        {
            bool dark = Theme.IsDark();
            if (shownDark.HasValue && shownDark.Value == dark) { return; }
            shownDark = dark;
            palette = Theme.Get(dark);
            SuspendLayout();
            BackColor = palette.Back; ForeColor = palette.Text;
            try
            {
                // The title bar (Windows 10 version 2004 and later: 20; before that: 19).
                int on = dark ? 1 : 0;
                if (Native.DwmSetWindowAttribute(Handle, 20, ref on, 4) != 0) { Native.DwmSetWindowAttribute(Handle, 19, ref on, 4); }
            }
            catch (Exception) { }
            ShadedBar.Fade = palette.Dark ? 0.3 : (double?)null;      // (greyed out sliders, dark: faded to 30%, 0.20.2; 40% in 0.20.0)
            foreach (Control child in Controls) { ThemeOn(child, palette); }
            if (gapGrid != null && Sliders.ContainsKey("Sentence gap")) { ShadeOwnPauses(); }      // (greyed or not, after the theme's colours)
            ThemeMenu();
            ShowSortArrow(InstalledList); ShowSortArrow(AddList);
            SpeakerList.SelectedBack = palette.Selected;
            SpeakerList.SelectedText = dark ? palette.Text : SystemColors.HighlightText;
            if (ThemeButton.Text.Length > 1) { ThemeButton.Text = dark ? "Light" : "Dark"; }
            ShowPage(PageIndex);
            ResumeLayout();
            InsetPreview();
            Refresh();
        }

        // The speaker beside the output volume: muted (0) or not, it shows which.
        public void ToggleMute()
        {
            if (OutputBar.Value > 0) { unmutedVolume = OutputBar.Value; OutputBar.Value = 0; }
            else { OutputBar.Value = unmutedVolume > 0 ? unmutedVolume : 100; }
        }
        void ShowMute()
        {
            if (MuteIcon == null || MuteIcon.Font.Name != "Segoe MDL2 Assets") { return; }
            string glyph = OutputBar.Value == 0 ? "\uE74F" : "\uE767";      // a speaker crossed out, or not
            if (MuteIcon.Text != glyph) { MuteIcon.Text = glyph; }
        }
        public int HeaderLineBottom { get { return headerLine.PointToScreen(new Point(0, headerLine.Height)).Y; } }
        // The About window: what the program is put together from (each with its link), who did what, and
        // a message from Lumoti.
        public Form AboutWindow()
        {
            Form about = new Form();
            about.Text = "About " + App.Name; about.Font = Font; about.Icon = Icon;
            about.FormBorderStyle = FormBorderStyle.FixedDialog; about.MaximizeBox = false; about.MinimizeBox = false;
            about.StartPosition = FormStartPosition.CenterParent; about.ShowInTaskbar = false;
            about.ClientSize = new Size(Px(560), Px(640)); about.Padding = new Padding(Px(14), Px(12), Px(6), Px(10));
            Panel scroll = new Panel();
            scroll.Dock = DockStyle.Fill; scroll.AutoScroll = true;
            TableLayoutPanel rows = new TableLayoutPanel();
            rows.ColumnCount = 1; rows.AutoSize = true; rows.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rows.Dock = DockStyle.Top; rows.Padding = new Padding(0, 0, Px(8), 0);
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            int width = Px(560) - Px(14) - Px(6) - Px(8) - SystemInformation.VerticalScrollBarWidth - 8;
            Func<string, bool, bool, int, Label> line = delegate(string text, bool muted, bool bold, int above)
            {
                Label l = Words(text, muted, bold);
                l.Dock = DockStyle.None; l.MaximumSize = new Size(width, 0); l.Margin = new Padding(3, above, 3, 2);
                Row(rows, l);
                return l;
            };
            Label title = line(App.Name + " " + App.VersionText, false, true, 0);
            title.Font = new Font(Font.FontFamily, Font.Size + 3f, FontStyle.Bold);
            line("Modern, natural-sounding voices for any Windows program that can speak. Free and open source.", false, false, Px(2));
            AddLink(rows, Credit.Home, Px(2));
            line("What it is made from", false, true, Px(16));
            line("This software does not make the voices or the speech engine itself. It takes the open source projects below and combines " +
                "them into one program that is simple to install and use.", false, false, Px(2));
            foreach (Credit credit in Credit.All)
            {
                line(credit.Name, false, true, Px(12));
                line("By " + credit.By + ". " + credit.Does, false, false, 0);
                AddLink(rows, credit.Link, 0);
                if (credit.Name == "sherpa-onnx")
                {
                    line(Credit.MVSpeechName, false, true, Px(12));
                    line(Credit.MVSpeech, false, false, 0);
                }
            }
            line(Credit.Thanks, false, false, Px(14));
            line("Who did what", false, true, Px(16));
            line(Credit.Coding, false, false, Px(2));
            line("A message from Lumoti:", false, true, Px(16));
            line(Credit.FromLumoti, false, false, Px(2));
            scroll.Controls.Add(rows);
            FlowLayoutPanel buttons = Flow();
            buttons.FlowDirection = FlowDirection.RightToLeft; buttons.Dock = DockStyle.Bottom;
            buttons.Padding = new Padding(0, Px(8), Px(8), 0);
            Button close = Btn("Close");
            close.DialogResult = DialogResult.OK;
            buttons.Controls.Add(close);
            about.Controls.Add(scroll); about.Controls.Add(buttons);
            about.AcceptButton = close; about.CancelButton = close;
            ThemeOn(scroll, palette); ThemeOn(buttons, palette);
            about.BackColor = palette.Back; about.ForeColor = palette.Text;
            foreach (Control c in rows.Controls)
            {
                LinkLabel link = c as LinkLabel;
                if (link != null) { link.LinkColor = palette.Dark ? Color.FromArgb(110, 180, 255) : Color.FromArgb(0, 90, 180); link.ActiveLinkColor = link.LinkColor; link.BackColor = palette.Back; }
            }
            return about;
        }
        void AddLink(TableLayoutPanel rows, string address, int above)
        {
            LinkLabel link = new LinkLabel();
            link.Text = address; link.AutoSize = true; link.Margin = new Padding(3, above, 3, 2);
            link.LinkBehavior = LinkBehavior.HoverUnderline; link.TabStop = false;
            link.LinkClicked += delegate
            {
                try { Process.Start(address); } catch (Exception e) { StatusLabel.Text = "Could not open " + address + ": " + e.Message; }
            };
            Row(rows, link);
        }

        // The "Powered by" window, the first time Modern Voices Config opens: the program's name, and what
        // it runs on, each with whose it is. A click anywhere on it (or its X, or a key) closes it.
        public Form PoweredByWindow()
        {
            Form window = new Form();
            window.Text = App.Name; window.Font = Font;
            window.FormBorderStyle = FormBorderStyle.None; window.ShowInTaskbar = false;
            window.StartPosition = FormStartPosition.CenterParent; window.KeyPreview = true;
            window.BackColor = palette.Input; window.ForeColor = palette.Text;
            window.Padding = new Padding(Px(2));
            window.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen edge = new Pen(palette.TabOn, Px(2))) { e.Graphics.DrawRectangle(edge, Px(1), Px(1), window.ClientSize.Width - Px(2), window.ClientSize.Height - Px(2)); }
            };
            int width = Px(460);
            TableLayoutPanel rows = new TableLayoutPanel();
            rows.ColumnCount = 1; rows.AutoSize = true; rows.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rows.Location = new Point(Px(2), Px(2)); rows.Padding = new Padding(Px(24), Px(30), Px(24), Px(26));
            rows.BackColor = palette.Input;
            Func<string, float, FontStyle, Color, int, Label> line = delegate(string text, float size, FontStyle style, Color colour, int above)
            {
                Label l = new Label();
                l.Text = text; l.AutoSize = false; l.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
                l.Font = new Font(Font.FontFamily, size, style); l.ForeColor = colour; l.BackColor = palette.Input;
                l.Margin = new Padding(0, above, 0, 0);
                l.Size = new Size(width, TextRenderer.MeasureText(text, l.Font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter).Height + 2);
                rows.RowCount++;
                rows.Controls.Add(l, 0, rows.RowCount - 1);
                return l;
            };
            line("MODERN VOICES", Font.Size + 9f, FontStyle.Bold, palette.Text, 0);
            line("Powered By...", Font.Size + 2f, FontStyle.Regular, palette.Muted, Px(4));
            bool first = true;
            foreach (Credit credit in Credit.All)
            {
                line(credit.Name, Font.Size + 3f, FontStyle.Bold, palette.Text, first ? Px(34) : Px(24));
                line(credit.By, Font.Size, FontStyle.Regular, palette.Muted, Px(3));
                first = false;
            }
            line(Credit.Thanks, Font.Size, FontStyle.Italic, palette.Text, Px(34));
            window.Controls.Add(rows);
            Size inner = rows.PreferredSize;
            window.ClientSize = new Size(inner.Width + Px(4), inner.Height + Px(4));
            // The X, in the top right corner (over the rows).
            Label x = new Label();
            x.Text = "\u2715"; x.AutoSize = false; x.Size = new Size(Px(34), Px(30)); x.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            x.Font = new Font(Font.FontFamily, Font.Size + 2f, FontStyle.Bold); x.ForeColor = palette.Text; x.BackColor = palette.Input; x.Cursor = Cursors.Hand;
            // (Windows' own close symbol where it has its symbols; else the letter.)
            Font closeSymbols = new Font("Segoe MDL2 Assets", Font.Size + 1f);
            if (closeSymbols.Name == "Segoe MDL2 Assets") { x.Font = closeSymbols; x.Text = "\uE8BB"; } else { x.Text = "X"; }
            x.Name = "close";
            x.Location = new Point(window.ClientSize.Width - x.Width - Px(4), Px(4));
            x.MouseEnter += delegate { x.BackColor = Color.FromArgb(196, 43, 28); x.ForeColor = Color.White; };
            x.MouseLeave += delegate { x.BackColor = palette.Input; x.ForeColor = palette.Text; };
            window.Controls.Add(x);
            x.BringToFront();
            EventHandler shut = delegate { window.DialogResult = DialogResult.OK; window.Close(); };
            window.Click += shut; rows.Click += shut; x.Click += shut;
            foreach (Control c in rows.Controls) { c.Click += shut; c.Cursor = Cursors.Hand; }
            rows.Cursor = Cursors.Hand; window.Cursor = Cursors.Hand;
            window.KeyDown += delegate { shut(null, EventArgs.Empty); };
            return window;
        }

        // Over Add or remove voices whenever Config opens with no voice installed (after "Powered by", the
        // first time): where to start. OK, its X, Enter or Esc closes it.
        public const string FirstVoicesWords = "Select the voices you wish to download and install, then click Apply changes.\r\n(Voice quality varies. Sample before downloading.)";
        // The same in the language chosen when installing (shown above the English; Claude's translations,
        // not checked by a speaker of each, like the installer's note). The button's name stays English, as
        // the button is.
        public static readonly Dictionary<string, string> FirstVoicesTranslated = new Dictionary<string, string>
        {
            { "bg", "Изберете гласовете, които искате да изтеглите и инсталирате, след което щракнете върху „Apply changes“.\r\n(Качеството на гласовете е различно. Чуйте мостра, преди да изтеглите.)" },
            { "ca", "Seleccioneu les veus que voleu baixar i instal·lar i, després, feu clic a «Apply changes».\r\n(La qualitat de les veus varia. Escolteu una mostra abans de baixar-les.)" },
            { "cs", "Vyberte hlasy, které chcete stáhnout a nainstalovat, a potom klikněte na „Apply changes“.\r\n(Kvalita hlasů se liší. Před stažením si poslechněte ukázku.)" },
            { "cy", "Dewiswch y lleisiau rydych am eu llwytho i lawr a'u gosod, yna cliciwch “Apply changes”.\r\n(Mae ansawdd y lleisiau'n amrywio. Gwrandewch ar sampl cyn llwytho i lawr.)" },
            { "da", "Vælg de stemmer, du vil hente og installere, og klik derefter på »Apply changes«.\r\n(Stemmernes kvalitet varierer. Lyt til en prøve, før du henter.)" },
            { "de", "Wählen Sie die Stimmen aus, die Sie herunterladen und installieren möchten, und klicken Sie dann auf „Apply changes“.\r\n(Die Qualität der Stimmen ist unterschiedlich. Hören Sie vor dem Herunterladen eine Hörprobe an.)" },
            { "el", "Επιλέξτε τις φωνές που θέλετε να κατεβάσετε και να εγκαταστήσετε και, στη συνέχεια, κάντε κλικ στο «Apply changes».\r\n(Η ποιότητα των φωνών διαφέρει. Ακούστε ένα δείγμα πριν από τη λήψη.)" },
            { "es", "Seleccione las voces que desea descargar e instalar y, después, haga clic en «Apply changes».\r\n(La calidad de las voces varía. Escuche una muestra antes de descargarlas.)" },
            { "eu", "Hautatu deskargatu eta instalatu nahi dituzun ahotsak, eta egin klik «Apply changes» botoian.\r\n(Ahotsen kalitatea aldakorra da. Entzun lagin bat deskargatu aurretik.)" },
            { "fi", "Valitse äänet, jotka haluat ladata ja asentaa, ja napsauta sitten ”Apply changes”.\r\n(Äänten laatu vaihtelee. Kuuntele näyte ennen lataamista.)" },
            { "fr", "Sélectionnez les voix que vous souhaitez télécharger et installer, puis cliquez sur « Apply changes ».\r\n(La qualité des voix varie. Écoutez un extrait avant de les télécharger.)" },
            { "gl", "Seleccione as voces que desexa descargar e instalar e, despois, prema en «Apply changes».\r\n(A calidade das voces varía. Escoite unha mostra antes de descargalas.)" },
            { "hu", "Jelölje ki a letölteni és telepíteni kívánt hangokat, majd kattintson az „Apply changes” gombra.\r\n(A hangok minősége eltérő. Letöltés előtt hallgasson meg egy mintát.)" },
            { "is", "Veldu raddirnar sem þú vilt sækja og setja upp og smelltu svo á „Apply changes“.\r\n(Gæði raddanna eru misjöfn. Hlustaðu á sýnishorn áður en þú sækir.)" },
            { "it", "Seleziona le voci che vuoi scaricare e installare, poi fai clic su «Apply changes».\r\n(La qualità delle voci varia. Ascolta un campione prima di scaricarle.)" },
            { "lb", "Wielt d'Stëmmen aus, déi Dir eroflueden an installéiere wëllt, a klickt dann op „Apply changes“.\r\n(D'Qualitéit vun de Stëmmen ass ënnerschiddlech. Lauschtert eng Prouf, ier Dir eroflued.)" },
            { "lv", "Atlasiet balsis, kuras vēlaties lejupielādēt un instalēt, un pēc tam noklikšķiniet uz „Apply changes”.\r\n(Balsu kvalitāte atšķiras. Pirms lejupielādes noklausieties paraugu.)" },
            { "nl", "Selecteer de stemmen die u wilt downloaden en installeren en klik daarna op ‘Apply changes’.\r\n(De kwaliteit van de stemmen verschilt. Luister naar een voorbeeld voordat u downloadt.)" },
            { "no", "Velg stemmene du vil laste ned og installere, og klikk deretter på «Apply changes».\r\n(Kvaliteten på stemmene varierer. Lytt til en prøve før du laster ned.)" },
            { "pl", "Zaznacz głosy, które chcesz pobrać i zainstalować, a następnie kliknij „Apply changes”.\r\n(Jakość głosów jest różna. Przed pobraniem odsłuchaj próbkę.)" },
            { "pt", "Selecione as vozes que pretende transferir e instalar e, depois, clique em «Apply changes».\r\n(A qualidade das vozes varia. Ouça uma amostra antes de transferir.)" },
            { "ro", "Selectați vocile pe care doriți să le descărcați și să le instalați, apoi faceți clic pe „Apply changes”.\r\n(Calitatea vocilor variază. Ascultați o mostră înainte de descărcare.)" },
            { "ru", "Выберите голоса, которые хотите загрузить и установить, а затем нажмите «Apply changes».\r\n(Качество голосов различается. Прослушайте образец перед загрузкой.)" },
            { "sk", "Vyberte hlasy, ktoré chcete stiahnuť a nainštalovať, a potom kliknite na „Apply changes“.\r\n(Kvalita hlasov sa líši. Pred stiahnutím si vypočujte ukážku.)" },
            { "sl", "Izberite glasove, ki jih želite prenesti in namestiti, nato kliknite »Apply changes«.\r\n(Kakovost glasov se razlikuje. Pred prenosom poslušajte vzorec.)" },
            { "sr", "Izaberite glasove koje želite da preuzmete i instalirate, a zatim kliknite na „Apply changes“.\r\n(Kvalitet glasova se razlikuje. Poslušajte uzorak pre preuzimanja.)" },
            { "sv", "Markera de röster du vill hämta och installera och klicka sedan på ”Apply changes”.\r\n(Röstkvaliteten varierar. Lyssna på ett prov innan du hämtar.)" },
            { "tr", "İndirip yüklemek istediğiniz sesleri seçin, ardından “Apply changes” düğmesine tıklayın.\r\n(Ses kalitesi farklılık gösterir. İndirmeden önce bir örnek dinleyin.)" },
            { "uk", "Виберіть голоси, які хочете завантажити та встановити, а потім натисніть «Apply changes».\r\n(Якість голосів різна. Прослухайте зразок перед завантаженням.)" }
        };
        public Form FirstVoicesWindow()
        {
            Form window = new Form();
            window.Text = App.Name; window.Font = Font;
            window.FormBorderStyle = FormBorderStyle.None; window.ShowInTaskbar = false;
            window.StartPosition = FormStartPosition.CenterParent; window.KeyPreview = true;
            window.BackColor = palette.Input; window.ForeColor = palette.Text;
            window.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen edge = new Pen(palette.TabOn, Px(2))) { e.Graphics.DrawRectangle(edge, Px(1), Px(1), window.ClientSize.Width - Px(2), window.ClientSize.Height - Px(2)); }
            };
            int width = Px(340);
            // (Another language chosen when installing: its words first, then the English.)
            string own;
            string text = FirstVoicesTranslated.TryGetValue(Languages.InstallLanguage, out own) ? own + "\r\n\r\n" + FirstVoicesWords : FirstVoicesWords;
            if (text != FirstVoicesWords) { width = Px(400); }
            Label words = new Label();
            words.Name = "words"; words.UseMnemonic = false;
            words.Text = text; words.AutoSize = false; words.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            words.Font = new Font(Font.FontFamily, Font.Size + 1.5f); words.ForeColor = palette.Text; words.BackColor = palette.Input;
            words.Size = new Size(width, TextRenderer.MeasureText(text, words.Font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter).Height + Px(4));
            words.Location = new Point(Px(30), Px(40));
            window.Controls.Add(words);
            Button ok = Btn("OK");
            ok.Name = "ok"; ok.MinimumSize = new Size(Px(90), 0);
            ok.Anchor = AnchorStyles.Top | AnchorStyles.Left;      // (stays put when the window is sized below)
            ThemeOn(ok, palette);
            ok.DialogResult = DialogResult.OK;
            window.Controls.Add(ok);
            Size okSize = ok.PreferredSize;
            ok.Size = new Size(Math.Max(okSize.Width, Px(90)), okSize.Height);
            ok.Location = new Point(Px(30) + (width - ok.Width) / 2, words.Bottom + Px(22));
            window.ClientSize = new Size(width + Px(60), ok.Bottom + Px(24));
            window.AcceptButton = ok; window.CancelButton = ok;
            // The X, in the top right corner, as on "Powered by".
            Label x = new Label();
            x.AutoSize = false; x.Size = new Size(Px(34), Px(30)); x.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            x.ForeColor = palette.Text; x.BackColor = palette.Input; x.Cursor = Cursors.Hand;
            Font closeSymbols = new Font("Segoe MDL2 Assets", Font.Size + 1f);
            if (closeSymbols.Name == "Segoe MDL2 Assets") { x.Font = closeSymbols; x.Text = "\uE8BB"; }
            else { x.Font = new Font(Font.FontFamily, Font.Size + 2f, FontStyle.Bold); x.Text = "X"; }
            x.Name = "close";
            x.Location = new Point(window.ClientSize.Width - x.Width - Px(4), Px(4));
            x.MouseEnter += delegate { x.BackColor = Color.FromArgb(196, 43, 28); x.ForeColor = Color.White; };
            x.MouseLeave += delegate { x.BackColor = palette.Input; x.ForeColor = palette.Text; };
            x.Click += delegate { window.DialogResult = DialogResult.OK; window.Close(); };
            window.Controls.Add(x);
            x.BringToFront();
            window.Shown += delegate { ok.Focus(); };
            return window;
        }

        public static string ReaderExe { get { return Path.Combine(Path.Combine(App.Folder, "reader"), "ModernVoicesReader.exe"); } }
        // Opening the Reader can take a few seconds (Windows checks the program, then it starts Windows' speech
        // and lists the voices). 0.20.6 (his ask): a small "Opening the Reader..." window shows at once, over
        // Config, until a window of the new Reader is up (its own, or its "already open" question), it has
        // ended, or 60 s have passed; clicks on Open Reader meanwhile do nothing, so they can't start several
        // Readers. The click's time goes to the Reader (MODERNVOICES_CLICKED) for its start-up log.
        Form readerOpening;
        public bool ReaderOpening { get { return readerOpening != null; } }

        void OpenReader()
        {
            if (readerOpening != null) { return; }
            string exe = ReaderExe;
            if (!File.Exists(exe)) { StatusLabel.Text = "The Reader is not installed (" + exe + " is missing)."; return; }
            DateTime clicked = DateTime.UtcNow;
            Form window = OpeningWindow("Opening the Reader\u2026");
            readerOpening = window;
            window.Show(this);
            window.Update();
            Process reader = null;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(exe);
                start.UseShellExecute = false; start.WorkingDirectory = Path.GetDirectoryName(exe);
                start.EnvironmentVariables["MODERNVOICES_CLICKED"] = clicked.Ticks.ToString(CultureInfo.InvariantCulture);
                reader = Process.Start(start);
            }
            catch (Exception e) { StatusLabel.Text = "Could not open the Reader: " + e.Message; }
            Timer watch = new Timer();
            MethodInvoker finish = delegate
            {
                watch.Stop(); watch.Dispose();
                if (reader != null) { reader.Dispose(); }
                try { window.Close(); window.Dispose(); } catch (Exception) { }
                readerOpening = null;
            };
            if (reader == null) { finish(); return; }
            watch.Interval = 150;
            watch.Tick += delegate
            {
                bool up;
                try { reader.Refresh(); up = reader.HasExited || reader.MainWindowHandle != IntPtr.Zero; }
                catch (Exception) { up = true; }
                if (up || (DateTime.UtcNow - clicked).TotalSeconds > 60) { finish(); }
            };
            watch.Start();
        }

        // A small window with one line on it, centred over Config, in the theme's colours with the same edge
        // as the "Powered by" window. Not a dialog: Config goes on drawing under it.
        public Form OpeningWindow(string text)
        {
            Form window = new Form();
            window.Text = App.Name; window.Font = new Font(Font.FontFamily, Font.Size + 2f);
            window.FormBorderStyle = FormBorderStyle.None; window.ShowInTaskbar = false;
            window.StartPosition = FormStartPosition.Manual;
            window.BackColor = palette.Input; window.ForeColor = palette.Text;
            window.Cursor = Cursors.AppStarting;
            Label words = new Label();
            words.Text = text; words.AutoSize = false; words.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            words.BackColor = palette.Input; words.ForeColor = palette.Text; words.Font = window.Font;
            Size need = TextRenderer.MeasureText(text, window.Font);
            window.ClientSize = new Size(need.Width + Px(64), need.Height + Px(40));
            words.Bounds = new Rectangle(Px(2), Px(2), window.ClientSize.Width - Px(4), window.ClientSize.Height - Px(4));
            window.Controls.Add(words);
            window.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen edge = new Pen(palette.TabOn, Px(2))) { e.Graphics.DrawRectangle(edge, Px(1), Px(1), window.ClientSize.Width - Px(2), window.ClientSize.Height - Px(2)); }
            };
            Rectangle over = Bounds;
            window.Location = new Point(over.Left + (over.Width - window.Width) / 2, over.Top + (over.Height - window.Height) / 2);
            return window;
        }

        // Shows one of the tabs' pages; its button stands out.
        // ---- (0.24.4) Settings: switches that had no place in the window. The engine's (files beside its
        // log), and the Reader's own options (its state.json; a running Reader takes them at once).

        public CheckBox LegacyBox, VerboseBox, CloseToTrayBox, TrayNoticeBox, ScreenWarningBox, AutoReadBox, TidyBox, PreloadBox, ScriptNamesBox, ScriptNicknamesBox;
        public ComboBox TagColourBox;
        public TextBox TagHexBox;
        public Button TagAddButton, TagRemoveButton;        // (0.26.9) + and - for the custom colours kept
        public Label TagColourLabel, SaveTextLabel;
        public int NoteIndent { get { return Px(20); } }     // (where the settings' notes, and the ticks' words, start)
        public ComboBox SaveTextBox;
        public Button ResetNoticesButton, LogFolderButton;
        Font SectionFont;
        public Label ResetNoticesNote;
        public Label SettingsTitle;
        bool settingsReady, settingsFilling;

        // (0.26.8, his ask) More room between settings (a tick's top margin 16, was 8). With `side`: that button at the right
        // of the tick and its note, on their rows (vertically centred).
        CheckBox SettingBox(TableLayoutPanel frame, string text, string note, Button side = null)
        {
            CheckBox box = new CheckBox();
            box.Text = text; box.AutoSize = true; box.Anchor = AnchorStyles.Left;
            box.Margin = new Padding(3, Px(16), 3, 0);
            TableLayoutPanel into = frame;
            if (side != null)
            {
                TableLayoutPanel line = Line("fill", "auto");
                TableLayoutPanel stack = new TableLayoutPanel();
                stack.ColumnCount = 1; stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                stack.AutoSize = true; stack.AutoSizeMode = AutoSizeMode.GrowAndShrink; stack.Dock = DockStyle.Fill; stack.Margin = new Padding(0);
                side.Anchor = AnchorStyles.Right; side.Margin = new Padding(Px(12), Px(16), 3, 0);
                line.Controls.Add(stack, 0, 0); line.Controls.Add(side, 1, 0);
                Row(frame, line);
                into = stack;
            }
            Row(into, box);
            if (note != null) { SettingNote(into, note); }
            return box;
        }
        void SettingNote(TableLayoutPanel frame, string note)
        {
            Label words = Words(note, true);
            words.Margin = new Padding(Px(20), 0, 3, Px(2));
            Row(frame, words);
        }
        TableLayoutPanel SettingsSection(TableLayoutPanel page, string title)
        {
            TableLayoutPanel frame = Frame();
            frame.Margin = new Padding(frame.Margin.Left, Px(10), frame.Margin.Right, frame.Margin.Bottom);
            Label heading = Words(title, false, true);
            heading.Font = SectionFont;      // (0.26.8, his ask: larger)
            Row(frame, heading);
            Row(page, frame);
            return frame;
        }

        void BuildSettings(Panel tab)
        {
            TableLayoutPanel page = Rows(tab);
            SettingsTitle = Words("Settings", false, true);
            SettingsTitle.Font = HeadingFont;
            Row(page, SettingsTitle);

            TableLayoutPanel voices = SettingsSection(page, "Voices");
            LegacyBox = SettingBox(voices, "Use legacy voice generation",
                "Use sherpa-onnx if voices sound strange or won't speak with MV-Speech. Programs that are already open, this one " +
                "included, change over when they are next started.");
            LogFolderButton = Btn("Open log folder");
            VerboseBox = SettingBox(voices, "Detailed engine log",
                "Writes every line spoken into the engine's log, to help track down a problem. Leave it off normally: the log grows quickly.", LogFolderButton);

            TableLayoutPanel reader = SettingsSection(page, "Reader");
            CloseToTrayBox = SettingBox(reader, "Close to tray",
                "The Reader's X keeps it running in the notification area, by the clock. Exit it from its icon there.");
            TrayNoticeBox = SettingBox(reader, "Show a message when the Reader closes to the tray", null);
            AutoReadBox = SettingBox(reader, "Instantly read on copy", "Reads whatever you copy, in any program, as soon as you copy it.");
            TidyBox = SettingBox(reader, "Don't read links", "Leaves out links, code and the symbols of formatted text.");
            // (0.26.5, voice tags stage 5) Script lines, each switchable (both on); voice tags in { } are always on.
            ScriptNamesBox = SettingBox(reader, "Script lines with voice names",
                "A line starting with a voice's name and a colon, such as \"Alba: Hello there.\", is read in that voice, " +
                "and the name isn't read out. Turn it off if your texts start lines with names that should be read.");
            ScriptNicknamesBox = SettingBox(reader, "Script lines with nicknames",
                "The same for a line starting with a voice's nickname and a colon.");
            // (0.26.6, his ask) The colour tags and script lines' names are shown in: green (as the Reader's progress bar),
            // grey, or a colour of your own (#rrggbb).
            TableLayoutPanel tagLine = Line("auto", "auto", "auto", "fill");
            tagLine.Margin = new Padding(0, Px(16), 0, 0);
            TagColourBox = new ComboBox();
            TagColourBox.DropDownStyle = ComboBoxStyle.DropDownList; TagColourBox.Anchor = AnchorStyles.Left;
            // (0.26.9, his ask) Green, Grey, then each colour of his own kept (added with +, removed with -).
            TagColourBox.Items.AddRange(new object[] { "Green", "Grey" });
            TagColourBox.Width = TextRenderer.MeasureText("#DDDDDD", Font).Width + SystemInformation.VerticalScrollBarWidth + Px(18);
            // (0.26.17, his ask) Each colour's words drawn in that colour (Green the tags' green, Grey the window's dimmed text,
            // his own as typed), in the list and in the box; the row the mouse is on: a light shade behind it.
            TagColourBox.DrawMode = DrawMode.OwnerDrawFixed;
            TagColourBox.DrawItem += DrawTagColourItem;
            TagHexBox = new TextBox();
            TagHexBox.Width = TextRenderer.MeasureText("#DDDDDDD", Font).Width; TagHexBox.Anchor = AnchorStyles.Left; TagHexBox.MaxLength = 7;
            TagHexBox.Text = "#";
            TagAddButton = Btn(""); TagRemoveButton = Btn("");
            TagAddButton.AccessibleName = "Add colour"; TagRemoveButton.AccessibleName = "Remove colour";
            foreach (Button b in new Button[] { TagAddButton, TagRemoveButton })
            {
                b.AutoSize = false; b.Size = new Size(Px(30), TagHexBox.PreferredHeight + Px(4)); b.Anchor = AnchorStyles.Left; b.Margin = new Padding(Px(4), 0, 0, 0);
                b.Padding = new Padding(0);
            }
            // (0.26.12, his ask) + and - drawn, bold and centred (the font's signs sat low and thin).
            TagAddButton.Paint += delegate(object sender, PaintEventArgs e) { DrawPlusMinus(e.Graphics, TagAddButton, true); };
            TagRemoveButton.Paint += delegate(object sender, PaintEventArgs e) { DrawPlusMinus(e.Graphics, TagRemoveButton, false); };
            tips.SetToolTip(TagAddButton, "Keep the colour typed in the box as one of yours");
            tips.SetToolTip(TagRemoveButton, "Remove the colour chosen (Green and Grey can't be removed)");
            tagLine.ColumnCount = 6; tagLine.ColumnStyles.Clear();
            foreach (string kind in new string[] { "auto", "auto", "auto", "auto", "auto", "fill" })
            {
                tagLine.ColumnStyles.Add(kind == "fill" ? new ColumnStyle(SizeType.Percent, 100f) : new ColumnStyle(SizeType.AutoSize));
            }
            // (0.26.12, his ask) The label starts where the ticks' words do (as their notes do), the rest of the row after it.
            Label tagLabel = Beside("Colour of voice tags");
            tagLabel.Margin = new Padding(Px(20), tagLabel.Margin.Top, tagLabel.Margin.Right, tagLabel.Margin.Bottom);
            TagColourLabel = tagLabel;
            tagLine.Controls.Add(tagLabel, 0, 0); tagLine.Controls.Add(TagColourBox, 1, 0); tagLine.Controls.Add(TagHexBox, 2, 0);
            tagLine.Controls.Add(TagAddButton, 3, 0); tagLine.Controls.Add(TagRemoveButton, 4, 0);
            Row(reader, tagLine);
            SettingNote(reader, "Voice tags and the names starting script lines show in this colour in the Reader, as they aren't read out. " +
                "To add your own: type it after the # as six digits or letters a-f (such as ffffff, white) and press +. " +
                "Choose one of yours and press \u2212 to remove it.");
            // (0.26.2, his ask) The Reader's loading ahead can be switched off. (0.26.3, his wording.)
            PreloadBox = SettingBox(reader, "Preload voices into reader buffer",
                "When a text changes voices, gets the next voices ready in the background so each starts without a wait. " +
                "Turn it off if speech stutters on a slow PC.");
            ScreenWarningBox = SettingBox(reader, "Show the warning before Read screen", null);
            TableLayoutPanel saveLine = Line("auto", "auto", "fill");
            saveLine.Margin = new Padding(0, Px(16), 0, 0);
            SaveTextBox = new ComboBox();
            SaveTextBox.DropDownStyle = ComboBoxStyle.DropDownList; SaveTextBox.Anchor = AnchorStyles.Left;
            SaveTextBox.Items.AddRange(ReaderSettings.SaveWords);
            int widest = 0;
            foreach (string words in ReaderSettings.SaveWords) { widest = Math.Max(widest, TextRenderer.MeasureText(words, Font).Width); }
            SaveTextBox.Width = widest + SystemInformation.VerticalScrollBarWidth + Px(14);
            Label saveLabel = Beside("When the Reader closes with text in it");
            saveLabel.Margin = new Padding(Px(20), saveLabel.Margin.Top, saveLabel.Margin.Right, saveLabel.Margin.Bottom);
            SaveTextLabel = saveLabel;
            saveLine.Controls.Add(saveLabel, 0, 0); saveLine.Controls.Add(SaveTextBox, 1, 0);
            Row(reader, saveLine);
            SettingNote(reader, "Ask: asks whether to keep the text for next time. Always: keeps it without asking. Never: doesn't keep it.");
            // (0.26.8, his ask) Its note at the left (where the ticks start), the button at the right, on one row.
            ResetNoticesButton = Btn("Reset all notifications");
            ResetNoticesButton.Anchor = AnchorStyles.Right; ResetNoticesButton.Margin = new Padding(Px(12), 0, 3, 0);
            ResetNoticesNote = Words("Shows again every message you chose not to see again (\"Don't show this again\").", true);
            ResetNoticesNote.Dock = DockStyle.None; ResetNoticesNote.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            TableLayoutPanel resetLine = Line("fill", "auto");
            resetLine.Margin = new Padding(0, Px(16), 0, 0);
            resetLine.Controls.Add(ResetNoticesNote, 0, 0); resetLine.Controls.Add(ResetNoticesButton, 1, 0);
            Row(reader, resetLine);

            LegacyBox.CheckedChanged += delegate
            {
                if (settingsFilling) { return; }
                string failed = EngineSwitches.Set(EngineSwitches.Legacy, LegacyBox.Checked);
                SettingSaved(failed, LegacyBox.Checked ? "Legacy voice generation (sherpa-onnx) is on: programs use it once they are restarted."
                    : "MV-Speech is on again: programs use it once they are restarted.");
            };
            VerboseBox.CheckedChanged += delegate
            {
                if (settingsFilling) { return; }
                string failed = EngineSwitches.Set(EngineSwitches.Verbose, VerboseBox.Checked);
                SettingSaved(failed, VerboseBox.Checked ? "The engine's log now has every line spoken." : "The engine's log is back to its short form.");
            };
            LogFolderButton.Click += delegate
            {
                try { Directory.CreateDirectory(EngineSwitches.Folder); Process.Start("explorer.exe", "\"" + EngineSwitches.Folder + "\""); }
                catch (Exception e) { StatusLabel.Text = "The log folder did not open: " + e.Message; }
            };
            ReaderFlag(CloseToTrayBox, "CloseToTray", false);
            ReaderFlag(TrayNoticeBox, "TrayNoticeOff", true);
            ReaderFlag(AutoReadBox, "AutoRead", false);
            ReaderFlag(TidyBox, "Tidy", false);
            ReaderFlag(PreloadBox, "Preload", false);
            ReaderFlag(ScriptNamesBox, "ScriptNames", false);
            ReaderFlag(ScriptNicknamesBox, "ScriptNicknames", false);
            TagColourBox.SelectedIndexChanged += delegate
            {
                if (settingsFilling || TagColourBox.SelectedIndex < 0) { return; }
                string chosen = TagChoice();
                SettingSaved(ReaderSettings.Set("TagColour", chosen), null);
                ShowTagChoice();
            };
            TagAddButton.Click += delegate { AddTagColour(); };
            TagRemoveButton.Click += delegate { RemoveTagColour(); };
            TagHexBox.TextChanged += delegate
            {
                // (0.26.8, his ask) The '#' always there, then up to six digits or letters a-f.
                if (!hexTidying)
                {
                    string typed = TagHexBox.Text, kept = "";
                    foreach (char c in typed) { if (Uri.IsHexDigit(c) && kept.Length < 6) { kept += c; } }
                    string tidy = "#" + kept;
                    if (tidy != typed)
                    {
                        int caret = 1, upTo = Math.Min(typed.Length, TagHexBox.SelectionStart);
                        for (int k = 0, n = 0; k < upTo; k++) { if (Uri.IsHexDigit(typed[k]) && n < 6) { n++; caret = n + 1; } }
                        hexTidying = true;
                        TagHexBox.Text = tidy;
                        TagHexBox.SelectionStart = Math.Min(tidy.Length, Math.Max(1, caret));
                        hexTidying = false;
                    }
                }
            };
            // (0.26.8, his ask) Enter, or a click anywhere else, leaves the box; leaving it applies what was typed (a colour
            // not finished: the one saved comes back).
            TagHexBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; ActiveControl = null; }
            };
            TagHexBox.Leave += delegate
            {
                // (Left by pressing +: + itself keeps what was typed as a new colour, not in place of the one chosen.)
                if (Control.MouseButtons == MouseButtons.Left && TagAddButton.ClientRectangle.Contains(TagAddButton.PointToClient(Cursor.Position))) { return; }
                ApplyTagHex();
            };
            tab.MouseDown += delegate { if (TagHexBox.Focused) { ActiveControl = null; } };
            LeaveHexOnClick(tab);
            ReaderFlag(ScreenWarningBox, "ScreenWarningOff", true);
            SaveTextBox.SelectedIndexChanged += delegate
            {
                if (settingsFilling || SaveTextBox.SelectedIndex < 0) { return; }
                SettingSaved(ReaderSettings.Set("SaveText", ReaderSettings.SaveModes[SaveTextBox.SelectedIndex]), null);
            };
            ResetNoticesButton.Click += delegate
            {
                Dictionary<string, object> back = new Dictionary<string, object>();
                back["TrayNoticeOff"] = false; back["ScreenWarningOff"] = false;
                string failed = ReaderSettings.Set(back);
                UpdateSettings();
                SettingSaved(failed, "Every message you had turned off will show again.");
            };
            settingsReady = true;
            UpdateSettings();
        }

        bool hexTidying;
        // (0.26.12) A bold + or -, centred in its button; dimmed when the button is greyed.
        void DrawPlusMinus(Graphics g, Button b, bool plus)
        {
            Color ink = b.Enabled ? b.ForeColor : (palette != null ? palette.Muted : SystemColors.GrayText);
            float w = b.ClientSize.Width, h = b.ClientSize.Height;
            float arm = Math.Min(w, h) * 0.5f, thick = Math.Max(2f, Px(3));
            float cx = (float)Math.Round(w / 2f), cy = (float)Math.Round(h / 2f);
            // (0.26.13, his ask) The + looked a little right of and below the centre: nudged left and up.
            // (0.26.17, his ask) Then 1 px down again: only the left nudge kept.
            if (plus) { cx -= Math.Max(1, Px(1)); }
            using (SolidBrush fill = new SolidBrush(ink))
            {
                g.FillRectangle(fill, cx - arm / 2f, cy - thick / 2f, arm, thick);
                if (plus) { g.FillRectangle(fill, cx - thick / 2f, cy - arm / 2f, thick, arm); }
            }
        }

        // (0.26.9) The setting the dropdown's choice stands for: "green", "grey" or a kept "#rrggbb".
        string TagChoice()
        {
            int at = TagColourBox.SelectedIndex;
            return at <= 0 ? "green" : at == 1 ? "grey" : (string)TagColourBox.Items[at];
        }
        // The box shows the colour chosen (just "#" for Green and Grey); - is greyed for Green and Grey.
        void ShowTagChoice()
        {
            int at = TagColourBox.SelectedIndex;
            hexTidying = true; TagHexBox.Text = at >= 2 ? (string)TagColourBox.Items[at] : "#"; hexTidying = false;
            TagRemoveButton.Enabled = at >= 2;
        }
        List<string> KeptTagColours()
        {
            List<string> kept = new List<string>();
            for (int k = 2; k < TagColourBox.Items.Count; k++) { kept.Add((string)TagColourBox.Items[k]); }
            return kept;
        }
        // Saves the colours kept and the one chosen, and shows them.
        void SaveTagColours(List<string> kept, string chosen)
        {
            Dictionary<string, object> both = new Dictionary<string, object>();
            both["TagColours"] = kept.ToArray(); both["TagColour"] = chosen;
            string failed = ReaderSettings.Set(both);
            UpdateSettings();
            SettingSaved(failed, null);
        }
        public static readonly Color TagGreen = Color.FromArgb(3, 242, 15);      // (as the Reader's: #03F20F)
        // A row of the tag colour list: its colour (null: no row).
        public Color? TagItemColour(int index)
        {
            if (index < 0 || index >= TagColourBox.Items.Count) { return null; }
            if (index == 0) { return TagGreen; }
            if (index == 1) { return palette != null ? palette.Muted : Color.DimGray; }
            string hex = ReaderSettings.HexColour(Convert.ToString(TagColourBox.Items[index]));
            if (hex == null) { return palette != null ? palette.Text : SystemColors.ControlText; }
            int v = int.Parse(hex.Substring(1), NumberStyles.HexNumber);
            return Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255);
        }
        // How bright a colour looks (0 black to 1 white: WCAG's relative luminance).
        public static double Lightness(Color c)
        {
            Func<int, double> lin = delegate(int v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * lin(c.R) + 0.7152 * lin(c.G) + 0.0722 * lin(c.B);
        }
        // The row's background for a colour's words: the box's own, or where they'd be hard to read on it (a contrast
        // under 2.5 to 1), a light grey (in the dark) or a dark grey (in the light).
        public static Color TagRowBack(Color words, Color back)
        {
            double a = Lightness(words), b = Lightness(back);
            double contrast = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            if (contrast >= 2.5) { return back; }
            return a < 0.18 ? Color.FromArgb(225, 225, 225) : Color.FromArgb(45, 45, 45);
        }
        void DrawTagColourItem(object sender, DrawItemEventArgs e)
        {
            Color back = TagColourBox.BackColor;
            bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
            Color? colour = TagItemColour(e.Index);
            // (0.26.18, his ask) A colour hard to read on the box's background (dark on dark, light on light): its row gets
            // the opposite shade behind it, in the list and in the box.
            if (colour != null) { back = TagRowBack(colour.Value, back); }
            if (inList && (e.State & DrawItemState.Selected) != 0)
            {
                Color text = Lightness(back) < 0.5 ? Color.White : Color.Black;
                back = Color.FromArgb((back.R * 4 + text.R) / 5, (back.G * 4 + text.G) / 5, (back.B * 4 + text.B) / 5);
            }
            using (SolidBrush fill = new SolidBrush(back)) { e.Graphics.FillRectangle(fill, e.Bounds); }
            if (colour == null) { return; }
            Rectangle words = new Rectangle(e.Bounds.X + Px(2), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Px(2)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(TagColourBox.Items[e.Index]), TagColourBox.Font, words, colour.Value,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (!inList && (e.State & DrawItemState.Focus) != 0) { ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds); }
        }

        // (0.26.9) +: the colour typed kept (if it isn't already) and chosen.
        public void AddTagColour()
        {
            string hex = ReaderSettings.HexColour(TagHexBox.Text);
            if (hex == null)
            {
                StatusLabel.Text = "Type a colour after the # first: six digits or letters a-f, such as ffffff.";
                TagHexBox.Focus(); TagHexBox.SelectionStart = TagHexBox.TextLength;
                return;
            }
            List<string> kept = KeptTagColours();
            if (!kept.Contains(hex)) { kept.Add(hex); }
            SaveTagColours(kept, hex);
            StatusLabel.Text = "Voice tags are shown in " + hex + ".";
        }
        // (0.26.9) -: the kept colour chosen removed; Green chosen in its place.
        public void RemoveTagColour()
        {
            if (TagColourBox.SelectedIndex < 2) { return; }
            List<string> kept = KeptTagColours();
            string gone = (string)TagColourBox.SelectedItem;
            kept.Remove(gone);
            SaveTagColours(kept, "green");
            StatusLabel.Text = gone + " removed; voice tags are green.";
        }
        // (0.26.8) Leaving the box (Enter, Escape, a click elsewhere) applies what was typed: (0.26.9) with one of his colours
        // chosen, that colour is changed to it; with Green or Grey, it is kept as a new one (as + does). A colour not
        // finished: the box shows the chosen one again.
        public void ApplyTagHex()
        {
            if (settingsFilling) { return; }
            string typed = TagHexBox.Text.Trim();
            if (typed == "#" || typed.Length == 0) { ShowTagChoice(); return; }
            string hex = ReaderSettings.HexColour(typed);
            int at = TagColourBox.SelectedIndex;
            if (hex == null)
            {
                StatusLabel.Text = "That colour isn't complete: type six digits or letters a-f after the #, such as ffffff.";
                ShowTagChoice();
                return;
            }
            if (at >= 2 && (string)TagColourBox.Items[at] == hex) { ShowTagChoice(); return; }
            List<string> kept = KeptTagColours();
            if (at >= 2) { kept[at - 2] = hex; } else if (!kept.Contains(hex)) { kept.Add(hex); }
            List<string> once = new List<string>();
            foreach (string k in kept) { if (!once.Contains(k)) { once.Add(k); } }
            SaveTagColours(once, hex);
            StatusLabel.Text = "Voice tags are shown in " + hex + ".";
        }
        // A click on the page's background, its words or frames (things that can't take the focus) while typing a colour:
        // the box is left, as a click on anything else leaves it.
        void LeaveHexOnClick(Control under)
        {
            foreach (Control c in under.Controls)
            {
                if (c is TextBoxBase || c is ComboBox || c is ButtonBase || c is ListView || c is ScrollBar || c is TrackBar) { continue; }
                c.MouseDown += delegate { if (TagHexBox.Focused) { ActiveControl = null; } };
                LeaveHexOnClick(c);
            }
        }
        // A tick box for one of the Reader's true/false settings (turnedOff: ticked means the setting is false,
        // as "Show the message" is TrayNoticeOff false).
        void ReaderFlag(CheckBox box, string name, bool turnedOff)
        {
            box.CheckedChanged += delegate
            {
                if (settingsFilling) { return; }
                SettingSaved(ReaderSettings.Set(name, turnedOff ? !box.Checked : box.Checked), null);
            };
        }

        void SettingSaved(string failed, string done)
        {
            if (failed != null) { StatusLabel.Text = "The setting was not saved: " + failed; UpdateSettings(); }
            else if (done != null) { StatusLabel.Text = done; }
        }

        // The Settings page's values, as the files have them now.
        public void UpdateSettings()
        {
            if (!settingsReady) { return; }
            settingsFilling = true;
            try
            {
                LegacyBox.Checked = EngineSwitches.IsOn(EngineSwitches.Legacy);
                VerboseBox.Checked = EngineSwitches.IsOn(EngineSwitches.Verbose);
                CloseToTrayBox.Checked = ReaderSettings.Flag("CloseToTray", true);
                TrayNoticeBox.Checked = !ReaderSettings.Flag("TrayNoticeOff", false);
                AutoReadBox.Checked = ReaderSettings.Flag("AutoRead", false);
                TidyBox.Checked = ReaderSettings.Flag("Tidy", true);
                PreloadBox.Checked = ReaderSettings.Flag("Preload", true);
                ScriptNamesBox.Checked = ReaderSettings.Flag("ScriptNames", true);
                ScriptNicknamesBox.Checked = ReaderSettings.Flag("ScriptNicknames", true);
                string tagColour = ReaderSettings.Text("TagColour", "green");
                string tagHex = ReaderSettings.HexColour(tagColour);
                TagColourBox.BeginUpdate();
                while (TagColourBox.Items.Count > 2) { TagColourBox.Items.RemoveAt(2); }
                foreach (string kept in ReaderSettings.Texts("TagColours"))
                {
                    string k = ReaderSettings.HexColour(kept);
                    if (k != null && !TagColourBox.Items.Contains(k)) { TagColourBox.Items.Add(k); }
                }
                if (tagHex != null && !TagColourBox.Items.Contains(tagHex)) { TagColourBox.Items.Add(tagHex); }
                TagColourBox.EndUpdate();
                TagColourBox.SelectedIndex = tagHex != null ? TagColourBox.Items.IndexOf(tagHex) : tagColour == "grey" ? 1 : 0;
                ShowTagChoice();
                ScreenWarningBox.Checked = !ReaderSettings.Flag("ScreenWarningOff", false);
                SaveTextBox.SelectedIndex = Array.IndexOf(ReaderSettings.SaveModes, ReaderSettings.SaveMode);
            }
            finally { settingsFilling = false; }
        }

        public void ShowPage(int index)
        {
            PageIndex = index;
            if (index < TabButtons.Count) { lastTab = index; }
            // Apply changes and Done are for Add or remove voices: nothing else needs applying.
            if (DoneButton != null) { DoneButton.Visible = index == 3; ApplyButton.Visible = index == 3; }
            // (0.24.4) The cog in the text's colour while Settings is open, else the header's grey; the page's
            // values read again each time it opens (the Reader may have changed its own).
            if (SettingsButton != null && palette != null) { SettingsButton.ForeColor = index == SettingsPage ? palette.Text : palette.Muted; }
            if (index == SettingsPage && settingsReady) { UpdateSettings(); }
            for (int i = 0; i < Pages.Count; i++)
            {
                Pages[i].Visible = i == index;
                if (i >= TabButtons.Count) { continue; }
                Button b = TabButtons[i];
                b.Font = i == index ? boldFont : Font;
                if (palette != null)
                {
                    b.BackColor = i == index ? palette.Input : palette.Tab;
                    b.ForeColor = i == index ? palette.Text : palette.TabText;
                    b.FlatAppearance.BorderColor = i == index ? palette.TabOn : palette.TabEdge;
                }
            }

        }

        // A list's column headings are drawn by the program when dark (Windows draws them light only), and
        // so are its rows (Windows would draw the selected one unreadably on a dark list).
        void DarkHeader(ListView view)
        {
            view.DrawColumnHeader += DrawHeading;
            view.DrawItem += delegate { };
            view.DrawSubItem += DrawCell;
        }
        void DrawHeading(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            ListView view = (ListView)sender;
            // (Light: Windows' own heading, arrows and all; the play column's speaker on Windows' background.)
            bool speakerHeading = view == InstalledList && e.ColumnIndex == IconColumn;
            if (!palette.Dark)
            {
                if (!speakerHeading) { e.DrawDefault = true; return; }
                e.DrawBackground();
                DrawHeadingSpeaker(e.Graphics, e.Bounds, SystemColors.ControlText);
                return;
            }
            using (SolidBrush fill = new SolidBrush(palette.Raised)) { e.Graphics.FillRectangle(fill, e.Bounds); }
            using (Pen line = new Pen(palette.Border)) { e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4); }
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (e.Header.TextAlign == HorizontalAlignment.Center) { flags |= TextFormatFlags.HorizontalCenter; }
            // The column sorted by has a small arrow at the top of its heading, as Windows draws it: up for A
            // to Z, down for Z to A.
            RowSorter sorter;
            if (sorters.TryGetValue(view, out sorter) && sorter.Column == e.ColumnIndex)
            {
                float mid = e.Bounds.X + e.Bounds.Width / 2f, w = Math.Max(3, Px(4)), top = e.Bounds.Y + Math.Max(1, Px(1)), h = Math.Max(2, Px(3));
                PointF[] arrow = sorter.Down
                    ? new PointF[] { new PointF(mid - w, top), new PointF(mid + w, top), new PointF(mid, top + h) }
                    : new PointF[] { new PointF(mid - w, top + h), new PointF(mid + w, top + h), new PointF(mid, top) };
                System.Drawing.Drawing2D.SmoothingMode was = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush mark = new SolidBrush(palette.Muted)) { e.Graphics.FillPolygon(mark, arrow); }
                e.Graphics.SmoothingMode = was;
            }
            if (speakerHeading) { DrawHeadingSpeaker(e.Graphics, e.Bounds, palette.Text); return; }
            Rectangle inside = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, view.Font, inside, palette.Text, flags);
        }
        void DrawCell(object sender, DrawListViewSubItemEventArgs e)
        {
            ListView view = (ListView)sender;
            ColumnHeader column = view.Columns[e.ColumnIndex];
            int x = e.Bounds.X;
            // (Windows gives the first column's cell as the whole row: once that column has been dragged
            // elsewhere, its place is after the columns now left of it.)
            if (e.ColumnIndex == 0 && column.DisplayIndex > 0)
            {
                x = e.Item.Bounds.X;
                foreach (ColumnHeader other in view.Columns) { if (other.DisplayIndex < column.DisplayIndex) { x += other.Width; } }
            }
            Rectangle cell = new Rectangle(x, e.Bounds.Y, column.Width, e.Bounds.Height);
            // (Light, as Windows draws a list: the selection's colour while it has the focus, grey without.)
            Color back = palette.Input, fore = palette.Text;
            if (e.Item.Selected)
            {
                if (palette.Dark) { back = palette.Selected; }
                else if (view.Focused) { back = SystemColors.Highlight; fore = SystemColors.HighlightText; }
                else { back = SystemColors.Control; }
            }
            using (SolidBrush fill = new SolidBrush(back)) { e.Graphics.FillRectangle(fill, cell); }
            if (view == InstalledList && e.Item.Tag is InstalledRow)
            {
                InstalledRow row = (InstalledRow)e.Item.Tag;
                if (e.ColumnIndex == IconColumn)
                {
                    bool says = RowSpeaking(row);
                    DrawSpeaker(e.Graphics, cell, says, e.Item.Selected ? (says ? StopRed : PlayGreen) : fore);
                    return;
                }
                if (e.ColumnIndex == DefaultColumn) { DrawDot(e.Graphics, cell, row.IsDefault, fore); return; }
                if (e.ColumnIndex == NickColumn && e.SubItem.Text.Length == 0 && row.Entry != null)
                {
                    // (Grey; on a light list's blue selection, a paler white.)
                    Color hint = !palette.Dark && e.Item.Selected && view.Focused ? Color.FromArgb(200, 215, 235) : palette.Muted;
                    Rectangle hintBox = new Rectangle(cell.X + 4, cell.Y, Math.Max(0, cell.Width - 8), cell.Height);
                    TextFormatFlags hintFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                    if (column.TextAlign == HorizontalAlignment.Center) { hintFlags |= TextFormatFlags.HorizontalCenter; }
                    TextRenderer.DrawText(e.Graphics, NickHint, e.Item.Font, hintBox, hint, hintFlags);
                    return;
                }
            }
            int left = cell.X + 4;
            if (e.ColumnIndex == 0 && view.CheckBoxes)
            {
                int box = view.StateImageList != null ? view.StateImageList.ImageSize.Width : Px(16);
                Boxes.Draw(e.Graphics, new Rectangle(left, cell.Y + (cell.Height - box) / 2, box, box), e.Item.Checked);
                left += box + 4;
            }
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (column.TextAlign == HorizontalAlignment.Center) { flags |= TextFormatFlags.HorizontalCenter; }
            Rectangle inside = new Rectangle(left, cell.Y, Math.Max(0, cell.Right - left - 4), cell.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.Item.Font, inside, fore, flags);
        }

        // ---- the Voice manager list's speakers, dots and nickname cells (0.18.16)

        // A row's play button: a solid triangle, or a solid stop square while its voice is speaking (0.18.22;
        // drawn, not a font's sign, so both are filled).
        void DrawSpeaker(Graphics g, Rectangle cell, bool speaking, Color colour)
        {
            float mid = cell.X + cell.Width / 2f, middle = cell.Y + cell.Height / 2f;
            System.Drawing.Drawing2D.SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (SolidBrush ink = new SolidBrush(colour))
            {
                if (speaking)
                {
                    float side = Px(11);
                    g.FillRectangle(ink, mid - side / 2f, middle - side / 2f, side, side);
                }
                else
                {
                    // (Its point to the right; moved a little right, so it looks centred.)
                    float h = Px(13), w = h * 0.87f, left = mid - w / 2f + w / 8f;
                    g.FillPolygon(ink, new PointF[] { new PointF(left, middle - h / 2f), new PointF(left + w, middle), new PointF(left, middle + h / 2f) });
                }
            }
            g.SmoothingMode = was;
        }
        // The play column's heading: a speaker (Segoe MDL2 Assets E767, else the word "Play").
        void DrawHeadingSpeaker(Graphics g, Rectangle bounds, Color colour)
        {
            bool mdl2 = symbolFont.Name == "Segoe MDL2 Assets";
            TextRenderer.DrawText(g, mdl2 ? "\uE767" : "Play", mdl2 ? symbolFont : InstalledList.Font, bounds, colour,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        // A ring in the middle of the cell, filled for Windows' default voice (as the Reader's voice list has them).
        void DrawDot(Graphics g, Rectangle cell, bool filled, Color colour)
        {
            int size = Px(13);
            float left = cell.X + (cell.Width - size) / 2f, top = cell.Y + (cell.Height - size) / 2f;
            System.Drawing.Drawing2D.SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (Pen ring = new Pen(colour, Math.Max(1f, Px(12) / 10f))) { g.DrawEllipse(ring, left, top, size, size); }
            if (filled)
            {
                float inner = size - Px(6);
                using (SolidBrush dot = new SolidBrush(colour)) { g.FillEllipse(dot, left + (size - inner) / 2f, top + (size - inner) / 2f, inner, inner); }
            }
            g.SmoothingMode = was;
        }

        // The name programs see for a row's voice (what Preview says it with).
        static string SpokenName(InstalledRow row)
        {
            return row.Entry != null ? Voices.DisplayName(row.Entry, row.Speaker) : row.Key;
        }
        public bool RowSpeaking(InstalledRow row)
        {
            return row != null && talking != null && talking == SpokenName(row) && PreviewTalking;
        }
        public bool RowSpeaking(int index) { return RowSpeaking((InstalledRow)InstalledList.Items[index].Tag); }

        // Which column is at x (the list's own coordinates) on an item's line, as the columns stand now.
        static int ColumnAt(ListView view, ListViewItem item, int x)
        {
            int at = item.GetBounds(ItemBoundsPortion.Entire).X;
            foreach (ColumnHeader column in ColumnOrder(view))
            {
                if (x >= at && x < at + column.Width) { return column.Index; }
                at += column.Width;
            }
            return -1;
        }
        // A cell's place in the list, as the columns stand now.
        public static Rectangle CellBounds(ListView view, ListViewItem item, int columnIndex)
        {
            Rectangle line = item.GetBounds(ItemBoundsPortion.Entire);
            int x = line.X;
            ColumnHeader wanted = view.Columns[columnIndex];
            foreach (ColumnHeader column in ColumnOrder(view))
            {
                if (column == wanted) { break; }
                x += column.Width;
            }
            return new Rectangle(x, line.Y, wanted.Width, line.Height);
        }

        // What the pointer resting on a voice's name or speaker says (0.18.22, his words).
        public const string NameTip = "Double click or press voice's 'play' button to preview";
        // An empty nickname cell says this, in grey (0.18.22).
        public const string NickHint = "Add nickname";
        // What the pointer resting on a nickname says (0.19.2, his words).
        public const string NickTip = "Type nickname and press enter";

        int rowSelectedAt;      // (when the selected row last changed: a click on its nickname then only selects it)
        int pointerCell = -1;

        // A click in the list: on a speaker, that row's voice speaks (or stops); on a dot, that voice becomes
        // Windows' default; on the nickname of the row already selected, its cell opens for typing.
        void InstalledClicked(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || Busy) { return; }
            ListViewHitTestInfo hit = InstalledList.HitTest(e.Location);
            if (hit.Item == null) { return; }
            int column = ColumnAt(InstalledList, hit.Item, e.X);
            if (column == IconColumn) { PlayRow(hit.Item); }
            else if (column == DefaultColumn) { DefaultRow(hit.Item); }
            else if (column == NickColumn && unchecked(Environment.TickCount - rowSelectedAt) > SystemInformation.DoubleClickTime && hit.Item.Selected) { BeginNickEdit(); }
        }
        // The hand over a speaker or a dot, and what it does in a tooltip.
        void InstalledPointer(object sender, MouseEventArgs e)
        {
            ListViewHitTestInfo hit = InstalledList.HitTest(e.Location);
            int column = hit.Item != null ? ColumnAt(InstalledList, hit.Item, e.X) : -1;
            int cell = hit.Item != null && (column == IconColumn || column == DefaultColumn || column == NickColumn || column == VoiceColumn || column == SpeakerColumn) ? hit.Item.Index * 16 + column : -1;
            InstalledList.Cursor = column == IconColumn || column == DefaultColumn ? Cursors.Hand : Cursors.Default;
            if (cell == pointerCell) { return; }
            pointerCell = cell;
            string tip = "";
            if (cell >= 0)
            {
                InstalledRow row = (InstalledRow)hit.Item.Tag;
                if (column == IconColumn) { tip = RowSpeaking(row) ? "Stop" : "Hear this voice say the text below"; }
                else if (column == DefaultColumn) { tip = row.IsDefault ? "Windows' default voice" : "Make this Windows' default voice"; }
                else if (column == VoiceColumn || column == SpeakerColumn) { tip = NameTip; }
                else if (row.Entry != null) { tip = NickTip; }
            }
            ShowListTip(tip);
        }
        // The list's tooltips are shown by the program (0.18.24): Windows' own goes quiet after a click until
        // the pointer leaves the control, and the whole list is one control, so once a row had been clicked
        // (selected) none showed. Now: after the usual pause in a cell, its tip shows beneath the pointer; a
        // click hides it, and moving on after the click shows the next one.
        Timer listTipTimer;
        string listTip = "";
        public string ListTipShown = "";      // (for the build's test: what the last shown tip said)
        public Point ListTipAt;               // (and where, in the list's coordinates)
        public const int ListTipDelay = 1200;  // (ms the pointer rests before a tip shows: longer since 0.19.2, his ask)
        void ShowListTip(string tip)
        {
            HideListTip();
            listTip = tip;
            if (tip.Length == 0) { return; }
            if (listTipTimer == null)
            {
                listTipTimer = new Timer();
                listTipTimer.Tick += delegate
                {
                    listTipTimer.Stop();
                    if (listTip.Length == 0 || InstalledList.IsDisposed || !InstalledList.IsHandleCreated) { return; }
                    Point at = InstalledList.PointToClient(Cursor.Position);
                    if (!InstalledList.ClientRectangle.Contains(at)) { return; }
                    // (0.19.1) Right of the pointer as well as below it: the arrow and the hand cover the tip's
                    // first letters otherwise ("Hear" lost its H). Half the pointer's width, and never under Px(16).
                    Size pointer = (Cursor.Current ?? Cursors.Default).Size;
                    ListTipAt = new Point(at.X + Math.Max(Px(16), pointer.Width / 2), at.Y + pointer.Height * 2 / 3);
                    tips.Show(listTip, InstalledList, ListTipAt.X, ListTipAt.Y, tips.AutoPopDelay);
                    ListTipShown = listTip;
                };
            }
            listTipTimer.Interval = ListTipDelay;
            listTipTimer.Start();
        }
        // (For the build's test: the pointer at a place in the list, and a click there, as the mouse makes them.)
        public void PointerInList(Point at) { InstalledPointer(InstalledList, new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, 0)); }
        public void PressInList() { listTip = ""; HideListTip(); pointerCell = -1; }
        void HideListTip()
        {
            if (listTipTimer != null) { listTipTimer.Stop(); }
            try { tips.Hide(InstalledList); } catch (Exception) { }
        }
        // Selects a row (as a click on it does) and makes it the one the sliders show.
        void SelectRow(ListViewItem item)
        {
            if (!item.Selected) { item.Selected = true; }
            item.Focused = true;
            if (CurrentInstalled != item.Tag) { UpdateInstalled(); }
        }
        // A row's speaker clicked: its voice says the preview text; clicked while it speaks, it stops.
        public void PlayRow(ListViewItem item)
        {
            if (Busy || item == null) { return; }
            SelectRow(item);
            string name = SpokenName((InstalledRow)item.Tag);
            TogglePreview(name, name, null);
        }
        public void ClickSpeaker(int index) { PlayRow(InstalledList.Items[index]); }
        // A row double-clicked: its nickname opens for typing; elsewhere (not the speaker or the dot, whose
        // first click has done its work) its voice plays, or stops if it is speaking (0.18.19).
        public void RowDoubleClicked(ListViewItem item, int column)
        {
            if (column == NickColumn) { BeginNickEdit(); }
            else if (column != IconColumn && column != DefaultColumn) { PlayRow(item); }
        }
        // A row's dot clicked: its voice becomes Windows' default (the default's own dot: nothing).
        public void DefaultRow(ListViewItem item)
        {
            if (Busy || item == null) { return; }
            SelectRow(item);
            if (!((InstalledRow)item.Tag).IsDefault) { SetDefaultVoice(); }
        }
        public void ClickDefaultDot(int index) { DefaultRow(InstalledList.Items[index]); }

        // The selected voice's folder in File Explorer (the build's test only notes it: OpenFolders off).
        public static bool OpenFolders = true;
        public string FolderOpened;
        public void OpenVoiceFolder()
        {
            InstalledRow row = CurrentInstalled;
            if (row == null || !Directory.Exists(row.Dir)) { return; }
            FolderOpened = row.Dir;
            if (!OpenFolders) { return; }
            try { Process.Start("explorer.exe", "\"" + row.Dir + "\""); }
            catch (Exception e) { StatusLabel.Text = "The voice's folder did not open: " + e.Message; }
        }

        // The nickname typed in its cell: a box laid over the cell while typing. Enter (or clicking away)
        // saves it, Esc leaves it as it was.
        InstalledRow nickEditing;
        string nickEditingId;
        readonly Timer nickFollow = new Timer();
        public bool NickEditing { get { return nickEditing != null; } }

        void BuildNickEditor()
        {
            NickBox = new TextBox();
            NickBox.MaxLength = 40; NickBox.Visible = false; NickBox.BorderStyle = BorderStyle.FixedSingle;
            NickBox.AutoSize = false; NickBox.Font = voiceListFont;
            InstalledList.Controls.Add(NickBox);
            // (Enter and Esc are the box's, not the window's Close.)
            NickBox.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) { e.IsInputKey = true; } };
            NickBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; EndNickEdit(true); }
                else if (e.KeyCode == Keys.Escape) { e.Handled = true; e.SuppressKeyPress = true; EndNickEdit(false); }
            };
            NickBox.LostFocus += delegate { if (nickEditing != null) { EndNickEdit(true); } };
            InstalledList.SelectedIndexChanged += delegate { rowSelectedAt = Environment.TickCount; UpdateStepButtons(); };
            // It stays over its cell while the list scrolls or its columns change; if the row goes, so does it.
            nickFollow.Interval = 100;
            nickFollow.Tick += delegate { PlaceNickBox(); };
        }
        ListViewItem NickItem()
        {
            foreach (ListViewItem item in InstalledList.Items)
            {
                InstalledRow row = (InstalledRow)item.Tag;
                if (Voices.IdOf(row.Key, row.Speaker) == nickEditingId) { return item; }
            }
            return null;
        }
        void PlaceNickBox()
        {
            if (nickEditing == null) { nickFollow.Stop(); return; }
            ListViewItem item = NickItem();
            if (item == null) { EndNickEdit(false); return; }
            Rectangle cell = CellBounds(InstalledList, item, NickColumn);
            if (NickBox.Bounds != cell) { NickBox.Bounds = cell; }
        }
        // The selected row's nickname cell opened for typing (a voice not in the catalogue has none).
        public void BeginNickEdit()
        {
            if (Busy || nickEditing != null || InstalledList.SelectedItems.Count == 0) { return; }
            ListViewItem item = InstalledList.SelectedItems[0];
            SelectRow(item);
            InstalledRow row = (InstalledRow)item.Tag;
            if (row.Entry == null) { return; }
            item.EnsureVisible();
            nickEditing = row;
            nickEditingId = Voices.IdOf(row.Key, row.Speaker);
            NickBox.Text = row.Nick;
            NickBox.BackColor = palette.Input; NickBox.ForeColor = palette.Text;
            PlaceNickBox();
            NickBox.Visible = true;
            NickBox.BringToFront();
            NickBox.Focus();
            NickBox.SelectAll();
            nickFollow.Start();
        }
        // Saved (when it differs) or left as it was; the box goes either way.
        public void EndNickEdit(bool save)
        {
            InstalledRow row = nickEditing;
            if (row == null) { return; }
            nickEditing = null;
            nickFollow.Stop();
            string typed = NickBox.Text, id = nickEditingId;
            NickBox.Visible = false;
            if (InstalledList.CanFocus && ContainsFocus) { InstalledList.Focus(); }
            if (!save || typed.Trim() == row.Nick) { return; }
            // (After this: the permission prompt is a window of its own, and the focus is still moving.)
            BeginInvoke((MethodInvoker)delegate
            {
                if (SelectedInstalledId() != id) { SelectInstalledId(id); }
                if (CurrentInstalled == null || Voices.IdOf(CurrentInstalled.Key, CurrentInstalled.Speaker) != id) { return; }
                SetNickname(typed);
            });
        }

        // ---- sliders

        public static int RoundedMs(double value) { return (int)(Math.Round(value / 10.0) * 10); }
        static string FormatGap(int ms, string kind)
        {
            if (ms <= 0) { return kind == "Comma gap" ? "none (as said)" : "none added"; }
            return "+" + ms + " ms";
        }
        // (0.19.15) A voice's own Expression or Rhythm as its slider shows it.
        public static string VariationWords(int percent)
        {
            return percent + "%" + (percent == 100 ? " (unmodified)" : percent == 0 ? " (none)" : "");
        }
        // (0.25.0) The Pitch slider's value (in half semitones): "no change", "+1.5 higher", "\u22122 lower".
        public static string FormatPitch(int halves)
        {
            if (halves == 0) { return "no change"; }
            string amount = (Math.Abs(halves) / 2.0).ToString("0.#", CultureInfo.InvariantCulture);
            return (halves > 0 ? "+" + amount + " higher" : "\u2212" + amount + " lower");
        }
        // (0.19.13) An override slider's value: "+20 ms", "\u221210 ms" (a minus sign), "no change".
        public static string FormatOffset(int ms)
        {
            if (ms == 0) { return "no change"; }
            return (ms > 0 ? "+" : "\u2212") + Math.Abs(ms) + " ms";
        }

        public void UpdateSliderLabels()
        {
            if (SpeedBar == null || Sliders.Count < 6 || GlobalBars.Count < 3) { return; }
            int volume = Sliders["Volume"].Bar.Value;
            Sliders["Volume"].Value.Text = volume == 0 ? "off (default)" : volume >= 100 ? "MAX" : volume + "%";
            double boost = Sliders["Boost"].Bar.Value / 10.0;
            Sliders["Boost"].Value.Text = boost <= 1.0 ? "none" : boost.ToString("0.0", CultureInfo.InvariantCulture) + "x";
            Sliders["Speed"].Value.Text = Sliders["Speed"].Bar.Value + "%";
            Sliders["Pitch"].Value.Text = FormatPitch(Sliders["Pitch"].Bar.Value);
            foreach (string part in Store.Parts) { if (Sliders.ContainsKey(OwnKey(part))) { Sliders[OwnKey(part)].Value.Text = VariationWords(Sliders[OwnKey(part)].Bar.Value); } }
            double speed = SpeedBar.Value / 100.0;
            SpeedValue.Text = SpeedBar.Value + "%";
            foreach (string k in GapKeys)
            {
                Sliders[k].Value.Text = FormatOffset(RoundedMs(Sliders[k].Bar.Value));
                Slider g = GlobalBars[k];
                int ms = RoundedMs(g.Bar.Value);
                g.Value.Text = FormatGap(ms, k);
                // (What is heard at the speed set; a program's own speed changes it again.)
                g.Example.Text = ms > 0 && SpeedBar.Value != 100 ? "At " + SpeedBar.Value + "% speed you hear about " + Math.Round(ms / speed) + " ms." : "";
            }
        }

        static int Clamp(double value, int low, int high) { return (int)Math.Max(low, Math.Min(high, value)); }

        // The Speed and pauses tab's sliders, from the settings file's values.
        public void SetGlobalBars(Pauses pauses, double speed)
        {
            Filling = true;
            try
            {
                SpeedBar.Value = Clamp(speed, 25, 200);
                GlobalBars["Sentence gap"].Bar.Value = Clamp(pauses.Sentence, 0, Store.SentenceLimit);
                GlobalBars["Comma gap"].Bar.Value = Clamp(pauses.Comma, 0, Store.CommaLimit);
                GlobalBars["Paragraph gap"].Bar.Value = Clamp(pauses.Paragraph, 0, Store.ParagraphLimit);
                UpdateSliderLabels();
            }
            finally { Filling = false; }
        }

        void GlobalBarMoved(object sender, EventArgs e)
        {
            UpdateSliderLabels();
            if (!Filling) { globalTimer.Stop(); globalTimer.Start(); }
        }

        public void SaveGlobalSettings()
        {
            try
            {
                Store.SetGlobalSpeed(App.SettingsFile, SpeedBar.Value);
                // (Written only once it differs from what is there: an untouched file keeps the default.)
                foreach (string part in Store.Parts)
                {
                    if (Math.Abs(Store.GetVariation(App.SettingsFile, part) - VariationBars[part].Value) > 0.01) { Store.SetVariation(App.SettingsFile, part, VariationBars[part].Value); }
                }
                Store.SetGlobalPauses(App.SettingsFile, RoundedMs(GlobalBars["Sentence gap"].Bar.Value), RoundedMs(GlobalBars["Comma gap"].Bar.Value),
                    RoundedMs(GlobalBars["Paragraph gap"].Bar.Value));
            }
            catch (Exception e) { MessageBox.Show(this, "Could not save the speed and pauses: " + e.Message, App.Name); }
        }

        void ResetGlobalPauses()
        {
            SpeedBar.Value = Store.SpeedDefault;
            foreach (KeyValuePair<string, TrackBar> pair in VariationBars) { pair.Value.Value = Store.VariationDefault(pair.Key); }
            GlobalBars["Sentence gap"].Bar.Value = Store.SentenceDefault;
            GlobalBars["Comma gap"].Bar.Value = Store.CommaDefault;
            GlobalBars["Paragraph gap"].Bar.Value = Store.ParagraphDefault;
        }

        public void UpdateWindowsRate()
        {
            int rate = Voices.WindowsRate;
            if (rate == 0) { RateWarn.Text = ""; RateReset.Visible = false; return; }
            RateWarn.Text = "Windows' own speech speed is set to " + (rate > 0 ? "+" : "") + rate + ", so in many programs these voices are " +
                (rate > 0 ? "faster" : "slower") + " than shown here.";
            RateReset.Visible = true;
        }

        // The selected voice's pauses: its own (ticked: its three sliders can be moved), else those for every
        // voice. (0.19.5, his ask: unticked, the sliders still show, greyed; they were hidden.)
        public void UpdateOwnPauses()
        {
            ShadeOwnPauses();
            if (!Filling && CurrentInstalled != null) { saveTimer.Stop(); saveTimer.Start(); }
        }
        void ShadeOwnPauses() { ShadeOwnPauses(CurrentInstalled != null && OwnBox.Checked); }
        void ShadeOwnPauses(bool on)
        {
            Color words = palette != null ? palette.Text : SystemColors.ControlText, grey = GreyedWords;
            foreach (string k in OwnKeys)
            {
                Slider own = Sliders[k];
                own.Bar.Enabled = on;
                own.Name.ForeColor = on ? words : grey;
                own.Value.ForeColor = on ? words : grey;
            }
        }
        // (Whether the override sliders can be moved: ticked, with a voice selected.)
        // (Not Visible: that is false while the tab isn't showing.)
        public bool OwnPausesShown { get { return Sliders["Sentence gap"].Bar.Enabled; } }
        public bool OwnPausesGreyed { get { return !Sliders["Sentence gap"].Bar.Enabled && Sliders["Sentence gap"].Name.ForeColor == GreyedWords; } }
        // A greyed out slider's name and value: darker than the usual grey when dark (0.19.6), the usual grey when light.
        public Color GreyedWords { get { return palette == null ? Color.DimGray : palette.Dark ? Color.FromArgb(110, 110, 110) : palette.Muted; } }
        // (For a picture of the override sliders: they always show since 0.19.5; nothing to do.)
        public void PeekOwnPauses(bool on) { }
        public string TipOf(Control c) { return tips.GetToolTip(c) ?? ""; }

        // ---- the Voice manager

        static long FolderMb(string path)
        {
            if (!Directory.Exists(path)) { return 0; }
            long bytes = 0;
            try
            {
                foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories)) { bytes += new FileInfo(file).Length; }
            }
            catch (Exception) { }
            return (long)Math.Round(bytes / 1048576.0);
        }

        // The Voice manager's list, from what is installed now (a row for each installed speaker; one row for
        // a voice with one), the default voice marked.
        // The nicknames as Windows has them now, and as the list last showed them.
        string nicknamesSeen;
        static string NicknamesNow()
        {
            StringBuilder all = new StringBuilder();
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(Voices.OurSettings + @"\Nicknames"))
                {
                    if (key != null)
                    {
                        string[] names = key.GetValueNames();
                        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                        foreach (string name in names) { all.Append(name).Append('=').Append(Convert.ToString(key.GetValue(name))).Append('|'); }
                    }
                }
            }
            catch (Exception) { }
            return all.ToString();
        }

        // Not while a nickname is being typed here (then at the next look); the selected voice stays selected.
        void CheckNicknames()
        {
            if (nicknamesSeen == null || NickEditing || !IsHandleCreated) { return; }
            if (NicknamesNow() == nicknamesSeen) { return; }
            string selected = SelectedInstalledId();
            UpdateInstalledList();
            if (selected != null) { SelectInstalledId(selected); }
        }

        public void UpdateInstalledList()
        {
            nicknamesSeen = NicknamesNow();
            List<string> keys = new List<string>();
            Dictionary<string, List<string>> speakersOf = SpeakersInstalled(keys);
            InstalledKeys = keys;
            string defaultToken = Voices.DefaultToken;
            string defaultName = "";
            List<string> allVoices = new List<string>();
            InstalledList.BeginUpdate();
            InstalledList.Items.Clear();
            int order = 0;
            foreach (string key in keys)
            {
                Entry entry;
                ByKey.TryGetValue(key, out entry);
                string title = entry != null ? entry.Display + " (" + entry.Accent + ")" : key;
                List<string> names = speakersOf[key];
                string dir = Path.Combine(App.VoiceRoot, key);
                long size = FolderMb(dir);
                int rows = Math.Max(1, names.Count);
                for (int r = 0; r < rows; r++)
                {
                    string speaker = names.Count > 0 ? names[r] : null;
                    string id = Voices.IdOf(key, speaker);
                    string nick = Voices.Nickname(id);
                    bool isDefault = string.Equals(Voices.TokenName(id), defaultToken, StringComparison.OrdinalIgnoreCase);
                    string shown = entry != null ? Voices.DisplayName(entry, speaker) : key;
                    if (isDefault && defaultName.Length == 0) { defaultName = shown; }
                    InstalledRow row = new InstalledRow();
                    row.Key = key; row.Dir = dir; row.Title = title; row.Shared = names.Count > 1; row.Speaker = speaker; row.Entry = entry;
                    // (The accent has a column of its own: the Voice column has the voice's name only.)
                    row.Voice = entry != null ? entry.Display : key;
                    row.Nick = nick; row.Accent = entry != null ? entry.Accent : ""; row.Gender = Voices.Gender(id);
                    row.SizeMb = size; row.IsDefault = isDefault; row.First = r == 0; row.Order = order++;
                    // (In the columns' order: the speaker (drawn), voice, speaker, nickname, gender, accent,
                    // Windows default (drawn as a dot; "yes" kept for sorting and the test), size.)
                    ListViewItem item = new ListViewItem("");
                    item.SubItems.Add(row.Voice);
                    item.SubItems.Add(speaker ?? "");      // (a voice of one speaker: empty, 0.19.5; was "n/a")
                    item.SubItems.Add(nick.Length > 0 ? "(" + nick + ")" : "");
                    item.SubItems.Add(row.Gender);
                    item.SubItems.Add(row.Accent);
                    item.SubItems.Add(isDefault ? "yes" : "");
                    item.SubItems.Add(size + " MB");
                    item.Tag = row;
                    InstalledList.Items.Add(item);
                    allVoices.Add(shown);
                    languageOfVoice[shown] = PreviewTexts.LanguageOfKey(key);
                }
            }
            InstalledList.Sort();
            ShowInstalledCells();
            InstalledList.EndUpdate();
            // The Speed and pauses tab's Preview: any installed voice (Windows' default first, if it is one).
            PreviewVoiceBox.Items.Clear();
            foreach (string n in allVoices) { PreviewVoiceBox.Items.Add(n); }
            if (allVoices.Count > 0) { PreviewVoiceBox.SelectedIndex = Math.Max(0, allVoices.IndexOf(defaultName)); }
            GlobalPreview.Enabled = allVoices.Count > 0;
            // (With none of these voices installed it is one of Windows' own, whichever that is.)
            DefaultLabel.Text = defaultName.Length > 0 ? defaultName : InstalledList.Items.Count == 0 ? NoVoicesDefault
                : defaultToken.Length > 0 ? defaultToken + " (not one of these)" : "not set";
            if (InstalledList.Items.Count > 0) { InstalledList.Items[0].Selected = true; }
            else { SoundLabel.Text = "No voices installed yet: add some on the Add/Remove Voices tab."; }
            UpdateInstalled();
            SaveVoiceList();
        }

        // ---- (0.19.7) A list of the voices installed, with their nicknames and settings, in Documents\Modern
        // Voices\Installed voices.txt (his choice: Uninstall leaves it, and it goes to a new PC with his files).
        // Written as the window opens (the list is filled), after changes are applied, and as it closes. With
        // no voices installed it is left as it was: it still lists the last ones there were.
        public static string VoiceListFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Modern Voices", "Installed voices.txt");
        public void SaveVoiceList()
        {
            try
            {
                List<InstalledRow> rows = new List<InstalledRow>();
                foreach (ListViewItem item in InstalledList.Items) { rows.Add((InstalledRow)item.Tag); }
                if (rows.Count == 0 || string.IsNullOrEmpty(VoiceListFile)) { return; }
                rows.Sort(delegate(InstalledRow a, InstalledRow b) { return a.Order.CompareTo(b.Order); });
                StringBuilder t = new StringBuilder();
                t.AppendLine("Modern Voices: the voices installed");
                t.AppendLine("Saved by Modern Voices Config " + App.VersionText + " on " + DateTime.Now.ToString("d MMMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture) +
                    ". It is saved again each time Config opens, after changes are applied, and when Config closes.");
                t.AppendLine("To have them again (after reinstalling, or on a new PC): open Modern Voices Config, tick the same voices and speakers on");
                t.AppendLine("Add/Remove Voices, then Apply changes. Then set the nicknames and settings below again.");
                t.AppendLine();
                if (SpeedBar != null && GlobalBars.Count >= 3)
                {
                    t.AppendLine("For all voices (Speed & Pauses): speed " + SpeedBar.Value + "%, sentence pause " + FormatGap(RoundedMs(GlobalBars["Sentence gap"].Bar.Value), "Sentence gap") +
                        ", comma pause " + FormatGap(RoundedMs(GlobalBars["Comma gap"].Bar.Value), "Comma gap") + ", paragraph gap " + FormatGap(RoundedMs(GlobalBars["Paragraph gap"].Bar.Value), "Paragraph gap") +
                        (VariationBars.Count == 2 ? ", expression " + VariationBars["expression"].Value + "%, rhythm " + VariationBars["rhythm"].Value + "%" : "") + ".");
                    t.AppendLine();
                }
                int n = 0;
                foreach (InstalledRow row in rows)
                {
                    // (0.19.9, his layout) 1. Alba (British)     [en_GB-alba-medium]    Nickname: none    Quality: Medium
                    //     Speed: 111%    Boost: 1.5x    Amplify: MAX
                    //     Pauses: sentence +500 ms, comma +90 ms, paragraph +1200 ms   (or "Pauses: Default")
                    // and a blank line between voices.
                    n++;
                    string title = row.Voice + (string.IsNullOrEmpty(row.Accent) ? "" : " (" + row.Accent + ")") +
                        (string.IsNullOrEmpty(row.Speaker) ? "" : ", speaker " + row.Speaker);
                    string line = n + ". " + title + "     [" + row.Key + "]    Nickname: " + (string.IsNullOrEmpty(row.Nick) ? "none" : row.Nick);
                    if (row.Entry != null && !string.IsNullOrEmpty(row.Entry.Quality))
                    {
                        string q = row.Entry.Quality.Replace('_', ' ');
                        line += "    Quality: " + char.ToUpperInvariant(q[0]) + q.Substring(1);
                    }
                    if (n > 1) { t.AppendLine(); }
                    t.AppendLine(line);
                    foreach (string words in SettingsWords(row)) { t.AppendLine("    " + words); }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(VoiceListFile));
                File.WriteAllText(VoiceListFile, t.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
            }
            catch (Exception) { }      // (best effort: a list not saved stops nothing else)
        }
        // A row's settings, in the words its sliders show (a speaker's own over its voice's): two lines,
        // "Speed: 111%    Boost: 1.5x    Amplify: MAX" and "Pauses: ..." (its own, or "Default").
        string[] SettingsWords(InstalledRow row)
        {
            VoiceSettings settings = Store.GetVoice(row.Dir);
            double peak = App.DefaultPeak, boost = App.DefaultBoost, lengthScale = 1.0, pitch = 0;
            if (settings != null)
            {
                if (settings.Pitch.HasValue) { pitch = settings.Pitch.Value; }
                if (settings.Peak.HasValue) { peak = settings.Peak.Value; }
                if (settings.Boost.HasValue) { boost = settings.Boost.Value; }
                if (settings.LengthScale.HasValue && settings.LengthScale.Value > 0) { lengthScale = settings.LengthScale.Value; }
            }
            Pauses voicePauses = Store.GetVoicePauses(row.Dir);
            Pauses shown = voicePauses;
            bool own = voicePauses.Own;
            double? ownExpression = Store.GetVoiceVariation(row.Dir, "expression"), ownRhythm = Store.GetVoiceVariation(row.Dir, "rhythm");
            int number = SpeakerNumber(row);
            if (number >= 0)
            {
                SpeakerSettings mine = Store.GetSpeaker(row.Dir, number);
                if (mine.Peak.HasValue) { peak = mine.Peak.Value; }
                if (mine.Boost.HasValue) { boost = mine.Boost.Value; }
                if (mine.LengthScale.HasValue && mine.LengthScale.Value > 0) { lengthScale = mine.LengthScale.Value; }
                if (mine.Pitch.HasValue) { pitch = mine.Pitch.Value; }
                if (mine.Own.HasValue) { own = mine.Own.Value; }
                if (mine.Own.HasValue) { ownExpression = mine.Expression; ownRhythm = mine.Rhythm; }
                if (mine.Sentence.HasValue) { shown.Sentence = mine.Sentence.Value; }
                if (mine.Comma.HasValue) { shown.Comma = mine.Comma.Value; }
                if (mine.Paragraph.HasValue) { shown.Paragraph = mine.Paragraph.Value; }
            }
            int volume = Clamp(Math.Round(peak * 10, MidpointRounding.AwayFromZero) * 10, 0, (int)(Store.MaxPeak * 100));
            double boostShown = Clamp(Math.Round(boost * 10), 10, (int)(App.MaxBoost * 10)) / 10.0;
            int speed = Clamp(Math.Round(100 / lengthScale), 25, 200);
            int pitchHalves = Clamp(Math.Round(pitch * 2), -(int)(Store.PitchLimit * 2), (int)(Store.PitchLimit * 2));
            string sound = "Speed: " + speed + "%" + (pitchHalves != 0 ? "    Pitch: " + FormatPitch(pitchHalves) : "") + "    Boost: " + (boostShown <= 1.0 ? "none" : boostShown.ToString("0.0", CultureInfo.InvariantCulture) + "x") +
                "    Amplify: " + (volume == 0 ? "off" : volume >= 100 ? "MAX" : volume + "%");
            // (0.19.13: its offsets on the pauses for all voices. The file is UTF-8, so the minus sign is kept.)
            string pauses = own ? "Pauses: sentence " + FormatOffset(RoundedMs(Clamp(shown.Sentence, -Store.SentenceOffsetLimit, Store.SentenceOffsetLimit))) +
                    ", comma " + FormatOffset(RoundedMs(Clamp(shown.Comma, -Store.CommaOffsetLimit, Store.CommaOffsetLimit))) +
                    ", paragraph " + FormatOffset(RoundedMs(Clamp(shown.Paragraph, -Store.ParagraphOffsetLimit, Store.ParagraphOffsetLimit))) +
                    (ownExpression.HasValue ? ", expression " + VariationWords(Clamp(ownExpression.Value, 0, Store.VariationLimit)) : "") +
                    (ownRhythm.HasValue ? ", rhythm " + VariationWords(Clamp(ownRhythm.Value, 0, Store.VariationLimit)) : "")
                : "Pauses: Default";
            return new string[] { sound, pauses };
        }

        public const string NoVoicesDefault = "Default windows voice";

        public CurrentVoice GetCurrentVoice()
        {
            InstalledRow row = CurrentInstalled;
            if (row == null) { return null; }
            CurrentVoice voice = new CurrentVoice();
            voice.Speaker = row.Speaker;
            voice.Id = Voices.IdOf(row.Key, row.Speaker);
            voice.Token = Voices.TokenName(voice.Id);
            voice.Voice = row.Entry != null ? Voices.DisplayName(row.Entry, row.Speaker) : row.Key;
            return voice;
        }

        // The sliders and the nickname box: the selected row's voice.
        bool emptyPending;      // (0.20.3) "nothing selected" waiting for the end of a row change
        public int SoundBarsGreyedCount;      // (for the build's test: how often the sound sliders were greyed out)
        public void UpdateInstalled()
        {
            if (saveTimer.Enabled) { saveTimer.Stop(); SaveSettings(); }
            CurrentInstalled = null;
            bool on = InstalledList.SelectedItems.Count > 0;
            if (!on && Sliders["Volume"].Bar.Enabled) { SoundBarsGreyedCount++; }
            Sliders["Volume"].Bar.Enabled = on; Sliders["Boost"].Bar.Enabled = on; Sliders["Speed"].Bar.Enabled = on; Sliders["Pitch"].Bar.Enabled = on;
            OwnBox.Enabled = on;
            ShadeOwnPauses(false);
            ResetButton.Enabled = on;
            if (!on) { return; }
            InstalledRow row = (InstalledRow)InstalledList.SelectedItems[0].Tag;
            // The preview text, unless typed over, in the voice's language.
            if (PreviewTexts.IsOneOfThem(PreviewBox.Text))
            {
                string inLanguage = PreviewTexts.For(PreviewTexts.LanguageOfKey(row.Key));
                if (PreviewBox.Text != inLanguage) { PreviewBox.Text = inLanguage; }
            }
            VoiceSettings settings = Store.GetVoice(row.Dir);
            double peak = App.DefaultPeak, boost = App.DefaultBoost, lengthScale = 1.0, pitch = 0;
            if (settings != null)
            {
                if (settings.Pitch.HasValue) { pitch = settings.Pitch.Value; }
                if (settings.Peak.HasValue) { peak = settings.Peak.Value; }
                if (settings.Boost.HasValue) { boost = settings.Boost.Value; }
                if (settings.LengthScale.HasValue && settings.LengthScale.Value > 0) { lengthScale = settings.LengthScale.Value; }
            }
            Pauses voicePauses = Store.GetVoicePauses(row.Dir);
            Pauses shown = voicePauses;      // (offsets: 0 when it has none)
            // (0.19.15) Its own Expression and Rhythm; none set: those for all voices, as heard.
            Dictionary<string, double?> variationOwn = new Dictionary<string, double?>();
            foreach (string part in Store.Parts) { variationOwn[part] = Store.GetVoiceVariation(row.Dir, part); }
            // A speaker of a voice of several: what it has of its own, over the voice's.
            int number = SpeakerNumber(row);
            if (number >= 0)
            {
                SpeakerSettings own = Store.GetSpeaker(row.Dir, number);
                if (own.Peak.HasValue) { peak = own.Peak.Value; }
                if (own.Boost.HasValue) { boost = own.Boost.Value; }
                if (own.LengthScale.HasValue && own.LengthScale.Value > 0) { lengthScale = own.LengthScale.Value; }
                if (own.Pitch.HasValue) { pitch = own.Pitch.Value; }
                if (own.Own.HasValue) { voicePauses.Own = own.Own.Value; variationOwn["expression"] = own.Expression; variationOwn["rhythm"] = own.Rhythm; }
                if (own.Sentence.HasValue) { shown.Sentence = own.Sentence.Value; }
                if (own.Comma.HasValue) { shown.Comma = own.Comma.Value; }
                if (own.Paragraph.HasValue) { shown.Paragraph = own.Paragraph.Value; }
            }
            Filling = true;
            try
            {
                OwnBox.Checked = voicePauses.Own;      // (its sliders show either way since 0.19.5, greyed when unticked)
                Sliders["Sentence gap"].Bar.Value = Clamp(shown.Sentence, -Store.SentenceOffsetLimit, Store.SentenceOffsetLimit);
                Sliders["Comma gap"].Bar.Value = Clamp(shown.Comma, -Store.CommaOffsetLimit, Store.CommaOffsetLimit);
                Sliders["Paragraph gap"].Bar.Value = Clamp(shown.Paragraph, -Store.ParagraphOffsetLimit, Store.ParagraphOffsetLimit);
                foreach (string part in Store.Parts)
                {
                    Sliders[OwnKey(part)].Bar.Value = Clamp(Math.Round((variationOwn[part] ?? GlobalVariation(part)) / 5.0) * 5, 0, Store.VariationLimit);
                    variationMoved[part] = false; variationStoredForRow[part] = variationOwn[part].HasValue; variationCleared[part] = false;
                }
                Sliders["Volume"].Bar.Value = Clamp(Math.Round(peak * 10, MidpointRounding.AwayFromZero) * 10, 0, (int)(Store.MaxPeak * 100));
                Sliders["Boost"].Bar.Value = Clamp(Math.Round(boost * 10), 10, (int)(App.MaxBoost * 10));
                Sliders["Speed"].Bar.Value = Clamp(Math.Round(100 / lengthScale), 25, 200);
                Sliders["Pitch"].Bar.Value = Clamp(Math.Round(pitch * 2), -(int)(Store.PitchLimit * 2), (int)(Store.PitchLimit * 2));
                UpdateSliderLabels();
            }
            finally { Filling = false; }
            CurrentInstalled = row;
            ShadeOwnPauses();
            // (A speaker of a voice of several is named as Windows lists it: its settings are its own.)
            SoundLabel.Text = "Modify " + (number >= 0 && row.Entry != null ? Voices.DisplayName(row.Entry, row.Speaker) : row.Title);
            UpdatePreviewButtons();
        }

        // ---- the output volume (for every voice): settings.json's, saved as the slider moves.

        public void UpdateOutput()
        {
            if (outputTimer.Enabled) { return; }      // (being moved: what it shows is newer than the file)
            Filling = true;
            try { OutputBar.Value = Clamp(Math.Round(Store.GetOutput(App.SettingsFile)), 0, 100); }
            finally { Filling = false; }
        }
        public void SaveOutput()
        {
            try { Store.SetOutput(App.SettingsFile, OutputBar.Value); }
            catch (Exception e) { StatusLabel.Text = "Could not save the output volume: " + e.Message; }
        }

        public void SaveSettings()
        {
            InstalledRow row = CurrentInstalled;
            if (row == null || !File.Exists(Path.Combine(row.Dir, "voice.json"))) { return; }
            double peak = Sliders["Volume"].Bar.Value / 100.0;
            double boost = Sliders["Boost"].Bar.Value / 10.0;
            double lengthScale = Math.Round(100.0 / Sliders["Speed"].Bar.Value, 3);
            double pitch = Sliders["Pitch"].Bar.Value / 2.0;
            double sentence = RoundedMs(Sliders["Sentence gap"].Bar.Value), comma = RoundedMs(Sliders["Comma gap"].Bar.Value),
                paragraph = RoundedMs(Sliders["Paragraph gap"].Bar.Value);
            int number = SpeakerNumber(row);
            // (0.19.15) Its own Expression and Rhythm, each written once it has one, or once moved off the one for
            // all voices (so a voice never touched still follows that one).
            SpeakerSettings speakerStored = number >= 0 ? Store.GetSpeaker(row.Dir, number) : null;
            Dictionary<string, double?> amounts = new Dictionary<string, double?>();
            foreach (string part in Store.Parts)
            {
                double? stored = speakerStored != null ? (part == "expression" ? speakerStored.Expression : speakerStored.Rhythm) : Store.GetVoiceVariation(row.Dir, part);
                double? amount = stored.HasValue || variationMoved[part] ? (double?)Sliders[OwnKey(part)].Bar.Value : null;
                if (variationCleared[part] && !variationMoved[part]) { amount = null; }      // (0.20.4: its handle double clicked)
                if (amount.HasValue) { variationStoredForRow[part] = true; }
                amounts[part] = amount;
            }
            try
            {
                // A speaker of a voice of several has its own; the voice's are left as they are (they are
                // what its other speakers have until they are changed).
                if (number >= 0) { Store.SetSpeaker(row.Dir, number, peak, boost, lengthScale, OwnBox.Checked, sentence, comma, paragraph, amounts["expression"], amounts["rhythm"], pitch); }
                else
                {
                    Store.SetVoice(row.Dir, peak, boost, lengthScale, pitch);
                    Store.SetVoicePauses(row.Dir, OwnBox.Checked, sentence, comma, paragraph);
                    foreach (string part in Store.Parts)
                    {
                        if (amounts[part].HasValue) { Store.SetVoiceVariation(row.Dir, part, amounts[part].Value); }
                        else if (variationCleared[part]) { Store.ClearVoiceVariation(row.Dir, part); }
                    }
                }
            }
            catch (Exception e) { MessageBox.Show(this, "Could not save the settings: " + e.Message, App.Name); }
            foreach (string part in Store.Parts) { if (!amounts[part].HasValue) { variationCleared[part] = false; } }
        }

        // (0.19.15) A row with no Expression (or Rhythm) of its own, its slider not moved, shows the one for all voices.
        void FollowAllVoicesVariation(string part)
        {
            if (CurrentInstalled == null || variationMoved[part] || variationStoredForRow[part] || !Sliders.ContainsKey(OwnKey(part))) { return; }
            bool was = Filling;
            Filling = true;
            try { Sliders[OwnKey(part)].Bar.Value = VariationBars[part].Value; }
            finally { Filling = was; }
            UpdateSliderLabels();
        }

        // (0.19.15) The Expression or Rhythm for all voices, as saved (Speed & Pauses).
        static double GlobalVariation(string part)
        {
            try { return Store.GetVariation(App.SettingsFile, part); } catch (Exception) { return Store.VariationDefault(part); }
        }

        // The model's number of a row's speaker, for a voice of several speakers (each has its own settings:
        // Store.SetSpeaker); -1 for a voice of one speaker (the voice's settings).
        public static int SpeakerNumber(InstalledRow row)
        {
            if (row == null || string.IsNullOrEmpty(row.Speaker)) { return -1; }
            int number = Voices.SpeakerId(Voices.IdOf(row.Key, row.Speaker));
            if (number < 0 && row.Entry != null && !row.Entry.SpeakerIds.TryGetValue(row.Speaker, out number)) { number = -1; }
            return number;
        }

        // (0.20.4, his ask) A double click on a slider's handle sets that slider alone as its Reset would:
        // Voice Modifier: speed the maker's, Boost and Amplify the defaults, the override pauses "no change",
        // its Voice variation back to following the one for all voices; Speed & Pauses: the defaults.
        void WireHandleResets()
        {
            OnHandleDoubleClick(Sliders["Volume"].Bar, delegate { Sliders["Volume"].Bar.Value = (int)(App.DefaultPeak * 100); });
            OnHandleDoubleClick(Sliders["Boost"].Bar, delegate { Sliders["Boost"].Bar.Value = (int)(App.DefaultBoost * 10); });
            OnHandleDoubleClick(Sliders["Pitch"].Bar, delegate { Sliders["Pitch"].Bar.Value = 0; });
            OnHandleDoubleClick(Sliders["Speed"].Bar, delegate
            {
                if (CurrentInstalled != null) { Sliders["Speed"].Bar.Value = Clamp(Math.Round(100 / Store.MakerLengthScale(CurrentInstalled.Dir)), 25, 200); }
            });
            foreach (string k in GapKeys) { string key = k; OnHandleDoubleClick(Sliders[key].Bar, delegate { Sliders[key].Bar.Value = 0; }); }
            // (0.25.3, his call) The override Rhythm and Expression back to following those for all voices (as since 0.20.4;
            // 0.25.2's fixed 65% and 60% undone: the odd values he saw were the double click's extra step, fixed in 0.25.2).
            foreach (string p in Store.Parts) { string part = p; OnHandleDoubleClick(Sliders[OwnKey(part)].Bar, delegate { ResetOwnVariation(part); }); }
            OnHandleDoubleClick(SpeedBar, delegate { SpeedBar.Value = Store.SpeedDefault; });
            foreach (KeyValuePair<string, TrackBar> pair in VariationBars) { TrackBar bar = pair.Value; int byDefault = Store.VariationDefault(pair.Key); OnHandleDoubleClick(bar, delegate { bar.Value = byDefault; }); }
            OnHandleDoubleClick(GlobalBars["Sentence gap"].Bar, delegate { GlobalBars["Sentence gap"].Bar.Value = Store.SentenceDefault; });
            OnHandleDoubleClick(GlobalBars["Comma gap"].Bar, delegate { GlobalBars["Comma gap"].Bar.Value = Store.CommaDefault; });
            OnHandleDoubleClick(GlobalBars["Paragraph gap"].Bar, delegate { GlobalBars["Paragraph gap"].Bar.Value = Store.ParagraphDefault; });
        }
        static void OnHandleDoubleClick(TrackBar bar, MethodInvoker reset)
        {
            ShadedBar shaded = bar as ShadedBar;
            if (shaded != null) { shaded.HandleDoubleClick += delegate { if (bar.Enabled) { reset(); } }; }
        }
        // The selected row's own Expression (or Rhythm) taken away: it follows the one for all voices again.
        Dictionary<string, bool> variationCleared = new Dictionary<string, bool> { { "expression", false }, { "rhythm", false } };      // (the next save writes none of its own)
        public void ResetOwnVariation(string part)
        {
            if (CurrentInstalled == null) { return; }
            variationMoved[part] = false; variationStoredForRow[part] = false; variationCleared[part] = true;
            bool was = Filling;
            Filling = true;
            try { Sliders[OwnKey(part)].Bar.Value = Clamp(Math.Round(VariationBars[part].Value / 5.0) * 5, 0, Store.VariationLimit); }
            finally { Filling = was; }
            UpdateSliderLabels();
            saveTimer.Stop(); SaveSettings();
        }
        void ResetSettings()
        {
            if (CurrentInstalled == null) { return; }
            Sliders["Volume"].Bar.Value = (int)(App.DefaultPeak * 100);
            Sliders["Boost"].Bar.Value = (int)(App.DefaultBoost * 10);
            // (0.19.10, his choice) The speed the voice's maker set, as a fresh install shows it (was 100% for all).
            Sliders["Speed"].Bar.Value = Clamp(Math.Round(100 / Store.MakerLengthScale(CurrentInstalled.Dir)), 25, 200);
            Sliders["Pitch"].Bar.Value = 0;      // (0.25.0)
        }

        // The row of a voice (its id) selected again, after the list was made afresh or sorted: wherever it
        // is now (the first row when it is gone).
        public void SelectInstalledId(string id)
        {
            ListViewItem found = null;
            foreach (ListViewItem item in InstalledList.Items)
            {
                InstalledRow row = (InstalledRow)item.Tag;
                if (id != null && string.Equals(Voices.IdOf(row.Key, row.Speaker), id, StringComparison.OrdinalIgnoreCase)) { found = item; break; }
            }
            if (found == null && InstalledList.Items.Count > 0) { found = InstalledList.Items[0]; }
            if (found == null) { return; }
            found.Selected = true; found.Focused = true;
            found.EnsureVisible();
            UpdateInstalled();
        }
        string SelectedInstalledId()
        {
            if (InstalledList.SelectedItems.Count == 0) { return null; }
            InstalledRow row = (InstalledRow)InstalledList.SelectedItems[0].Tag;
            return Voices.IdOf(row.Key, row.Speaker);
        }

        // Makes the selected voice SAPI's default: what programs that don't choose a voice speak with (the
        // setting in sapi.cpl, Windows' Speech control panel).
        public void SetDefaultVoice()
        {
            CurrentVoice voice = GetCurrentVoice();
            if (voice == null) { return; }
            try { Voices.DefaultToken = voice.Token; }
            catch (Exception e) { MessageBox.Show(this, "Could not set the default voice: " + e.Message, App.Name); return; }
            string id = voice.Id;
            UpdateInstalledList();
            SelectInstalledId(id);
        }

        // The administrator's part, started if it is not there (Windows asks for permission, once; it then
        // stays until the window closes). False, with the status line saying why, when it is not to be had.
        public bool Elevate()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Elevated.Start();
                return true;
            }
            catch (OperationCanceledException e) { StatusLabel.Text = e.Message; return false; }
            catch (Exception e)
            {
                StatusLabel.Text = "Windows' permission could not be had: " + e.Message;
                return false;
            }
            finally { Cursor = Cursors.Default; }
        }

        // Gives the selected row's voice the nickname typed in its cell (empty: none), renaming the voice in
        // Windows (the administrator's to do: see Elevate).
        public void SetNickname(string typed)
        {
            CurrentVoice voice = GetCurrentVoice();
            InstalledRow row = CurrentInstalled;
            if (voice == null || row.Entry == null) { return; }
            string nick = Regex.Replace(Regex.Replace(typed ?? "", @"[()\r\n]", " "), @"\s+", " ").Trim();
            string wanted = Voices.FormatName(row.Entry, voice.Speaker, nick);
            if (wanted == voice.Voice) { return; }
            if (Voices.OurNames().Contains(wanted))
            {
                StatusLabel.Text = "Another voice is already named " + wanted + ".";
                return;
            }
            if (!Elevate()) { return; }
            try
            {
                Answer answer = Elevated.Ask("nick " + B64.To(voice.Id) + " " + B64.To(nick) + " " + B64.To(wanted), null);
                if (answer.Code != 0) { throw new InvalidOperationException(answer.Message ?? "it was refused."); }
            }
            catch (Exception e) { MessageBox.Show(this, "Could not rename the voice: " + e.Message, App.Name); return; }
            UpdateInstalledList();
            SelectInstalledId(voice.Id);
            StatusLabel.Text = "Now named " + wanted + ". Restart programs that were open to see the new name.";
        }

        // ---- Preview: the line is spoken by a second copy of this program, as any program would speak it
        // (the engine is never loaded into this one, so nothing here holds its files).

        public bool PreviewTalking
        {
            get
            {
                try { return previewProcess != null && !previewProcess.HasExited; }
                catch (Exception) { return false; }
            }
        }

        // (0.26.16, his ask) While a preview is starting, the bottom line says "Generating voice..." (the second copy of the
        // program loads the voice afresh each time), then "Speaking: NAME" from its first word (the copy reports it), until
        // it ends or is stopped. The line doesn't fade meanwhile; another message takes its place as usual.
        public const string GeneratingText = "Generating voice...";
        bool previewLine, settingPreviewLine;
        void ShowPreviewLine(string text)
        {
            settingPreviewLine = true;
            try { StatusLabel.Text = text; } finally { settingPreviewLine = false; }
            previewLine = true;
            statusFade.Stop();
            if (palette != null) { StatusLabel.ForeColor = palette.Muted; }
            StatusLabel.Refresh();
        }
        void ClearPreviewLine()
        {
            if (!previewLine) { return; }
            previewLine = false;
            clearingStatus = true;
            try { StatusLabel.Text = ""; } finally { clearingStatus = false; }
        }
        public void StopPreview()
        {
            Process p = previewProcess;
            previewProcess = null;
            talking = null;
            if (p != null)
            {
                try { if (!p.HasExited) { p.Kill(); } } catch (Exception) { }
                try { p.Dispose(); } catch (Exception) { }
            }
            ClearPreviewLine();
            UpdatePreviewButtons();
        }

        // A Preview button pressed: it says the thing with that voice. Pressed while that voice is saying
        // it, it stops it; while another is speaking, that one stops and this one starts at once.
        // 'what' names what is said: the voice's name (or "hear:" and it, for Hear it).
        public void TogglePreview(string what, string voiceName, string say)
        {
            bool same = PreviewTalking && talking == what;
            StopPreview();
            if (same) { return; }
            StartPreview(voiceName, say);
            if (previewProcess != null) { talking = what; }
            UpdatePreviewButtons();
        }

        // Each Preview button reads Stop while what it would say is being said.
        void UpdatePreviewButtons()
        {
            if (IsDisposed || InstalledList == null || GlobalPreview == null || HearButton == null) { return; }
            bool on = PreviewTalking;
            // (The Voice manager's rows: a speaker each, a stop square while that voice speaks.)
            if (InstalledList.IsHandleCreated) { InstalledList.Invalidate(); }
            string chosen = PreviewVoiceBox.SelectedItem as string;
            GlobalPreview.Text = on && chosen != null && talking == chosen ? "Stop" : "Preview";
            HearButton.Text = on && talking != null && talking.StartsWith("hear:", StringComparison.Ordinal) ? "Stop" : "Hear it";
            if (PreviewPlay != null)
            {
                if (PreviewPlay.Tag == null) { PreviewPlay.Invalidate(); } else { PreviewPlay.Text = on ? "Stop" : "Play"; }
                tips.SetToolTip(PreviewPlay, on ? "Stop the preview" : "Play the preview with the selected voice (press again to stop)");
            }
            UpdateStepButtons();
        }

        // (0.25.1) A square button with a Segoe MDL2 symbol (its words where Windows has no such font).
        Button SquareButton(string symbol, string words, string tip)
        {
            Button b = new Button();
            b.UseMnemonic = false; b.Padding = new Padding(0); b.Margin = new Padding(0);
            bool symbols = symbolFont != null && symbolFont.Name == "Segoe MDL2 Assets";
            if (symbols) { b.Font = symbolFont; b.Text = symbol; } else { b.Text = symbol.Length > 0 ? words : ""; }
            b.Tag = symbols ? null : words;
            tips.SetToolTip(b, tip);
            return b;
        }
        // (0.25.1) The three buttons sized and stacked to the box's height (a small gap between them); the box's right
        // edge moved to where the output volume's track ends (the buttons stay on the frames' line).
        bool placingButtons;
        public void PlacePreviewButtons()
        {
            if (placingButtons || PreviewButtons == null || PreviewBox == null || OutputBar == null) { return; }
            placingButtons = true;
            try
            {
                int high = PreviewBox.Height, gap = Px(4);
                int side = Math.Max(Px(16), (high - 2 * gap) / 3);
                if (PreviewButtons.Width != side || PreviewButtons.Height != high) { PreviewButtons.Size = new Size(side, high); }
                PreviewUp.SetBounds(0, 0, side, side);
                PreviewPlay.SetBounds(0, (high - side) / 2, side, side);
                PreviewDown.SetBounds(0, high - side, side, side);
                if (!OutputBar.IsHandleCreated || !PreviewBox.IsHandleCreated || !OutputBar.Visible) { return; }
                int target = OutputBar.PointToScreen(new Point(OutputBar.Width, 0)).X - TrackInset;
                int boxRight = PreviewBox.Parent.PointToScreen(new Point(PreviewBox.Right, 0)).X;
                int right = Math.Max(Px(4), PreviewBox.Margin.Right + (boxRight - target));
                if (right != PreviewBox.Margin.Right) { PreviewBox.Margin = new Padding(PreviewBox.Margin.Left, PreviewBox.Margin.Top, right, PreviewBox.Margin.Bottom); }
            }
            finally { placingButtons = false; }
        }
        // (0.26.7) Play / Stop: nothing playing, the selected voice says the preview; playing, it stops.
        public void PlayOrStopPreview()
        {
            if (PreviewTalking) { StopPreview(); return; }
            CurrentVoice voice = GetCurrentVoice();
            if (voice == null) { StatusLabel.Text = "Select a voice above first."; return; }
            TogglePreview(voice.Voice, voice.Voice, null);
        }
        // (0.26.7, his ask) The voice above (-1) or below (1) the selected one in the list, as the arrow keys there do (no
        // going round from one end to the other: the button is greyed at that end).
        public void StepInstalled(int step)
        {
            int count = InstalledList.Items.Count;
            if (count == 0) { return; }
            int at = InstalledList.SelectedIndices.Count > 0 ? InstalledList.SelectedIndices[0] : (step > 0 ? -1 : count);
            int to = at + step;
            if (to < 0 || to >= count) { return; }
            ListViewItem item = InstalledList.Items[to];
            item.Selected = true; item.Focused = true;
            item.EnsureVisible();
            UpdateStepButtons();
        }
        void UpdateStepButtons()
        {
            if (PreviewUp == null || InstalledList == null) { return; }
            int count = InstalledList.Items.Count, at = InstalledList.SelectedIndices.Count > 0 ? InstalledList.SelectedIndices[0] : -1;
            PreviewUp.Enabled = count > 0 && at != 0;
            PreviewDown.Enabled = count > 0 && (at < 0 || at < count - 1);
        }

        // Speaks with a voice (by the name programs see). Settings not yet saved are saved first.
        public void StartPreview(string voiceName, string say)
        {
            if (saveTimer.Enabled) { saveTimer.Stop(); SaveSettings(); }
            if (globalTimer.Enabled) { globalTimer.Stop(); SaveGlobalSettings(); }
            if (outputTimer.Enabled) { outputTimer.Stop(); SaveOutput(); }
            StopPreview();
            // The preview box's words; as given (not typed over), in the voice's own language.
            string language;
            languageOfVoice.TryGetValue(voiceName ?? "", out language);
            string text = !string.IsNullOrEmpty(say) ? say : !PreviewTexts.IsOneOfThem(PreviewBox.Text) ? PreviewBox.Text : PreviewTexts.For(language);
            if (text.Length > 6000) { text = text.Substring(0, 6000); }
            try
            {
                ShowPreviewLine(GeneratingText);
                string name = voiceName;
                Process started = StartSpeaker(SpeakHow, voiceName, text, true);
                previewProcess = started;
                started.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != "speaking") { return; }
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (previewProcess == started && previewLine && StatusLabel.Text == GeneratingText) { ShowPreviewLine("Speaking: " + name); }
                        });
                    }
                    catch (Exception) { }
                };
                started.BeginOutputReadLine();
                // When it has finished speaking, its button reads Preview again.
                started.EnableRaisingEvents = true;
                started.Exited += delegate { try { BeginInvoke(new Action<Process>(PreviewEnded), started); } catch (Exception) { } };
            }
            catch (Exception e) { StatusLabel.Text = "Preview did not start: " + e.Message; }
        }
        void PreviewEnded(Process ended)
        {
            if (previewProcess != ended) { return; }
            previewProcess = null;
            talking = null;
            ClearPreviewLine();
            try { ended.Dispose(); } catch (Exception) { }
            UpdatePreviewButtons();
        }
        // This program started again to speak (--speak), or to speak to nowhere and say whether sound came
        // out (--speak-check: the build's test, on a PC with no sound device).
        // (0.26.16) `watch`: its output read (it writes "speaking" at its first word).
        public static Process StartSpeaker(string how, string voiceName, string text, bool watch = false)
        {
            ProcessStartInfo start = new ProcessStartInfo(Application.ExecutablePath, how + " " + B64.To(voiceName) + " " + B64.To(text));
            start.UseShellExecute = false; start.CreateNoWindow = true;
            start.RedirectStandardOutput = watch;
            return Process.Start(start);
        }

        // ---- the Pronunciation tab. Each row of its list is a rule (its Tag); changes are saved at once.

        static string WordMatch(Rule rule)
        {
            return (rule.Whole ? "whole words" : "parts of words too") + (rule.Case ? ", with these capitals" : "");
        }
        // (0.24.8) The first button's left edge where the "Say it as" box's is (and so the last one's right edge where its
        // right is): every button gets the same side margins, so all four stay one width.
        void AlignWordButtons()
        {
            if (WordButtons == null || WordTo == null || WordButtons.Parent != WordTo.Parent) { return; }
            Control first = WordButtons.GetControlFromPosition(0, 0);
            if (first == null) { return; }
            int side = Math.Max(0, first.Margin.Left + (WordTo.Left - (WordButtons.Left + first.Left)));
            if (first.Margin.Left == side) { return; }
            foreach (Control button in WordButtons.Controls) { button.Margin = new Padding(side, button.Margin.Top, side, button.Margin.Bottom); }
        }
        // (0.24.8) What a rule's "Applies to" cell shows: All voices, or the chosen voices' short names
        // (a voice no longer installed by its id, marked so).
        string AppliesTo(Rule rule)
        {
            List<string> ids = VoicePicker.Split(rule.Voices);
            if (ids.Count == 0) { return VoicePicker.AllVoices; }
            List<string> names = new List<string>();
            foreach (string id in ids) { names.Add(ShortVoiceName(id)); }
            return string.Join(", ", names.ToArray());
        }
        // A voice's short name for its id ("Alba", "VCTK p225"); one not installed: its id, "(not installed)".
        string ShortVoiceName(string id)
        {
            bool installed = false;
            if (Installed != null) { foreach (string have in Installed) { if (string.Equals(have, id, StringComparison.OrdinalIgnoreCase)) { installed = true; break; } } }
            int hash = id.IndexOf('#');
            string key = hash < 0 ? id : id.Substring(0, hash), speaker = hash < 0 ? "" : id.Substring(hash + 1);
            Entry entry;
            string name = ByKey.TryGetValue(key, out entry) ? (speaker.Length > 0 ? entry.Display + " " + speaker : entry.Display) : id;
            return installed ? name : name + " (not installed)";
        }
        // (0.24.8) The voices the Pronunciation tab's list offers: the installed voices of the language whose
        // rules are shown (another language's voices never use them), each speaker of its own, by the name
        // programs see; asked each time the list opens, so it follows installs and nicknames.
        List<KeyValuePair<string, string>> OfferedVoices()
        {
            List<KeyValuePair<string, string>> offered = new List<KeyValuePair<string, string>>();
            if (Installed == null) { return offered; }
            foreach (string id in Installed)
            {
                int hash = id.IndexOf('#');
                string key = hash < 0 ? id : id.Substring(0, hash), speaker = hash < 0 ? null : id.Substring(hash + 1);
                Entry entry;
                if (!ByKey.TryGetValue(key, out entry)) { continue; }
                string family = string.IsNullOrEmpty(entry.Family) ? "en" : entry.Family;
                if (family != wordFamily) { continue; }
                offered.Add(new KeyValuePair<string, string>(id, Voices.DisplayName(entry, speaker)));
            }
            offered.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> c) { return string.Compare(a.Value, c.Value, StringComparison.CurrentCultureIgnoreCase); });
            return offered;
        }
        // What a rule's "Said as" cell shows: nothing to say means it is not read at all.
        public const string NotRead = "(not read)";
        static string SaidAs(string to) { return string.IsNullOrEmpty(to) ? NotRead : to; }
        ListViewItem AddWordRow(Rule rule)
        {
            ListViewItem item = new ListViewItem(rule.From);
            item.SubItems.Add(SaidAs(rule.To));
            item.SubItems.Add(AppliesTo(rule));
            item.SubItems.Add(WordMatch(rule));
            item.Tag = rule;
            item.Checked = rule.On;
            WordList.Items.Add(item);
            return item;
        }
        public void UpdateWordList()
        {
            Filling = true;
            try
            {
                wordRules = Store.GetDictionary(App.DictionaryFor(wordFamily));
                WordListOnBox.Checked = !Store.DictionaryOff(App.DictionaryFor(wordFamily));
                WordList.BeginUpdate();
                WordList.Items.Clear();
                foreach (Rule rule in wordRules) { AddWordRow(rule); }
                WordList.EndUpdate();
            }
            finally { Filling = false; }
            UpdateWordFields();
        }
        // A rule ticked or unticked by the person: switched on or off, and saved.
        void WordTicked(object sender, ItemCheckedEventArgs e)
        {
            if (Filling || !listsReady.Contains(WordList)) { return; }
            Rule rule = e.Item.Tag as Rule;
            if (rule == null || rule.On == e.Item.Checked) { return; }
            rule.On = e.Item.Checked;
            SaveWords();
        }
        // Writes the rules to the dictionary file (the engine picks it up at the next thing said).
        public void SaveWords()
        {
            // (A language's list with no rules and not switched off needs no file: none is left behind.)
            string file = App.DictionaryFor(wordFamily);
            try
            {
                if (wordFamily != "en" && wordRules.Count == 0 && WordListOnBox.Checked) { if (File.Exists(file)) { File.Delete(file); } }
                else { Store.SetDictionary(file, wordRules, !WordListOnBox.Checked); }
            }
            catch (Exception e) { StatusLabel.Text = "Could not save the pronunciation rules: " + e.Message; }
        }
        // The boxes under the list: the selected rule's, to change it; empty for a new one.
        void UpdateWordFields()
        {
            bool selected = WordList.SelectedItems.Count > 0;
            if (selected)
            {
                Rule rule = (Rule)WordList.SelectedItems[0].Tag;
                WordFrom.Text = rule.From; WordTo.Text = rule.To;
                WordWhole.Checked = rule.Whole; WordCase.Checked = rule.Case;
                WordVoices.Chosen = rule.Voices;
            }
            WordSave.Text = selected ? "Save rule" : "Add rule";
            WordRemove.Enabled = selected;
        }
        public void ClearWordFields()
        {
            List<ListViewItem> chosen = new List<ListViewItem>();
            foreach (ListViewItem item in WordList.SelectedItems) { chosen.Add(item); }
            foreach (ListViewItem item in chosen) { item.Selected = false; }
            WordFrom.Text = ""; WordTo.Text = ""; WordWhole.Checked = true; WordCase.Checked = false;
            WordVoices.Chosen = "";
            UpdateWordFields();
            WordFrom.Focus();
        }
        // Adds the rule in the boxes, or changes the selected one (or the one already there for that word).
        public void SaveWord()
        {
            string from = Regex.Replace(WordFrom.Text, @"\s+", " ").Trim();
            string to = Regex.Replace(WordTo.Text, @"\s+", " ").Trim();
            if (from.Length == 0) { StatusLabel.Text = "Type the word or phrase first."; return; }
            Rule rule = new Rule();
            rule.On = true; rule.Whole = WordWhole.Checked; rule.Case = WordCase.Checked; rule.From = from; rule.To = to;
            rule.Voices = WordVoices.Chosen;
            ListViewItem target = WordList.SelectedItems.Count > 0 ? WordList.SelectedItems[0] : null;
            if (target == null)
            {
                foreach (ListViewItem item in WordList.Items)
                {
                    Rule other = (Rule)item.Tag;
                    bool same = string.Equals(other.From, from, rule.Case || other.Case ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
                    // (0.24.8) The same word for other voices is a rule of its own ("Thx" one way for Alba, another for the rest).
                    if (same && other.Case == rule.Case && VoicePicker.Same(other.Voices, rule.Voices)) { target = item; break; }
                }
            }
            Filling = true;
            try
            {
                if (target != null)
                {
                    Rule old = (Rule)target.Tag;
                    rule.On = old.On;
                    int at = wordRules.IndexOf(old);
                    if (at >= 0) { wordRules[at] = rule; } else { wordRules.Add(rule); }
                    target.Tag = rule;
                    target.Text = from; target.SubItems[1].Text = SaidAs(to); target.SubItems[2].Text = AppliesTo(rule); target.SubItems[3].Text = WordMatch(rule);
                }
                else
                {
                    wordRules.Add(rule);
                    target = AddWordRow(rule);
                }
            }
            finally { Filling = false; }
            SaveWords();
            target.Selected = true;
            target.EnsureVisible();
            UpdateWordFields();
            StatusLabel.Text = "Saved: \"" + from + "\" is said as \"" + to + "\" by " + (rule.Voices.Length == 0 ? "every voice" : AppliesTo(rule)) +
                " from the next thing a program says.";
        }
        public void RemoveWord()
        {
            if (WordList.SelectedItems.Count == 0) { return; }
            ListViewItem gone = WordList.SelectedItems[0];
            wordRules.Remove((Rule)gone.Tag);
            WordList.Items.Remove(gone);
            SaveWords();
            ClearWordFields();
        }
        // Says the "Say it as" text (the word itself if that is empty) with the Voice manager's selected voice,
        // else the one chosen on Speed and pauses: to try a spelling before saving it.
        void HearWord()
        {
            string say = WordTo.Text.Trim().Length > 0 ? WordTo.Text.Trim() : WordFrom.Text.Trim();
            if (say.Length == 0) { StatusLabel.Text = "Type something to hear first."; return; }
            CurrentVoice voice = GetCurrentVoice();
            string name = voice != null ? voice.Voice : PreviewVoiceBox.SelectedItem as string;
            if (string.IsNullOrEmpty(name)) { StatusLabel.Text = "Install a voice first (Add/Remove Voices)."; return; }
            TogglePreview("hear:" + name, name, say);
        }

        // ---- Add or remove voices

        List<Entry> Ticked()
        {
            List<Entry> ticked = new List<Entry>();
            foreach (ListViewItem item in VoiceItems) { if (item.Checked) { ticked.Add((Entry)item.Tag); } }
            return ticked;
        }

        public void UpdateSummary()
        {
            List<Entry> ticked = Ticked();
            int total = 0, download = 0, added = 0, gone = 0;
            HashSet<string> tickedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry v in ticked)
            {
                total += v.SizeMb;
                tickedKeys.Add(v.Key);
                if (!InstalledKeys.Contains(v.Key)) { added++; download += v.SizeMb; }
            }
            foreach (string key in InstalledKeys) { if (!tickedKeys.Contains(key)) { gone++; } }
            string text = "Ticked: " + ticked.Count + " voice(s), about " + total + " MB on disk.";
            if (added > 0) { text += " To download: " + added + ", " + download + " MB."; }
            if (gone > 0) { text += " To remove: " + gone + "."; }
            if (added == 0 && gone == 0) { text += " No changes to apply."; }
            SizeLabel.Text = text;
            // The same voice ticked in two qualities: each is a model of its own.
            SortedDictionary<string, List<Entry>> groups = new SortedDictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry v in ticked)
            {
                string sameVoice = v.Name + "|" + v.Code;
                if (!groups.ContainsKey(sameVoice)) { groups[sameVoice] = new List<Entry>(); }
                groups[sameVoice].Add(v);
            }
            List<string> warnings = new List<string>();
            foreach (List<Entry> g in groups.Values)
            {
                if (g.Count < 2) { continue; }
                List<string> qualities = new List<string>(), sizes = new List<string>();
                foreach (Entry v in g) { qualities.Add(v.Quality); sizes.Add(v.SizeMb + " MB"); }
                warnings.Add(Catalogue.PrettyName(g[0].Name) + " (" + g[0].Accent + ") is ticked in " + g.Count + " qualities (" +
                    string.Join(" and ", qualities.ToArray()) + "): each is a separate model, " + string.Join(" + ", sizes.ToArray()) + ".");
            }
            WarnLabel.Text = string.Join(" ", warnings.ToArray());
        }

        static List<string> Names(string joined)
        {
            List<string> names = new List<string>();
            foreach (string part in (joined ?? "").Split(','))
            {
                if (part.Trim().Length > 0) { names.Add(part.Trim()); }
            }
            return names;
        }

        // Keeps the speakers ticked for the voice selected (as the selection moves on, and before the ticks are read).
        public void SaveSpeakers()
        {
            if (Current == null || !Current.Several) { return; }
            List<string> ticked = new List<string>();
            foreach (object item in SpeakerList.CheckedItems) { ticked.Add(Convert.ToString(item)); }
            Speakers[Current.Key] = string.Join(", ", ticked.ToArray());
        }

        // The speakers of the voice selected in the list, to tick.
        public void UpdateSelection()
        {
            SaveSpeakers();
            Current = null;
            Filling = true;
            SpeakerList.BeginUpdate();
            try
            {
                SpeakerList.Items.Clear();
                SpeakerList.Enabled = false;
                if (AddList.SelectedItems.Count == 0)
                {
                    SpeakerLabel.Text = "Select a voice above to see its speakers.";
                    return;
                }
                bool voiceTicked = AddList.SelectedItems[0].Checked;
                bool onlyTicked = OnlyTickedBox.Checked;
                Entry v = (Entry)AddList.SelectedItems[0].Tag;
                Current = v;
                if (!v.Several)
                {
                    // Its one speaker, named by the catalogue or else by the voice; its box is the voice's tick.
                    string only = OnlySpeaker(v);
                    if (onlyTicked && !voiceTicked)
                    {
                        SpeakerLabel.Text = v.Display + " is not ticked.";
                        return;
                    }
                    SpeakerList.Items.Add(only, voiceTicked);
                    SpeakerList.Enabled = true;
                    SpeakerLabel.Text = "Click the name to hear it. Tick the box to install it.";
                    return;
                }
                // Listed in name order, numbers by value (p225 before p1000; the voice's own order is kept in its files).
                List<string> names = new List<string>(v.SpeakerNames);
                names.Sort(delegate(string a, string b)
                {
                    int order = string.Compare(Padded(a), Padded(b), StringComparison.CurrentCultureIgnoreCase);
                    return order != 0 ? order : string.CompareOrdinal(a, b);
                });
                List<string> ticked = Speakers.ContainsKey(v.Key) ? Names(Speakers[v.Key]) : new List<string>();
                if (onlyTicked)
                {
                    // Only the ticked ones. With none ticked, a ticked voice installs its first speaker: that one shows.
                    List<string> shown = new List<string>();
                    foreach (string n in names) { if (ticked.Contains(n)) { shown.Add(n); } }
                    if (shown.Count == 0 && voiceTicked && v.FirstSpeaker != null) { shown.Add(v.FirstSpeaker); }
                    if (shown.Count == 0)
                    {
                        SpeakerLabel.Text = "None of " + v.Display + "'s " + names.Count + " speakers are ticked.";
                        return;
                    }
                    foreach (string n in shown) { SpeakerList.Items.Add(n, true); }
                    SpeakerList.Enabled = true;
                    SpeakerLabel.Text = shown.Count + " of " + names.Count + " speakers ticked. Click a name to hear it.";
                    return;
                }
                foreach (string n in names) { SpeakerList.Items.Add(n, ticked.Contains(n)); }
                SpeakerList.Enabled = true;
                // (With none ticked, the first speaker is the one installed.)
                SpeakerLabel.Text = names.Count + " speakers. Click a name to hear it. Tick the ones to install: each becomes a voice of its own.";
            }
            finally
            {
                // (Columns as wide as the longest name shown needs, and no narrower than a short one.)
                int widest = Px(120);
                foreach (object shownName in SpeakerList.Items)
                {
                    widest = Math.Max(widest, TextRenderer.MeasureText(Convert.ToString(shownName), SpeakerList.Font).Width + SpeakerList.TextLeft + Px(14));
                }
                if (SpeakerList.ColumnWidth != widest) { SpeakerList.ColumnWidth = widest; }
                SpeakerList.EndUpdate();
                Filling = false;
            }
        }
        // The name of a one-speaker voice's speaker: the catalogue's, if it names one; else the voice's own.
        public static string OnlySpeaker(Entry v)
        {
            return v.FirstSpeaker ?? Catalogue.PrettyName(v.Name);
        }
        static string Padded(string name)
        {
            return Regex.Replace(name, @"\d+", delegate(Match m) { return m.Value.PadLeft(10, '0'); });
        }

        // A voice's name clicked in Add or remove voices: a one-speaker voice plays its sample, as its speaker's
        // name below would; one of several speakers plays nothing.
        public void VoiceNameClicked(ListViewItem item)
        {
            if (item == null || item.ListView != AddList || !item.Selected || ((Entry)item.Tag).Several) { return; }
            PlaySample();
        }
        // A voice of several speakers ticked or unticked by hand: all its speakers with it.
        public void AllSpeakers(ListViewItem item, bool on)
        {
            Entry v = (Entry)item.Tag;
            List<string> names = new List<string>(v.SpeakerNames);
            if (Current == v)
            {
                // (Shown below: their boxes, then kept as the list's ticks are.)
                if (OnlyTickedBox.Checked) { Speakers[v.Key] = on ? string.Join(", ", names.ToArray()) : ""; }
                else
                {
                    Filling = true;
                    try { for (int i = 0; i < SpeakerList.Items.Count; i++) { SpeakerList.SetItemChecked(i, on); } }
                    finally { Filling = false; }
                    SaveSpeakers();
                }
                BeginInvoke((MethodInvoker)delegate { Current = null; UpdateSelection(); });
            }
            else { Speakers[v.Key] = on ? string.Join(", ", names.ToArray()) : ""; }
        }
        // Whether the pointer is on a voice's box (Windows may tick it before the click is reported).
        bool PointerOnBox(ListViewItem item)
        {
            try
            {
                if (!AddList.IsHandleCreated) { return false; }
                ListViewHitTestInfo hit = AddList.HitTest(AddList.PointToClient(Cursor.Position));
                return hit.Item == item && hit.Location == ListViewHitTestLocations.StateImage;
            }
            catch (Exception) { return false; }
        }
        // A voice of more than two speakers ticked by hand: "Select all" ticks them all; "Choose" (or closing
        // the window) leaves the voice unticked and selected, its speakers below to tick one by one.
        public delegate bool AllSpeakersQuestion(Entry voice);
        public AllSpeakersQuestion AskAll;      // (the build's test answers it; else the window below)
        void AskAllSpeakers(ListViewItem item)
        {
            if (!item.Checked || item.ListView != AddList) { return; }
            Entry v = (Entry)item.Tag;
            bool all;
            if (AskAll != null) { all = AskAll(v); }
            else { using (Form ask = AllSpeakersWindow(v)) { all = ask.ShowDialog(this) == DialogResult.Yes; } }
            if (all) { AllSpeakers(item, true); return; }
            item.Checked = false;
            if (!item.Selected) { item.Selected = true; }
            item.EnsureVisible();
            BeginInvoke((MethodInvoker)delegate { if (SpeakerList.Enabled) { SpeakerList.Focus(); } });
        }
        public static string AllSpeakersWords(Entry v)
        {
            return "Ticking " + v.Display + " (" + v.Accent + ") will install all " + v.SpeakerNames.Count + " voices.\r\n\r\n" +
                "It is recommended to only select individual voices\r\nfrom the list below...";
        }
        public Form AllSpeakersWindow(Entry v)
        {
            Form window = new Form();
            window.Text = App.Name; window.Font = Font;
            window.FormBorderStyle = FormBorderStyle.FixedDialog; window.MaximizeBox = false; window.MinimizeBox = false;
            window.ShowInTaskbar = false; window.StartPosition = FormStartPosition.CenterParent;
            window.BackColor = palette.Back; window.ForeColor = palette.Text;
            int width = Px(420);
            Label words = new Label();
            words.Name = "words"; words.UseMnemonic = false;
            words.Text = AllSpeakersWords(v);
            words.ForeColor = palette.Text; words.BackColor = palette.Back;
            // (The label wraps its words and sizes itself to them: measured beforehand, it came out a line short.)
            words.AutoSize = true; words.MaximumSize = new Size(width, 0); words.MinimumSize = new Size(width, 0);
            words.Location = new Point(Px(20), Px(20));
            window.Controls.Add(words);
            Button all = Btn("Select all"), choose = Btn("Choose");
            all.Name = "all"; choose.Name = "choose";
            all.DialogResult = DialogResult.Yes; choose.DialogResult = DialogResult.No;
            foreach (Button b in new Button[] { all, choose })
            {
                ThemeOn(b, palette);
                window.Controls.Add(b);
                Size preferred = b.PreferredSize;
                b.Size = new Size(Math.Max(preferred.Width, Px(100)), preferred.Height);
            }
            // (Choose, the recommended one, on the right and the default: Enter and Esc both choose it. Placed
            // under the words now, and again as the window opens, the words' size then being final.)
            MethodInvoker place = delegate
            {
                choose.Location = new Point(Px(20) + width - choose.Width, words.Bottom + Px(18));
                all.Location = new Point(choose.Left - Px(10) - all.Width, choose.Top);
                window.ClientSize = new Size(width + Px(40), choose.Bottom + Px(18));
            };
            place();
            window.Load += delegate { place(); };
            window.AcceptButton = choose; window.CancelButton = choose;
            window.Shown += delegate { choose.Focus(); };
            // (A dark title bar when the window is dark, as the main window has.)
            window.HandleCreated += delegate
            {
                int on = palette.Dark ? 1 : 0;
                try { if (Native.DwmSetWindowAttribute(window.Handle, 20, ref on, 4) != 0) { Native.DwmSetWindowAttribute(window.Handle, 19, ref on, 4); } } catch (Exception) { }
            };
            return window;
        }

        // (For the build's test: a voice's box clicked by hand.)
        public void TickByHand(ListViewItem item, bool on)
        {
            tickByHand = true;
            try { item.Checked = on; } finally { tickByHand = false; }
        }

        // Plays the catalogue's sample of the voice selected (of its speaker selected, else the first ticked,
        // else the first).
        void PlaySample()
        {
            if (AddList.SelectedItems.Count == 0) { return; }
            SaveSpeakers();
            Entry v = (Entry)AddList.SelectedItems[0].Tag;
            int number = 0;
            if (v.Several)
            {
                string name = SpeakerList.SelectedItem as string;
                if (string.IsNullOrEmpty(name) && SpeakerList.CheckedItems.Count > 0) { name = SpeakerList.CheckedItems[0] as string; }
                if (!string.IsNullOrEmpty(name) && v.SpeakerIds.ContainsKey(name)) { number = v.SpeakerIds[name]; }
            }
            string folder = v.Onnx.Substring(0, v.Onnx.LastIndexOf('/'));
            string file = Path.Combine(Path.GetTempPath(), "modernvoices_sample_" + v.Key + "_" + number + ".mp3");
            try
            {
                Cursor = Cursors.WaitCursor;
                if (!File.Exists(file)) { Catalogue.Download(App.BaseUrl + "/" + folder + "/samples/speaker_" + number + ".mp3", file); }
                Sample.Play(file);
            }
            catch (Exception e) { MessageBox.Show(this, "Could not play the sample: " + e.Message, App.Name); }
            finally { Cursor = Cursors.Default; }
        }

        // The ids the list's ticks stand for: a key per single-speaker voice, key#name per chosen speaker.
        public List<string> PickedIds()
        {
            List<string> ids = new List<string>();
            foreach (Entry v in Ticked())
            {
                if (!v.Several) { if (!ids.Contains(v.Key)) { ids.Add(v.Key); } continue; }
                List<string> good = new List<string>();
                if (Speakers.ContainsKey(v.Key))
                {
                    foreach (string n in Names(Speakers[v.Key])) { if (v.SpeakerIds.ContainsKey(n)) { good.Add(n); } }
                }
                if (good.Count == 0) { good.Add(v.FirstSpeaker); }
                foreach (string n in good)
                {
                    string id = v.Key + "#" + n;
                    if (!ids.Contains(id)) { ids.Add(id); }
                }
            }
            return ids;
        }

        public bool NothingToApply(List<string> wanted, bool us)
        {
            List<string> a = new List<string>(wanted), b = new List<string>(Installed);
            a.Sort(StringComparer.OrdinalIgnoreCase); b.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join("|", a.ToArray()).Equals(string.Join("|", b.ToArray()), StringComparison.OrdinalIgnoreCase) && us == UsTags;
        }

        // Apply changes is greyed out while there is nothing to apply: the voices (and speakers) ticked are the
        // ones installed, and the US English option is as it was.
        public void UpdateApply()
        {
            if (Busy || Filling) { return; }
            SaveSpeakers();
            bool same = NothingToApply(PickedIds(), UsBox.Checked);
            if (ApplyButton.Enabled == same) { ApplyButton.Enabled = !same; }
        }

        // Applies the Add or remove tab's ticks: the installer (installer\Install.ps1) downloads, removes,
        // registers and tests, with no window of its own; what it says shows at the bottom of this one. It
        // is the administrator's work: run by the helper (see Elevate). Then the window shows the new state.
        public void Apply()
        {
            if (Busy) { return; }
            // (A sample still playing stops: Apply changes is pressed when the choosing is done.)
            Sample.Stop();
            SaveSpeakers();
            List<string> wanted = PickedIds();
            bool us = UsBox.Checked;
            if (NothingToApply(wanted, us)) { StatusLabel.Text = "Nothing to change."; return; }
            pendingIds = null;
            StartApply(wanted, us);
        }
        // Has the installer make the voices installed exactly 'wanted' (false: the administrator's permission
        // was not given, nothing started).
        bool StartApply(List<string> wanted, bool us)
        {
            if (!Elevate()) { return false; }
            string request = "apply " + (us ? "1" : "0") + " " + B64.To(string.Join(",", wanted.ToArray()));
            lock (applyLock) { ApplyLines.Clear(); }
            applyUsTags = us;
            applyHad = new List<string>(Installed);
            applyDefault = Voices.DefaultToken;
            ProgressSeen = 0;
            Busy = true;
            pageHost.Enabled = false; tabStrip.Enabled = false; ApplyButton.Enabled = false; DoneButton.Enabled = false; CloseButton.Enabled = false;
            Progress.Value = 0; Progress.Visible = true;
            Cursor = Cursors.WaitCursor;
            StatusLabel.Text = "Starting...";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                int code = 1;
                string stopped = null;
                try
                {
                    Answer answer = Elevated.Ask(request, ApplySaid);
                    code = answer.Code;
                    stopped = answer.Message;
                }
                catch (Exception e) { stopped = "Stopped: " + e.Message; }
                try { BeginInvoke(new Action<int, string>(ApplyFinished), code, stopped); } catch (Exception) { }
            });
            return true;
        }

        // ---- Remove voice (the Voice manager's right-click menu): the selected speaker is uninstalled at
        // once, after a question. Only that changes: ticks waiting on Add or remove voices stay waiting.
        public const string RemoveWords = "Uninstall selected speaker?";
        public delegate bool RemoveQuestion(string id);
        public RemoveQuestion AskRemove;      // (the build's test answers it; else the window below)
        List<string> pendingIds;              // the Add page's ticks to put back once a removal is done (null: none)
        bool pendingUs;                       // and its US English tick
        string selectAfter;                   // the row to select once it is done (the removed one's neighbour)

        public void RemoveSelectedVoice()
        {
            if (Busy) { return; }
            CurrentVoice voice = GetCurrentVoice();
            if (voice == null) { return; }
            string id = null;
            foreach (string have in Installed) { if (string.Equals(have, voice.Id, StringComparison.OrdinalIgnoreCase)) { id = have; } }
            if (id == null) { return; }
            bool yes;
            if (AskRemove != null) { yes = AskRemove(id); }
            else { using (Form ask = RemoveWindow()) { yes = ask.ShowDialog(this) == DialogResult.Yes; } }
            if (!yes) { return; }
            Sample.Stop();
            SaveSpeakers();
            // What is ticked on Add or remove voices, less this one, is put back afterwards.
            List<string> pending = new List<string>();
            foreach (string picked in PickedIds()) { if (!string.Equals(picked, id, StringComparison.OrdinalIgnoreCase)) { pending.Add(picked); } }
            List<string> wanted = new List<string>();
            foreach (string have in Installed) { if (have != id) { wanted.Add(have); } }
            // (Its neighbour is selected afterwards: the row below, else the one above.)
            selectAfter = null;
            if (InstalledList.SelectedItems.Count > 0)
            {
                int at = InstalledList.SelectedItems[0].Index;
                int next = at + 1 < InstalledList.Items.Count ? at + 1 : at - 1;
                if (next >= 0)
                {
                    InstalledRow row = (InstalledRow)InstalledList.Items[next].Tag;
                    selectAfter = Voices.IdOf(row.Key, row.Speaker);
                }
            }
            pendingIds = pending;
            pendingUs = UsBox.Checked;
            if (!StartApply(wanted, UsTags)) { pendingIds = null; selectAfter = null; }
        }
        // Puts the Add page's ticks as they are in 'ids' (the list's rows and their speakers).
        void TickAsPending(List<string> ids)
        {
            foreach (ListViewItem item in VoiceItems)
            {
                Entry v = (Entry)item.Tag;
                bool on = false;
                List<string> names = new List<string>();
                foreach (string id in ids)
                {
                    if (!string.Equals(Voices.KeyOf(id), v.Key, StringComparison.OrdinalIgnoreCase)) { continue; }
                    on = true;
                    string name = Voices.SpeakerOf(id);
                    if (name != null && !names.Contains(name)) { names.Add(name); }
                }
                item.Checked = on;
                if (v.Several) { Speakers[v.Key] = string.Join(", ", names.ToArray()); }
            }
        }
        public Form RemoveWindow()
        {
            Form window = new Form();
            window.Text = App.Name; window.Font = Font;
            window.FormBorderStyle = FormBorderStyle.FixedDialog; window.MaximizeBox = false; window.MinimizeBox = false;
            window.ShowInTaskbar = false; window.StartPosition = FormStartPosition.CenterParent;
            window.BackColor = palette.Back; window.ForeColor = palette.Text;
            int width = Px(300);
            Label words = new Label();
            words.Name = "words"; words.UseMnemonic = false;
            words.Text = RemoveWords;
            words.ForeColor = palette.Text; words.BackColor = palette.Back;
            words.AutoSize = true; words.MaximumSize = new Size(width, 0); words.MinimumSize = new Size(width, 0);
            words.Location = new Point(Px(20), Px(20));
            window.Controls.Add(words);
            Button yes = Btn("Yes"), no = Btn("No");
            yes.Name = "yes"; no.Name = "no";
            yes.DialogResult = DialogResult.Yes; no.DialogResult = DialogResult.No;
            foreach (Button b in new Button[] { yes, no })
            {
                ThemeOn(b, palette);
                window.Controls.Add(b);
                Size preferred = b.PreferredSize;
                b.Size = new Size(Math.Max(preferred.Width, Px(90)), preferred.Height);
            }
            // (No on the right and the default: Enter, Esc and closing the window change nothing.)
            MethodInvoker place = delegate
            {
                no.Location = new Point(Px(20) + width - no.Width, words.Bottom + Px(18));
                yes.Location = new Point(no.Left - Px(10) - yes.Width, no.Top);
                window.ClientSize = new Size(width + Px(40), no.Bottom + Px(18));
            };
            place();
            window.Load += delegate { place(); };
            window.AcceptButton = no; window.CancelButton = no;
            window.Shown += delegate { no.Focus(); };
            window.HandleCreated += delegate
            {
                int on = palette.Dark ? 1 : 0;
                try { if (Native.DwmSetWindowAttribute(window.Handle, 20, ref on, 4) != 0) { Native.DwmSetWindowAttribute(window.Handle, 19, ref on, 4); } } catch (Exception) { }
            };
            return window;
        }

        // A line from the installer (on another thread): kept, and shown.
        void ApplySaid(string line)
        {
            lock (applyLock) { ApplyLines.Add(line); }
            try { BeginInvoke(new Action<string>(ApplyShow), line); } catch (Exception) { }
        }
        void ApplyShow(string line)
        {
            if (!Busy) { return; }
            if (line.StartsWith("##progress ", StringComparison.Ordinal))
            {
                int percent;
                if (int.TryParse(line.Substring(11), out percent))
                {
                    Progress.Value = Math.Max(0, Math.Min(100, percent));
                    ProgressSeen = Math.Max(ProgressSeen, Progress.Value);
                }
                return;
            }
            StatusLabel.Text = line;
        }

        // Windows' default voice after voices were installed or removed: when it is not one of these (it is
        // one of Windows' own, such as Hazel, or one of these that has just been removed) and voices were
        // added (or the default was the one removed), the first voice of the list becomes the default. A
        // Modern Voice that is the default stays so; with none installed nothing is done.
        // (Once a default voice is gone, Windows names one of its own as soon as anything speaks, as the
        // installer's test of the voices does: so what the default was is taken from before the changes.)
        void SetDefaultAfterApply()
        {
            if (Installed.Count == 0) { return; }
            string token = Voices.DefaultToken;
            bool ours = false, added = false;
            foreach (string id in Installed)
            {
                if (string.Equals(Voices.TokenName(id), token, StringComparison.OrdinalIgnoreCase)) { ours = true; }
                if (!applyHad.Contains(id)) { added = true; }
            }
            if (ours) { return; }
            bool removed = applyDefault.StartsWith("ModernVoices_", StringComparison.OrdinalIgnoreCase);
            foreach (string id in Installed)
            {
                if (string.Equals(Voices.TokenName(id), applyDefault, StringComparison.OrdinalIgnoreCase)) { removed = false; }
            }
            if (!added && !removed) { return; }
            try { Voices.DefaultToken = Voices.TokenName(Installed[0]); } catch (Exception) { }
        }

        // 0: done and every voice passed its test; 2: done, but a voice failed its test; else it stopped
        // ('stopped' says why).
        void ApplyFinished(int code, string stopped)
        {
            // (After Remove voice: the Add page's ticks that were waiting, put back.)
            List<string> pending = pendingIds;
            pendingIds = null;
            string select = selectAfter;
            selectAfter = null;
            Busy = false;
            Progress.Visible = false;
            pageHost.Enabled = true; tabStrip.Enabled = true; ApplyButton.Enabled = true; DoneButton.Enabled = true; CloseButton.Enabled = true;
            Cursor = Cursors.Default;
            Installed = Voices.InstalledIds();
            if (code == 0 || code == 2)
            {
                UsTags = applyUsTags;
                SetDefaultAfterApply();
            }
            // The new state: ticks and bold for what is installed, the manager's list. (After Remove voice the
            // speakers' list below is let go first, so its old ticks aren't saved over the ones put back.)
            if (pending != null) { Current = null; }
            Filling = true;
            try
            {
                foreach (ListViewItem item in VoiceItems)
                {
                    string key = ((Entry)item.Tag).Key;
                    bool isIn = false;
                    foreach (string id in Installed) { if (string.Equals(Voices.KeyOf(id), key, StringComparison.OrdinalIgnoreCase)) { isIn = true; break; } }
                    item.Checked = isIn;
                    item.Font = isIn ? listBold : listFont;
                }
                if (pending != null) { TickAsPending(pending); }
            }
            finally { Filling = false; }
            // (A language listed only for its installed voices goes from the lists with the last of them.)
            int choicesBefore = VoiceFilterBox.Items.Count;
            FillLanguageChoices();
            if (VoiceFilterBox.Items.Count != choicesBefore) { LanguagesChanged(); }
            UsBox.Checked = pending != null ? pendingUs : UsTags;
            UpdateInstalledList();
            if (pending != null)
            {
                // (The speakers' list below shows the ticks put back; the removed one's neighbour is selected.)
                Current = null;
                UpdateSelection();
                if (select != null || InstalledList.Items.Count > 0) { SelectInstalledId(select); }
            }
            UpdateSummary();
            UpdateApply();
            if (code == 0)
            {
                StatusLabel.Text = "Done: every voice passed its test. Restart programs that were open to see new voices.";
                if (InstalledList.Items.Count > 0) { ShowPage(0); }
            }
            else if (code == 2)
            {
                StatusLabel.Text = "A voice failed its test. The engine's log says why: " +
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"ModernVoices\engine.log");
            }
            else
            {
                string why = string.IsNullOrEmpty(stopped) ? "Stopped: the installer ended without finishing (code " + code + ")." : stopped;
                StatusLabel.Text = why;
                if (!SelfTest.Running) { MessageBox.Show(this, why, App.Name); }
            }
        }

        void WindowClosing(object sender, FormClosingEventArgs e)
        {
            if (Busy) { e.Cancel = true; return; }      // not while changes are being applied
            SaveSpeakers();
            if (saveTimer.Enabled) { saveTimer.Stop(); SaveSettings(); }
            if (globalTimer.Enabled) { globalTimer.Stop(); SaveGlobalSettings(); }
            if (outputTimer.Enabled) { outputTimer.Stop(); SaveOutput(); }
            SaveVoiceList();      // (the settings as they are now)
            Sample.Stop();
            StopPreview();
            Elevated.Stop();
        }

        // (For the build's test: changes waiting to be saved are dropped, and the Preview's process.)
        public void StopTimers() { saveTimer.Stop(); globalTimer.Stop(); outputTimer.Stop(); }
        public Process PreviewProcess { get { return previewProcess; } }

        // A picture of the window (the build's test looks at them).
        public void Picture(string file)
        {
            using (Bitmap b = new Bitmap(Width, Height))
            {
                DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                b.Save(file, ImageFormat.Png);
            }
        }
    }

    // The catalogue's sample of a voice (an MP3), played with Windows' own player.
    static class Sample
    {
        static object player;
        // Whether a sample is playing (until it ends, or is stopped).
        public static bool Playing { get { return player != null; } }
        // A sample that has played to its end is let go (the Play sample button says "Play sample" again).
        public static void Check()
        {
            if (player == null) { return; }
            try { if (Ended()) { Stop(); } } catch (Exception) { }
        }
        static bool Ended()
        {
            System.Windows.Media.MediaPlayer p = (System.Windows.Media.MediaPlayer)player;
            return p.NaturalDuration.HasTimeSpan && p.Position >= p.NaturalDuration.TimeSpan;
        }

        public static void Play(string file)
        {
            Stop();
            System.Windows.Media.MediaPlayer p = new System.Windows.Media.MediaPlayer();
            p.Open(new Uri(file));
            p.Play();
            player = p;
        }
        public static void Stop()
        {
            if (player == null) { return; }
            try { StopPlayer(); } catch (Exception) { }
            player = null;
        }
        static void StopPlayer()
        {
            System.Windows.Media.MediaPlayer p = (System.Windows.Media.MediaPlayer)player;
            p.Stop();
            p.Close();
        }
    }

    // ---------------------------------------------------------------- the administrator's part

    static class B64
    {
        public static string To(string text) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? "")); }
        public static string From(string coded) { return Encoding.UTF8.GetString(Convert.FromBase64String(coded)); }
    }

    // What the helper answered: 0 when done (for Apply changes, the installer's own exit code), and what
    // went wrong when something did.
    public class Answer
    {
        public int Code;
        public string Message;
    }

    // The window's side of the administrator's part: a second copy of this program started as
    // administrator (Windows asks for permission then, once) and kept until the window closes, so that
    // nothing asks again. The two talk over a pipe of the window's making, a line each way: "nick ..." or
    // "apply ..." one way; "say ..." (the installer's progress) and "done <code> [what went wrong]" back.
    // Everything after the command word is Base64, so a line is a line whatever is in it.
    public static class Elevated
    {
        static NamedPipeServerStream pipe;
        static StreamReader reader;
        static StreamWriter writer;
        static Process helper;
        static readonly object asking = new object();

        public static bool Ready
        {
            get
            {
                try { return pipe != null && pipe.IsConnected && helper != null && !helper.HasExited; }
                catch (Exception) { return false; }
            }
        }

        // Starts the helper if it is not there. Throws OperationCanceledException when Windows was not given
        // permission, and another exception (its message says what) when the helper did not start.
        public static void Start()
        {
            if (Ready) { return; }
            Stop();
            string name = "ModernVoicesConfig-" + Guid.NewGuid().ToString("N");
            // The pipe is for this Windows user and for administrators (the helper is one or the other).
            PipeSecurity security = new PipeSecurity();
            security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            NamedPipeServerStream server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, security);
            Process started = null;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(Application.ExecutablePath, "--helper " + name + " " + Process.GetCurrentProcess().Id);
                start.UseShellExecute = true; start.Verb = "runas"; start.WindowStyle = ProcessWindowStyle.Hidden;
                try { started = Process.Start(start); }
                catch (Win32Exception e)
                {
                    if (e.NativeErrorCode == 1223) { throw new OperationCanceledException("Windows was not given permission, so nothing was changed."); }
                    throw;
                }
                IAsyncResult waiting = server.BeginWaitForConnection(null, null);
                DateTime until = DateTime.UtcNow.AddSeconds(30);
                while (!waiting.IsCompleted && DateTime.UtcNow < until && !started.HasExited) { System.Threading.Thread.Sleep(30); }
                if (!waiting.IsCompleted) { throw new IOException("The part of the program that runs as administrator did not start."); }
                server.EndWaitForConnection(waiting);
                // It is the copy just started that has connected, and nothing else.
                uint client;
                if (!Native.GetNamedPipeClientProcessId(server.SafePipeHandle.DangerousGetHandle(), out client) || client != (uint)started.Id)
                {
                    throw new IOException("Something other than this program answered as its administrator's part.");
                }
            }
            catch (Exception)
            {
                try { server.Dispose(); } catch (Exception) { }
                try { if (started != null && !started.HasExited) { started.Kill(); } } catch (Exception) { }
                throw;
            }
            pipe = server;
            reader = new StreamReader(server, new UTF8Encoding(false));
            writer = new StreamWriter(server, new UTF8Encoding(false));
            writer.AutoFlush = true;
            helper = started;
        }

        public static void Stop()
        {
            try { if (pipe != null) { pipe.Dispose(); } } catch (Exception) { }      // (the helper ends when the pipe does)
            pipe = null; reader = null; writer = null;
            try { if (helper != null) { helper.Dispose(); } } catch (Exception) { }
            helper = null;
        }

        // Asks the helper for one thing and waits for its answer; what the installer says meanwhile goes to
        // 'said' (on the thread that asked).
        public static Answer Ask(string request, Action<string> said)
        {
            lock (asking)
            {
                try
                {
                    writer.WriteLine(request);
                    while (true)
                    {
                        string line = reader.ReadLine();
                        if (line == null) { throw new IOException("The part of the program that runs as administrator stopped."); }
                        if (line.StartsWith("say ", StringComparison.Ordinal))
                        {
                            if (said != null) { said(B64.From(line.Substring(4))); }
                        }
                        else if (line.StartsWith("done ", StringComparison.Ordinal))
                        {
                            string[] parts = line.Split(' ');
                            Answer answer = new Answer();
                            answer.Code = int.Parse(parts[1], CultureInfo.InvariantCulture);
                            answer.Message = parts.Length > 2 ? B64.From(parts[2]) : null;
                            return answer;
                        }
                    }
                }
                catch (Exception)
                {
                    Stop();
                    throw;
                }
            }
        }
    }

    // The helper's side (ModernVoicesConfig.exe --helper PIPE PID, as administrator): it does two things,
    // for the window that started it and for nothing else: gives an installed voice a nickname, and runs
    // the installer for a list of voices. It ends when the window does (the pipe closes).
    static class Helper
    {
        static readonly Regex GoodId = new Regex(@"^[A-Za-z0-9_\-]{1,80}(#[A-Za-z0-9_\-]{1,80})?$");

        public static int Run(string pipeName, string ownerText)
        {
            try
            {
                int owner = int.Parse(ownerText, CultureInfo.InvariantCulture);
                using (NamedPipeClientStream pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None))
                {
                    pipe.Connect(15000);
                    // The pipe is the one made by the window that started this, and that window is this program.
                    uint server;
                    if (!Native.GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out server) || server != (uint)owner) { return 3; }
                    using (Process window = Process.GetProcessById(owner))
                    {
                        if (!string.Equals(window.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) { return 3; }
                    }
                    App.Find();
                    StreamReader reader = new StreamReader(pipe, new UTF8Encoding(false));
                    StreamWriter writer = new StreamWriter(pipe, new UTF8Encoding(false));
                    writer.AutoFlush = true;
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        Answer answer = new Answer();
                        try { Do(line.Split(' '), writer, answer); }
                        catch (Exception e) { answer.Code = 1; answer.Message = e.Message; }
                        lock (writer) { writer.WriteLine("done " + answer.Code + (string.IsNullOrEmpty(answer.Message) ? "" : " " + B64.To(answer.Message))); }
                    }
                }
                return 0;
            }
            catch (Exception) { return 1; }
        }

        static void Do(string[] parts, StreamWriter writer, Answer answer)
        {
            if (parts.Length == 4 && parts[0] == "nick")
            {
                string id = B64.From(parts[1]), nick = B64.From(parts[2]), display = B64.From(parts[3]);
                if (!GoodId.IsMatch(id) || nick.Length > 60 || display.Length == 0 || display.Length > 200 || Regex.IsMatch(nick + display, @"[\x00-\x1F]"))
                {
                    throw new ArgumentException("That is not a name a voice can have.");
                }
                Voices.SetNickname(id, nick, display);
            }
            else if (parts.Length == 3 && parts[0] == "gender")
            {
                string id = B64.From(parts[1]), gender = B64.From(parts[2]);
                if (!GoodId.IsMatch(id) || (gender != "" && gender != "Female" && gender != "Male"))
                {
                    throw new ArgumentException("That is not a gender a voice can be given.");
                }
                Voices.SetGender(id, gender);
            }
            else if (parts.Length == 3 && parts[0] == "apply")
            {
                List<string> ids = new List<string>();
                foreach (string id in B64.From(parts[2]).Split(','))
                {
                    if (id.Length == 0) { continue; }
                    if (!GoodId.IsMatch(id)) { throw new ArgumentException("'" + id + "' is not a voice."); }
                    ids.Add(id);
                }
                RunInstaller(ids, parts[1] == "1", writer, answer);
            }
            else { throw new ArgumentException("That is not something this can do."); }
        }

        static void Say(StreamWriter writer, string line)
        {
            try { lock (writer) { writer.WriteLine("say " + B64.To(line)); } } catch (Exception) { }
        }

        // The installer, for exactly these voices (none: none installed), with no window: what it prints is
        // passed on as it comes. The answer is its exit code (0 done, 2 a voice failed its test) and, when
        // it stopped, the line that says why.
        static void RunInstaller(List<string> ids, bool usTags, StreamWriter writer, Answer answer)
        {
            string script = Path.Combine(App.Installer, "Install.ps1");
            if (!File.Exists(script)) { throw new FileNotFoundException("The installer was not found (" + script + ")."); }
            string arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -ExactVoices -Unattended -NoPause -Progress";
            if (ids.Count > 0) { arguments += " -Voices \"" + string.Join(",", ids.ToArray()) + "\""; }
            if (usTags) { arguments += " -UsEnglishTags"; }
            using (Process run = new Process())
            {
                run.StartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), arguments);
                run.StartInfo.UseShellExecute = false; run.StartInfo.CreateNoWindow = true;
                run.StartInfo.RedirectStandardOutput = true; run.StartInfo.RedirectStandardError = true;
                run.StartInfo.WorkingDirectory = App.Folder;
                run.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null && e.Data.Trim().Length > 0) { Say(writer, e.Data.Trim()); } };
                run.Start();
                run.BeginErrorReadLine();
                string stopped = null, line;
                while ((line = run.StandardOutput.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0) { continue; }
                    if (line.StartsWith("Stopped:", StringComparison.Ordinal)) { stopped = line; }
                    Say(writer, line);
                }
                if (!run.WaitForExit(30000))
                {
                    try { run.Kill(); } catch (Exception) { }
                    throw new TimeoutException("The installer did not finish.");
                }
                answer.Code = run.ExitCode;
                answer.Message = stopped;
            }
        }
    }

    // ---------------------------------------------------------------- starting

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Preview: this program started again by its own window, to say one thing and end.
            if (args.Length >= 3 && args[0] == "--speak") { return Speak(args[1], args[2], false); }
            if (args.Length >= 3 && args[0] == "--speak-check") { return Speak(args[1], args[2], true); }
            // The administrator's part: this program started again by its own window (see Helper).
            if (args.Length >= 3 && args[0] == "--helper") { return Helper.Run(args[1], args[2]); }
            try { Native.SetProcessDPIAware(); } catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            App.Find();
            if (args.Length >= 2 && args[0] == "--selftest")
            {
                return SelfTest.Run(args[1], Array.IndexOf(args, "--pictures") >= 0, Array.IndexOf(args, "--apply") >= 0);
            }
            if (args.Length >= 1 && args[0] == "--warm") { return Warm(); }
            // Already open: that window comes to the front.
            bool first;
            System.Threading.Mutex running = new System.Threading.Mutex(true, "ModernVoicesConfig.Running", out first);
            if (!first) { ShowTheOther(); return 0; }
            string problem;
            // The busy pointer over the program until its window is up.
            Application.UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            List<Entry> catalogue = Catalogue.Load(out problem);
            Languages.TakeInstallChoice();
            List<string> installedIds = Voices.InstalledIds();
            bool usTags = Voices.UsEnglishTags;
            ConfigForm form = new ConfigForm(catalogue, installedIds, usTags);
            if (problem != null) { form.StatusLabel.Text = problem; }
            form.Shown += delegate
            {
                Application.UseWaitCursor = false;
                Cursor.Current = Cursors.Default;
                // The first time: "Powered by", over the window, until it is clicked. Then, with no voice
                // installed (the window opens on Add or remove voices), where to start.
                bool welcome = !Welcome.Seen;
                if (welcome) { Welcome.Seen = true; }
                if (welcome || form.InstalledList.Items.Count == 0)
                {
                    form.BeginInvoke((MethodInvoker)delegate
                    {
                        if (welcome) { using (Form powered = form.PoweredByWindow()) { powered.ShowDialog(form); } }
                        if (form.InstalledList.Items.Count == 0 && !form.IsDisposed)
                        {
                            using (Form start = form.FirstVoicesWindow()) { start.ShowDialog(form); }
                        }
                    });
                }
            };
            Application.Run(form);
            GC.KeepAlive(running);
            return 0;
        }

        // (0.19.0) Run by the installer just before it opens Config: the fonts the window uses are made and
        // drawn once, with no window, then it ends. The first start after an install was once 17.6 s, all of it
        // in making the fonts, and the next start fast again: so the slow part seems to be Windows' (its font
        // cache, or a virus scanner reading the new files), and is done here while the installer shows that it
        // is getting ready. (0.19.0's log showed it working: 18 s in the warm-up, Config then 1.7 s.)
        static int Warm()
        {
            try
            {
                Font first = new Font("Segoe UI", 9f);
                ConfigForm.ScreenScale();
                List<Font> fonts = new List<Font>();
                fonts.Add(first);
                fonts.Add(new Font(first, FontStyle.Bold));
                foreach (float size in new float[] { 10f, 11f, 12f }) { fonts.Add(new Font("Segoe UI", size)); fonts.Add(new Font("Segoe UI", size, FontStyle.Bold)); }
                foreach (float size in new float[] { 11f, 13f, 15f }) { fonts.Add(new Font("Segoe MDL2 Assets", size)); }
                // (Measured as the window draws them: Windows' own font, not only .NET's.)
                using (Bitmap page = new Bitmap(64, 64))
                using (Graphics g = Graphics.FromImage(page))
                {
                    foreach (Font f in fonts) { TextRenderer.MeasureText(g, "Modern Voices \uE767", f); }
                }
                foreach (Font f in fonts) { f.Dispose(); }
                return 0;
            }
            catch (Exception) { return 1; }
        }

        static void ShowTheOther()
        {
            int self = Process.GetCurrentProcess().Id;
            foreach (Process other in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))
            {
                try
                {
                    if (other.Id != self && other.MainWindowHandle != IntPtr.Zero)
                    {
                        if (Native.IsIconic(other.MainWindowHandle)) { Native.ShowWindowAsync(other.MainWindowHandle, 9); }
                        Native.SetForegroundWindow(other.MainWindowHandle);
                        break;
                    }
                }
                catch (Exception) { }
                finally { other.Dispose(); }
            }
        }

        // 0: spoken; 1: it could not be; 2 (checking only): spoken, but no sound came out.
        static int Speak(string voice64, string text64, bool check)
        {
            try
            {
                long made = SpeakNow(B64.From(voice64), B64.From(text64), check);
                return !check || made > 20000 ? 0 : 2;
            }
            catch (Exception) { return 1; }
        }
        static long SpeakNow(string voice, string text, bool toNowhere)
        {
            // (0.26.16) Its events go to the thread pool (a window's context would hold them until Speak ends).
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Threading.SynchronizationContext());
            using (System.Speech.Synthesis.SpeechSynthesizer synth = new System.Speech.Synthesis.SpeechSynthesizer())
            using (MemoryStream sound = new MemoryStream())
            {
                // (0.26.16) Its first word: "speaking" written for the window that started it (its bottom line).
                int told = 0;
                synth.SpeakProgress += delegate
                {
                    if (System.Threading.Interlocked.Exchange(ref told, 1) != 0) { return; }
                    try { Console.Out.WriteLine("speaking"); Console.Out.Flush(); } catch (Exception) { }
                };
                synth.SelectVoice(voice);
                if (toNowhere) { synth.SetOutputToWaveStream(sound); } else { synth.SetOutputToDefaultAudioDevice(); }
                synth.Speak(text);
                synth.SetOutputToNull();
                return sound.Length;
            }
        }
    }

    // The build's test (ModernVoicesConfig.exe --selftest FOLDER [--pictures] [--apply]): the window is
    // built and driven as clicks would. What it finds goes in FOLDER\config-selftest.log (with pictures of
    // every tab, light, dark and small, when asked); the exit code is the number of failures. --apply also
    // adds and removes a voice through Apply changes, as a person would (only with voices installed).
    public static class SelfTest
    {
        public static bool Running;
        static StringBuilder log = new StringBuilder();
        static int failures;

        // A picture of a window that is not on the screen for long (shown, drawn, hidden).
        static void SavePicture(Form window, string file)
        {
            try
            {
                window.StartPosition = FormStartPosition.Manual; window.Location = new Point(40, 40);
                window.Show();
                Settle(200);
                using (Bitmap shot = new Bitmap(window.Width, window.Height))
                {
                    window.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    shot.Save(file, ImageFormat.Png);
                }
                window.Hide();
            }
            catch (Exception e) { Note("no picture " + Path.GetFileName(file) + ": " + e.Message); }
        }

        static void Check(bool ok, string what)
        {
            log.AppendLine((ok ? "  ok   " : "  FAIL ") + what);
            if (!ok) { failures++; }
        }
        static void Note(string text) { log.AppendLine(text); }
        // Whether a control, or any control inside it, shows these words.
        static bool HasText(Control parent, string words)
        {
            if (parent.Text == words) { return true; }
            foreach (Control c in parent.Controls) { if (HasText(c, words)) { return true; } }
            return false;
        }

        static bool WaitWhile(Func<bool> busy, int seconds)
        {
            DateTime until = DateTime.UtcNow.AddSeconds(seconds);
            while (busy() && DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            return !busy();
        }
        static void Settle(int milliseconds)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            do { Application.DoEvents(); System.Threading.Thread.Sleep(10); } while (DateTime.UtcNow < until);
        }

        public static int Run(string folder, bool pictures, bool apply)
        {
            Running = true;
            Directory.CreateDirectory(folder);
            ConfigForm.VoiceListFile = Path.Combine(folder, "Installed voices.txt");      // (not the test machine's Documents)
            // An error in one of the window's handlers is noted (Windows would otherwise show a box and wait
            // for a click that never comes).
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                log.AppendLine("  FAIL error in the window: " + e.Exception);
                failures++;
            };
            try { Body(folder, pictures, apply); }
            catch (Exception e)
            {
                log.AppendLine("  FAIL the test stopped: " + e);
                failures++;
            }
            finally
            {
                Theme.Override = null;
                try { File.WriteAllText(Path.Combine(folder, "config-selftest.log"), log.ToString(), Encoding.UTF8); } catch (Exception) { }
            }
            return failures;
        }

        static ListViewItem Find(ConfigForm ui, string key)
        {
            foreach (ListViewItem item in ui.AddList.Items) { if (((Entry)item.Tag).Key == key) { return item; } }
            return null;
        }
        static List<Rule> Rules(string from)
        {
            List<Rule> found = new List<Rule>();
            foreach (Rule rule in Store.GetDictionary(App.DictionaryFile)) { if (rule.From == from) { found.Add(rule); } }
            return found;
        }
        static List<string> TickedSpeakers(ConfigForm ui)
        {
            List<string> ticked = new List<string>();
            foreach (object item in ui.SpeakerList.CheckedItems) { ticked.Add(Convert.ToString(item)); }
            return ticked;
        }

        static void Body(string folder, bool pictures, bool apply)
        {
            Note("Modern Voices Config " + App.VersionText + ", program folder: " + App.Folder);
            string problem;
            // (No additional languages to begin with, whatever the person at this PC has chosen: theirs is left alone.)
            Languages.Override = "";
            // (The lists as made, unsorted, in their first column order; the person's own arrangement is left alone.)
            ListLayout.Override = new Dictionary<string, string>();
            ConfigForm.StatusFades = false;      // (checks read the message after waiting; one tries the fading)
            List<Entry> everything = Catalogue.Load(out problem);
            List<Entry> catalogue = everything.FindAll(delegate(Entry v) { return v.Family == "en"; });
            Check(catalogue.Count > 20 && everything.Count > catalogue.Count, "the catalogue is read: " + catalogue.Count + " English voices, " +
                (everything.Count - catalogue.Count) + " of other languages" + (problem == null ? "" : " (" + problem + ")"));
            List<string> real = Voices.InstalledIds();
            List<string> ids = real.Count > 0 ? real : new List<string>(new string[] { "en_GB-alba-medium", "en_GB-vctk-medium#p239" });
            // Opening with both lists sorted as left last time (0.18.2 failed so, as Windows made the list).
            if (real.Count > 1)
            {
                ListLayout.Override["VoiceSort"] = "Size|down";
                ListLayout.Override["AddSort"] = "Download|up";
                ListLayout.Override["VoiceColumns"] = "Nickname|Voice|Speaker|Gender|Accent|Default|Size";
                using (ConfigForm sortedFirst = new ConfigForm(everything, ids, Voices.UsEnglishTags))
                {
                    sortedFirst.Show();
                    Settle(300);
                    IntPtr listMade = sortedFirst.AddList.Handle;
                    Settle(200);
                    bool byDisk = Sorted(sortedFirst.InstalledList, ConfigForm.SizeColumn, true), byDownload = AddSorted(sortedFirst.AddList, false);
                    bool firstSelected = sortedFirst.InstalledList.Items.Count > 0 && sortedFirst.InstalledList.Items[0].Selected;
                    bool nickFirst = sortedFirst.InstalledList.Columns[ConfigForm.NickColumn].DisplayIndex == 1 && sortedFirst.InstalledList.Columns[ConfigForm.IconColumn].DisplayIndex == 0;
                    Check(byDisk && byDownload && firstSelected && nickFirst, "opened with the lists sorted and the columns moved as left last time: the Voice manager by Size, Z to A (" +
                        byDisk + "), its first row selected (" + firstSelected + "), Nickname first after the speakers (" + nickFirst + "); Add or remove voices by Download (" + byDownload + ")");
                    sortedFirst.StopTimers();
                    sortedFirst.Close();
                }
                ListLayout.Override.Clear();
                Settle(100);
            }
            DateTime started = DateTime.UtcNow;
            ConfigForm ui = new ConfigForm(everything, ids, Voices.UsEnglishTags);
            Check(ui.InstalledList.Items.Count > 0 ? ui.DefaultLabel.Text != ConfigForm.NoVoicesDefault : ui.DefaultLabel.Text == ConfigForm.NoVoicesDefault,
                "the default voice box says \"" + ConfigForm.NoVoicesDefault + "\" only while none of these voices is installed (" + ui.DefaultLabel.Text + ")");
            Note("the window was built in " + (int)(DateTime.UtcNow - started).TotalMilliseconds + " ms");
            ui.Show();
            Settle(200);
            // (Lists on tabs not yet opened are made now, as opening their tabs would.)
            IntPtr made = ui.AddList.Handle; made = ui.InstalledList.Handle; made = ui.WordList.Handle; made = ui.SpeakerList.Handle;
            Settle(100);
            Note("window: " + ui.AddList.Items.Count + " voices in the catalogue, " + ui.InstalledList.Items.Count + " installed shown; " + ui.SizeLabel.Text);
            Check(ui.AddList.Items.Count == catalogue.Count && ui.InstalledList.Items.Count == ids.Count, "the lists are filled: the catalogue's voices, a row for each installed voice");
            Check(ui.PageIndex == 0 && ui.Pages[0].Visible && !ui.Pages[3].Visible, "the window opens on the Voice manager");
            // As the window opens, nothing is waiting to be applied: Apply changes is greyed out.
            ui.UpdateApply();
            Check(!ui.ApplyButton.Enabled, "Apply changes is greyed out as the window opens");
            if (real.Count > 0)
            {
                // (0.19.5) The window opened tall enough for the first tabs to need no scroll bar, as far as the screen allows.
                {
                    Rectangle fitArea = Screen.FromControl(ui).WorkingArea;
                    ui.FitHeight();
                    Settle(50);
                    int fitNeed = 0;
                    for (int i = 0; i < 3; i++) { Control inside = ui.Pages[i].Controls[0]; fitNeed = Math.Max(fitNeed, inside.PreferredSize.Height + inside.Margin.Vertical); }
                    bool fits = ui.Pages[0].ClientSize.Height >= fitNeed || ui.Height >= fitArea.Height;
                    Check(fits, "the window is tall enough for the first three tabs without a scroll bar (needs " + fitNeed + ", has " + ui.Pages[0].ClientSize.Height +
                        "; window " + ui.Height + " of the screen's " + fitArea.Height + ")");
                }
                // (0.19.7) The list of installed voices, saved as the window filled its list.
                {
                    string listed = File.Exists(ConfigForm.VoiceListFile) ? File.ReadAllText(ConfigForm.VoiceListFile) : "";
                    bool allNamed = listed.Length > 0;
                    foreach (ListViewItem item in ui.InstalledList.Items) { if (!listed.Contains(((InstalledRow)item.Tag).Key)) { allNamed = false; } }
                    Check(allNamed && listed.Contains("Nickname:") && listed.Contains("Amplify") && listed.Contains("For all voices"),
                        "the list of installed voices is saved (" + ConfigForm.VoiceListFile + "): every voice, its nickname and settings, the settings for all voices");
                    log.AppendLine("--- Installed voices.txt:");
                    foreach (string line in listed.Split('\n')) { log.AppendLine("    " + line.TrimEnd('\r')); }
                    bool centred = true;
                    foreach (int c in new int[] { ConfigForm.NickColumn, ConfigForm.GenderColumn, ConfigForm.AccentColumn, ConfigForm.SizeColumn, ConfigForm.DefaultColumn })
                    {
                        if (ui.InstalledList.Columns[c].TextAlign != HorizontalAlignment.Center) { centred = false; }
                    }
                    int defaultWidth = ui.InstalledList.Columns[ConfigForm.DefaultColumn].Width, defaultWords = TextRenderer.MeasureText("Default", ui.InstalledList.Font).Width;
                    Check(centred && defaultWidth < defaultWords + 30 && ui.InstalledList.Columns[ConfigForm.DefaultColumn].Text == "Default",
                        "Nickname, Gender, Accent, Default and Size are centred; Default is " + defaultWidth + " px; Speaker " + ui.InstalledList.Columns[ConfigForm.SpeakerColumn].Width +
                        ", Nickname " + ui.InstalledList.Columns[ConfigForm.NickColumn].Width + ", Accent " + ui.InstalledList.Columns[ConfigForm.AccentColumn].Width);
                }
                int nickWidth = ui.InstalledList.Columns[ConfigForm.NickColumn].Width, hintWidth = TextRenderer.MeasureText(ConfigForm.NickHint, ui.InstalledList.Font).Width;
                // (0.20.3) Moving from row to row (Windows unselects one, then selects the next) leaves the sound
                // sliders usable throughout: never greyed out and back, which flashed. Nothing selected still greys them.
                if (ui.InstalledList.Items.Count > 1)
                {
                    ui.ShowPage(0);
                    ui.InstalledList.Items[0].Selected = true;
                    Settle(50);
                    int greyedBefore = ui.SoundBarsGreyedCount;
                    for (int step = 0; step < 4; step++)
                    {
                        int from = step % 2, to = 1 - from;
                        ui.InstalledList.Items[from].Selected = false;
                        ui.InstalledList.Items[to].Selected = true;
                        Settle(20);
                    }
                    bool usable = ui.Sliders["Boost"].Bar.Enabled;
                    int greyedSwitching = ui.SoundBarsGreyedCount - greyedBefore;
                    ui.InstalledList.Items[0].Selected = false;
                    Settle(50);
                    bool greyedEmpty = !ui.Sliders["Boost"].Bar.Enabled && ui.CurrentInstalled == null;
                    ui.InstalledList.Items[0].Selected = true;
                    Settle(50);
                    FramePanel soundFrame = ui.SoundFrame as FramePanel;
                    Check(greyedSwitching == 0 && usable && greyedEmpty && ui.Sliders["Boost"].Bar.Enabled && soundFrame != null && soundFrame.Buffered,
                        "row to row, the sound sliders are never greyed out (" + greyedSwitching + " times, usable " + usable + "); nothing selected greys them " +
                        greyedEmpty + "; the frames are drawn off screen " + (soundFrame != null && soundFrame.Buffered));
                }
                // (0.20.4) The Voice column fits "Northern English Male" in full; "Add nickname" still whole.
                {
                    int voiceWidth = ui.InstalledList.Columns[ConfigForm.VoiceColumn].Width;
                    int longName = TextRenderer.MeasureText(ConfigForm.LongVoiceName, ui.InstalledList.Font).Width;
                    Check(voiceWidth >= longName + 8 && nickWidth >= hintWidth,
                        "the Voice column is " + voiceWidth + " px, '" + ConfigForm.LongVoiceName + "' needs " + longName + " (+8); Nickname " + nickWidth + " for '" +
                        ConfigForm.NickHint + "' " + hintWidth + "; Speaker " + ui.InstalledList.Columns[ConfigForm.SpeakerColumn].Width + ", Size " + ui.InstalledList.Columns[ConfigForm.SizeColumn].Width);
                }
                // (0.20.4) A double click on a slider's handle resets that slider alone.
                if (ui.InstalledList.Items.Count > 0)
                {
                    ui.ShowPage(0);
                    ui.InstalledList.Items[0].Selected = true;
                    Settle(50);
                    ShadedBar boostBar = (ShadedBar)ui.Sliders["Boost"].Bar;
                    int boostWas = boostBar.Value, volumeWas = ui.Sliders["Volume"].Bar.Value;
                    boostBar.Value = 20;
                    Settle(20);
                    Rectangle handle = boostBar.HandleBounds;
                    Point middle = new Point(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
                    boostBar.PressHandle(middle);
                    bool afterOne = boostBar.Value == 20;
                    boostBar.PressHandle(middle);
                    int boostReset = boostBar.Value;
                    bool volumeKept = ui.Sliders["Volume"].Bar.Value == volumeWas;
                    // A press off the handle, then on it: not a double click.
                    boostBar.Value = 20; Settle(20);
                    boostBar.PressHandle(new Point(2, middle.Y));
                    handle = boostBar.HandleBounds; middle = new Point(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
                    boostBar.PressHandle(middle);
                    bool offHandleKept = boostBar.Value == 20;
                    // (0.25.2) With real mouse messages, each slider ends exactly on its default (the reset press is
                    // not also a click on the track).
                    Settle(600);
                    string realClicks = "";
                    bool realOk = true;
                    ui.Sliders["Speed"].Bar.Value = 150; ui.Sliders["Pitch"].Bar.Value = 6; boostBar.Value = 22; ui.Sliders["Volume"].Bar.Value = 40;
                    ui.Sliders["Comma gap"].Bar.Value = 300; ui.Sliders[ConfigForm.OwnKeyOf("rhythm")].Bar.Value = 120; ui.Sliders[ConfigForm.OwnKeyOf("expression")].Bar.Value = 120;
                    Settle(20);
                    foreach (string sliderKey in new string[] { "Speed", "Pitch", "Boost", "Volume", "Comma gap", ConfigForm.OwnKeyOf("rhythm"), ConfigForm.OwnKeyOf("expression") })
                    {
                        ShadedBar realBar = (ShadedBar)ui.Sliders[sliderKey].Bar;
                        bool wasEnabled = realBar.Enabled;
                        realBar.Enabled = true;
                        Rectangle h = realBar.HandleBounds;
                        Point mid = new Point(h.X + h.Width / 2, h.Y + h.Height / 2);
                        realBar.ClickAt(mid); realBar.ClickAt(mid);
                        int wanted = sliderKey == "Speed" ? (int)Math.Max(25, Math.Min(200, Math.Round(100 / Store.MakerLengthScale(ui.CurrentInstalled.Dir)))) : sliderKey == "Pitch" ? 0 :
                            sliderKey == "Boost" ? (int)(App.DefaultBoost * 10) : sliderKey == "Volume" ? (int)(App.DefaultPeak * 100) : sliderKey == "Comma gap" ? 0 :
                            (int)(Math.Round(ui.VariationBars[sliderKey == ConfigForm.OwnKeyOf("rhythm") ? "rhythm" : "expression"].Value / 5.0) * 5);      // (those for all voices)
                        realClicks += sliderKey + " " + realBar.Value + "/" + wanted + "; ";
                        if (realBar.Value != wanted) { realOk = false; }
                        realBar.Enabled = wasEnabled;
                        Settle(600);      // (so the next pair is not taken as more of this one's clicks)
                    }
                    Check(realOk, "a double click with real mouse messages puts each slider exactly on its default: " + realClicks);
                    foreach (string partBack in Store.Parts) { ui.ResetOwnVariation(partBack); }      // (no Rhythm or Expression of its own left behind)
                    ui.Pages[0].AutoScrollPosition = new Point(0, 0);      // (clicking the lower sliders scrolled the page: back to its top)
                    ui.InstalledList.Focus();
                    ui.SaveSettings(); ui.StopTimers();
                    boostBar.Value = boostWas;
                    Settle(300);
                    ui.ShowPage(1);
                    Settle(50);
                    ShadedBar speedAll = (ShadedBar)ui.SpeedBar;
                    int speedAllWas = speedAll.Value;
                    speedAll.Value = 150; Settle(20);
                    handle = speedAll.HandleBounds; middle = new Point(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
                    speedAll.PressHandle(middle); speedAll.PressHandle(middle);
                    int speedAllReset = speedAll.Value;
                    speedAll.Value = speedAllWas;
                    Settle(300);
                    ui.ShowPage(0);
                    Check(afterOne && boostReset == (int)(App.DefaultBoost * 10) && volumeKept && offHandleKept && speedAllReset == Store.SpeedDefault,
                        "a double click on a handle resets that slider alone: Boost 2.0x -> " + boostReset / 10.0 + "x (one press: unchanged " + afterOne + "; Amplify kept " + volumeKept +
                        "; a press off the handle first: unchanged " + offHandleKept + "); Speed & Pauses' speed 150% -> " + speedAllReset + "%");
                }
                // (0.18.24) The tip over a name shows with a row selected, after a click, as it does without.
                if (ui.InstalledList.Items.Count > 1)
                {
                    ui.ShowPage(0);
                    Settle(50);
                    ui.InstalledList.Focus();
                    ui.InstalledList.Items[0].Selected = true;
                    ui.PressInList();
                    Rectangle nameCell = ConfigForm.CellBounds(ui.InstalledList, ui.InstalledList.Items[1], ConfigForm.VoiceColumn);
                    Point inName = new Point(nameCell.X + nameCell.Width / 2, nameCell.Y + nameCell.Height / 2);
                    Point cursorWas = Cursor.Position;
                    Cursor.Position = ui.InstalledList.PointToScreen(inName);
                    ui.ListTipShown = "";
                    ui.PointerInList(inName);
                    Settle(ConfigForm.ListTipDelay + 600);
                    string nameTip = ui.ListTipShown;
                    int tipRight = ui.ListTipAt.X - inName.X;
                    Rectangle playCell = ConfigForm.CellBounds(ui.InstalledList, ui.InstalledList.Items[1], ConfigForm.IconColumn);
                    Point inPlay = new Point(playCell.X + playCell.Width / 2, playCell.Y + playCell.Height / 2);
                    Cursor.Position = ui.InstalledList.PointToScreen(inPlay);
                    ui.ListTipShown = "";
                    ui.PointerInList(inPlay);
                    Settle(ConfigForm.ListTipDelay + 600);
                    string playTip = ui.ListTipShown;
                    Cursor.Position = cursorWas;
                    Check(nameTip == ConfigForm.NameTip && playTip.Length > 0 && playTip != nameTip && tipRight >= 16,
                        "with a row selected (and a click), the tips still show: over a name '" + nameTip + "', over a play button '" + playTip + "'; " + tipRight + " px right of the pointer");
                }
                Check(nickWidth >= hintWidth + 8, "the Nickname column fits \"" + ConfigForm.NickHint + "\" in full (" + nickWidth + " px for " + hintWidth + ")");
                Check(ui.CurrentInstalled != null && ui.Sliders["Volume"].Bar.Enabled && ui.SoundLabel.Text.StartsWith("Modify ", StringComparison.Ordinal) && ui.SoundLabel.Font.Size > ui.Font.Size,
                    "the first installed voice is selected, its sliders ready (" + ui.SoundLabel.Text + ")");
            }

            // Speakers: select VCTK, tick a second speaker.
            ListViewItem vctk = Find(ui, "en_GB-vctk-medium");
            Check(vctk != null, "VCTK is in the catalogue");
            if (vctk == null) { return; }
            Entry vctkEntry = (Entry)vctk.Tag;
            vctk.Selected = true;
            ui.UpdateSelection();
            int count = ui.SpeakerList.Items.Count;
            List<string> before = TickedSpeakers(ui);
            int index = 0;
            while (index < count - 1 && before.Contains(Convert.ToString(ui.SpeakerList.Items[index]))) { index++; }
            string other = Convert.ToString(ui.SpeakerList.Items[index]);
            ui.SpeakerList.SetItemChecked(index, true);
            ui.SaveSpeakers();
            List<string> picked = ui.PickedIds();
            Note("speakers: " + count + " listed for VCTK, ticked " + string.Join(",", before.ToArray()) + "; after ticking " + other + ": " + string.Join(" ", picked.ToArray()));
            Check(count == vctkEntry.SpeakerNames.Count && picked.Contains("en_GB-vctk-medium#" + other), "a voice's speakers are listed, and a second one ticked is picked");
            foreach (string kept in before) { Check(picked.Contains("en_GB-vctk-medium#" + kept), "speaker " + kept + " is still picked"); }
            ui.SpeakerList.SetItemChecked(index, false);
            ui.SaveSpeakers();
            Settle(50);

            // "Only show selected speakers": off as the window opens; on, only VCTK's ticked speakers show (its
            // first, when none is ticked and the voice is); off again, all of them.
            Check(!ui.OnlyTickedBox.Checked, "\"Only show selected speakers\" is off as the window opens");
            List<string> tickedVctk = TickedSpeakers(ui);
            int expected = tickedVctk.Count > 0 ? tickedVctk.Count : (vctk.Checked ? 1 : 0);
            ui.OnlyTickedBox.Checked = true;
            Settle(50);
            Note("only selected: " + ui.SpeakerList.Items.Count + " shown, " + ui.SpeakerList.CheckedItems.Count + " ticked; " + ui.SpeakerLabel.Text);
            Check(ui.SpeakerList.Items.Count == expected && ui.SpeakerList.CheckedItems.Count == expected,
                "\"Only show selected speakers\" on: only the ticked speakers are listed (" + expected + ")");
            List<string> pickedFiltered = ui.PickedIds();
            ui.OnlyTickedBox.Checked = false;
            Settle(50);
            Check(ui.SpeakerList.Items.Count == vctkEntry.SpeakerNames.Count && string.Join(" ", ui.PickedIds().ToArray()) == string.Join(" ", pickedFiltered.ToArray()),
                "and off again: all " + vctkEntry.SpeakerNames.Count + " are listed, with the same ones picked");

            // VCTK's own box ticked by hand: all its speakers ticked; unticked by hand, none. Its name clicked:
            // no sample (its speakers are clicked to hear them). Then as it was.
            {
                bool vctkWas = vctk.Checked;
                string speakersWas = ui.Speakers.ContainsKey(vctkEntry.Key) ? ui.Speakers[vctkEntry.Key] : null;
                List<string> pickedWas = ui.PickedIds();
                Sample.Stop();
                ui.VoiceNameClicked(vctk);
                bool vctkSilent = !Sample.Playing;
                if (vctk.Checked) { ui.TickByHand(vctk, false); Settle(50); }
                // Asked first (more than two speakers): "Choose" leaves it unticked, nothing ticked.
                string asked = null;
                ui.AskAll = delegate(Entry v) { asked = v.Key; return false; };
                ui.TickByHand(vctk, true);
                Settle(100);
                bool chose = asked == vctkEntry.Key && !vctk.Checked && TickedSpeakers(ui).Count == 0 && vctk.Selected;
                Check(chose, "VCTK's box ticked by hand asks first (" + (asked ?? "not asked") + "); \"Choose\" leaves it unticked, selected, no speaker ticked");
                using (Form ask = ui.AllSpeakersWindow(vctkEntry))
                {
                    Control askAll = ask.Controls["all"], askChoose = ask.Controls["choose"];
                    Check(askAll != null && askAll.Text == "Select all" && askChoose != null && askChoose.Text == "Choose" && ask.AcceptButton == askChoose &&
                        ask.CancelButton == askChoose && ask.Controls["words"].Text.Contains("all " + vctkEntry.SpeakerNames.Count + " voices."),
                        "its question: \"" + ConfigForm.AllSpeakersWords(vctkEntry).Replace("\r\n\r\n", " ") + "\" with Select all and Choose (Enter and Esc: Choose)");
                    ask.Show(); Settle(200);
                    Control askWords = ask.Controls["words"];
                    int needed = TextRenderer.MeasureText(askWords.Text, askWords.Font, new Size(askWords.Width, 0), TextFormatFlags.WordBreak).Height;
                    Check(askChoose.Top >= askWords.Bottom && askWords.Height >= needed && ask.ClientSize.Height > askChoose.Bottom,
                        "shown, its buttons are under all its words (words " + askWords.Height + " px tall, needing " + needed + "; buttons at " + askChoose.Top + ")");
                    if (pictures)
                    {
                        using (Bitmap shot = new Bitmap(ask.Width, ask.Height))
                        {
                            ask.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                            shot.Save(Path.Combine(folder, "all-speakers-question.png"), ImageFormat.Png);
                        }
                    }
                    ask.Close();
                }
                // "Select all": all of them.
                ui.AskAll = delegate(Entry v) { return true; };
                ui.TickByHand(vctk, true);
                Settle(150);
                int allTicked = TickedSpeakers(ui).Count, allPicked = 0;
                foreach (string id in ui.PickedIds()) { if (id.StartsWith("en_GB-vctk-medium#", StringComparison.Ordinal)) { allPicked++; } }
                ui.TickByHand(vctk, false);
                Settle(100);
                int noneTicked = TickedSpeakers(ui).Count, nonePicked = 0;
                foreach (string id in ui.PickedIds()) { if (id.StartsWith("en_GB-vctk-medium#", StringComparison.Ordinal)) { nonePicked++; } }
                Check(vctkSilent && allTicked == vctkEntry.SpeakerNames.Count && allPicked == vctkEntry.SpeakerNames.Count && noneTicked == 0 && nonePicked == 0,
                    "VCTK's box ticked by hand ticks all " + allTicked + " of its speakers (" + allPicked + " picked), unticked none (" + noneTicked +
                    "); its name clicked plays nothing (" + vctkSilent + ")");
                ui.AskAll = null;
                if (speakersWas == null) { ui.Speakers.Remove(vctkEntry.Key); } else { ui.Speakers[vctkEntry.Key] = speakersWas; }
                ui.Current = null;
                vctk.Checked = vctkWas;
                ui.UpdateSelection();
                Settle(50);
                Check(string.Join(" ", ui.PickedIds().ToArray()) == string.Join(" ", pickedWas.ToArray()), "and put back as it was (a tick not by hand ticks no speakers)");
            }

            // A voice with one speaker: its name is listed, its box is the voice's own tick (both ways), and
            // nothing goes into the speakers ticked.
            ListViewItem single = null;
            foreach (ListViewItem item in ui.AddList.Items) { if (!((Entry)item.Tag).Several) { single = item; break; } }
            Check(single != null, "the catalogue has a voice with one speaker");
            if (single != null)
            {
                Entry singleEntry = (Entry)single.Tag;
                bool was = single.Checked;
                single.Selected = true;
                ui.UpdateSelection();
                Settle(50);
                Note("one speaker: " + singleEntry.Key + " lists " + (ui.SpeakerList.Items.Count > 0 ? Convert.ToString(ui.SpeakerList.Items[0]) : "nothing") + "; " + ui.SpeakerLabel.Text);
                Check(ui.SpeakerList.Items.Count == 1 && Convert.ToString(ui.SpeakerList.Items[0]) == ConfigForm.OnlySpeaker(singleEntry) &&
                    ui.SpeakerList.GetItemChecked(0) == was && ui.SpeakerList.Enabled, "a voice with one speaker lists its speaker, ticked as the voice is");
                Sample.Stop();
                ui.VoiceNameClicked(single);
                bool singlePlays = Sample.Playing;
                Sample.Stop();
                Check(singlePlays, "its name clicked plays its sample, as its speaker's name below does");
                ui.SpeakerList.SetItemChecked(0, !was);
                Settle(50);
                Check(single.Checked == !was && ui.SpeakerList.Items.Count == 1 && ui.SpeakerList.GetItemChecked(0) == !was && !ui.Speakers.ContainsKey(singleEntry.Key),
                    "ticking its speaker's box ticks the voice (and keeps no speaker list for it)");
                single.Checked = was;
                Settle(50);
                Check(ui.SpeakerList.Items.Count == 1 && ui.SpeakerList.GetItemChecked(0) == was, "and the voice's own tick is shown in the speaker's box");
                ui.OnlyTickedBox.Checked = true;
                Settle(50);
                Check(ui.SpeakerList.Items.Count == (was ? 1 : 0), "with \"Only show selected speakers\" on, it shows only if the voice is ticked");
                ui.OnlyTickedBox.Checked = false;
                Settle(50);
            }

            // The "Show" box: all voices as the window opens; American only lists those, British only those, and
            // a voice not shown keeps its tick (what would be installed is the same throughout). Done is on this
            // tab only and goes back to the Voice manager.
            {
                int showAmerican = 0, showBritish = 0;
                foreach (Entry v in catalogue) { if (v.Code == "en_US") { showAmerican++; } else if (v.Code == "en_GB") { showBritish++; } }
                Check(ui.VoiceFilterBox.SelectedIndex == 0 && ui.AddList.Items.Count == catalogue.Count, "\"Show\" is on All voices as the window opens");
                ListViewItem showGb = null;
                foreach (ListViewItem item in ui.VoiceItems) { if (((Entry)item.Tag).Code == "en_GB" && !((Entry)item.Tag).Several && !item.Checked) { showGb = item; break; } }
                Check(showGb != null, "the catalogue has a British voice not ticked");
                if (showGb != null) { showGb.Checked = true; Settle(50); }
                string showBefore = string.Join(" ", ui.PickedIds().ToArray());
                ui.VoiceFilterBox.SelectedIndex = 2;
                Settle(50);
                bool showAllAmerican = true;
                foreach (ListViewItem item in ui.AddList.Items) { if (((Entry)item.Tag).Code != "en_US") { showAllAmerican = false; } }
                Note("show American only: " + ui.AddList.Items.Count + " of " + catalogue.Count + " listed; " + ui.SizeLabel.Text);
                Check(showAmerican > 0 && ui.AddList.Items.Count == showAmerican && showAllAmerican, "American only: the " + showAmerican + " American voices are listed");
                Check(string.Join(" ", ui.PickedIds().ToArray()) == showBefore && (showGb == null || showGb.Checked), "voices not shown keep their ticks");
                ui.VoiceFilterBox.SelectedIndex = 3;
                Settle(50);
                Check(ui.AddList.Items.Count == showBritish && (showGb == null || (showGb.ListView == ui.AddList && showGb.Checked)) && string.Join(" ", ui.PickedIds().ToArray()) == showBefore,
                    "British only: the " + showBritish + " British voices, ticked as before");
                ui.VoiceFilterBox.SelectedIndex = 1;
                Settle(50);
                Check(ui.AddList.Items.Count == catalogue.Count, "English only: every voice (all are English for now)");
                ui.VoiceFilterBox.SelectedIndex = 0;
                Settle(50);
                // (The voices listed: the English ones, which come first of them all.)
                bool showSameOrder = ui.AddList.Items.Count == catalogue.Count;
                for (int i = 0; showSameOrder && i < catalogue.Count; i++) { if (ui.AddList.Items[i] != ui.VoiceItems[i]) { showSameOrder = false; } }
                Check(showSameOrder && string.Join(" ", ui.PickedIds().ToArray()) == showBefore, "All voices again: the whole list in its order, ticked as before");
                if (showGb != null) { showGb.Checked = false; Settle(50); }

                int showPage = ui.PageIndex;
                ui.ShowPage(3);
                Settle(50);
                bool showOnAdd = ui.DoneButton.Visible;
                ui.DoneButton.PerformClick();
                Settle(50);
                Check(showOnAdd && ui.PageIndex == 0 && !ui.DoneButton.Visible, "Done shows on Add or remove voices only, and opens the Voice manager");
                ui.ShowPage(showPage);
                Settle(50);
            }

            // Open Reader is left of Close; Apply changes shows on Add or remove voices only; the speaker mutes and
            // unmutes; the preview box lines up with the sliders. The header: the Voice manager's list starts
            // right under it.
            {
                // (0.19.7) Open Reader at the top, left of Windows' speech settings, a gap after the tabs; no Close.
                int readerRight = ui.ReaderButton.PointToScreen(new Point(ui.ReaderButton.Width, 0)).X, readerLeft = ui.ReaderButton.PointToScreen(Point.Empty).X;
                int speechLeft = ui.SpeechButton.PointToScreen(Point.Empty).X, tabsEnd = ui.TabButtons[3].PointToScreen(new Point(ui.TabButtons[3].Width, 0)).X;
                bool readerOnTop = ui.ReaderButton.Parent == ui.SpeechButton.Parent;
                // (0.24.4) The Settings cog between them: Open Reader, the cog, Windows' speech settings.
                int cogLeft = ui.SettingsButton.PointToScreen(Point.Empty).X, cogRight = ui.SettingsButton.PointToScreen(new Point(ui.SettingsButton.Width, 0)).X;
                bool cogBetween = ui.SettingsButton.Visible && ui.SettingsButton.Parent == ui.SpeechButton.Parent && readerRight <= cogLeft && cogLeft - readerRight < 30 &&
                    cogRight <= speechLeft && speechLeft - cogRight < 30;
                Check(ui.ReaderButton.Visible && readerOnTop && cogBetween && readerLeft - tabsEnd >= 10 && ui.CloseButton.Parent == null,
                    "Open Reader is at the top, then the Settings cog (" + (cogLeft - readerRight) + " px), then Windows' speech settings (" + (speechLeft - cogRight) + " px), " +
                    (readerLeft - tabsEnd) + " px after the tabs; no Close button");
                // (0.24.4) The cog opens Settings (no tab lit), and clicked again goes back to the tab that was open.
                {
                    int settingsFrom = ui.PageIndex;
                    ui.SettingsButton.GetType().GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(ui.SettingsButton, new object[] { EventArgs.Empty });
                    Settle(50);
                    bool opened = ui.PageIndex == ConfigForm.SettingsPage && ui.Pages[ConfigForm.SettingsPage].Visible && !ui.Pages[settingsFrom].Visible;
                    bool noTabLit = true;
                    foreach (Button tabButton in ui.TabButtons) { if (tabButton.Font.Bold) { noTabLit = false; } }
                    bool filled = ui.LegacyBox.Checked == EngineSwitches.IsOn(EngineSwitches.Legacy) && ui.VerboseBox.Checked == EngineSwitches.IsOn(EngineSwitches.Verbose) &&
                        ui.CloseToTrayBox.Checked == ReaderSettings.Flag("CloseToTray", true) && ui.SaveTextBox.SelectedIndex >= 0 &&
                        ui.PreloadBox.Checked == ReaderSettings.Flag("Preload", true) &&
                        ui.ScriptNamesBox.Checked == ReaderSettings.Flag("ScriptNames", true) && ui.ScriptNicknamesBox.Checked == ReaderSettings.Flag("ScriptNicknames", true) &&
                        ui.TagColourBox.SelectedIndex == (ReaderSettings.HexColour(ReaderSettings.Text("TagColour", "green")) != null ?
                            ui.TagColourBox.Items.IndexOf(ReaderSettings.HexColour(ReaderSettings.Text("TagColour", "green"))) : ReaderSettings.Text("TagColour", "green") == "grey" ? 1 : 0) &&
                        ReaderSettings.HexColour("#FFF") == "#ffffff" && ReaderSettings.HexColour("12ab34") == "#12ab34" && ReaderSettings.HexColour("#12345") == null && ReaderSettings.HexColour("#gggggg") == null;
                    // (0.26.8, his asks) Open log folder at the right of Detailed engine log; Reset all notifications at the right of
                    // its note, which starts where the ticks do; the colour box keeps its '#' and only a colour's letters.
                    Rectangle logTick = ui.VerboseBox.RectangleToScreen(ui.VerboseBox.ClientRectangle), logButton = ui.LogFolderButton.RectangleToScreen(ui.LogFolderButton.ClientRectangle);
                    Rectangle resetNote = ui.ResetNoticesNote.RectangleToScreen(ui.ResetNoticesNote.ClientRectangle), resetButton = ui.ResetNoticesButton.RectangleToScreen(ui.ResetNoticesButton.ClientRectangle);
                    int readerTickLeft = ui.CloseToTrayBox.PointToScreen(Point.Empty).X;
                    bool logBeside = logButton.Left > logTick.Right && logButton.Top < logTick.Bottom + ui.VerboseBox.Height * 3 && logButton.Bottom > logTick.Top;
                    bool resetBeside = resetButton.Left >= resetNote.Right && resetButton.Top < resetNote.Bottom && resetButton.Bottom > resetNote.Top && Math.Abs(resetNote.Left - readerTickLeft) <= 3;
                    string hexWas = ui.TagHexBox.Text;
                    ui.TagHexBox.Text = "ab12cd"; string hexA = ui.TagHexBox.Text;
                    ui.TagHexBox.Text = "zz#1g2"; string hexB = ui.TagHexBox.Text;
                    ui.TagHexBox.Text = hexWas;
                    // (0.26.9) + keeps a colour typed (chosen, saved); - removes it (Green chosen); - greyed for Green and Grey.
                    string tagWas = ReaderSettings.Text("TagColour", "green");
                    List<string> keptWas = ReaderSettings.Texts("TagColours");
                    ui.TagHexBox.Text = "123456";
                    ui.AddTagColour();
                    bool added = ui.TagColourBox.SelectedItem as string == "#123456" && ReaderSettings.Text("TagColour", "") == "#123456" &&
                        ReaderSettings.Texts("TagColours").Contains("#123456") && ui.TagRemoveButton.Enabled && ui.TagHexBox.Text == "#123456";
                    // (0.26.17) Each row's words in its own colour.
                    Color? ownColour = ui.TagItemColour(ui.TagColourBox.SelectedIndex);
                    added = added && ui.TagColourBox.DrawMode == DrawMode.OwnerDrawFixed && ownColour.HasValue && ownColour.Value.ToArgb() == Color.FromArgb(0x12, 0x34, 0x56).ToArgb() &&
                        ui.TagItemColour(0).Value.ToArgb() == ConfigForm.TagGreen.ToArgb() && ui.TagItemColour(1).Value.ToArgb() == ui.Palette.Muted.ToArgb();
                    // (0.26.18) Dark words on a dark box: a light row; light on light: a dark row; readable ones: the box's own.
                    Color darkBox = Color.FromArgb(32, 32, 32), lightBox = Color.White;
                    bool shaded = ConfigForm.TagRowBack(Color.FromArgb(0, 0, 1), darkBox).R > 200 && ConfigForm.TagRowBack(Color.FromArgb(250, 250, 250), lightBox).R < 80 &&
                        ConfigForm.TagRowBack(ConfigForm.TagGreen, darkBox) == darkBox && ConfigForm.TagRowBack(Color.FromArgb(0, 0, 1), lightBox) == lightBox;
                    added = added && shaded;
                    ui.RemoveTagColour();
                    bool removed = ui.TagColourBox.SelectedIndex == 0 && ReaderSettings.Text("TagColour", "") == "green" && !ReaderSettings.Texts("TagColours").Contains("#123456") &&
                        !ui.TagColourBox.Items.Contains("#123456") && !ui.TagRemoveButton.Enabled && ui.TagHexBox.Text == "#";
                    Dictionary<string, object> putBack = new Dictionary<string, object>();
                    putBack["TagColour"] = tagWas; putBack["TagColours"] = keptWas.ToArray();
                    ReaderSettings.Set(putBack);
                    ui.UpdateSettings();
                    Check(added && removed, "custom tag colours: + keeps the colour typed and chooses it, each shown in its own colour (" + added + "); - removes it, Green chosen, - greyed (" + removed + ")");
                    int scriptWordsLeft = ui.ScriptNamesBox.Parent.PointToScreen(new Point(ui.ScriptNamesBox.Left - ui.ScriptNamesBox.Margin.Left + ui.NoteIndent, 0)).X;
                    int tagLabelLeft = ui.TagColourLabel.PointToScreen(Point.Empty).X, saveLabelLeft = ui.SaveTextLabel.PointToScreen(Point.Empty).X;
                    bool labelsIn = Math.Abs(tagLabelLeft - scriptWordsLeft) <= 1 && saveLabelLeft == tagLabelLeft && ui.TagColourBox.PointToScreen(Point.Empty).X > tagLabelLeft + ui.TagColourLabel.Width;
                    Check(labelsIn, "Settings: \"Colour of voice tags\" and \"When the Reader closes\" start where the ticks' words do (" + tagLabelLeft + ", " + saveLabelLeft + ", " + scriptWordsLeft + "), their controls after them");
                    Check(logBeside && resetBeside && hexA == "#ab12cd" && hexB == "#12", "Settings: Open log folder at the right of Detailed engine log (" + logBeside + "); Reset all notifications at the right of its note, " +
                        "the note where the ticks start (" + resetBeside + "); the colour box keeps its # (" + hexA + ", " + hexB + ")");
                    ui.SettingsButton.GetType().GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(ui.SettingsButton, new object[] { EventArgs.Empty });
                    Settle(50);
                    Check(opened && noTabLit && filled && ui.PageIndex == settingsFrom, "the cog opens Settings (no tab lit, its values read from the files) and goes back to the tab that was open");
                }
                int applyPage = ui.PageIndex;
                bool[] applyShown = new bool[4];
                for (int applyTab = 0; applyTab < 4; applyTab++) { ui.ShowPage(applyTab); Settle(20); applyShown[applyTab] = ui.ApplyButton.Visible; }
                ui.ShowPage(applyPage);
                Settle(20);
                Check(!applyShown[0] && !applyShown[1] && !applyShown[2] && applyShown[3], "Apply changes shows on Add or remove voices only");
                int volumeWas = ui.OutputBar.Value;
                bool settingsHad = File.Exists(App.SettingsFile);
                ui.OutputBar.Value = 70;
                ui.ToggleMute();
                bool muted = ui.OutputBar.Value == 0 && ui.MuteIcon.Text != "\uE767";
                ui.ToggleMute();
                Check(muted && ui.OutputBar.Value == 70, "the speaker mutes the output volume, and clicked again puts it back (70%)");
                ui.OutputBar.Value = volumeWas;
                // (Nothing saved by it: a settings file the test made would hide the installer's defaults.)
                ui.StopTimers();
                if (!settingsHad && File.Exists(App.SettingsFile)) { File.Delete(App.SettingsFile); }
                ui.ShowPage(0);
                Settle(100);
                // The sections stand in the middle: the sliders' names start where the preview box does, and the
                // sliders end where the output volume slider does; each section has a frame around it.
                // (The box's outer edge: PointToScreen(Point.Empty) is inside its border.)
                int boxLeft = ui.PreviewBox.Parent.PointToScreen(ui.PreviewBox.Location).X;
                int nameLeft = ui.Sliders["Volume"].Name.PointToScreen(Point.Empty).X;
                int tickLeft = ui.OwnBox.PointToScreen(Point.Empty).X;
                TrackBar volumeBar = ui.Sliders["Volume"].Bar;
                int sliderRight = volumeBar.PointToScreen(new Point(volumeBar.Width, 0)).X;
                int outputRight = ui.OutputBar.PointToScreen(new Point(ui.OutputBar.Width, 0)).X;
                Note("preview box starts at " + boxLeft + ", the sliders' names at " + nameLeft + ", the override box at " + tickLeft +
                    "; the sliders end at " + sliderRight + ", the output volume at " + outputRight);
                Check(Math.Abs(nameLeft + ui.NameInset - tickLeft) <= 1 && ui.NameInset >= 1 && ui.NameInset <= 8,
                    "the sliders' names (their words, " + ui.NameInset + " px inside their labels) and the override box start in one line");
                // (0.18.17) The output volume's line is under the list: the value's right edge on the list's.
                int valueRight = ui.OutputValue.Parent.PointToScreen(new Point(ui.OutputValue.Right, 0)).X;
                int listRightEdge = ui.InstalledList.Parent.PointToScreen(new Point(ui.InstalledList.Right, 0)).X;
                int outTop = ui.OutLine.Parent.PointToScreen(ui.OutLine.Location).Y;
                int listBottomEdge = ui.InstalledList.Parent.PointToScreen(new Point(0, ui.InstalledList.Bottom)).Y;
                int previewTop = ui.PreviewBox.Parent.PointToScreen(ui.PreviewBox.Location).Y;
                Check(Math.Abs(valueRight - listRightEdge) <= 1 && outTop > listBottomEdge && previewTop > outTop && ui.DefaultCaption.Font.Size == 11f && ui.DefaultLabel.Font.Size == 11f,
                    "the default voice and output volume are under the list, above the preview box; the volume's value ends on the list's right edge (" + valueRight + ", " + listRightEdge + ")");
                Check(volumeBar.Width > 200, "the sliders have room (" + volumeBar.Width + " px)");
                // Each frame's line is as far from the words inside it on its right (the end of the widest
                // value) as on its left (the sliders' names): twice what it was in 0.16.
                int frameLeft = ui.SoundFrame.PointToScreen(Point.Empty).X, frameRight = frameLeft + ui.SoundFrame.Width;
                int leftGap = nameLeft + ui.NameInset - frameLeft;      // (SectionShift less than it was up to 0.18.18)
                Label volumeValue = ui.Sliders["Volume"].Value;
                int valueEnd = volumeValue.PointToScreen(Point.Empty).X + ui.NameInset +
                    TextRenderer.MeasureText(ui.WidestValue, volumeValue.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                int rightGap = frameRight - valueEnd;
                int pauseLeft = ui.PauseFrame.PointToScreen(Point.Empty).X;
                Note("the frames' gaps: " + leftGap + " px on the left, " + rightGap + " px on the right (after \"" + ui.WidestValue + "\"); meant to be " + ui.FrameGap);
                // (Since 0.18.4 the lines are in the middle of the page, the words inside where they were.)
                Control pageGrid = ui.SoundFrame.Parent;
                int pageLeft = pageGrid.PointToScreen(Point.Empty).X, pageRight = pageLeft + pageGrid.ClientSize.Width;
                int boxLeft2 = ui.DefaultBox.PointToScreen(Point.Empty).X;
                // The message at the bottom: its words on the frames' line; it fades away and goes.
                int statusWords = ui.StatusLabel.PointToScreen(Point.Empty).X + ui.StatusInset;
                ConfigForm.StatusFades = true;
                string statusWas = ui.StatusLabel.Text;
                ui.StatusLabel.Text = "A message that fades.";
                ui.StatusStayFor(200);
                Settle(300 + ConfigForm.StatusFadeMs / 2);
                Color halfway = ui.StatusLabel.ForeColor;
                Settle(ConfigForm.StatusFadeMs);
                bool faded = ui.StatusLabel.Text.Length == 0 && halfway != ui.Palette.Muted;
                ConfigForm.StatusFades = false;
                ui.StatusLabel.Text = statusWas;
                Check(Math.Abs(statusWords - frameLeft) <= 1 && faded, "the message at the bottom starts on the preview box's left edge (" + statusWords + ", frames' line " + frameLeft +
                    "), and fades away (halfway: " + halfway.Name + ") and goes (" + faded + ")");
                // "Preview says:" half-way between the default voice's line and the box, its words starting where
                // the box does; the first tab where the lists start (Add or remove voices').
                int buttonBottom = ui.OutLine.PointToScreen(new Point(0, ui.OutLine.Height)).Y;
                int labelTop = ui.PreviewLabel.PointToScreen(Point.Empty).Y, labelBottom = labelTop + ui.PreviewLabel.Height;
                int labelWords = ui.PreviewLabel.Parent.PointToScreen(ui.PreviewLabel.Location).X + ui.NameInset;
                int boxTop = ui.PreviewBox.PointToScreen(Point.Empty).Y;
                int tabLeft = ui.TabButtons[0].PointToScreen(Point.Empty).X, listLeft = ui.ListEdgeOnScreen();
                // The voice list: its sides on the frames' lines, as the preview box's; Windows Speech Settings in
                // the header, after the tabs with a gap.
                int vlLeft = ui.InstalledList.Parent.PointToScreen(ui.InstalledList.Location).X, vlRight = vlLeft + ui.InstalledList.Width;
                int lastTabRight = ui.TabButtons[3].Parent.PointToScreen(new Point(ui.TabButtons[3].Right, 0)).X;
                int sbRight = ui.SpeechButton.Parent.PointToScreen(new Point(ui.SpeechButton.Right, 0)).X, aboutLeft = ui.AboutButton.Parent.PointToScreen(ui.AboutButton.Location).X;
                int sbLeft = ui.SpeechButton.Parent.PointToScreen(ui.SpeechButton.Location).X;
                Check(Math.Abs(vlLeft - frameLeft) <= 1 && Math.Abs(vlRight - frameRight) <= 1 && sbLeft > lastTabRight && aboutLeft > sbRight && aboutLeft - sbRight <= 3 * ui.HeaderGap &&
                    ui.TabButtons[0].Text == "Voice Modifier" && ui.TabButtons[1].Text == "Speed & Pauses" && ui.TabButtons[3].Text == "Add/Remove Voices",
                    "the voice list's sides are on the frames' lines (" + vlLeft + "-" + vlRight + ", frames " + frameLeft + "-" + frameRight +
                    "); Windows Speech Settings (the four panes) just left of About (" + (aboutLeft - sbRight) + " px between); the tabs read " + ui.TabButtons[0].Text + ", " + ui.TabButtons[1].Text + ", " +
                    ui.TabButtons[2].Text + ", " + ui.TabButtons[3].Text);
                int boxBottom = ui.PreviewBox.Parent.PointToScreen(new Point(0, ui.PreviewBox.Bottom)).Y, soundTop = ui.SoundFrame.Parent.PointToScreen(ui.SoundFrame.Location).Y;
                int wordsTop = ui.PreviewTextTop();
                Check(wordsTop >= ui.PreviewTextTopWanted && wordsTop <= ui.PreviewTextTopWanted + 3 && ui.PreviewTextTopWanted > 0, "the preview box's words start " + wordsTop + " px below its top inside (wanted " + ui.PreviewTextTopWanted + ")");
                Check(Math.Abs(labelWords - boxLeft) <= 1 && soundTop - boxBottom >= 10, "\"Preview says:\" starts where the preview box does (" + labelWords + ", " + boxLeft +
                    "); a gap of " + (soundTop - boxBottom) + " px under the box, before the frames");
                Check(Math.Abs((labelTop - buttonBottom) - (boxTop - labelBottom)) <= 1 && tabLeft == listLeft,
                    "\"Preview says:\" is half-way between the default voice's line and the box (" + (labelTop - buttonBottom) + " and " + (boxTop - labelBottom) +
                    " px); the first tab starts where the list does (" + tabLeft + ", " + listLeft + ")");
                // (Since 0.18.8 the preview box is under "Preview says:", its sides on the frames' lines, four lines tall.)
                int boxRight = boxLeft + ui.PreviewBox.Width;
                // (0.25.1) The box's right edge where the output volume's track ends; its three buttons beside it, square,
                // stacked from its top to its bottom, their right edges on the frames' line.
                int trackEnd = ui.OutputBar.PointToScreen(new Point(ui.OutputBar.Width, 0)).X - ui.TrackInset;
                Rectangle pb = ui.PreviewBox.Parent.RectangleToScreen(ui.PreviewBox.Bounds);
                Rectangle bPlay = ui.PreviewButtons.RectangleToScreen(ui.PreviewUp.Bounds), bStop = ui.PreviewButtons.RectangleToScreen(ui.PreviewPlay.Bounds),
                    bReset = ui.PreviewButtons.RectangleToScreen(ui.PreviewDown.Bounds);
                bool squares = bPlay.Width == bPlay.Height && bStop.Size == bPlay.Size && bReset.Size == bPlay.Size;
                bool stacked = Math.Abs(bPlay.Top - pb.Top) <= 1 && Math.Abs(bReset.Bottom - pb.Bottom) <= 1 && bStop.Top > bPlay.Bottom && bReset.Top > bStop.Bottom;
                Check(Math.Abs(pb.Left - frameLeft) <= 1 && Math.Abs(pb.Right - trackEnd) <= 1 && Math.Abs(bPlay.Right - frameRight) <= 1 && squares && stacked &&
                    ui.PreviewBox.ClientSize.Height >= ui.PreviewBox.Font.Height * 4,
                    "the preview box runs from the frames' left line to the volume track's end (" + pb.Left + "-" + pb.Right + ", " + frameLeft + "-" + trackEnd + "); Up, Play/Stop and Down " +
                    bPlay.Width + " px squares, " + bPlay.Top + "-" + bReset.Bottom + " beside it (" + pb.Top + "-" + pb.Bottom + "), ending on the frames' line (" + bPlay.Right + ", " + frameRight + ")");
                Check(Math.Abs((frameLeft - pageLeft) - (pageRight - frameRight)) <= 1 && pauseLeft == frameLeft && ui.PauseFrame.Width == ui.SoundFrame.Width &&
                    Math.Abs(ui.SavedNote.PointToScreen(Point.Empty).X - nameLeft) <= 1 && volumeValue.Height < 2 * volumeValue.Font.Height &&
                    ui.Sliders["Speed"].Value.Height < 2 * volumeValue.Font.Height,
                    "the frames' lines are in the middle of the page (" + (frameLeft - pageLeft) + " px from its left, " + (pageRight - frameRight) + " px from its right), the words inside them " +
                    leftGap + " px from the left line, the sliders' tracks " + (frameRight - sliderRight + ui.TrackInset) + " px from the right; \"Changes are saved\" starts where the names do; values on one line (" + volumeValue.Text + ", " + ui.Sliders["Speed"].Value.Text + ")");
                Check(boxLeft2 == frameLeft && ui.MuteIcon.PointToScreen(Point.Empty).X > boxLeft2 + ui.DefaultBox.Width,
                    "the default voice's box starts where the frames' lines do (" + boxLeft2 + " and " + frameLeft + "), the speaker after it");
                Check(ui.SoundFrame.Contains(volumeBar) && ui.SoundFrame.Contains(ui.ResetButton) && ui.PauseFrame.Contains(ui.OwnBox) &&
                    ui.PauseFrame.Contains(ui.Sliders["Paragraph gap"].Bar) && ui.PauseFrame.Top - ui.SoundFrame.Bottom >= 10,
                    "\"How it sounds\" and the override section each have a frame, with a gap between them");
                Check(ui.TipOf(volumeBar).Length > 0 && ui.TipOf(volumeBar) == ui.TipOf(ui.Sliders["Volume"].Name) && ui.TipOf(ui.Sliders["Paragraph gap"].Name).Length > 0 &&
                    ui.SoundFrame.Controls.Count == 2, "a slider's description shows when the pointer rests on it or its name (none under the sliders)");
                ui.ShowPage(1);
                Settle(100);
                int speedName = ui.GlobalBars["Sentence gap"].Name.PointToScreen(Point.Empty).X;
                int speedRight = ui.SpeedBar.PointToScreen(new Point(ui.SpeedBar.Width, 0)).X;
                int variationRight = ui.VariationBars["expression"].PointToScreen(new Point(ui.VariationBars["expression"].Width, 0)).X;
                Note("Speed and pauses: names at " + speedName + ", sliders end at " + speedRight + " and " + variationRight);
                Check(Math.Abs(speedRight - variationRight) <= 1,
                    "Speed and pauses: its sliders stand in the same columns");
                // (0.19.6) Its title's words start on the frame's left line; "Preview with" and its list end on its
                // right line; (0.20.4) the Preview button just after the title; all on one line.
                int globalLeft = ui.GlobalFrame.PointToScreen(Point.Empty).X;
                int titleWords = ui.SpeedTitle.PointToScreen(Point.Empty).X + ConfigForm.InsetFor(ui.SpeedTitle.Font);
                int globalRight = ui.GlobalFrame.PointToScreen(new Point(ui.GlobalFrame.Width, 0)).X;
                int hearRight = ui.PreviewVoiceBox.PointToScreen(new Point(ui.PreviewVoiceBox.Width, 0)).X;
                int buttonLeft = ui.GlobalPreview.PointToScreen(Point.Empty).X, titleRight = ui.SpeedTitle.PointToScreen(new Point(ui.SpeedTitle.Width, 0)).X;
                int resetGap = ui.ResetButton.PointToScreen(Point.Empty).X - ui.SoundLabel.PointToScreen(new Point(ui.SoundLabel.Width, 0)).X;
                int titleMiddle = ui.SpeedTitle.PointToScreen(new Point(0, ui.SpeedTitle.Height / 2)).Y, hearMiddle = ui.PreviewVoiceBox.PointToScreen(new Point(0, ui.PreviewVoiceBox.Height / 2)).Y,
                    buttonMid = ui.GlobalPreview.PointToScreen(new Point(0, ui.GlobalPreview.Height / 2)).Y;
                Check(Math.Abs(titleWords - globalLeft) <= 1 && Math.Abs(hearRight - globalRight) <= 2 && buttonLeft > titleRight && Math.Abs((buttonLeft - titleRight) - resetGap) <= 3 &&
                    Math.Abs(titleMiddle - hearMiddle) <= 3 && Math.Abs(titleMiddle - buttonMid) <= 3 && ui.SpeedTitle.Font.Size > ui.Font.Size,
                    "Speed and pauses: the title's words on the frame's left line (" + titleWords + ", " + globalLeft + "); the list ends on its right line (" + hearRight + ", " + globalRight +
                    "); Preview just after the title (" + (buttonLeft - titleRight) + " px after it; Reset " + resetGap + " px after Modify); one line (" + titleMiddle + ", " + hearMiddle + ", " + buttonMid + ")");
                Check(ui.GlobalFrame.Contains(ui.SpeedBar) && ui.GlobalFrame.Contains(ui.GlobalBars["Paragraph gap"].Bar) && !ui.GlobalFrame.Contains(ui.VariationBars["expression"]) &&
                    ui.AdvancedFrame.Contains(ui.VariationBars["expression"]) && ui.AdvancedFrame.Contains(ui.VariationBars["rhythm"]) &&
                    ui.VariationBars["rhythm"].PointToScreen(Point.Empty).Y < ui.VariationBars["expression"].PointToScreen(Point.Empty).Y && HasText(ui.AdvancedFrame, "Advanced settings") && !HasText(ui.GlobalFrame, "Reset to defaults") &&
                    ui.GlobalFrame.Width == ui.AdvancedFrame.Width,
                    "Speed and pauses: the four sliders in a frame, Reset to defaults outside it, Rhythm above Expression in a frame of their own with its heading");
                // (0.22.2) Advanced straight under the pauses, the note under it, then Reset to defaults on the right.
                {
                    int globalBottom = ui.GlobalFrame.PointToScreen(new Point(0, ui.GlobalFrame.Height)).Y, advancedTop = ui.AdvancedFrame.PointToScreen(Point.Empty).Y;
                    int advancedBottom = ui.AdvancedFrame.PointToScreen(new Point(0, ui.AdvancedFrame.Height)).Y, noteTop = ui.HeardNote.PointToScreen(Point.Empty).Y;
                    int noteBottom = ui.HeardNote.PointToScreen(new Point(0, ui.HeardNote.Height)).Y, resetTop = ui.PausesReset.PointToScreen(Point.Empty).Y;
                    int resetRight = ui.PausesReset.PointToScreen(new Point(ui.PausesReset.Width, 0)).X, advancedRight = ui.AdvancedFrame.PointToScreen(new Point(ui.AdvancedFrame.Width, 0)).X;
                    int noteLeft = ui.HeardNote.PointToScreen(Point.Empty).X, defaultsLeft = ui.DefaultsNote.PointToScreen(Point.Empty).X;
                    // (Rhythm's value at 100%: no line of it broken by the label, no ")" alone.)
                    Label rhythmValue = ui.VariationValues["rhythm"];
                    int rhythmWas = ui.VariationBars["rhythm"].Value;
                    ui.VariationBars["rhythm"].Value = 100;
                    int linesWanted = rhythmValue.Text.Split('\n').Length;
                    Size fitted = rhythmValue.GetPreferredSize(new Size(rhythmValue.MaximumSize.Width > 0 ? rhythmValue.MaximumSize.Width : 1000, 0));
                    int rhythmLines = (int)Math.Round(fitted.Height / (double)rhythmValue.Font.Height);
                    Note("Rhythm at 100%: '" + rhythmValue.Text.Replace("\r\n", " | ") + "', " + rhythmLines + " line(s) shown for " + linesWanted + " (bold: " + rhythmValue.Font.Bold + ")");
                    Check(rhythmLines == linesWanted, "Rhythm's value at 100% shows its own lines, none broken further (" + rhythmLines + " of " + linesWanted + ")");
                    ui.VariationBars["rhythm"].Value = rhythmWas;
                    // (0.24.0) With Rhythm's default 65% the moves above are real changes: the save they start is not wanted
                    // (it wrote a settings.json before the kit's install, so the install found one and made no fresh file).
                    ui.StopTimers();
                    Check(advancedTop > globalBottom && advancedTop - globalBottom < 40 && noteTop >= advancedBottom && resetTop >= noteBottom && Math.Abs(resetRight - advancedRight) <= 2 &&
                        Math.Abs(noteLeft - defaultsLeft) <= 1 &&
                        !HasText(ui.AdvancedFrame, "Preview uses a new value straight away. Programs that are already open use it after you restart them."),
                        "Speed and pauses: Advanced settings just under the pauses (" + (advancedTop - globalBottom) + " px), the note under it (starting where the defaults line does: " + noteLeft + ", " + defaultsLeft +
                        "), Reset to defaults last, its right edge on the frames' (" + resetRight + ", " + advancedRight + ")");
                }
                int speedPageFrameLeft = ui.GlobalFrame.PointToScreen(Point.Empty).X;
                ui.ShowPage(0);
                Settle(50);
                int managerFrameLeft = ui.SoundFrame.PointToScreen(Point.Empty).X, managerName = ui.Sliders["Volume"].Name.PointToScreen(Point.Empty).X,
                    managerBarRight = ui.Sliders["Volume"].Bar.PointToScreen(new Point(ui.Sliders["Volume"].Bar.Width, 0)).X;
                Check(Math.Abs(managerFrameLeft - speedPageFrameLeft) <= 1 && Math.Abs(managerName - speedName) <= 1 && Math.Abs(managerBarRight - speedRight) <= 1,
                    "Speed and pauses' frames, names and sliders stand where the Voice manager's do (frames " + speedPageFrameLeft + ", " + managerFrameLeft + "; names " + speedName + ", " +
                    managerName + "; sliders end " + speedRight + ", " + managerBarRight + ")");
                // (0.19.5) Pronunciation: Conditions; the instructions on the left. (0.24.8, his layout) The four buttons
                // one width, across the "Say it as" box; the ticks from where "Word or phrase" starts; the voices list
                // between them; an Applies to column.
                ui.ShowPage(2);
                Settle(100);
                int listRight = ui.WordList.PointToScreen(new Point(ui.WordList.Width, 0)).X;
                int listLeft2 = ui.WordList.PointToScreen(Point.Empty).X, helpLeft = ui.WordHelp.PointToScreen(Point.Empty).X;
                int toolsGap = ui.WordHelp.PointToScreen(Point.Empty).Y - ui.WordButtons.PointToScreen(new Point(0, ui.WordButtons.Height)).Y;
                // (Outer edges: a text box's PointToScreen is inside its 2 px border.)
                Rectangle toBox = ui.WordTo.Parent.RectangleToScreen(ui.WordTo.Bounds);
                int toLeft = toBox.Left, toRight = toBox.Right;
                Control firstButton = ui.WordButtons.GetControlFromPosition(0, 0), lastButton = ui.WordButtons.GetControlFromPosition(3, 0);
                int buttonsLeft = firstButton.PointToScreen(Point.Empty).X, buttonsRight = lastButton.PointToScreen(new Point(lastButton.Width, 0)).X;
                int narrowest = int.MaxValue, widest = 0;
                foreach (Control button in ui.WordButtons.Controls) { narrowest = Math.Min(narrowest, button.Width); widest = Math.Max(widest, button.Width); }
                int fromLabelLeft = ui.WordFromLabel.PointToScreen(Point.Empty).X, wholeLeft = ui.WordWhole.PointToScreen(Point.Empty).X;
                int caseRight = ui.WordCase.PointToScreen(new Point(ui.WordCase.Width, 0)).X;
                int pickerLeft = ui.WordVoices.PointToScreen(Point.Empty).X, pickerRight = ui.WordVoices.PointToScreen(new Point(ui.WordVoices.Width, 0)).X;
                Check(ui.WordList.Columns[2].Text == "Applies to" && ui.WordList.Columns[3].Text == "Conditions" && Math.Abs(helpLeft - listLeft2) <= 3 && toolsGap >= 20,
                    "Pronunciation: the columns end with Applies to and Conditions; the instructions start on the left (" + helpLeft + ", " + listLeft2 + "), " + toolsGap + " px under the buttons");
                Check(Math.Abs(buttonsLeft - toLeft) <= 1 && Math.Abs(buttonsRight - toRight) <= 1 && widest - narrowest <= 1 && Math.Abs(toRight - listRight) <= 4,
                    "Pronunciation: the four buttons span the \"Say it as\" box (" + buttonsLeft + "-" + buttonsRight + ", box " + toLeft + "-" + toRight + "), each " +
                    narrowest + "-" + widest + " px wide");
                Check(Math.Abs(wholeLeft - fromLabelLeft) <= 1 && pickerLeft > caseRight && pickerRight < buttonsLeft && pickerRight - pickerLeft >= 120,
                    "Pronunciation: the ticks start under \"Word or phrase\" (" + wholeLeft + ", " + fromLabelLeft + "); the voices list (" + pickerLeft + "-" + pickerRight +
                    ") is between them and the buttons");
                ui.ShowPage(0);
                Settle(50);
                ui.ShowPage(0);
                Settle(50);
                ui.ShowPage(applyPage);
                Settle(20);
                int headerPage = ui.PageIndex;
                ui.ShowPage(0);
                Settle(50);
                int lineBottom = ui.HeaderLineBottom;
                int listTop = ui.InstalledList.Parent.PointToScreen(ui.InstalledList.Location).Y;      // (its outer edge)
                int pageTop = ui.Pages[0].PointToScreen(Point.Empty).Y;
                Note("header line ends at " + lineBottom + "; the Voice manager's page starts at " + pageTop + ", its list at " + listTop);
                int tabBottom = ui.TabButtons[0].Parent.PointToScreen(new Point(0, ui.TabButtons[0].Bottom)).Y;
                Check(lineBottom == pageTop && listTop == pageTop + 2 * ui.HeaderGap && Math.Abs(listTop - tabBottom - 3 * ui.HeaderGap) <= 1,
                    "the Voice manager's page starts under the header's line, where its scroll bar does; the list three times the header's gap under the tabs (" + (listTop - tabBottom) + " px)");
                ui.ShowPage(headerPage);
                Settle(50);
            }

            // Add or remove voices: Speakers is the second column; Play sample stops a sample playing.
            Check(ui.AddList.Columns[1].Text == "Speakers" && ui.AddList.Columns[2].Text == "Accent or language", "Speakers is the second column, before the accent");
            // The Licence column: every voice offered has a group (from VOICE-LICENCES.md's table), and a tooltip.
            {
                int licenceColumn = -1;
                for (int c = 0; c < ui.AddList.Columns.Count; c++) { if (ui.AddList.Columns[c].Text == "Licence") { licenceColumn = c; } }
                List<string> without = new List<string>();
                int grouped = 0;
                string ljTip = "";
                foreach (ListViewItem item in ui.VoiceItems)
                {
                    Entry v = (Entry)item.Tag;
                    string shown = licenceColumn < 0 ? "" : item.SubItems[licenceColumn].Text;
                    if (shown.Length == 0) { without.Add(v.Key); } else { grouped++; }
                    if (v.Key == "en_US-ljspeech-high") { ljTip = item.ToolTipText + " [" + shown + "]"; }
                }
                Note("licences: " + grouped + " voices grouped, " + VoiceLicences.Count + " in the table; tooltip of LJSpeech high: " + ljTip.Replace("\r\n", " | "));
                Check(licenceColumn == 5 && ui.AddList.ShowItemToolTips && without.Count == 0 && grouped > 0 && ljTip.Contains("Public domain") &&
                    VoiceLicences.Group("en_GB-vctk-medium") == "Unsettled (lessac)",
                    "the Licence column is the sixth, and every voice listed has a group (" + grouped + "; without one: " + string.Join(", ", without.ToArray()) + ")");
            }
            {
                string fakeSample = Path.Combine(Path.GetTempPath(), "modernvoices_selftest_silence.wav");
                try
                {
                    // Two seconds of silence, as a sample to play.
                    using (FileStream wav = File.Create(fakeSample))
                    using (BinaryWriter w = new BinaryWriter(wav))
                    {
                        int bytes = 22050 * 2 * 2;
                        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(44100); w.Write((short)2); w.Write((short)16);
                        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes); w.Write(new byte[bytes]);
                    }
                    int samplePage = ui.PageIndex;
                    ui.ShowPage(3);       // (a button clicks only while it is shown)
                    Sample.Play(fakeSample);
                    Settle(300);
                    bool saysStop = ui.PlayButton.Text == "Stop sample";
                    ui.PlayButton.PerformClick();
                    Settle(300);
                    Note("Play sample: said \"" + (saysStop ? "Stop sample" : "Play sample") + "\" while playing; now \"" + ui.PlayButton.Text + "\"");
                    Check(saysStop && !Sample.Playing && ui.PlayButton.Text == "Play sample", "Play sample says Stop sample while one plays, and pressed then, stops it");
                    // Apply changes stops it too (with nothing to change, it does nothing else).
                    Sample.Play(fakeSample);
                    Settle(300);
                    bool playedAgain = Sample.Playing;
                    bool nothing = ui.NothingToApply(ui.PickedIds(), ui.UsBox.Checked);
                    if (nothing) { ui.Apply(); }
                    Settle(100);
                    Note("Apply changes while a sample played: " + (nothing ? (Sample.Playing ? "still playing" : "stopped") : "not tried (there were changes to apply)"));
                    Check(!nothing || (playedAgain && !Sample.Playing), "Apply changes stops a sample that is playing");
                    ui.ShowPage(samplePage);
                    Settle(50);
                }
                finally { Sample.Stop(); try { File.Delete(fakeSample); } catch (Exception) { } }
            }

            // Additional languages: none to begin with (English voices only); one chosen, its voices are listed
            // after the English ones and it has a choice in "Show" and in the Pronunciation tab's "Rules for";
            // its rules are its own file, which can be switched off as a whole; unchosen, all as before.
            {
                List<KeyValuePair<string, string>> offeredLanguages = ui.OtherLanguages();
                string germanName = null;
                foreach (KeyValuePair<string, string> offeredLanguage in offeredLanguages) { if (offeredLanguage.Key == "de") { germanName = offeredLanguage.Value; } }
                Note("other languages offered: " + offeredLanguages.Count + (germanName == null ? " (no German)" : ""));
                Check(offeredLanguages.Count >= 10 && germanName != null, "the catalogue's other languages are offered (" + offeredLanguages.Count + ")");
                bool noneBadly = true;
                foreach (Entry v in everything) { if (v.Family == "ar" || v.Family == "fa" || v.Family == "zh" || v.Family == "he") { noneBadly = false; } }
                Check(noneBadly, "languages written right to left or without spaces are not offered");
                Check(ui.AddList.Items.Count == catalogue.Count && ui.VoiceFilterBox.Items.Count == 4 && ui.WordLanguageBox.Items.Count == 1,
                    "with no additional language chosen, only English voices and choices are listed");
                CheckedListBox languageBoxes;
                List<string> languageFamilies;
                using (Form languageDialog = ui.LanguagesDialog(out languageBoxes, out languageFamilies))
                {
                    Check(languageBoxes.Items.Count == offeredLanguages.Count + 1 && languageBoxes.CheckedItems.Count == 1 && languageBoxes.GetItemChecked(0) &&
                        languageFamilies[0] == "en", "the Additional languages window lists English (ticked) and the others (not)");
                    if (pictures)
                    {
                        languageDialog.StartPosition = FormStartPosition.Manual; languageDialog.Location = new Point(40, 40);
                        languageDialog.Show();
                        Settle(200);
                        try
                        {
                            using (Bitmap shot = new Bitmap(languageDialog.Width, languageDialog.Height))
                            {
                                languageDialog.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                                shot.Save(Path.Combine(folder, "languages.png"), ImageFormat.Png);
                            }
                        }
                        catch (Exception pictureError) { Note("no picture of the languages window: " + pictureError.Message); }
                        languageDialog.Hide();
                    }
                }
                if (germanName != null)
                {
                    int germanVoices = 0;
                    foreach (Entry v in everything) { if (v.Family == "de") { germanVoices++; } }
                    ui.SetLanguages(new List<string>(new string[] { "de" }));
                    Settle(50);
                    LanguageChoice lastShow = ui.VoiceFilterBox.Items[ui.VoiceFilterBox.Items.Count - 1] as LanguageChoice;
                    Note("German chosen: " + ui.AddList.Items.Count + " voices listed (" + germanVoices + " German); Show has \"" + (lastShow == null ? "?" : lastShow.Text) + "\"");
                    Check(ui.AddList.Items.Count == catalogue.Count + germanVoices && ui.VoiceFilterBox.Items.Count == 5 && lastShow != null && lastShow.Text == germanName + " only",
                        "German chosen: its " + germanVoices + " voices are listed, and Show has \"" + germanName + " only\"");
                    Check(((Entry)ui.AddList.Items[0].Tag).Family == "en" && ((Entry)ui.AddList.Items[ui.AddList.Items.Count - 1].Tag).Family == "de", "the English voices come first");
                    ui.VoiceFilterBox.SelectedIndex = 4;
                    Settle(50);
                    Check(ui.AddList.Items.Count == germanVoices, "\"" + germanName + " only\" lists just those");
                    if (pictures) { ui.ShowPage(3); Settle(100); ui.Picture(Path.Combine(folder, "german.png")); }
                    ui.VoiceFilterBox.SelectedIndex = 0;
                    Settle(50);

                    // Its rules: its own file, apart from the English one.
                    string germanFile = App.DictionaryFor("de");
                    bool hadGermanFile = File.Exists(germanFile);
                    string keptGerman = hadGermanFile ? File.ReadAllText(germanFile) : null;
                    try
                    {
                        if (hadGermanFile) { File.Delete(germanFile); }
                        int englishRules = ui.WordList.Items.Count;
                        string englishText = File.Exists(App.DictionaryFile) ? File.ReadAllText(App.DictionaryFile) : "";
                        Check(ui.WordLanguageBox.Items.Count == 2, "the Pronunciation tab has rules for English and " + germanName);
                        ui.WordLanguageBox.SelectedIndex = 1;
                        Settle(50);
                        Check(ui.WordList.Items.Count == 0 && ui.WordListOnBox.Checked && !File.Exists(germanFile), germanName + "'s rules start empty, in use, with no file");
                        Store.SetDictionary(germanFile, new Rule[] { new Rule { On = true, Whole = true, Case = false, From = "zB", To = "zum Beispiel" } });
                        ui.UpdateWordList();
                        Settle(50);
                        Check(ui.WordList.Items.Count == 1 && Path.GetFileName(germanFile) == "dictionary-de.txt", "a " + germanName + " rule is listed from dictionary-de.txt");
                        ui.WordListOnBox.Checked = false;
                        Settle(50);
                        Check(Store.DictionaryOff(germanFile) && Store.GetDictionary(germanFile).Count == 1, "\"Use these rules\" unticked: the list is switched off, its rule kept");
                        ui.WordListOnBox.Checked = true;
                        Settle(50);
                        Check(!Store.DictionaryOff(germanFile) && Store.GetDictionary(germanFile).Count == 1, "ticked again: in use");
                        ui.WordLanguageBox.SelectedIndex = 0;
                        Settle(50);
                        Check(ui.WordList.Items.Count == englishRules && (File.Exists(App.DictionaryFile) ? File.ReadAllText(App.DictionaryFile) : "") == englishText,
                            "the English rules are listed again, untouched");
                    }
                    finally
                    {
                        try { if (keptGerman != null) { File.WriteAllText(germanFile, keptGerman); } else if (File.Exists(germanFile)) { File.Delete(germanFile); } } catch (Exception) { }
                    }
                    ui.SetLanguages(new List<string>());
                    Settle(50);
                    Check(ui.AddList.Items.Count == catalogue.Count && ui.VoiceFilterBox.Items.Count == 4 && ui.WordLanguageBox.Items.Count == 1,
                        "German unchosen: the lists are as they were");

                    // English switched off (the installer's language choice does it, or the Additional languages
                    // window): only the other language is listed, unless English has a voice ticked, or nothing
                    // else is listed.
                    bool englishTicked = false;
                    foreach (ListViewItem voiceRow in ui.VoiceItems) { if (voiceRow.Checked && ((Entry)voiceRow.Tag).Family == "en") { englishTicked = true; } }
                    ui.SetLanguages(new List<string>(new string[] { "de" }), false);
                    Settle(50);
                    LanguageChoice rulesNow = ui.WordLanguageBox.SelectedItem as LanguageChoice;
                    Note("English switched off, German on: " + ui.AddList.Items.Count + " voices listed, " + ui.VoiceFilterBox.Items.Count + " choices in Show, rules for " +
                        (rulesNow == null ? "?" : rulesNow.Text) + (englishTicked ? " (English has voices ticked: it stays)" : ""));
                    if (englishTicked)
                    {
                        Check(ui.LanguageShown("en") && ui.AddList.Items.Count == catalogue.Count + germanVoices, "English switched off with English voices ticked: they stay listed");
                    }
                    else
                    {
                        Check(!ui.LanguageShown("en") && ui.AddList.Items.Count == germanVoices && ui.VoiceFilterBox.Items.Count == 2 &&
                            ui.WordLanguageBox.Items.Count == 1 && rulesNow != null && rulesNow.Family == "de", "English switched off: only " + germanName + "'s voices, choice and rules are listed");
                    }
                    ui.SetLanguages(new List<string>(), false);
                    Settle(50);
                    Check(ui.LanguageShown("en") && ui.AddList.Items.Count == catalogue.Count, "English switched off and nothing else chosen: English is listed all the same");
                    ui.SetLanguages(new List<string>(), true);
                    Settle(50);
                    LanguageChoice rulesBack = ui.WordLanguageBox.SelectedItem as LanguageChoice;
                    Check(ui.VoiceFilterBox.Items.Count == 4 && rulesBack != null && rulesBack.Family == "en", "English switched back on: the lists are as they were");
                    // The installer's language choice, as the window takes it up.
                    bool british = Languages.Apply("en_GB") && Languages.English && Languages.Show == Languages.BritishOnly;
                    bool american = Languages.Apply("en_US") && Languages.English && Languages.Show == Languages.AmericanOnly;
                    bool german = Languages.Apply("de") && !Languages.English && Languages.Show == "" && Languages.Enabled.Contains("de");
                    bool english = Languages.Apply("en") && Languages.English && Languages.Show == "";
                    bool unknown = !Languages.Apply("zh") && !Languages.Apply("") && Languages.English;
                    Check(british && american && german && english && unknown, "the installer's language choice: British or American sets Show, another language is listed without English");
                    Languages.Override = "";
                    Languages.English = true; Languages.Show = "";
                    // A window opened with no voice installed, after another language was chosen at install: only
                    // that language is listed, its rules are the ones shown, and the default voice box says so.
                    Languages.Override = "de";
                    Languages.English = false;
                    using (ConfigForm bare = new ConfigForm(everything, new List<string>(), Voices.UsEnglishTags))
                    {
                        bare.StopTimers();
                        LanguageChoice bareRules = bare.WordLanguageBox.SelectedItem as LanguageChoice;
                        Note("no voices installed, German chosen at install: " + bare.AddList.Items.Count + " voices listed, " + bare.VoiceFilterBox.Items.Count +
                            " choices in Show, rules for " + (bareRules == null ? "?" : bareRules.Text) + ", default voice box \"" + bare.DefaultLabel.Text + "\"");
                        Check(!bare.LanguageShown("en") && bare.AddList.Items.Count == germanVoices && bare.VoiceFilterBox.Items.Count == 2 &&
                            bare.WordLanguageBox.Items.Count == 1 && bareRules != null && bareRules.Family == "de",
                            "another language chosen at install, nothing installed: only " + germanName + "'s voices, choice and rules are listed");
                        Check(bare.DefaultLabel.Text == ConfigForm.NoVoicesDefault, "with no voice installed the default voice box says \"" + ConfigForm.NoVoicesDefault + "\"");
                        bare.StopTimers();
                    }
                    Languages.Override = "";
                    Languages.English = true; Languages.Show = "";
                    // The file the installer leaves is taken up once, and deleted (where there is a settings folder).
                    string choiceFile = Path.Combine(App.SettingsFolder, Languages.ChoiceFile);
                    if (Directory.Exists(App.SettingsFolder) && !File.Exists(choiceFile))
                    {
                        File.WriteAllText(choiceFile, "de");
                        Languages.TakeInstallChoice();
                        Check(!File.Exists(choiceFile) && !Languages.English && Languages.Enabled.Contains("de") && Languages.InstallLanguage == "de",
                            "the installer's language file is taken up (and remembered for the start note), and deleted");
                        Languages.InstallLanguage = "";
                        Languages.Override = "";
                        Languages.English = true; Languages.Show = "";
                    }
                }
            }

            // The preview text: in each language offered, three lines; swapped for a voice's language unless
            // typed over.
            {
                bool allThree = true;
                foreach (string offered in Catalogue.Offered)
                {
                    string text;
                    // (Three lines, and since 0.18.8 an empty one before the last.)
                    if (!PreviewTexts.ByLanguage.TryGetValue(offered, out text) || text.Split('\n').Length != 4 || text.Split('\n')[2].Trim().Length != 0 ||
                        text.IndexOf(',') < 0) { allThree = false; }
                }
                Check(allThree && PreviewTexts.ByLanguage.Count == Catalogue.Offered.Length + 1, "a preview text in each language offered, in three lines (an empty one before the last) with commas");
                Check(PreviewTexts.For("de").StartsWith("Hier", StringComparison.Ordinal) && PreviewTexts.For("xx") == App.PreviewText &&
                    PreviewTexts.LanguageOfKey("de_DE-thorsten-medium") == "de" && PreviewTexts.IsOneOfThem(PreviewTexts.For("fr")) &&
                    PreviewTexts.IsOneOfThem(App.PreviewText) && !PreviewTexts.IsOneOfThem("my own words"), "a voice's language picks its preview text; typed text is kept");
                // (0.22.2) The English text is the file's (made when missing): changed there, Config says that instead.
                {
                    string file = PreviewTexts.FilePath;
                    bool previewMade = File.Exists(file);
                    string was = previewMade ? File.ReadAllText(file, Encoding.UTF8) : null;
                    bool asFile = previewMade && PreviewTexts.English.Replace("\r", "").Trim() == was.Replace("\r", "").Trim();
                    File.WriteAllText(file, "My own preview.\nSecond line, with a comma.", new UTF8Encoding(true));
                    PreviewTexts.Reload();
                    bool changed = PreviewTexts.For("en") == "My own preview.\r\nSecond line, with a comma." && PreviewTexts.IsOneOfThem("My own preview.\r\nSecond line, with a comma.") &&
                        PreviewTexts.For("de").StartsWith("Hier", StringComparison.Ordinal);
                    File.WriteAllText(file, "  ", new UTF8Encoding(true));
                    PreviewTexts.Reload();
                    bool emptied = PreviewTexts.For("en") == PreviewTexts.ByLanguage["en"];
                    if (was != null) { File.WriteAllText(file, was, new UTF8Encoding(true)); } else { File.Delete(file); }
                    PreviewTexts.Reload();
                    Check(previewMade && asFile && changed && emptied, "the English preview text is " + PreviewTexts.FileName + " (there: " + previewMade + ", Config shows it: " + asFile +
                        "); changed there, it is what Config says (" + changed + "); emptied, the program's own (" + emptied + ")");
                }
            }

            // Voice variation (Speed and pauses, Advanced): 60% unless set; moved, it is saved for the engine.
            {
                bool hadSettings = File.Exists(App.SettingsFile);
                string settingsWere = hadSettings ? File.ReadAllText(App.SettingsFile) : null;
                // (0.22.0) Expression and Rhythm apart: one moved, the other stays.
                double expressionWas = Store.GetVariation(App.SettingsFile, "expression"), rhythmWas = Store.GetVariation(App.SettingsFile, "rhythm");
                ui.VariationBars["expression"].Value = 120;
                ui.StopTimers(); ui.SaveGlobalSettings();
                double expressionNow = Store.GetVariation(App.SettingsFile, "expression"), rhythmNow = Store.GetVariation(App.SettingsFile, "rhythm");
                Note("expression: " + expressionWas + "% -> " + expressionNow + "%; rhythm " + rhythmWas + "% -> " + rhythmNow + "%");
                Check(expressionNow == 120 && rhythmNow == rhythmWas && File.ReadAllText(App.SettingsFile).Contains("\"expression_percent\""),
                    "Expression is saved as it is moved (expression_percent), Rhythm left as it was");
                ui.VariationBars["rhythm"].Value = 30;
                ui.StopTimers(); ui.SaveGlobalSettings();
                Check(Store.GetVariation(App.SettingsFile, "rhythm") == 30 && Store.GetVariation(App.SettingsFile, "expression") == 120, "Rhythm saved on its own (rhythm_percent)");
                ui.VariationBars["expression"].Value = (int)expressionWas;
                ui.VariationBars["rhythm"].Value = (int)rhythmWas;
                ui.StopTimers();
                if (hadSettings) { File.WriteAllText(App.SettingsFile, settingsWere); } else if (File.Exists(App.SettingsFile)) { File.Delete(App.SettingsFile); }
            }

            // About and "Powered by": every project is named, with whose it is; About has their links, who did
            // what and Lumoti's message.
            {
                using (Form aboutForm = ui.AboutWindow())
                {
                    int links = 0;
                    StringBuilder aboutWords = new StringBuilder();
                    foreach (Control c in aboutForm.Controls[0].Controls[0].Controls) { if (c is LinkLabel) { links++; } aboutWords.AppendLine(c.Text); }
                    string aboutText = aboutWords.ToString();
                    bool allNamed = true;
                    foreach (Credit credit in Credit.All) { if (!aboutText.Contains(credit.Name) || !aboutText.Contains(credit.By) || !aboutText.Contains(credit.Link)) { allNamed = false; } }
                    Check(allNamed && links == Credit.All.Length + 1 && aboutText.Contains(Credit.Coding) && aboutText.Contains(Credit.MVSpeech) &&
                        aboutText.IndexOf(Credit.MVSpeech) > aboutText.IndexOf("sherpa-onnx") && aboutText.IndexOf(Credit.MVSpeech) < aboutText.IndexOf("ONNX Runtime\r\n") && aboutText.Contains("Kindness is free! <3") && aboutText.Contains("A message from Lumoti:"),
                        "About names each project with its author and link, MV-Speech under sherpa-onnx, who did what, and Lumoti's message");
                    if (pictures) { SavePicture(aboutForm, Path.Combine(folder, "about.png")); }
                }
                using (Form powered = ui.PoweredByWindow())
                {
                    StringBuilder poweredWords = new StringBuilder();
                    foreach (Control c in powered.Controls) { foreach (Control inner in c.Controls) { poweredWords.AppendLine(inner.Text); } }
                    string poweredText = poweredWords.ToString();
                    bool allNamed = poweredText.Contains("MODERN VOICES") && poweredText.Contains("Powered By...") && poweredText.Contains(Credit.Thanks);
                    foreach (Credit credit in Credit.All) { if (!poweredText.Contains(credit.Name) || !poweredText.Contains(credit.By)) { allNamed = false; } }
                    Check(allNamed, "\"Powered by\" names the program and each project with its author, and thanks the voices");
                    // (In front of the rest: first of the window's controls; and where the top right corner is.)
                    Control corner = powered.Controls[0];
                    Check(corner.Name == "close" && corner.Text.Length == 1 && corner.Bounds.Contains(new Point(powered.ClientSize.Width - 16, 16)),
                        "its X is in the top right corner, over the rest");
                    if (pictures) { SavePicture(powered, Path.Combine(folder, "powered-by.png")); }
                }
                // 0.20.6: the "Opening the Reader..." window (made, not opened: the test doesn't start the Reader).
                using (Form opening = ui.OpeningWindow("Opening the Reader\u2026"))
                {
                    Control words = opening.Controls[0];
                    Check(words.Text == "Opening the Reader\u2026" && opening.FormBorderStyle == FormBorderStyle.None && !opening.ShowInTaskbar &&
                        TextRenderer.MeasureText(words.Text, words.Font).Width < words.Width,
                        "\"Opening the Reader\" fits its small window (" + opening.ClientSize.Width + " x " + opening.ClientSize.Height + ")");
                    if (pictures) { SavePicture(opening, Path.Combine(folder, "opening-reader.png")); }
                }
                // In the language chosen when installing, above the English (each one offered has its words).
                string installWas = Languages.InstallLanguage;
                string overrideWas = Languages.Override;
                Languages.Override = Languages.Override ?? "";
                Languages.InstallLanguage = "es";
                using (Form translated = ui.FirstVoicesWindow())
                {
                    Control translatedWords = translated.Controls["words"], translatedOk = translated.Controls["ok"];
                    translated.Show(); Application.DoEvents();
                    Note("select voices, Spanish chosen: " + translatedWords.Text.Replace("\r\n\r\n", " / ") + "; words " + translatedWords.Bounds + ", OK " + translatedOk.Bounds);
                    Check(translatedWords.Text.StartsWith(ConfigForm.FirstVoicesTranslated["es"]) && translatedWords.Text.EndsWith(ConfigForm.FirstVoicesWords) &&
                        translatedOk.Top >= translatedWords.Bottom + 10 && translatedOk.Bottom < translated.ClientSize.Height,
                        "with Spanish chosen when installing, the note is in Spanish above the English, and fits");
                    bool everyOne = true;
                    foreach (string offered in Catalogue.Offered) { if (offered != "en" && !ConfigForm.FirstVoicesTranslated.ContainsKey(offered)) { everyOne = false; Note("  no words for " + offered); } }
                    Check(everyOne, "every language offered when installing has its words");
                    if (pictures) { SavePicture(translated, Path.Combine(folder, "select-voices-es.png")); }
                    translated.Hide();
                }
                Languages.InstallLanguage = "en_GB";
                using (Form english = ui.FirstVoicesWindow())
                {
                    Check(english.Controls["words"].Text == ConfigForm.FirstVoicesWords, "English chosen when installing: the note is in English only");
                }
                Languages.InstallLanguage = installWas;
                Languages.Override = overrideWas;
                using (Form start = ui.FirstVoicesWindow())
                {
                    Control startWords = start.Controls["words"], startOk = start.Controls["ok"], startX = start.Controls["close"];
                    Check(startWords != null && startWords.Text == "Select the voices you wish to download and install, then click Apply changes.\r\n(Voice quality varies. Sample before downloading.)" &&
                        startOk is Button && startOk.Text == "OK" && start.AcceptButton == startOk && start.CancelButton == startOk &&
                        startX != null && startX.Bounds.Contains(new Point(start.ClientSize.Width - 16, 16)) && start.Controls[0] == startX,
                        "with no voice installed: \"Select the voices...\", with OK and an X in the top right corner");
                    start.Show(); Application.DoEvents();
                    Note("select voices: words " + startWords.Bounds + ", OK " + startOk.Bounds + ", window " + start.ClientSize);
                    Check(startOk.Top >= startWords.Bottom + 10 && startOk.Bottom < start.ClientSize.Height && startWords.Top >= startX.Bottom - 2,
                        "its words, then OK under them, fit inside it, under the X");
                    start.Hide();
                    if (pictures) { SavePicture(start, Path.Combine(folder, "select-voices.png")); }
                }
                Check(ui.AboutButton.Visible && ui.AboutButton.PointToScreen(Point.Empty).X < ui.ThemeButton.PointToScreen(Point.Empty).X, "About is in the header, left of the moon");
                int notePage = ui.PageIndex;
                ui.ShowPage(0);
                Settle(150);
                int savedLeft = ui.SavedNote.PointToScreen(Point.Empty).X, noteLeft = ui.Sliders["Volume"].Name.PointToScreen(Point.Empty).X;
                Note("\"Changes are saved\" starts at " + savedLeft + ", the sliders' names at " + noteLeft);
                Check(Math.Abs(savedLeft - noteLeft) <= 1, "\"Changes are saved straight away\" lines up with the sliders' names");
                ui.ShowPage(notePage);
                Settle(20);
            }

            // Two qualities of one voice: the warning.
            List<ListViewItem> lessac = new List<ListViewItem>();
            foreach (ListViewItem item in ui.AddList.Items)
            {
                if (((Entry)item.Tag).Name == "lessac" && !item.Checked) { item.Checked = true; lessac.Add(item); }
            }
            ui.UpdateSummary();
            Note("warning: " + ui.WarnLabel.Text);
            Check(ui.WarnLabel.Text.Contains("Lessac"), "two qualities of one voice ticked: the warning shows");
            ui.UpdateApply();
            Check(ui.ApplyButton.Enabled, "a voice ticked: Apply changes is lit");

            if (real.Count > 0 && ui.InstalledList.Items.Count > 0)
            {
                // Sliders, on a real installed voice: saved to its voice.json.
                ui.ShowPage(0);
                ui.InstalledList.Items[0].Selected = true;
                ui.UpdateInstalled();
                string dir = ui.CurrentInstalled.Dir;
                VoiceSettings was = Store.GetVoice(dir);
                ui.Sliders["Volume"].Bar.Value = 57; ui.Sliders["Boost"].Bar.Value = 20; ui.Sliders["Speed"].Bar.Value = 80;
                Check(ui.Sliders["Volume"].Bar.Value == 60, "the Volume slider moves in tens: 57 snaps to " + ui.Sliders["Volume"].Bar.Value);
                ui.SaveSettings();
                ui.StopTimers();
                VoiceSettings now = Store.GetVoice(dir);
                Check(now.Peak == 0.6 && now.Boost == 2 && now.LengthScale == 1.25,
                    "sliders: " + ui.CurrentInstalled.Title + " -> peak " + now.Peak + ", boost " + now.Boost + ", length_scale " + now.LengthScale);
                // (0.25.0) Pitch: under Dictation speed, half semitones, saved in the voice's file; Reset puts it back to no change.
                ui.Sliders["Pitch"].Bar.Value = 3;
                string pitchShown = ui.Sliders["Pitch"].Value.Text;
                ui.SaveSettings(); ui.StopTimers();
                double? pitchSaved = Store.GetVoice(dir).Pitch;
                ui.Sliders["Pitch"].Bar.Value = -4;
                string pitchLower = ui.Sliders["Pitch"].Value.Text;
                ui.SaveSettings(); ui.StopTimers();
                double? pitchDown = Store.GetVoice(dir).Pitch;
                ui.UpdateInstalled();
                int pitchReloaded = ui.Sliders["Pitch"].Bar.Value;
                int pitchRowAt = 0, speedRowAt = 0;
                TableLayoutPanel soundGridSeen = ui.Sliders["Pitch"].Name.Parent as TableLayoutPanel;
                if (soundGridSeen != null) { pitchRowAt = soundGridSeen.GetRow(ui.Sliders["Pitch"].Name); speedRowAt = soundGridSeen.GetRow(ui.Sliders["Speed"].Name); }
                Check(pitchShown == "+1.5 higher" && pitchSaved == 1.5 && pitchLower == "\u22122 lower" && pitchDown == -2 && pitchReloaded == -4 && pitchRowAt == speedRowAt + 1,
                    "pitch: '" + pitchShown + "' saved as " + pitchSaved + ", '" + pitchLower + "' as " + pitchDown + ", shown again as " + pitchReloaded + "; its row " + pitchRowAt + " under Dictation speed's " + speedRowAt);
                ui.Sliders["Pitch"].Bar.Value = 0; ui.SaveSettings(); ui.StopTimers();
                Check(ui.Sliders["Volume"].Bar.Maximum == 100, "the Volume slider ends at " + ui.Sliders["Volume"].Bar.Maximum + "%");
                // (Since 0.18.9: named Amplify, off is the default, 100% says MAX; Boost ends at 2.5x.)
                ui.Sliders["Volume"].Bar.Value = 100; string atMax = ui.Sliders["Volume"].Value.Text;
                ui.Sliders["Volume"].Bar.Value = 0; string atOff = ui.Sliders["Volume"].Value.Text;
                ui.Sliders["Volume"].Bar.Value = 60;
                Check(ui.Sliders["Volume"].Name.Text == "Amplify" && atMax == "MAX" && atOff == "off (default)" && App.DefaultPeak == 1 &&
                    ui.Sliders["Boost"].Bar.Maximum == 25, "Amplify: '" + atOff + "' to '" + atMax + "' (the default); Boost up to " + ui.Sliders["Boost"].Bar.Maximum / 10.0 + "x");
                ui.StopTimers();
                // A voice left above 100% by 0.12.0 shows as 100%.
                File.WriteAllText(App.VoiceFile(dir), File.ReadAllText(App.VoiceFile(dir)).Replace("\"peak\": 0.6", "\"peak\": 1.7"));
                ui.UpdateInstalled();
                Check(ui.Sliders["Volume"].Bar.Value == 100, "a voice saved at 170% by 0.12.0 shows as " + ui.Sliders["Volume"].Bar.Value + "%");
                Check(File.Exists(App.VoiceFile(dir)) && App.VoiceFile(dir).StartsWith(App.SettingsFolder, StringComparison.OrdinalIgnoreCase),
                    "a voice's settings are kept in the settings folder (" + App.VoiceFile(dir) + "), which needs no administrator");
                Store.SetVoice(dir, was.Peak ?? App.DefaultPeak, was.Boost ?? App.DefaultBoost, was.LengthScale ?? 1);
                ui.UpdateInstalled();
                Check(ui.Sliders["Volume"].Bar.Value == (int)Math.Round((was.Peak ?? App.DefaultPeak) * 100), "the sliders show the voice's settings again (volume " + ui.Sliders["Volume"].Bar.Value + "%)");

                // The Speed and pauses tab: saved to settings.json.
                Pauses pausesBefore = Store.GetPauses(App.SettingsFile);
                double speedBefore = Store.GetGlobalSpeed(App.SettingsFile);
                ui.GlobalBars["Sentence gap"].Bar.Value = 750;
                ui.SpeedBar.Value = 150;
                ui.SaveGlobalSettings();
                ui.StopTimers();
                Pauses pausesNow = Store.GetPauses(App.SettingsFile);
                double speedNow = Store.GetGlobalSpeed(App.SettingsFile);
                Check(pausesNow.Sentence == 750 && speedNow == 150 && speedBefore == 100 && pausesNow.Paragraph == pausesBefore.Paragraph,
                    "speed and pauses tab: speed " + speedBefore + " -> " + speedNow + "%, sentence " + pausesBefore.Sentence + " -> " + pausesNow.Sentence +
                    " ms; example: " + ui.GlobalBars["Sentence gap"].Example.Text);
                Check(ui.GlobalBars["Sentence gap"].Example.Text == "At 150% speed you hear about 500 ms.", "the line under a pause shows what you hear at the speed set");
                Store.SetGlobalSpeed(App.SettingsFile, speedBefore);
                Store.SetGlobalPauses(App.SettingsFile, pausesBefore.Sentence, pausesBefore.Comma, pausesBefore.Paragraph);
                ui.SetGlobalBars(Store.GetPauses(App.SettingsFile), Store.GetGlobalSpeed(App.SettingsFile));

                // The output volume, for every voice: saved to settings.json as it moves.
                double outputWas = Store.GetOutput(App.SettingsFile);
                ui.OutputBar.Value = 40;
                ui.SaveOutput();
                ui.StopTimers();
                double outputNow = Store.GetOutput(App.SettingsFile);
                ui.OutputBar.Value = 0;
                string silent = ui.OutputValue.Text;
                ui.SaveOutput();
                ui.StopTimers();
                Check(outputWas == 100 && outputNow == 40 && Store.GetOutput(App.SettingsFile) == 0 && silent == "0%" && Store.GetGlobalSpeed(App.SettingsFile) == speedBefore,
                    "output volume: " + outputWas + "% -> " + outputNow + "% -> 0% ('" + silent + "'), the speed beside it in the file untouched");
                Store.SetOutput(App.SettingsFile, outputWas);
                ui.UpdateOutput();
                Check(ui.OutputBar.Value == 100 && ui.OutputValue.Text == "100%", "the output volume slider shows the file's value again (" + ui.OutputValue.Text + ")");

                // Windows' own speed: the warning shows when it isn't 0, and the button sets it back.
                int? rateWas = Voices.WindowsRateStored;
                Voices.WindowsRateStored = 2;
                ui.UpdateWindowsRate();
                bool warned = ui.RateWarn.Text.Contains("+2");
                Voices.WindowsRateStored = 0;      // what the button does
                ui.UpdateWindowsRate();
                bool cleared = Voices.WindowsRate == 0 && ui.RateWarn.Text.Length == 0;
                Check(warned && cleared, "Windows' speed +2: warning shown " + warned + "; set back to 0, it goes " + cleared);
                Voices.WindowsRateStored = rateWas;

                // A voice's own pauses: off to begin with (its sliders hidden); ticked, its sentence gap moved
                // and saved to its voice.json; unticked again.
                bool offFirst = !ui.OwnBox.Checked && !ui.OwnPausesShown && ui.OwnPausesGreyed;      // (0.19.5: shown, greyed)
                ui.OwnBox.Checked = true;
                ui.UpdateOwnPauses();
                bool shown = ui.OwnPausesShown && ui.Sliders["Sentence gap"].Bar.Enabled;
                ui.Sliders["Sentence gap"].Bar.Value = -300;
                ui.Sliders["Comma gap"].Bar.Value = 37;
                int snappedTo = ui.Sliders["Comma gap"].Bar.Value;
                Check(snappedTo == 40 && ui.Sliders["Comma gap"].Bar.SmallChange == 10 && ui.Sliders["Comma gap"].Bar.LargeChange == 10,
                    "the override sliders move in steps of 10 ms: 37 snaps to " + snappedTo);
                ui.UpdateSliderLabels();
                string offsetWords = ui.Sliders["Sentence gap"].Value.Text + " / " + ui.Sliders["Comma gap"].Value.Text + " / " + ui.Sliders["Paragraph gap"].Value.Text;
                Check(offsetWords == "\u2212300 ms / +40 ms / no change" && ui.Sliders["Sentence gap"].Bar.Minimum == -1000 && ui.Sliders["Comma gap"].Bar.Maximum == 500 &&
                    ui.Sliders["Paragraph gap"].Bar.Minimum == -1500, "the override sliders are + or - ms on the pauses for all voices: " + offsetWords);
                ui.SaveSettings();
                ui.StopTimers();
                Pauses own = Store.GetVoicePauses(dir);
                // (0.19.15) The override section has its own Expression and Rhythm (0.22.0), in place of those for all
                // voices: untouched, nothing saved (they show those for all voices); Expression moved to 20, saved as
                // 20, Rhythm still none of its own.
                double? variationFirst = Store.GetVoiceVariation(dir, "expression");
                string variationStateFirst = ui.VariationState("expression");
                bool variationAsAll = ui.Sliders["Own expression"].Bar.Value == ui.VariationBars["expression"].Value && ui.Sliders["Own rhythm"].Bar.Value == ui.VariationBars["rhythm"].Value;
                // (It follows the one for all voices while it has none of its own and is not moved.)
                int allWas = ui.VariationBars["expression"].Value;
                ui.VariationBars["expression"].Value = allWas == 80 ? 85 : 80;
                variationAsAll = variationAsAll && ui.Sliders["Own expression"].Bar.Value == ui.VariationBars["expression"].Value;
                ui.VariationBars["expression"].Value = allWas;
                ui.StopTimers();
                ui.Sliders["Own expression"].Bar.Value = 22;
                int variationSnapped = ui.Sliders["Own expression"].Bar.Value;
                ui.Sliders["Own expression"].Bar.Value = 20;
                ui.UpdateSliderLabels();
                ui.SaveSettings();
                ui.StopTimers();
                bool rhythmAbove = ui.Sliders["Own rhythm"].Bar.PointToScreen(Point.Empty).Y < ui.Sliders["Own expression"].Bar.PointToScreen(Point.Empty).Y;
                Check(HasText(ui.PauseFrame, "Expression") && HasText(ui.PauseFrame, "Rhythm") && rhythmAbove && ui.OwnBox.Text.Contains("variation") && !variationFirst.HasValue &&
                    variationAsAll && variationSnapped == 20 && Store.GetVoiceVariation(dir, "expression") == 20 && !Store.GetVoiceVariation(dir, "rhythm").HasValue &&
                    ui.Sliders["Own expression"].Value.Text == "20%" && ui.Sliders["Own expression"].Bar.Enabled,
                    "the override section has its own Rhythm above Expression: untouched, none saved (" + (variationFirst.HasValue ? "saved " + variationFirst : "none") + "; shows those for all voices: " + variationAsAll +
                    " [" + variationStateFirst + "]); 22 snaps to " + variationSnapped +
                    "; Expression 20 saved as " + Store.GetVoiceVariation(dir, "expression") + ", Rhythm none of its own");
                // (Tidied away, and the window told: else it holds them as the voice's own and saves them again later.)
                ui.StopTimers();
                Store.ClearVoiceVariation(dir, "expression");
                Store.ClearVoiceVariation(dir, "rhythm");
                ui.UpdateInstalled();
                ui.UpdateApply();
                if (pictures) { Pictures(ui, folder); }
                ui.OwnBox.Checked = false;
                ui.UpdateOwnPauses();
                ui.SaveSettings();
                ui.StopTimers();
                Pauses back = Store.GetVoicePauses(dir);
                bool greyedAgain = ui.OwnPausesGreyed;
                string ownFile = File.ReadAllText(App.VoiceFile(dir));
                Check(ownFile.Contains("\"sentence_add_ms\": -300") && ownFile.Contains("\"comma_add_ms\": 40") && !ownFile.Contains("\"sentence_ms\""),
                    "the voice's own file has the offsets (sentence_add_ms -300, comma_add_ms 40), no absolute gaps");
                Check(offFirst && shown && own.Own && own.Sentence == -300 && own.Comma == 40 && !back.Own && greyedAgain,
                    "own pauses: off at first, greyed " + offFirst + "; ticked: sliders usable " + shown + ", own " + own.Own + ", sentence " + own.Sentence + " ms; unticked: own " + back.Own + ", greyed again " + greyedAgain);
                // (0.19.6) Greyed out while dark: drawn in the darker grey (a picture of it, the tab at its foot).
                if (pictures)
                {
                    string themeWas = Theme.Override;
                    Theme.Override = "dark";
                    ui.ApplyTheme();
                    ui.ShowPage(0);
                    ui.Pages[0].AutoScrollPosition = new Point(0, 20000);
                    Settle(200);
                    ShadedBar greyBar = (ShadedBar)ui.Sliders["Sentence gap"].Bar;
                    greyBar.Refresh();
                    Settle(50);
                    Check(greyBar.DrawnShaded, "dark, a greyed out slider is drawn faded (" + greyBar.DrawnShaded + ")");
                    Check(greyBar.BrightestAfter < greyBar.BrightestBefore, "dark, the faded slider is darker than Windows' own: lightest pixel " +
                        greyBar.BrightestBefore + " -> " + greyBar.BrightestAfter);
                    ShadedBar shownBar = ui.SpeedBar as ShadedBar;
                    if (shownBar != null)
                    {
                        Color erased = shownBar.ErasedTo(), backColour = shownBar.BackColor;
                        Check(erased.R == backColour.R && erased.G == backColour.G && erased.B == backColour.B,
                            "dark, a slider is erased to the window's background, not light grey: " + erased + " (background " + backColour + ")");
                    }
                    ui.Picture(Path.Combine(folder, "override-greyed-dark.png"));
                    Theme.Override = themeWas;
                    ui.ApplyTheme();
                }

                // A speaker of a voice of several speakers has settings of its own (since 0.18.13): its
                // sliders are saved for it alone, the voice's own and another speaker's left as they were.
                ListViewItem spItem = null;
                foreach (ListViewItem spEach in ui.InstalledList.Items)
                {
                    if (!string.IsNullOrEmpty(((InstalledRow)spEach.Tag).Speaker)) { spItem = spEach; break; }
                }
                if (spItem != null)
                {
                    string spFirst = Voices.IdOf(ui.CurrentInstalled.Key, ui.CurrentInstalled.Speaker);
                    InstalledRow spRow = (InstalledRow)spItem.Tag;
                    string spId = Voices.IdOf(spRow.Key, spRow.Speaker);
                    string spDir = spRow.Dir;
                    int spNumber = ConfigForm.SpeakerNumber(spRow);
                    int spOther = spNumber + 1;
                    SpeakerSettings spWas = Store.GetSpeaker(spDir, spNumber);
                    VoiceSettings spVoiceWas = Store.GetVoice(spDir);
                    Pauses spPausesWas = Store.GetVoicePauses(spDir);
                    Store.ClearSpeaker(spDir, spNumber);
                    Store.SetSpeaker(spDir, spOther, 0.3, 2, 2, true, 100, 10, 200);
                    ui.SelectInstalledId(spId);
                    string spHeading = ui.SoundLabel.Text;
                    int spVolumeFirst = ui.Sliders["Volume"].Bar.Value, spSpeedFirst = ui.Sliders["Speed"].Bar.Value;
                    bool spAsVoice = spVolumeFirst == (int)Math.Round((spVoiceWas.Peak ?? App.DefaultPeak) * 100) && ui.OwnBox.Checked == spPausesWas.Own;
                    ui.Sliders["Volume"].Bar.Value = 40; ui.Sliders["Boost"].Bar.Value = 10; ui.Sliders["Speed"].Bar.Value = 125;
                    ui.OwnBox.Checked = true;
                    ui.UpdateOwnPauses();
                    ui.Sliders["Comma gap"].Bar.Value = 200;
                    ui.Sliders["Own expression"].Bar.Value = 35;
                    ui.Sliders["Own rhythm"].Bar.Value = 75;
                    ui.SaveSettings();
                    ui.StopTimers();
                    SpeakerSettings spMine = Store.GetSpeaker(spDir, spNumber);
                    SpeakerSettings spTheirs = Store.GetSpeaker(spDir, spOther);
                    VoiceSettings spVoiceNow = Store.GetVoice(spDir);
                    Pauses spPausesNow = Store.GetVoicePauses(spDir);
                    Check(spNumber >= 0 && spAsVoice && spHeading.Contains(spRow.Speaker) && !spHeading.Contains("all its speakers"),
                        "a speaker of a voice of several (" + spId + ", the model's speaker " + spNumber + ") starts as the voice has it; its section is headed '" + spHeading + "'");
                    Check(spMine.Stored && spMine.Peak == 0.4 && spMine.Boost == 1 && spMine.LengthScale == 0.8 && spMine.Own == true && spMine.Comma == 200 && spMine.Expression == 35 && spMine.Rhythm == 75,
                        "its sliders are saved as its own: peak " + spMine.Peak + ", boost " + spMine.Boost + ", length_scale " + spMine.LengthScale + ", own pauses " + spMine.Own + ", comma " + spMine.Comma +
                        " ms, expression " + spMine.Expression + "%, rhythm " + spMine.Rhythm + "%");
                    Check(spVoiceNow.Peak == spVoiceWas.Peak && spVoiceNow.Boost == spVoiceWas.Boost && spVoiceNow.LengthScale == spVoiceWas.LengthScale &&
                        spPausesNow.Own == spPausesWas.Own && spPausesNow.Sentence == spPausesWas.Sentence && spPausesNow.Comma == spPausesWas.Comma &&
                        spTheirs.Peak == 0.3 && spTheirs.Boost == 2 && spTheirs.LengthScale == 2 && spTheirs.Own == true && spTheirs.Comma == 10,
                        "the voice's own settings (peak " + spVoiceNow.Peak + ", length_scale " + spVoiceNow.LengthScale + ") and another speaker's (peak " + spTheirs.Peak + ") are as they were");
                    // Another voice selected and this one again: the sliders show the speaker's own.
                    ui.SelectInstalledId(spFirst);
                    ui.SelectInstalledId(spId);
                    Check(ui.Sliders["Volume"].Bar.Value == 40 && ui.Sliders["Boost"].Bar.Value == 10 && ui.Sliders["Speed"].Bar.Value == 125 && ui.OwnBox.Checked &&
                        ui.Sliders["Comma gap"].Bar.Value == 200 && ui.Sliders["Own expression"].Bar.Value == 35 && ui.Sliders["Own rhythm"].Bar.Value == 75, "selected again, the sliders show the speaker's own (volume " + ui.Sliders["Volume"].Bar.Value +
                        "%, speed " + ui.Sliders["Speed"].Bar.Value + "%, comma " + ui.Sliders["Comma gap"].Bar.Value + " ms)");
                    // Its block taken out: as the voice has it again, and the file as it was.
                    ui.SelectInstalledId(spFirst);
                    ui.StopTimers();
                    Store.ClearSpeaker(spDir, spNumber);
                    Store.ClearSpeaker(spDir, spOther);
                    string spFile = File.ReadAllText(App.VoiceFile(spDir));
                    ui.SelectInstalledId(spId);
                    Check(!spFile.Contains("speaker_") && !Regex.IsMatch(spFile, ",\\s*\\}") && !Store.GetSpeaker(spDir, spNumber).Stored &&
                        ui.Sliders["Volume"].Bar.Value == spVolumeFirst && ui.Sliders["Speed"].Bar.Value == spSpeedFirst && ui.OwnBox.Checked == spPausesWas.Own,
                        "its block taken out of the file, the speaker is as the voice has it again (volume " + ui.Sliders["Volume"].Bar.Value + "%)");
                    ui.SelectInstalledId(spFirst);
                    ui.StopTimers();
                    if (spWas.Stored)
                    {
                        Store.SetSpeaker(spDir, spNumber, spWas.Peak ?? App.DefaultPeak, spWas.Boost ?? App.DefaultBoost, spWas.LengthScale ?? 1, spWas.Own ?? false,
                            spWas.Sentence ?? 0, spWas.Comma ?? 0, spWas.Paragraph ?? 0, spWas.Expression, spWas.Rhythm);
                    }
                }

                // A nickname, typed in its cell: the voice renamed where Windows lists it, and back. (Esc first:
                // nothing changes.)
                string plain = ui.GetCurrentVoice().Voice;
                string selectedId = ui.GetCurrentVoice().Id;
                ui.BeginNickEdit();
                Settle(150);
                Rectangle nickCell = ui.InstalledList.SelectedItems.Count > 0 ? ConfigForm.CellBounds(ui.InstalledList, ui.InstalledList.SelectedItems[0], ConfigForm.NickColumn) : Rectangle.Empty;
                bool overCell = ui.NickEditing && ui.NickBox.Visible && ui.NickBox.Bounds == nickCell && (ui.NickBox.Focused || !ui.ContainsFocus);
                ui.NickBox.Text = "Not kept";
                ui.EndNickEdit(false);
                Settle(150);
                bool escaped = !ui.NickEditing && !ui.NickBox.Visible && ui.GetCurrentVoice().Voice == plain;
                Check(overCell && escaped, "the nickname cell opens for typing, over its cell (" + overCell + " at " + ui.NickBox.Bounds + "), and Esc leaves the name as it was (" + escaped + ")");
                ui.BeginNickEdit();
                ui.NickBox.Text = "Test (Name)";
                ui.EndNickEdit(true);
                Settle(300);
                string named = ui.GetCurrentVoice().Voice;
                bool listed = Voices.OurNames().Contains(named);
                string cellShows = ui.InstalledList.SelectedItems.Count > 0 ? ui.InstalledList.SelectedItems[0].SubItems[ConfigForm.NickColumn].Text : "(none selected)";
                ui.BeginNickEdit();
                string boxShows = ui.NickBox.Text;
                ui.NickBox.Text = "";
                ui.EndNickEdit(true);
                Settle(300);
                string restored = ui.GetCurrentVoice().Voice;
                Check(named.EndsWith("(Test Name)", StringComparison.Ordinal) && listed && cellShows == "(Test Name)" && boxShows == "Test Name" && restored == plain &&
                    Voices.OurNames().Contains(plain) && ui.GetCurrentVoice().Id == selectedId,
                    "nickname typed in its cell: " + plain + " -> " + named + " (Windows lists it: " + listed + "; the cell shows '" + cellShows + "', typing again starts from '" + boxShows +
                    "'); saved empty -> " + restored);

                ListsAndGender(ui, folder, pictures);

                // A pronunciation rule: added, changed, switched off and removed, each saved to the dictionary file.
                ui.ShowPage(2);
                Settle(100);
                int rulesBefore = Store.GetDictionary(App.DictionaryFile).Count;
                int offBefore = 0, offShown = 0;
                foreach (Rule rule in Store.GetDictionary(App.DictionaryFile)) { if (!rule.On) { offBefore++; } }
                foreach (ListViewItem row in ui.WordList.Items) { if (!row.Checked) { offShown++; } }
                Check(ui.WordList.Items.Count == rulesBefore && offShown == offBefore,
                    "the Pronunciation list shows the dictionary's " + rulesBefore + " rules (" + offShown + " switched off), and opening the tab changes none");
                // (0.25.4, his ask) The settings folder is C:\ProgramData\Modern Voices.
                Check(App.SettingsFolder.EndsWith("\\Modern Voices", StringComparison.OrdinalIgnoreCase), "the settings folder is " + App.SettingsFolder);
                ui.WordFrom.Text = " Niamh "; ui.WordTo.Text = "Neev";
                ui.SaveWord();
                List<Rule> added = Rules("Niamh");
                ui.WordTo.Text = "Neeve"; ui.WordCase.Checked = true;
                ui.SaveWord();
                List<Rule> changed = Rules("Niamh");
                bool selected = ui.WordList.SelectedItems.Count == 1;
                if (selected) { ui.WordList.SelectedItems[0].Checked = false; }      // (unticking saves)
                Settle(50);
                List<Rule> off = Rules("Niamh");
                ui.RemoveWord();
                int rulesAfter = Store.GetDictionary(App.DictionaryFile).Count;
                Check(added.Count == 1 && added[0].To == "Neev" && added[0].On && added[0].Whole, "pronunciation: a rule is added (Niamh as Neev, on, whole words)");
                Check(changed.Count == 1 && changed[0].To == "Neeve" && changed[0].Case, "pronunciation: the selected rule is changed, not added again");
                Check(selected && off.Count == 1 && !off[0].On, "pronunciation: unticking a rule switches it off");
                Check(rulesAfter == rulesBefore && Rules("Niamh").Count == 0, "pronunciation: Remove takes the rule out (" + rulesBefore + " -> " + rulesAfter + " rules)");
                // A rule with nothing to say: kept as such, listed as not read.
                ui.ClearWordFields();
                ui.WordFrom.Text = "***"; ui.WordTo.Text = "";
                ui.SaveWord();
                List<Rule> skip = Rules("***");
                string skipShown = ui.WordList.SelectedItems.Count == 1 ? ui.WordList.SelectedItems[0].SubItems[1].Text : "(none selected)";
                ui.RemoveWord();
                Check(skip.Count == 1 && skip[0].To == "" && skip[0].On && skipShown == ConfigForm.NotRead && Rules("***").Count == 0,
                    "pronunciation: a rule with \"Say it as\" empty is saved with nothing to say, listed as '" + skipShown + "', and removed again");
                // (0.24.8) A rule for chosen voices: All voices clears them, choosing a voice clears All voices, none
                // left is All voices; saved with its voices, listed by name, and a rule of its own beside the general one.
                {
                    List<KeyValuePair<string, string>> pvOfferedNow = ui.WordVoices.Offered();
                    ui.ClearWordFields();
                    bool pvStartsAll = ui.WordVoices.Chosen == "" && Convert.ToString(ui.WordVoices.Items[0]) == VoicePicker.AllVoices;
                    int pvEnglish = 0;
                    foreach (string pvId in ui.Installed)
                    {
                        Entry pvEntry;
                        string pvKey = pvId.IndexOf('#') < 0 ? pvId : pvId.Substring(0, pvId.IndexOf('#'));
                        if (ui.ByKey.TryGetValue(pvKey, out pvEntry) && (string.IsNullOrEmpty(pvEntry.Family) ? "en" : pvEntry.Family) == "en") { pvEnglish++; }
                    }
                    Check(pvStartsAll && pvOfferedNow.Count == pvEnglish,
                        "pronunciation: a new rule is for All voices; the voices list offers the " + pvOfferedNow.Count + " English voice(s) installed");
                    if (pvOfferedNow.Count >= 1)
                    {
                        string pvOne = pvOfferedNow[0].Key, pvTwo = pvOfferedNow.Count > 1 ? pvOfferedNow[1].Key : null;
                        ui.WordVoices.Toggle(pvOne);
                        if (pvTwo != null) { ui.WordVoices.Toggle(pvTwo); }
                        string pvBoth = ui.WordVoices.Chosen;
                        ui.WordVoices.Toggle(null);
                        string pvCleared = ui.WordVoices.Chosen;
                        ui.WordVoices.Toggle(pvOne); ui.WordVoices.Toggle(pvOne);
                        string pvBackToAll = ui.WordVoices.Chosen;
                        Check(VoicePicker.Same(pvBoth, pvTwo != null ? pvOne + "," + pvTwo : pvOne) && pvCleared == "" && pvBackToAll == "",
                            "pronunciation: voices are chosen together (" + pvBoth + "); All voices clears them; unchoosing the last is All voices again");
                        ui.WordFrom.Text = "Zibbo"; ui.WordTo.Text = "thanks";
                        ui.SaveWord();
                        ui.ClearWordFields();
                        ui.WordFrom.Text = "Zibbo"; ui.WordTo.Text = "cheers";
                        ui.WordVoices.Toggle(pvOne);
                        ui.SaveWord();
                        List<Rule> pvThx = Rules("Zibbo");
                        string pvShownFor = ui.WordList.SelectedItems.Count == 1 ? ui.WordList.SelectedItems[0].SubItems[2].Text : "(none selected)";
                        bool pvFileHasIt = File.ReadAllText(App.DictionaryFile).Contains("\tZibbo\tcheers\t" + pvOne);
                        ui.WordList.SelectedItems[0].Selected = false;
                        Settle(20);
                        Rule pvGeneral = pvThx.Find(delegate(Rule pvR) { return string.IsNullOrEmpty(pvR.Voices); });
                        foreach (ListViewItem pvRow in ui.WordList.Items)
                        {
                            Rule pvShown = (Rule)pvRow.Tag;
                            if (pvShown.From == "Zibbo" && string.IsNullOrEmpty(pvShown.Voices)) { pvRow.Selected = true; }
                        }
                        Settle(20);
                        string pvGeneralShows = ui.WordVoices.Chosen;
                        Check(pvThx.Count == 2 && pvGeneral != null && pvThx.Exists(delegate(Rule pvR) { return pvR.Voices == pvOne && pvR.To == "cheers"; }) && pvFileHasIt &&
                            pvShownFor == pvOfferedNow[0].Value.Split(new string[] { " (" }, StringSplitOptions.None)[0] && pvGeneralShows == "",
                            "pronunciation: a rule for one voice is saved with it (" + pvThx.Count + " Zibbo rules), listed as applying to '" + pvShownFor + "'; selecting the general one shows All voices");
                        while (Rules("Zibbo").Count > 0)
                        {
                            foreach (ListViewItem pvRow in ui.WordList.Items) { if (((Rule)pvRow.Tag).From == "Zibbo") { pvRow.Selected = true; break; } }
                            Settle(20);
                            ui.RemoveWord();
                        }
                    }
                }
                ui.ShowPage(0);

                // Preview: the selected voice by the name programs see; the Speed and pauses tab lists every voice.
                CurrentVoice voice = ui.GetCurrentVoice();
                List<string> known = Voices.OurNames();
                bool allKnown = ui.PreviewVoiceBox.Items.Count == known.Count;
                foreach (object offered in ui.PreviewVoiceBox.Items) { if (!known.Contains(Convert.ToString(offered))) { allKnown = false; } }
                Check(known.Contains(voice.Voice) && allKnown, "preview: the Voice manager would say it with '" + voice.Voice + "'; Speed and pauses offers " +
                    ui.PreviewVoiceBox.Items.Count + " voice(s), '" + ui.PreviewVoiceBox.SelectedItem + "' chosen");
                using (Process checking = ConfigForm.StartSpeaker("--speak-check", voice.Voice, "Testing the preview of this voice."))
                {
                    bool said = checking.WaitForExit(120000);
                    if (!said) { try { checking.Kill(); } catch (Exception) { } }
                    Check(said && checking.ExitCode == 0, "the second copy of the program speaks with that voice (to nowhere, for this test: " + (said ? "code " + checking.ExitCode : "it did not finish") + ")");
                }
                // A row's speaker: it says the preview text with that row's voice (and selects the row); clicked
                // again while that voice speaks (a stop square then), it stops it; another row's clicked, that
                // one stops and the new one starts. (The speaking is to nowhere here, and of a long text, so that
                // it lasts while the test looks.)
                ConfigForm.SpeakHow = "--speak-check";
                string was1 = ui.PreviewBox.Text;
                ui.PreviewBox.Text = new StringBuilder().Insert(0, "This is a long preview, said to nowhere, for the test of the speakers. ", 60).ToString();
                ui.ClickSpeaker(0);
                Process speaking = ui.PreviewProcess;
                bool begun = ui.PreviewTalking && ui.RowSpeaking(0) && ui.InstalledList.Items[0].Selected;
                // (0.26.16, his ask) The bottom line: "Generating voice..." at once, then "Speaking: NAME" from the first word.
                string lineFirst = ui.StatusLabel.Text;
                for (int waited = 0; waited < 60000 && ui.PreviewTalking && !ui.StatusLabel.Text.StartsWith("Speaking: ", StringComparison.Ordinal); waited += 100) { Settle(100); }
                string lineThen = ui.StatusLabel.Text;
                ui.ClickSpeaker(0);
                Check(lineFirst == ConfigForm.GeneratingText && lineThen.StartsWith("Speaking: ", StringComparison.Ordinal) && ui.StatusLabel.Text == "",
                    "a preview's bottom line: '" + lineFirst + "' at once, then '" + lineThen + "', cleared when stopped ('" + ui.StatusLabel.Text + "')");
                bool stopped = !ui.PreviewTalking && !ui.RowSpeaking(0) && ui.PreviewProcess == null;
                Check(speaking != null && begun && stopped, "a row's speaker starts its voice (the row selected, its speaker a stop square: " + begun + "), and clicked again stops it (" + stopped + ")");
                if (ui.InstalledList.Items.Count > 1)
                {
                    ui.ClickSpeaker(0);
                    Process one = ui.PreviewProcess;
                    bool firstOnly = ui.RowSpeaking(0) && !ui.RowSpeaking(1);
                    ui.ClickSpeaker(1);
                    Process two = ui.PreviewProcess;
                    bool swapped = one != null && two != null && !ReferenceEquals(one, two) && ui.PreviewTalking && ui.RowSpeaking(1) && !ui.RowSpeaking(0) &&
                        ui.InstalledList.Items[1].Selected;
                    Check(firstOnly && swapped, "only the speaking row shows the stop square (" + firstOnly + "); another row's speaker stops the first voice and starts its own, and selects its row (" + swapped + ")");
                    ui.StopPreview();
                    // (0.18.19) A double-click on a row's voice name plays it (and selects it); again, it stops.
                    ui.RowDoubleClicked(ui.InstalledList.Items[0], ConfigForm.VoiceColumn);
                    bool doublePlays = ui.RowSpeaking(0) && ui.InstalledList.Items[0].Selected;
                    ui.RowDoubleClicked(ui.InstalledList.Items[0], ConfigForm.VoiceColumn);
                    bool doubleStops = !ui.PreviewTalking;
                    ui.RowDoubleClicked(ui.InstalledList.Items[0], ConfigForm.IconColumn);
                    bool iconLeft = !ui.PreviewTalking;
                    Check(doublePlays && doubleStops && iconLeft, "double-clicking a voice plays it (" + doublePlays + "), again stops it (" + doubleStops +
                        "); a double-click on the speaker adds nothing to its clicks (" + iconLeft + ")");
                    ui.ShowPage(1);
                    Settle(50);
                    ui.GlobalPreview.PerformClick();      // (Speed and pauses: another voice is speaking, so its own starts)
                    bool onOther = ui.PreviewTalking && ui.GlobalPreview.Text == "Stop";
                    ui.GlobalPreview.PerformClick();
                    ui.ShowPage(0);
                    Settle(50);
                    Check(onOther && !ui.PreviewTalking && ui.GlobalPreview.Text == "Preview", "the Speed and pauses tab's Preview does the same with the voice chosen there");
                    ui.InstalledList.Items[0].Selected = true;
                    ui.UpdateInstalled();
                }
                // (0.26.7) The buttons beside the preview box: the middle one plays the selected voice and, pressed again, stops;
                // the arrows select the voice above / below in the list (greyed at the list's ends).
                {
                    ui.InstalledList.Items[0].Selected = true;
                    ui.UpdateInstalled();
                    ui.PreviewPlay.PerformClick();
                    bool pvPlays = ui.PreviewTalking && ui.RowSpeaking(0);
                    ui.PreviewPlay.PerformClick();
                    bool pvStopped = !ui.PreviewTalking;
                    bool upGreyAtTop = !ui.PreviewUp.Enabled;
                    int rows = ui.InstalledList.Items.Count;
                    bool steps = true;
                    if (rows >= 2)
                    {
                        ui.PreviewDown.PerformClick();
                        Settle(50);
                        bool down = ui.InstalledList.SelectedIndices.Count == 1 && ui.InstalledList.SelectedIndices[0] == 1 && ui.CurrentInstalled != null &&
                            (object)ui.CurrentInstalled == ui.InstalledList.Items[1].Tag && ui.PreviewUp.Enabled;
                        ui.PreviewUp.PerformClick();
                        Settle(50);
                        bool up = ui.InstalledList.SelectedIndices.Count == 1 && ui.InstalledList.SelectedIndices[0] == 0 && !ui.PreviewUp.Enabled;
                        ui.InstalledList.Items[rows - 1].Selected = true;
                        Settle(50);
                        bool downGreyAtEnd = !ui.PreviewDown.Enabled;
                        ui.InstalledList.Items[0].Selected = true;
                        ui.UpdateInstalled();
                        steps = down && up && downGreyAtEnd;
                    }
                    Check(pvPlays && pvStopped && upGreyAtTop && steps, "the preview's buttons: the middle one plays the selected voice (" + pvPlays + ") and stops it (" + pvStopped +
                        "); the arrows select the voice below and above, greyed at the list's ends (" + upGreyAtTop + ", " + steps + ")");
                }
                // Left to finish, the speaker shows again by itself.
                ui.PreviewBox.Text = "Short.";
                ui.ClickSpeaker(0);
                bool ended = WaitWhile(delegate { return ui.PreviewTalking || ui.RowSpeaking(0); }, 120);
                Check(ended, "when the voice has finished, its row shows the speaker again");
                ui.StopPreview();
                ui.PreviewBox.Text = was1;
                ConfigForm.SpeakHow = "--speak";
            }

            // Apply with nothing changed: says so, changes nothing.
            foreach (ListViewItem item in lessac) { item.Checked = false; }
            ui.Speakers.Clear();
            foreach (string id in ids)
            {
                string speaker = Voices.SpeakerOf(id);
                if (speaker == null) { continue; }
                string key = Voices.KeyOf(id);
                ui.Speakers[key] = ui.Speakers.ContainsKey(key) ? ui.Speakers[key] + ", " + speaker : speaker;
            }
            ui.Current = null;
            ui.Apply();
            Check(ui.StatusLabel.Text == "Nothing to change." && !ui.Busy, "Apply with nothing changed says so (" + ui.StatusLabel.Text + ")");
            // Apply changes is greyed out with nothing to apply, and not once a tick differs.
            ui.UpdateApply();
            bool greyed = !ui.ApplyButton.Enabled;
            ListViewItem first = null;
            foreach (ListViewItem item in ui.AddList.Items) { if (!item.Checked) { first = item; break; } }
            if (first != null) { first.Checked = true; }
            ui.UpdateApply();
            bool lit = ui.ApplyButton.Enabled;
            if (first != null) { first.Checked = false; }
            ui.UpdateApply();
            Check(greyed && lit && !ui.ApplyButton.Enabled, "Apply changes: nothing to apply, greyed out " + greyed + "; a voice ticked, lit " + lit + "; unticked again, greyed out " + !ui.ApplyButton.Enabled);

            // Windows' default voice, set from the Voice manager (put back afterwards).
            if (real.Count > 0 && ui.InstalledList.Items.Count > 0)
            {
                string defaultWas = Voices.DefaultTokenId;
                // (Through row 0's dot, unless it is the default already.)
                ui.InstalledList.Items[0].Selected = true;
                ui.UpdateInstalled();
                string token = ui.GetCurrentVoice().Token;
                if (((InstalledRow)ui.InstalledList.Items[0].Tag).IsDefault) { ui.SetDefaultVoice(); } else { ui.ClickDefaultDot(0); }
                string defaultNow = Voices.DefaultTokenId;
                string marked = ui.InstalledList.Items[0].SubItems[ConfigForm.DefaultColumn].Text;
                Check(defaultNow == @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\" + token && marked == "yes",
                    "default voice: " + defaultNow + " (marked '" + marked + "'); " + ui.DefaultLabel.Text);
                Voices.DefaultTokenId = defaultWas;
            }

            // A sample, downloaded as Play sample does.
            string sample = Path.Combine(Path.GetTempPath(), "modernvoices_selftest.mp3");
            try { File.Delete(sample); } catch (Exception) { }
            Catalogue.Download(App.BaseUrl + "/en/en_GB/alba/medium/samples/speaker_0.mp3", sample);
            Check(new FileInfo(sample).Length > 1000, "a voice's sample downloads (" + new FileInfo(sample).Length + " bytes)");
            bool played = false;
            string notPlayed = "";
            try { Sample.Play(sample); Settle(300); Sample.Stop(); played = true; } catch (Exception e) { notPlayed = e.Message; }
            Check(played, "the sample is given to Windows' player without an error (not heard: this test can't listen) " + notPlayed);

            // Apply changes for real, as a person would: a second VCTK speaker ticked (no download: the model
            // is shared) and a voice not yet installed (downloaded, with the bar moving); then both unticked
            // again. The installer does the work; the window shows what it says and the new state.
            if (apply && real.Count > 0)
            {
                List<string> had = new List<string>(ui.Installed);
                string defaultBefore = Voices.DefaultTokenId;
                Voices.DefaultTokenId = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\TTS_MS_EN-GB_HAZEL_11.0";      // (one of Windows' own)
                ui.ShowPage(3);
                Settle(100);
                vctk.Selected = true;
                ui.UpdateSelection();
                List<string> tickedNow = TickedSpeakers(ui);
                int extraIndex = 0;
                while (extraIndex < ui.SpeakerList.Items.Count - 1 && tickedNow.Contains(Convert.ToString(ui.SpeakerList.Items[extraIndex]))) { extraIndex++; }
                string extra = "en_GB-vctk-medium#" + Convert.ToString(ui.SpeakerList.Items[extraIndex]);
                ui.SpeakerList.SetItemChecked(extraIndex, true);
                ListViewItem alan = Find(ui, "en_GB-alan-medium");
                bool download = alan != null && !alan.Checked;
                if (download) { alan.Checked = true; }
                string alanFolder = Path.Combine(App.VoiceRoot, "en_GB-alan-medium");
                int more = download ? 2 : 1;
                // A gender chosen in the Voice manager is kept when the installer registers the voices again.
                string gendered = had[0];
                string genderWas = Voices.Gender(gendered);
                string genderChosen = genderWas == "Male" ? "Female" : "Male";
                ui.ShowPage(0);
                Settle(50);
                ui.SelectInstalledId(gendered);
                ui.SetGender(genderChosen);
                ui.ShowPage(3);
                Settle(50);
                ui.UpdateApply();
                Check(ui.ApplyButton.Enabled, "a second speaker and another voice ticked: Apply changes is lit (" + ui.SizeLabel.Text + ")");
                ui.Apply();
                Check(ui.Busy && ui.Progress.Visible && !ui.CloseButton.Enabled, "Apply changes: the installer is started, the window waits (progress shown, Close greyed out)");
                bool finished = WaitWhile(delegate { return ui.Busy; }, 1200);
                List<string> after = Voices.InstalledIds();
                Note("apply (add " + extra + (download ? " and en_GB-alan-medium" : "") + "): " + ui.ApplyLines.Count + " lines from the installer; status: " + ui.StatusLabel.Text);
                foreach (string line in ui.ApplyLines) { if (!line.StartsWith("##progress", StringComparison.Ordinal)) { Note("    | " + line); } }
                Check(finished && after.Count == had.Count + more && after.Contains(extra) && ui.StatusLabel.Text.StartsWith("Done", StringComparison.Ordinal),
                    "Apply changes adds them: " + after.Count + " voices installed, every one tested");
                Check(Voices.Gender(gendered) == genderChosen, "the gender chosen for " + gendered + " (" + genderChosen + ", was '" + genderWas +
                    "') is still Windows' after the installer registered the voices again ('" + Voices.Gender(gendered) + "')");
                if (download)
                {
                    Check(after.Contains("en_GB-alan-medium") && File.Exists(Path.Combine(alanFolder, "model.onnx")) && ui.ProgressSeen >= 90,
                        "the new voice was downloaded, with the bar moving (it reached " + ui.ProgressSeen + "%)");
                }
                Check(Voices.DefaultToken == Voices.TokenName(after[0]) && ui.InstalledList.Items[0].SubItems[ConfigForm.DefaultColumn].Text == "yes",
                    "Windows' default was one of its own voices: the first voice of the list is now the default (" + ui.DefaultLabel.Text + ")");
                Note("after apply: page " + ui.PageIndex + ", Apply changes lit " + ui.ApplyButton.Enabled + ", Close " + ui.CloseButton.Enabled + ", progress shown " + ui.Progress.Visible +
                    "; ticked: " + string.Join(", ", ui.PickedIds().ToArray()) + "; installed: " + string.Join(", ", ui.Installed.ToArray()));
                Check(ui.InstalledList.Items.Count == after.Count && ui.PageIndex == 0 && !ui.ApplyButton.Enabled && ui.CloseButton.Enabled && !ui.Progress.Visible,
                    "afterwards the Voice manager shows them (" + ui.InstalledList.Items.Count + " rows), with nothing left to apply");
                // And "neither": none given, even where the installer knows one.
                ui.ShowPage(0);
                Settle(50);
                ui.SelectInstalledId(gendered);
                ui.SetGender("");
                ui.ShowPage(3);
                Settle(50);
                ui.SpeakerList.SetItemChecked(extraIndex, false);
                if (download) { alan.Checked = false; }
                ui.Apply();
                finished = WaitWhile(delegate { return ui.Busy; }, 1200);
                after = Voices.InstalledIds();
                Note("apply (remove them again): " + ui.ApplyLines.Count + " lines from the installer; status: " + ui.StatusLabel.Text);
                Check(finished && after.Count == had.Count && !after.Contains(extra) && !after.Contains("en_GB-alan-medium") && ui.StatusLabel.Text.StartsWith("Done", StringComparison.Ordinal),
                    "Apply changes removes them again: " + after.Count + " voices installed");
                Check(Voices.Gender(gendered) == "", "a voice given neither gender has none after the installer registered the voices again ('" + Voices.Gender(gendered) + "')");
                ForgetGender(gendered, genderWas);
                if (download) { Check(!Directory.Exists(alanFolder), "the removed voice's files are gone"); }
                Check(Voices.DefaultToken == Voices.TokenName(after[0]), "the default voice was one of those removed: the first voice left is the default now (" + ui.DefaultLabel.Text + ")");
                // A Modern Voice that is the default stays so when voices are added.
                Voices.DefaultTokenId = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\" + Voices.TokenName(after[after.Count - 1]);
                ui.ShowPage(3);
                Settle(50);
                ui.SpeakerList.SetItemChecked(extraIndex, true);
                ui.Apply();
                finished = WaitWhile(delegate { return ui.Busy; }, 1200);
                Check(finished && Voices.InstalledIds().Count == had.Count + 1 && Voices.DefaultToken == Voices.TokenName(after[after.Count - 1]),
                    "a Modern Voice that is Windows' default stays the default when a voice is added (" + ui.DefaultLabel.Text + ")");
                // Remove voice (the Voice manager's right-click menu): asked first; No changes nothing; Yes
                // uninstalls that speaker only, and a tick waiting on Add or remove voices stays waiting.
                bool pendingTick = alan != null && !alan.Checked;
                if (pendingTick) { alan.Checked = true; }
                ui.ShowPage(0);
                Settle(50);
                ui.SelectInstalledId(extra);
                ui.UpdateVoiceMenu();
                bool offered = ui.MenuRemove.Enabled && ui.MenuRemove.Text == "Remove voice";
                string askedAbout = null;
                ui.AskRemove = delegate(string id) { askedAbout = id; return false; };
                ui.MenuRemove.PerformClick();
                Settle(200);
                bool keptOnNo = askedAbout == extra && !ui.Busy && Voices.InstalledIds().Contains(extra);
                Check(offered && keptOnNo, "Remove voice is on the right-click menu; it asks about " + (askedAbout ?? "nothing") + "; No changes nothing");
                using (Form ask = ui.RemoveWindow())
                {
                    Control askYes = ask.Controls["yes"], askNo = ask.Controls["no"];
                    Check(ask.Controls["words"].Text == "Uninstall selected speaker?" && askYes != null && askYes.Text == "Yes" && askNo != null && askNo.Text == "No" &&
                        ask.AcceptButton == askNo && ask.CancelButton == askNo, "its question: \"Uninstall selected speaker?\" with Yes and No (Enter and Esc: No)");
                    ask.Show(); Settle(200);
                    if (pictures)
                    {
                        using (Bitmap shot = new Bitmap(ask.Width, ask.Height))
                        {
                            ask.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                            shot.Save(Path.Combine(folder, "remove-question.png"), ImageFormat.Png);
                        }
                    }
                    ask.Close();
                }
                ui.AskRemove = delegate(string id) { return true; };
                ui.MenuRemove.PerformClick();
                Settle(200);
                bool removing = ui.Busy;
                finished = WaitWhile(delegate { return ui.Busy; }, 1200);
                ui.AskRemove = null;
                List<string> left = Voices.InstalledIds();
                Note("remove voice: " + ui.ApplyLines.Count + " lines from the installer; status: " + ui.StatusLabel.Text + "; ticked now: " + string.Join(", ", ui.PickedIds().ToArray()));
                Check(removing && finished && left.Count == had.Count && !left.Contains(extra) && !left.Contains("en_GB-alan-medium") && ui.StatusLabel.Text.StartsWith("Done", StringComparison.Ordinal),
                    "Yes: " + extra + " is uninstalled, and nothing else changes (" + left.Count + " voices installed)");
                ui.ShowPage(3);
                Settle(50);
                vctk.Selected = true;
                ui.UpdateSelection();
                Settle(50);
                bool speakerUnticked = !ui.SpeakerList.GetItemChecked(extraIndex) && !ui.PickedIds().Contains(extra);
                bool stillWaiting = !pendingTick || (alan.Checked && ui.PickedIds().Contains("en_GB-alan-medium") && ui.ApplyButton.Enabled);
                Check(speakerUnticked && stillWaiting, "on Add or remove voices the removed speaker is unticked (" + speakerUnticked + "), and the tick that was waiting still waits, Apply changes lit (" + stillWaiting + ")");
                if (pendingTick) { alan.Checked = false; }
                ui.UpdateApply();
                Check(!ui.ApplyButton.Enabled && Voices.InstalledIds().Count == had.Count, "and the voices are as they were again");
                Check(Elevated.Ready, "the administrator's part was started once and is still there (nothing asks twice)");
                Voices.DefaultTokenId = defaultBefore;
            }
            ui.StopTimers();
            ui.Close();
            ui.Dispose();
        }

        // The Voice manager's columns, sorting both lists, the column order kept, the right-click menu and a
        // voice's gender (set through the administrator's part, as a person would; put back afterwards).
        static void ListsAndGender(ConfigForm ui, string folder, bool pictures)
        {
            ui.ShowPage(0);
            Settle(50);
            ListView list = ui.InstalledList;
            List<string> names = new List<string>();
            foreach (ColumnHeader column in list.Columns) { names.Add(column.Text); }
            Check(string.Join("|", names.ToArray()) == "|Voice|Speaker|Nickname|Gender|Accent|Default|Size" && list.AllowColumnReorder && list.OwnerDraw,
                "the Voice manager's columns: the speakers, " + string.Join(", ", names.ToArray()).TrimStart(',', ' ') + " (they can be dragged into another order: " + list.AllowColumnReorder +
                "; drawn by the program, light or dark: " + list.OwnerDraw + ")");
            bool cellsRight = list.Items.Count > 0;
            foreach (ListViewItem item in list.Items)
            {
                InstalledRow row = (InstalledRow)item.Tag;
                string id = Voices.IdOf(row.Key, row.Speaker);
                if (row.Entry != null && item.SubItems[ConfigForm.AccentColumn].Text != row.Entry.Accent) { cellsRight = false; }
                if (item.SubItems[ConfigForm.GenderColumn].Text != Voices.Gender(id)) { cellsRight = false; }
            }
            Check(cellsRight, "each row's accent is the catalogue's, as Add or remove voices shows it, and its gender is the one Windows has now (" +
                (list.Items.Count > 0 ? list.Items[0].SubItems[ConfigForm.AccentColumn].Text + ", '" + list.Items[0].SubItems[ConfigForm.GenderColumn].Text + "'" : "") + ")");

            // A gender: set and cleared through the administrator's part, for 64- and 32-bit programs, and kept.
            list.Items[0].Selected = true;
            ui.UpdateInstalled();
            CurrentVoice voice = ui.GetCurrentVoice();
            string was = Voices.Gender(voice.Id);
            string wanted = was == "Female" ? "Male" : "Female";
            ui.SetGender(wanted);
            string now = Voices.Gender(voice.Id), now32 = Gender32(voice.Token), kept = KeptGender(voice.Id);
            string cell = ui.InstalledList.SelectedItems.Count > 0 ? ui.InstalledList.SelectedItems[0].SubItems[ConfigForm.GenderColumn].Text : "(none selected)";
            Check(now == wanted && (now32 == null || now32 == wanted) && kept == wanted && cell == wanted,
                "gender: " + voice.Voice + " set to " + wanted + ": Windows has '" + now + "' (32-bit: '" + now32 + "'), kept '" + kept + "', the list shows '" + cell + "'");
            ui.UpdateVoiceMenu();
            bool menuTicks = (wanted == "Female" ? ui.MenuFemale.Checked && !ui.MenuMale.Checked : ui.MenuMale.Checked && !ui.MenuFemale.Checked);
            ui.SetGender("");
            now = Voices.Gender(voice.Id); now32 = Gender32(voice.Token); kept = KeptGender(voice.Id);
            ui.UpdateVoiceMenu();
            Check(now == "" && (now32 == null || now32 == "") && kept == "" && menuTicks && !ui.MenuFemale.Checked && !ui.MenuMale.Checked,
                "gender cleared: Windows has none (32-bit: '" + now32 + "'), kept as '' (so the installer gives it none); the menu ticked the one set (" + menuTicks + "), and now neither");
            ForgetGender(voice.Id, was);
            Check(Voices.Gender(voice.Id) == was && KeptGender(voice.Id) == null, "and put back as it was ('" + was + "'), with no choice kept");

            // The right-click menu: its five choices (Remove voice after a line), the selected voice's state ticked.
            ui.UpdateVoiceMenu();
            List<string> offered = new List<string>();
            foreach (ToolStripItem item in ui.VoiceMenu.Items) { offered.Add(item.Text); }
            bool isDefault = string.Equals(Voices.DefaultToken, voice.Token, StringComparison.OrdinalIgnoreCase);
            Check(string.Join("|", offered.ToArray()) == "Set nickname|Set gender|Override defaults|Make default voice|Open file location||Remove voice" &&
                ui.MenuGender.DropDownItems.Count == 2 && ui.MenuDefault.Checked == isDefault && ui.MenuDefault.Enabled == !isDefault && ui.MenuOverride.Checked == ui.OwnBox.Checked,
                "the right-click menu offers " + string.Join(", ", offered.ToArray()) + " (Female and Male under Set gender); default ticked " + ui.MenuDefault.Checked);
            bool ownWas = ui.OwnBox.Checked;
            ui.MenuOverride.PerformClick();
            bool flipped = ui.OwnBox.Checked != ownWas && ui.OwnPausesShown == ui.OwnBox.Checked;
            ui.MenuOverride.PerformClick();
            ui.SaveSettings();
            ui.StopTimers();
            Check(flipped && ui.OwnBox.Checked == ownWas, "the menu's Override defaults ticks and unticks the override box (" + flipped + ")");
            ui.MenuNickname.PerformClick();
            Settle(100);
            bool typing = ui.NickEditing && ui.NickBox.Visible && (ui.NickBox.Focused || !ui.ContainsFocus);
            ui.EndNickEdit(false);
            Check(typing, "the menu's Set nickname opens the nickname cell for typing (" + typing + ")");
            // Open file location: the selected voice's folder (File Explorer is not opened by the test).
            ConfigForm.OpenFolders = false;
            ui.UpdateVoiceMenu();
            ui.MenuFolder.PerformClick();
            ConfigForm.OpenFolders = true;
            Check(ui.MenuFolder.Enabled && ui.FolderOpened == ui.CurrentInstalled.Dir && Directory.Exists(ui.FolderOpened),
                "the menu's Open file location opens the voice's folder (" + ui.FolderOpened + ")");
            if (pictures)
            {
                foreach (string look in new string[] { "light", "dark" })
                {
                    try
                    {
                        Theme.Override = look;
                        ui.ApplyTheme();
                        ui.UpdateVoiceMenu();
                        ui.VoiceMenu.Show(list, new Point(Math.Min(list.Width / 3, 200), 30));
                        ui.MenuGender.ShowDropDown();
                        Settle(200);
                        SaveControl(ui.VoiceMenu, Path.Combine(folder, "voice-menu-" + look + ".png"));
                        SaveControl(ui.MenuGender.DropDown, Path.Combine(folder, "voice-menu-gender-" + look + ".png"));
                    }
                    catch (Exception e) { Note("(no picture of the right-click menu, " + look + ": " + e.Message + ")"); }
                    finally { ui.VoiceMenu.Close(); }
                }
                Theme.Override = null;
                ui.ApplyTheme();
            }

            // (Pictures from here on: the window at its usual size, dark, each tab at its top.)
            Rectangle boundsWere = ui.Bounds;
            if (pictures)
            {
                Theme.Override = "dark";
                ui.ApplyTheme();
                ui.Bounds = ConfigForm.WindowBounds(ConfigForm.ScreenScale());
                ui.Pages[0].AutoScrollPosition = Point.Empty;
                Settle(100);
            }

            // Sorting the Voice manager: by gender, then the other way, by size as numbers; each kept for next time.
            ui.SortInstalled(ConfigForm.GenderColumn);
            bool up = Sorted(list, ConfigForm.GenderColumn, false);
            string keptUp = ListLayout.Get("VoiceSort");
            ui.SortInstalled(ConfigForm.GenderColumn);
            bool down = Sorted(list, ConfigForm.GenderColumn, true);
            Check(up && down && keptUp == "Gender|up" && ListLayout.Get("VoiceSort") == "Gender|down",
                "the Voice manager sorts by Gender A to Z (" + up + "), clicked again Z to A (" + down + "); kept as '" + ListLayout.Get("VoiceSort") + "'");
            bool everyRowNamed = true;
            foreach (ListViewItem item in list.Items) { if (item.SubItems[ConfigForm.VoiceColumn].Text.Length == 0) { everyRowNamed = false; } }
            ui.SortInstalled(ConfigForm.SizeColumn);
            bool bySize = Sorted(list, ConfigForm.SizeColumn, false);
            Check(bySize && everyRowNamed, "sorted by Size the sizes go up as numbers (" + bySize + "); sorted by anything but the voice, every row names its voice (" + everyRowNamed + ")");
            if (pictures) { ui.Picture(Path.Combine(folder, "voice-manager-sorted.png")); }
            ui.SortInstalledAsListed();
            bool grouped = true;
            foreach (ListViewItem item in list.Items)
            {
                InstalledRow named = (InstalledRow)item.Tag;
                if (item.SubItems[ConfigForm.VoiceColumn].Text != named.Voice || named.First != (item.SubItems[ConfigForm.SizeColumn].Text.Length > 0) ||
                    (named.Speaker == null && item.SubItems[ConfigForm.SpeakerColumn].Text.Length > 0)) { grouped = false; }
            }
            Check(grouped && ListLayout.Get("VoiceSort") == "", "as installed again, every row names its voice, a voice of several speakers shows its size once, one speaker's Speaker cell is empty (" + grouped + ")");

            // The column order: as it was left last time (Nickname dragged to the left, after the speakers),
            // the last one filling the row.
            ListLayout.Set("VoiceColumns", "Nickname|Voice|Speaker|Gender|Accent|Default|Size");
            ui.RestoreColumnOrder();
            ui.FillLastColumn(list);
            bool nickFirst = list.Columns[ConfigForm.IconColumn].DisplayIndex == 0 && list.Columns[ConfigForm.NickColumn].DisplayIndex == 1 &&
                list.Columns[ConfigForm.VoiceColumn].DisplayIndex == 2;
            if (pictures) { ui.Picture(Path.Combine(folder, "voice-manager-nickname-first.png")); }
            if (pictures)
            {
                // (The nickname cell open for typing, as it looks.)
                ui.BeginNickEdit();
                Settle(150);
                ui.Picture(Path.Combine(folder, "voice-manager-typing-nickname.png"));
                ui.EndNickEdit(false);
            }
            ListLayout.Set("VoiceColumns", string.Join("|", names.ToArray()));
            ui.RestoreColumnOrder();
            ui.FillLastColumn(list);
            bool back = true;
            for (int i = 0; i < list.Columns.Count; i++) { if (list.Columns[i].DisplayIndex != i) { back = false; } }
            // An order kept by 0.18.15 or before (Folder, On disk) is let go: the columns stay as made.
            ListLayout.Set("VoiceColumns", "Nickname|Voice|Speaker|Accent|Gender|On disk|Windows default|Folder");
            ui.RestoreColumnOrder();
            bool oldIgnored = true;
            for (int i = 0; i < list.Columns.Count; i++) { if (list.Columns[i].DisplayIndex != i) { oldIgnored = false; } }
            ListLayout.Set("VoiceColumns", string.Join("|", names.ToArray()));
            Check(nickFirst && back && oldIgnored, "the columns come up in the order they were left in: Nickname first after the speakers (" + nickFirst + "), and back again (" + back +
                "); an order kept by an older version is let go (" + oldIgnored + ")");

            // Add or remove voices: sorted by download size, then the other way; ticks and the "Show" choice untouched.
            ui.ShowPage(3);
            Settle(50);
            int tickedBefore = 0, shownBefore = ui.AddList.Items.Count;
            foreach (ListViewItem item in ui.VoiceItems) { if (item.Checked) { tickedBefore++; } }
            ui.SortAdd(4);
            bool addUp = AddSorted(ui.AddList, false);
            ui.SortAdd(4);
            bool addDown = AddSorted(ui.AddList, true);
            int tickedAfter = 0;
            foreach (ListViewItem item in ui.VoiceItems) { if (item.Checked) { tickedAfter++; } }
            ui.ApplyVoiceFilter();      // (refilled, as a change of the "Show" box does: still sorted)
            bool keptSorted = AddSorted(ui.AddList, true);
            Check(addUp && addDown && keptSorted && tickedAfter == tickedBefore && ui.AddList.Items.Count == shownBefore && ListLayout.Get("AddSort") == "Download|down",
                "Add or remove voices sorts by Download as numbers, up (" + addUp + ") and down (" + addDown + "), still sorted after the list is refilled (" + keptSorted +
                "); " + tickedAfter + " ticked before and after, " + ui.AddList.Items.Count + " shown");
            if (pictures)
            {
                ui.Pages[3].AutoScrollPosition = Point.Empty;
                ui.SortAdd(2);      // (by accent: a column in view, so its arrow shows)
                Settle(100);
                ui.Picture(Path.Combine(folder, "add-sorted.png"));
                Theme.Override = null;
                ui.ApplyTheme();
                ui.Bounds = boundsWere;
            }
            ui.SortAddAsListed();
            ui.ShowPage(0);
            Settle(50);
            ui.SelectInstalledId(voice.Id);
        }
        static bool Sorted(ListView list, int column, bool down)
        {
            for (int i = 1; i < list.Items.Count; i++)
            {
                InstalledRow a = (InstalledRow)list.Items[i - 1].Tag, b = (InstalledRow)list.Items[i].Tag;
                int c = column == ConfigForm.SizeColumn ? a.SizeMb.CompareTo(b.SizeMb) : string.Compare(a.Gender, b.Gender, StringComparison.CurrentCultureIgnoreCase);
                if (down ? c < 0 : c > 0) { return false; }
            }
            return true;
        }
        static bool AddSorted(ListView list, bool down)
        {
            for (int i = 1; i < list.Items.Count; i++)
            {
                int c = ((Entry)list.Items[i - 1].Tag).SizeMb.CompareTo(((Entry)list.Items[i].Tag).SizeMb);
                if (down ? c < 0 : c > 0) { return false; }
            }
            return true;
        }
        // The gender the 32-bit programs' token has (null: no such token).
        static string Gender32(string token)
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Speech\Voices\Tokens\" + token + @"\Attributes"))
            {
                return key == null ? null : Voices.NormalGender(key.GetValue("Gender") as string);
            }
        }
        // The choice kept for the installer (null: none).
        static string KeptGender(string id)
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Modern Voices\Genders"))
            {
                return key == null ? null : key.GetValue(id) as string;
            }
        }
        // A voice's gender put back as it was before the test, with no choice kept (the test runs as an administrator).
        static void ForgetGender(string id, string was)
        {
            try
            {
                Voices.SetGender(id, was);
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Modern Voices\Genders", true)) { if (key != null) { key.DeleteValue(id, false); } }
            }
            catch (Exception e) { Note("(the test's gender was not put back: " + e.Message + ")"); }
        }
        static void SaveControl(Control control, string file)
        {
            using (Bitmap shot = new Bitmap(Math.Max(1, control.Width), Math.Max(1, control.Height)))
            {
                control.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                shot.Save(file, ImageFormat.Png);
            }
        }

        // Pictures of the window's tabs: as it opens, dark, and made small.
        static void Pictures(ConfigForm ui, string folder)
        {
            string[][] shapes = { new string[] { "open", "0", "0", "light" }, new string[] { "dark", "0", "0", "dark" }, new string[] { "small", "640", "440", "light" } };
            int page = ui.PageIndex;
            foreach (string[] shape in shapes)
            {
                if (shape[1] != "0") { ui.Size = new Size(int.Parse(shape[1]), int.Parse(shape[2])); }
                Theme.Override = shape[3];
                ui.ApplyTheme();
                for (int i = 0; i < ui.Pages.Count; i++)
                {
                    ui.ShowPage(i);
                    Settle(200);
                    ui.Picture(Path.Combine(folder, shape[0] + "-" + (i + 1) + ".png"));
                    // The dark ones again, scrolled to the foot of a tab that doesn't fit (the Voice manager's with
                    // the override sliders showing).
                    if (shape[0] != "dark") { continue; }
                    bool peeked = i == 0 && !ui.OwnPausesShown;
                    if (peeked) { ui.PeekOwnPauses(true); Settle(100); }
                    if (ui.Pages[i].DisplayRectangle.Height > ui.Pages[i].ClientSize.Height)
                    {
                        ui.Pages[i].AutoScrollPosition = new Point(0, 20000);
                        Settle(200);
                        ui.Picture(Path.Combine(folder, shape[0] + "-" + (i + 1) + "-lower.png"));
                        ui.Pages[i].AutoScrollPosition = new Point(0, 0);
                    }
                    if (peeked) { ui.PeekOwnPauses(false); }
                    Settle(100);
                }
            }
            Theme.Override = null;
            ui.ApplyTheme();
            ui.ShowPage(page);
            Note("pictures of the window: " + folder);
        }
    }
}
