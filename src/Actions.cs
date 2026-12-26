using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace FluxDeck
{
    internal static class Actions
    {
        internal static string Validate(string kind, string target)
        {
            string path;
            ushort[] keys;
            return Check(kind, target, out path, out keys);
        }

        private static string Check(string kind, string target, out string path, out ushort[] keys)
        {
            path = null;
            keys = null;
            target = target ?? "";
            foreach (char ch in target)
                if (char.IsControl(ch)) return "Use a single line without control characters.";
            target = target.Trim();
            switch (kind)
            {
                case "none": case "mic": case "mute": case "louder": case "quieter":
                case "sound": case "mixer": case "spotify":
                    return null;
                case "play": keys = new ushort[] { 0xB3 }; return null;
                case "prev": keys = new ushort[] { 0xB1 }; return null;
                case "next": keys = new ushort[] { 0xB0 }; return null;
                case "key":
                    keys = Parse(target);
                    return keys == null ? "Choose one key or a shortcut such as Ctrl+Shift+F8." : null;
                case "web":
                    Uri url;
                    if (!Uri.TryCreate(target, UriKind.Absolute, out url) ||
                        (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp) ||
                        url.Host.Length == 0 || !url.IsWellFormedOriginalString())
                        return "Enter a full address starting with https:// or http://.";
                    path = url.AbsoluteUri;
                    return null;
                case "app": case "folder":
                    try
                    {
                        if (target.Length > 1 && target[0] == '"' && target[target.Length-1] == '"')
                            target = target.Substring(1, target.Length-2);
                        string p = Environment.ExpandEnvironmentVariables(target).Replace('/', '\\');
                        if (p.Length < 3 || p[1] != ':' || p[2] != '\\' || p.IndexOf(':', 2) != -1)
                            return "Choose a full path on a local drive.";
                        path = Path.GetFullPath(p);
                        if (new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                            return "Choose a local drive.";
                        if (kind == "folder")
                            return Directory.Exists(path) ? null : "Choose an existing folder.";
                        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                            !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                            return "Choose an .exe or a trusted .lnk shortcut.";
                        return File.Exists(path) ? null : "The app or shortcut could not be found.";
                    }
                    catch (Exception) { return "Check the path and try again."; }
                default: return "Choose a supported action.";
            }
        }

        internal static string Run(string kind, string target)
        {
            try
            {
                string path;
                ushort[] keys;
                string error = Check(kind, target, out path, out keys);
                if (error != null) return error;
                if (keys != null) return Send(keys);
                switch (kind)
                {
                    case "none": return null;
                    case "mic": return Audio.Toggle(true) ? null : "Check the default microphone.";
                    case "mute": return Audio.Toggle(false) ? null : "Check the default output.";
                    case "louder": case "quieter":
                        return Audio.ChangeVolume(kind == "louder" ? 5 : -5) ? null : "Check the default output.";
                    case "sound": path = "ms-settings:sound"; break;
                    case "mixer": path = "ms-settings:apps-volume"; break;
                    case "spotify": path = @"shell:AppsFolder\SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"; break;
                }
                var start = new ProcessStartInfo(path) { UseShellExecute = true, ErrorDialog = false };
                if (kind == "spotify")
                    start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), path) { UseShellExecute = false };
                if (kind == "app" && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    start.UseShellExecute = false;
                    start.WorkingDirectory = Path.GetDirectoryName(path);
                }
                using (Process process = Process.Start(start)) { }
                return null;
            }
            catch (Exception e) { return "Action failed. " + e.Message; }
        }

        // The same names drive keyboard capture, validation and playback.
        private static readonly Dictionary<ushort, string> Names = new Dictionary<ushort, string>();
        private static readonly Dictionary<string, ushort> Codes =
            new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);

        static Actions()
        {
            Add(0x08, "Backspace Tab");
            Add(0x0C, "Clear Enter");
            Add(0x13, "Pause CapsLock");
            Add(0x1B, "Esc");
            Add(0x20, "Space PageUp PageDown End Home Left Up Right Down");
            Add(0x2C, "PrintScreen Insert Delete");
            Add(0x30, "0 1 2 3 4 5 6 7 8 9");
            Add(0x41, "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z");
            Add(0x5D, "Menu");
            Add(0x60, "NumPad0 NumPad1 NumPad2 NumPad3 NumPad4 NumPad5 NumPad6 NumPad7 NumPad8 NumPad9");
            Add(0x6A, "Multiply Add Separator Subtract Decimal Divide");
            Add(0x70, "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24");
            Add(0x90, "NumLock ScrollLock");
            Add(0xA6, "BrowserBack BrowserForward BrowserRefresh BrowserStop BrowserSearch BrowserFavorites BrowserHome");
            Add(0xAD, "VolumeMute VolumeDown VolumeUp MediaNextTrack MediaPreviousTrack MediaStop MediaPlayPause");
            Add(0xBA, "Semicolon Plus Comma Minus Period Slash Backtick");
            Add(0xDB, "OpenBracket Backslash CloseBracket Quote");
            Add(0xE2, "Oem102");
            Codes["Escape"] = 0x1B;
            Codes["Return"] = 0x0D;
            Codes["Del"] = 0x2E;
            Codes["PgUp"] = 0x21;
            Codes["PgDn"] = 0x22;
        }

        private static void Add(ushort code, string names)
        {
            foreach (string name in names.Split(' '))
            {
                Names.Add(code, name);
                Codes.Add(name, code++);
            }
        }

        internal static string Chord(Key key, ModifierKeys modifiers)
        {
            string name;
            if (((int)modifiers & ~15) != 0 ||
                !Names.TryGetValue((ushort)KeyInterop.VirtualKeyFromKey(key), out name)) return null;
            return ((modifiers & ModifierKeys.Windows) != 0 ? "Win+" : "") +
                   ((modifiers & ModifierKeys.Control) != 0 ? "Ctrl+" : "") +
                   ((modifiers & ModifierKeys.Alt) != 0 ? "Alt+" : "") +
                   ((modifiers & ModifierKeys.Shift) != 0 ? "Shift+" : "") + name;
        }

        private static ushort[] Parse(string chord)
        {
            if (chord.Length > 80) return null;
            var parts = chord.Split('+');
            if (parts.Length > 5) return null;
            var keys = new ushort[parts.Length];
            for (int i = 0; i < parts.Length - 1; i++)
            {
                ushort code;
                switch (parts[i].Trim().ToUpperInvariant())
                {
                    case "WIN": case "WINDOWS": code = 0x5B; break;
                    case "CTRL": case "CONTROL": code = 0x11; break;
                    case "ALT": code = 0x12; break;
                    case "SHIFT": code = 0x10; break;
                    default: return null;
                }
                if (Array.IndexOf(keys, code) >= 0) return null;
                keys[i] = code;
            }
            int last = parts.Length - 1;
            return Codes.TryGetValue(parts[last].Trim(), out keys[last]) ? keys : null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort VirtualKey, Scan;
            public uint Flags, Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public KeyboardInput Keyboard;
            public uint Padding1, Padding2; // The native INPUT union also fits MOUSEINPUT.
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, [In] Input[] inputs, int size);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        private static Input[] Sequence(ushort[] keys)
        {
            var events = new Input[keys.Length * 2];
            for (int i = 0; i < keys.Length; i++)
            {
                ushort k = keys[i];
                bool extended = (k >= 0x21 && k <= 0x28) || (k >= 0x2C && k <= 0x2E) ||
                    k == 0x5B || k == 0x5D || k == 0x6F || k == 0x90 || (k >= 0xA6 && k <= 0xB3);
                Input ev = new Input { Type = 1 };
                ev.Keyboard.VirtualKey = k;
                ev.Keyboard.Flags = extended ? 1u : 0u;
                events[i] = ev;
                ev.Keyboard.Flags |= 2u; // Release in reverse order.
                events[events.Length - 1 - i] = ev;
            }
            return events;
        }

        private static string Send(ushort[] keys)
        {
            // Avoid adding an unintended modifier or releasing a physically held key.
            foreach (int vk in new int[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, keys[keys.Length-1] })
                if (GetAsyncKeyState(vk) < 0) return "Release held keyboard keys and try again.";
            Input[] events = Sequence(keys);
            int size = Marshal.SizeOf(typeof(Input));
            int count = (int)SendInput((uint)events.Length, events, size);
            if (count == events.Length) return null;
            // Recover only the down events still outstanding after a partial send.
            int outstanding = Math.Min(count, events.Length - count);
            if (outstanding > 0)
            {
                var releases = new Input[outstanding];
                Array.Copy(events, events.Length - outstanding, releases, 0, outstanding);
                SendInput((uint)outstanding, releases, size);
            }
            return "Windows blocked the shortcut. Check the active app.";
        }
    }
}
