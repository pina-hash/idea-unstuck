using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IdeaUnstuck.Core
{
    // The IDEA Armory card (docs/research/armory-card-2026-12.md). Everything in this file is
    // pure: no file, registry, pipe or SOLIDWORKS call, so it runs and is tested on Linux too
    // (tools/ArmoryCheck). The Windows half is IdeaUnstuck.AddIn/ArmoryLink.cs.
    //
    // Facts mirrored from pina-hash/idea-armory, read 2026-12-07:
    //  * settings: %LOCALAPPDATA%\IDEA Armory\settings.json, "vaultRoot", default C:\IDEA\Armory
    //    (src/Armory.Agent/AgentSettings.cs, docs/agent/INSTALL.md).
    //  * a file the server has is read-only on disk unless THIS computer has it checked out
    //    (docs/agent/ENGINE.md, "The read-only rule").
    //  * the right-click items run "<app>\ArmoryShell.exe" <verb> "<path>", registered by the running
    //    Armory under HKCU\Software\Classes\IDEAArmory.Menu (docs/agent/EXPLORER.md 1.1).
    //  * the pipe and its line: \\.\pipe\IDEA-Armory-Agent-<user SID>-shell,
    //    "1<TAB>verb<TAB>path<TAB>tick<LF>" in UTF-8, answer 0x06 taken or 0x15 refused
    //    (docs/agent/EXPLORER.md 1.3, src/Armory.Agent/ShellInbox.cs).
    public static class ArmoryPaths
    {
        public const string DefaultVaultRoot = @"C:\IDEA\Armory";
        public const string ShellExe = "ArmoryShell.exe";
        public const string AppExe = "IdeaArmory.exe";
        /// <summary>Where Armory writes the right-click item's command; the running Armory keeps it current.</summary>
        public const string MenuCommandKey = @"Software\Classes\IDEAArmory.Menu\shell\01checkout\command";

        static string Join(string a, string b) => a.TrimEnd('\\', '/') + "\\" + b;

        public static string SettingsFile(string localAppData) => string.IsNullOrEmpty(localAppData) ? null : Join(Join(localAppData, "IDEA Armory"), "settings.json");

        /// <summary>
        /// The vault root from settings.json text, as Armory's own SettingsStore reads it: a missing,
        /// unreadable or unusable value gives the default.
        /// </summary>
        public static string VaultRootFromSettings(string json)
        {
            var value = MiniJson.TopLevelString(json, "vaultRoot");
            return TryNormalizeVaultRoot(value, out var root) ? root : DefaultVaultRoot;
        }

        static readonly char[] BadNameChars = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        /// <summary>Armory's rule (AgentSettings.TryNormalizeVaultRoot): a local drive folder below the root, at most 120 characters.</summary>
        public static bool TryNormalizeVaultRoot(string candidate, out string root)
        {
            root = null;
            var text = (candidate ?? "").Trim().Replace('/', '\\');
            if (text.Length < 4 || !IsAsciiLetter(text[0]) || text[1] != ':' || text[2] != '\\') return false;
            var segments = text.Substring(3).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return false;
            foreach (var s in segments)
            {
                if (s.IndexOfAny(BadNameChars) >= 0 || s.Any(c => c < ' ') || s.EndsWith(".", StringComparison.Ordinal) || s.EndsWith(" ", StringComparison.Ordinal) || s == "..") return false;
            }
            var normalized = char.ToUpperInvariant(text[0]) + ":\\" + string.Join("\\", segments);
            if (normalized.Length > 120) return false;
            root = normalized;
            return true;
        }

        static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        /// <summary>
        /// The path inside the vault with backslashes ("Robot 2027\Arm\Plate.SLDPRT"), or null when the
        /// file is outside it, is the vault folder itself, or is a name Armory ignores (Armory's
        /// ShellPaths.TryVaultPath: "~$" markers, the hidden ".armory" folder, desktop.ini, Thumbs.db).
        /// </summary>
        public static string RelativePath(string vaultRoot, string fullPath)
        {
            if (string.IsNullOrWhiteSpace(vaultRoot) || string.IsNullOrWhiteSpace(fullPath)) return null;
            var root = vaultRoot.Trim().Replace('/', '\\').TrimEnd('\\');
            var path = fullPath.Trim().Replace('/', '\\');
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) && !path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) path = path.Substring(4);
            if (path.Length <= root.Length + 1 || !path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            var rest = path.Substring(root.Length + 1).TrimEnd('\\');
            if (rest.Length == 0) return null;
            var parts = rest.Split('\\');
            if (parts.Any(p => p.Length == 0 || p == "." || p == ".." || p.Equals(".armory", StringComparison.OrdinalIgnoreCase))) return null;
            var name = parts[parts.Length - 1];
            if (name.StartsWith("~$", StringComparison.Ordinal) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)) return null;
            return rest;
        }

        /// <summary>
        /// The ArmoryShell.exe path in a registered command such as
        /// "C:\Users\a\AppData\Local\IDEAArmory\current\ArmoryShell.exe" checkout "%1", or null.
        /// </summary>
        public static string ShellFromCommand(string command)
        {
            var text = (command ?? "").Trim();
            string exe;
            if (text.StartsWith("\"", StringComparison.Ordinal))
            {
                int end = text.IndexOf('"', 1);
                if (end < 0) return null;
                exe = text.Substring(1, end - 1);
            }
            else
            {
                int space = text.IndexOf(' ');
                exe = space < 0 ? text : text.Substring(0, space);
            }
            exe = exe.Replace('/', '\\');
            if (exe.Length < 4 || !IsAsciiLetter(exe[0]) || exe[1] != ':' || exe[2] != '\\') return null;
            return exe.EndsWith("\\" + ShellExe, StringComparison.OrdinalIgnoreCase) ? exe : null;
        }

        /// <summary>
        /// Where ArmoryShell.exe may be, best first: the command the running Armory registered for
        /// File Explorer (always the copy that is really installed), then the updating install
        /// (%LOCALAPPDATA%\IDEAArmory\current, 0.4.0 and later), then the older per-user install
        /// (%LOCALAPPDATA%\Programs\IDEA Armory). Each once.
        /// </summary>
        public static IReadOnlyList<string> ShellCandidates(string localAppData, string registeredCommand)
        {
            var list = new List<string>();
            void Add(string p) { if (!string.IsNullOrEmpty(p) && !list.Any(x => x.Equals(p, StringComparison.OrdinalIgnoreCase))) list.Add(p); }
            Add(ShellFromCommand(registeredCommand));
            if (!string.IsNullOrEmpty(localAppData))
            {
                Add(Join(Join(Join(localAppData, "IDEAArmory"), "current"), ShellExe));
                Add(Join(Join(Join(localAppData, "Programs"), "IDEA Armory"), ShellExe));
            }
            return list;
        }

        /// <summary>The pipe name (without \\.\pipe\) the real Armory serves for this Windows user.</summary>
        public static string PipeName(string userSid)
        {
            if (string.IsNullOrEmpty(userSid) || userSid.Any(c => c < ' ' || c == '\\')) throw new ArgumentException("A user SID is needed.", nameof(userSid));
            return "IDEA-Armory-Agent-" + userSid + "-shell";
        }

        /// <summary>The server end of the pipe must be Armory itself, so a path never reaches another program.</summary>
        public static bool IsArmoryServer(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath)) return false;
            var p = imagePath.Replace('/', '\\');
            int slash = p.LastIndexOf('\\');
            return (slash < 0 ? p : p.Substring(slash + 1)).Equals(AppExe, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class ArmoryLine
    {
        public const string CheckOut = "checkout", CheckOutAndOpen = "checkoutopen", CheckIn = "checkin", Undo = "undo", Show = "show";
        /// <summary>The verbs this card may send. forcecheckin is a mentor's, and uri is Armory's own.</summary>
        public static readonly IReadOnlyList<string> Verbs = new[] { CheckOut, CheckOutAndOpen, CheckIn, Undo, Show };
        public const byte Ack = 0x06, Refused = 0x15;
        public const int MaxBytes = 100 * 1024, MaxPathLength = 32767;

        /// <summary>ArmoryShell.exe's own rule: 1 to 32,767 characters, no control character, no quote.</summary>
        public static bool IsSendablePath(string path) => !string.IsNullOrEmpty(path) && path.Length <= MaxPathLength && !path.Any(c => c < ' ' || c == '"');

        public static bool IsVerb(string verb) => verb != null && Verbs.Contains(verb);

        /// <summary>"1&lt;TAB&gt;verb&lt;TAB&gt;path&lt;TAB&gt;tick&lt;LF&gt;", exactly as ArmoryShell.exe writes it.</summary>
        public static string Format(string verb, string path, ulong tick)
        {
            if (!IsVerb(verb)) throw new ArgumentException("Unknown verb: " + verb, nameof(verb));
            if (!IsSendablePath(path)) throw new ArgumentException("This path cannot be sent to Armory.", nameof(path));
            return "1\t" + verb + "\t" + path + "\t" + tick.ToString(CultureInfo.InvariantCulture) + "\n";
        }

        public static byte[] Bytes(string verb, string path, ulong tick)
        {
            var bytes = new UTF8Encoding(false).GetBytes(Format(verb, path, tick));
            if (bytes.Length > MaxBytes) throw new ArgumentException("The line is too long for Armory.", nameof(path));
            return bytes;
        }

        /// <summary>Command-line arguments for ArmoryShell.exe: &lt;verb&gt; "&lt;path&gt;".</summary>
        public static string ShellArguments(string verb, string path)
        {
            if (!IsVerb(verb)) throw new ArgumentException("Unknown verb: " + verb, nameof(verb));
            if (!IsSendablePath(path)) throw new ArgumentException("This path cannot be sent to Armory.", nameof(path));
            // A path ending in a backslash would escape the closing quote; ArmoryShell reads a trailing
            // quote as that backslash, so the doubled form is never needed. Files never end in one.
            return verb + " \"" + path + "\"";
        }
    }

    /// <summary>What the pane and the add-in know about the active document and Armory.</summary>
    public sealed class ArmoryFacts
    {
        public string FullPath { get; set; } = "";
        public string FileName { get; set; } = "";
        /// <summary>The path inside the vault, or null when the document is not in it.</summary>
        public string RelativePath { get; set; }
        public bool InVault => !string.IsNullOrEmpty(RelativePath);
        public bool FileExists { get; set; }
        /// <summary>The read-only attribute on disk; null when it could not be read.</summary>
        public bool? ReadOnlyOnDisk { get; set; }
        /// <summary>SOLIDWORKS opened the document read-only (IModelDoc2.IsOpenedReadOnly).</summary>
        public bool OpenedReadOnly { get; set; }
        /// <summary>The document has changes not saved yet (IModelDoc2.GetSaveFlag).</summary>
        public bool Dirty { get; set; }
        /// <summary>ArmoryShell.exe was found, or Armory's pipe is up.</summary>
        public bool ArmoryInstalled { get; set; }
        /// <summary>Armory's pipe answers for this Windows user.</summary>
        public bool ArmoryRunning { get; set; }
    }

    public sealed class ArmoryCardView
    {
        public bool Visible { get; set; }
        public string Headline { get; set; } = "";
        public string Detail { get; set; } = "";
        public string ButtonLabel { get; set; }
        public string ButtonVerb { get; set; }
        public string ButtonTip { get; set; } = "";
        public string Note { get; set; } = "";
        /// <summary>"show" when the small Show in Armory link belongs on the card.</summary>
        public string LinkVerb { get; set; }
        /// <summary>One of: hidden, missing, absent, unknown, read-only, reopen, unsaved, checked-out.</summary>
        public string State { get; set; } = "hidden";
        public string Key => string.Join("|", Visible, State, Headline, Detail, ButtonLabel, ButtonVerb, Note, LinkVerb);
    }

    public static class ArmoryCard
    {
        public const string ShowLabel = "Show in Armory";

        /// <summary>
        /// The card for these facts: one headline in plain words, one main button chosen by the state,
        /// and the small Show in Armory link. Never more than one button.
        /// </summary>
        public static ArmoryCardView Decide(ArmoryFacts f)
        {
            if (f == null || !f.InVault) return new ArmoryCardView();
            var v = new ArmoryCardView { Visible = true };
            if (!f.ArmoryInstalled)
            {
                v.State = "missing";
                v.Headline = "IDEA Armory is not on this computer, so it can't check this file in or out.";
                return v;
            }
            v.LinkVerb = ArmoryLine.Show;
            string running = f.ArmoryRunning ? "" : "IDEA Armory is not running. A button here starts it.";
            if (!f.FileExists)
            {
                v.State = "absent";
                v.Headline = "Armory can't find this file on the disk.";
                v.Detail = "It may have been moved or renamed. Save it again, or ask a TA.";
                v.Note = running;
                return v;
            }
            if (f.ReadOnlyOnDisk == null)
            {
                v.State = "unknown";
                v.Headline = "Armory's file check did not finish.";
                v.Detail = "Open it in Armory to see who has it.";
                v.Note = running;
                return v;
            }
            if (f.ReadOnlyOnDisk == true)
            {
                v.State = "read-only";
                v.Headline = "Read-only. Check out to change it.";
                v.Detail = "You can look and measure. SOLIDWORKS can't save it until it is checked out to you here.";
                v.ButtonLabel = "Check out";
                v.ButtonVerb = ArmoryLine.CheckOutAndOpen;
                v.ButtonTip = "Asks IDEA Armory to check this file out to you on this computer. Armory then makes it editable here, so you can save. If someone else has it, Armory tells you who.";
                v.Note = running;
                return v;
            }
            if (f.OpenedReadOnly)
            {
                v.State = "reopen";
                v.Headline = "Checked out, but SOLIDWORKS still has it read-only.";
                v.Detail = "Armory can make it editable here. Then you can save.";
                v.ButtonLabel = "Make it editable";
                v.ButtonVerb = ArmoryLine.CheckOutAndOpen;
                v.ButtonTip = "Asks IDEA Armory to check it out and open it again in SOLIDWORKS, so SOLIDWORKS can save it.";
                v.Note = running;
                return v;
            }
            v.Headline = "Checked out to you here. You can change it.";
            if (f.Dirty)
            {
                v.State = "unsaved";
                v.Detail = "Save first (Ctrl+S). Then you can check it in.";
                v.Note = running;
                return v;
            }
            v.State = "checked-out";
            v.Detail = "Done changing it? Check it in so your team gets your work.";
            v.ButtonLabel = "Check in";
            v.ButtonVerb = ArmoryLine.CheckIn;
            v.ButtonTip = "Asks IDEA Armory to share your saved file with your team. While the file is open, it stays yours. Armory finishes the check in when you close it.";
            v.Note = string.IsNullOrEmpty(running) ? "Armory finishes the check in when you close the file." : running;
            return v;
        }

        /// <summary>The pane's line after a button, from what the send came to.</summary>
        public static string SentWords(string verb, bool delivered, bool installed)
        {
            if (!installed) return "IDEA Armory is not on this computer.";
            if (!delivered) return "IDEA Armory did not answer. Open IDEA Armory from the Start menu, then try again.";
            switch (verb)
            {
                case ArmoryLine.CheckOutAndOpen: case ArmoryLine.CheckOut: return "Sent to IDEA Armory. Watch for its answer. If you get the file, it becomes editable here.";
                case ArmoryLine.CheckIn: return "Sent to IDEA Armory. It checks the file in when you close it in SOLIDWORKS.";
                case ArmoryLine.Show: return "IDEA Armory is showing this file.";
                default: return "Sent to IDEA Armory.";
            }
        }
    }

    /// <summary>
    /// Just enough JSON to read one top-level string value from Armory's settings.json, with no
    /// dependency (System.Web is not on Linux, System.Text.Json is not in .NET Framework 4.8).
    /// Anything malformed gives null.
    /// </summary>
    public static class MiniJson
    {
        public static string TopLevelString(string json, string name)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                int i = 0;
                if (json.Length > 0 && json[0] == '\uFEFF') i = 1;
                Ws(json, ref i);
                if (i >= json.Length || json[i] != '{') return null;
                i++;
                string found = null;
                Ws(json, ref i);
                if (i < json.Length && json[i] == '}') return null;
                while (true)
                {
                    Ws(json, ref i);
                    var key = Str(json, ref i);
                    Ws(json, ref i);
                    if (i >= json.Length || json[i] != ':') return null;
                    i++;
                    Ws(json, ref i);
                    if (i < json.Length && json[i] == '"')
                    {
                        var value = Str(json, ref i);
                        if (key == name) found = value;
                    }
                    else
                    {
                        Skip(json, ref i);
                        if (key == name) found = null;
                    }
                    Ws(json, ref i);
                    if (i >= json.Length) return null;
                    if (json[i] == ',') { i++; continue; }
                    if (json[i] == '}') return found;
                    return null;
                }
            }
            catch (FormatException) { return null; }
        }

        static void Ws(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++; }

        static string Str(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') throw new FormatException();
            i++;
            var b = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException();
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c < ' ') throw new FormatException();
                if (c != '\\') { b.Append(c); continue; }
                if (i >= s.Length) throw new FormatException();
                char e = s[i++];
                switch (e)
                {
                    case '"': b.Append('"'); break;
                    case '\\': b.Append('\\'); break;
                    case '/': b.Append('/'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)) throw new FormatException();
                        b.Append((char)code); i += 4; break;
                    default: throw new FormatException();
                }
            }
        }

        static void Skip(string s, ref int i)
        {
            if (i >= s.Length) throw new FormatException();
            char c = s[i];
            if (c == '"') { Str(s, ref i); return; }
            if (c == '{' || c == '[')
            {
                char close = c == '{' ? '}' : ']';
                i++;
                Ws(s, ref i);
                if (i < s.Length && s[i] == close) { i++; return; }
                while (true)
                {
                    Ws(s, ref i);
                    if (c == '{') { Str(s, ref i); Ws(s, ref i); if (i >= s.Length || s[i] != ':') throw new FormatException(); i++; Ws(s, ref i); }
                    Skip(s, ref i);
                    Ws(s, ref i);
                    if (i >= s.Length) throw new FormatException();
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == close) { i++; return; }
                    throw new FormatException();
                }
            }
            int start = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++;
            if (i == start) throw new FormatException();
        }
    }
}
