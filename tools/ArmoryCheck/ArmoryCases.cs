using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using IdeaUnstuck.Core;

namespace IdeaUnstuck.SelfTest
{
    // The IDEA Armory card's pure logic. Compiled into tools/ArmoryCheck (runs on Linux) and into
    // IdeaUnstuck.SelfTest (runs with --unit on Windows), so one list of cases guards both.
    public static class ArmoryCases
    {
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Equal(string want, string got, string what) { if (want != got) throw new InvalidOperationException(what + ": wanted [" + want + "] got [" + got + "]"); }
        static void Throws(Action a, string what) { try { a(); } catch (ArgumentException) { return; } throw new InvalidOperationException(what + " did not refuse."); }

        static ArmoryFacts Facts(Action<ArmoryFacts> change = null)
        {
            var f = new ArmoryFacts { FullPath = @"C:\IDEA\Armory\Robot 2027\Arm\Plate.SLDPRT", FileName = "Plate.SLDPRT", RelativePath = @"Robot 2027\Arm\Plate.SLDPRT", FileExists = true, ReadOnlyOnDisk = false, ArmoryInstalled = true, ArmoryRunning = true };
            change?.Invoke(f);
            return f;
        }

        static IEnumerable<string> Texts(ArmoryCardView v) => new[] { v.Headline, v.Detail, v.ButtonLabel, v.ButtonTip, v.Note }.Where(t => !string.IsNullOrEmpty(t));

        // Armory's own parser for the line (src/Armory.Agent/ShellInbox.cs ShellLine.TryParse), restated.
        static bool ArmoryAccepts(byte[] line, out string verb, out string path)
        {
            verb = path = null;
            if (line.Length == 0 || line.Length > 100 * 1024 || line[line.Length - 1] != (byte)'\n') return false;
            string text;
            try { text = new UTF8Encoding(false, true).GetString(line, 0, line.Length - 1); } catch (DecoderFallbackException) { return false; }
            var fields = text.Split('\t');
            if (fields.Length != 4 || fields[0] != "1") return false;
            if (!new[] { "checkout", "checkoutopen", "checkin", "undo", "show", "forcecheckin", "uri" }.Contains(fields[1])) return false;
            if (fields[2].Length == 0 || fields[2].Length > 32767 || fields[2].Any(c => c < ' ' || c == '"')) return false;
            if (fields[3].Length == 0 || fields[3].Length > 20 || !fields[3].All(c => c >= '0' && c <= '9') || !ulong.TryParse(fields[3], out _)) return false;
            verb = fields[1]; path = fields[2];
            return true;
        }

        public static IEnumerable<Tuple<string, Action>> All()
        {
            var list = new List<Tuple<string, Action>>();
            void Case(string name, Action a) => list.Add(Tuple.Create("armory: " + name, a));

            Case("settings file sits in the user's IDEA Armory folder", () => {
                Equal(@"C:\Users\s\AppData\Local\IDEA Armory\settings.json", ArmoryPaths.SettingsFile(@"C:\Users\s\AppData\Local"), "settings path");
                Equal(@"C:\Users\s\AppData\Local\IDEA Armory\settings.json", ArmoryPaths.SettingsFile(@"C:\Users\s\AppData\Local\"), "trailing slash");
                Require(ArmoryPaths.SettingsFile(null) == null && ArmoryPaths.SettingsFile("") == null, "No LOCALAPPDATA must give no file.");
            });
            Case("vault root: missing or broken settings give C:\\IDEA\\Armory", () => {
                foreach (var json in new[] { null, "", "   ", "not json", "[]", "{}", "{\"vaultRoot\":5}", "{\"vaultRoot\":null}", "{\"vaultRoot\":\"\"}", "{\"vaultRoot\":\"C:\\\\IDEA\\\\Armory\"", "{\"vaultRoot\" \"D:\\\\X\"}", "{\"theme\":\"idea\"}" })
                    Equal(ArmoryPaths.DefaultVaultRoot, ArmoryPaths.VaultRootFromSettings(json), "settings " + (json ?? "null"));
            });
            Case("vault root: a chosen folder is read and tidied like Armory does", () => {
                Equal(@"D:\Team\Armory", ArmoryPaths.VaultRootFromSettings("{\r\n  \"vaultRoot\": \"D:\\\\Team\\\\Armory\",\r\n  \"startAtSignIn\": true,\r\n  \"theme\": \"system\"\r\n}"), "pretty settings");
                Equal(@"D:\team\armory", ArmoryPaths.VaultRootFromSettings("{\"vaultRoot\":\"d:/team/armory/\"}"), "slashes and lower drive");
                Equal("E:\\Caf\u00e9", ArmoryPaths.VaultRootFromSettings("\uFEFF{\"vaultRoot\":\"E:\\\\Caf\\u00e9\"}"), "BOM and unicode escape");
                Equal(@"F:\Vault", ArmoryPaths.VaultRootFromSettings("{\"profiles\":{\"a\":[1,2,{\"vaultRoot\":\"X:\\\\Nested\"}]},\"sharedComputer\":true,\"vaultRoot\":\"F:\\\\Vault\"}"), "a nested vaultRoot is not the top-level one");
                Equal(@"G:\Second", ArmoryPaths.VaultRootFromSettings("{\"vaultRoot\":\"G:\\\\First\",\"vaultRoot\":\"G:\\\\Second\"}"), "last duplicate wins");
            });
            Case("vault root: drive roots, shares, bad names and long paths are refused", () => {
                foreach (var bad in new[] { "C:\\", "C:", "\\\\server\\share\\Armory", "Armory", "C:\\IDEA\\Arm|ory", "C:\\IDEA\\Armory.", "C:\\IDEA\\..\\Armory", "C:\\" + new string('a', 130) })
                    Require(!ArmoryPaths.TryNormalizeVaultRoot(bad, out _), "Accepted a bad vault root: " + bad);
                Require(ArmoryPaths.TryNormalizeVaultRoot("  c:\\IDEA\\\\Armory\\ ", out var root) && root == @"C:\IDEA\Armory", "A tidy-able root was refused.");
            });
            Case("inside the vault: any case, either slash, folders below the root", () => {
                Equal(@"Robot 2027\Arm\Plate.SLDPRT", ArmoryPaths.RelativePath(@"C:\IDEA\Armory", @"C:\IDEA\Armory\Robot 2027\Arm\Plate.SLDPRT"), "plain");
                Equal(@"Robot 2027\Plate.SLDPRT", ArmoryPaths.RelativePath(@"C:\IDEA\Armory\", @"c:/idea/armory/Robot 2027/Plate.SLDPRT"), "case and slashes");
                Equal(@"Robot\A.SLDASM", ArmoryPaths.RelativePath(@"C:\IDEA\Armory", @"\\?\C:\IDEA\Armory\Robot\A.SLDASM"), "long path prefix");
            });
            Case("outside the vault: other folders, look-alike names, the root itself, ignored names", () => {
                foreach (var p in new[] { @"C:\IDEA\Armory", @"C:\IDEA\Armory\", @"C:\IDEA\ArmoryOld\Plate.SLDPRT", @"C:\IDEA\Arm\Plate.SLDPRT", @"D:\IDEA\Armory\Plate.SLDPRT", @"C:\Users\s\Desktop\Plate.SLDPRT",
                    @"C:\IDEA\Armory\.armory\saved\Plate.SLDPRT", @"C:\IDEA\Armory\Robot\~$Plate.SLDPRT", @"C:\IDEA\Armory\Robot\desktop.ini", @"C:\IDEA\Armory\Thumbs.db", @"C:\IDEA\Armory\Robot\..\..\x.SLDPRT", "", null, @"\\server\IDEA\Armory\x.SLDPRT" })
                    Require(ArmoryPaths.RelativePath(@"C:\IDEA\Armory", p) == null, "Counted as in the vault: " + (p ?? "null"));
                Require(ArmoryPaths.RelativePath(null, @"C:\IDEA\Armory\x.SLDPRT") == null, "No root must mean no vault.");
            });
            Case("ArmoryShell.exe is read from the command Armory registered", () => {
                Equal(@"C:\Users\s\AppData\Local\IDEAArmory\current\ArmoryShell.exe", ArmoryPaths.ShellFromCommand("\"C:\\Users\\s\\AppData\\Local\\IDEAArmory\\current\\ArmoryShell.exe\" checkout \"%1\""), "quoted");
                Equal(@"C:\A\ArmoryShell.exe", ArmoryPaths.ShellFromCommand(@"C:\A\ArmoryShell.exe checkout ""%1"""), "unquoted");
                foreach (var bad in new[] { null, "", "\"C:\\A\\notepad.exe\" \"%1\"", "\"ArmoryShell.exe\" checkout", "\"C:\\A\\ArmoryShell.exe checkout", "\"\\\\srv\\a\\ArmoryShell.exe\" x", "\"C:\\A\\MyArmoryShell.exe\" x" })
                    Require(ArmoryPaths.ShellFromCommand(bad) == null, "Accepted a command: " + (bad ?? "null"));
            });
            Case("ArmoryShell.exe candidates: registered first, then both install folders, each once", () => {
                var c = ArmoryPaths.ShellCandidates(@"C:\Users\s\AppData\Local", "\"D:\\Apps\\Armory\\ArmoryShell.exe\" checkout \"%1\"");
                Equal(@"D:\Apps\Armory\ArmoryShell.exe|C:\Users\s\AppData\Local\IDEAArmory\current\ArmoryShell.exe|C:\Users\s\AppData\Local\Programs\IDEA Armory\ArmoryShell.exe", string.Join("|", c), "order");
                var d = ArmoryPaths.ShellCandidates(@"C:\Users\s\AppData\Local", "\"c:\\users\\s\\appdata\\local\\ideaarmory\\current\\armoryshell.exe\" checkout \"%1\"");
                Require(d.Count == 2, "A registered copy that is also a default folder was listed twice: " + string.Join("|", d));
                Require(ArmoryPaths.ShellCandidates(null, null).Count == 0, "Nothing known must give no candidates.");
            });
            Case("pipe name and the server check", () => {
                Equal("IDEA-Armory-Agent-S-1-5-21-1-2-3-1001-shell", ArmoryPaths.PipeName("S-1-5-21-1-2-3-1001"), "pipe");
                Throws(() => ArmoryPaths.PipeName(""), "empty SID");
                Throws(() => ArmoryPaths.PipeName("S-1\\x"), "SID with a backslash");
                Require(ArmoryPaths.IsArmoryServer(@"C:\Users\s\AppData\Local\IDEAArmory\current\IdeaArmory.exe") && ArmoryPaths.IsArmoryServer(@"C:\x\IDEAARMORY.EXE"), "Armory refused as a server.");
                Require(!ArmoryPaths.IsArmoryServer(@"C:\x\IdeaArmory.exe.evil.exe") && !ArmoryPaths.IsArmoryServer(@"C:\x\notepad.exe") && !ArmoryPaths.IsArmoryServer(null), "Another program accepted as Armory.");
            });
            Case("the pipe line is byte for byte what ArmoryShell.exe writes, and Armory accepts it", () => {
                Equal("1\tcheckoutopen\tC:\\IDEA\\Armory\\Robot\\Plate.SLDPRT\t123456789\n", ArmoryLine.Format("checkoutopen", @"C:\IDEA\Armory\Robot\Plate.SLDPRT", 123456789UL), "line");
                foreach (var verb in ArmoryLine.Verbs)
                {
                    var bytes = ArmoryLine.Bytes(verb, @"C:\IDEA\Armory\Équipe\Pièce é.SLDPRT", ulong.MaxValue);
                    Require(ArmoryAccepts(bytes, out var v, out var p) && v == verb && p == @"C:\IDEA\Armory\Équipe\Pièce é.SLDPRT", "Armory would refuse the " + verb + " line.");
                }
                Require(Encoding.UTF8.GetString(ArmoryLine.Bytes("show", "C:\\A\\é.SLDPRT", 1)).Contains("é") && ArmoryLine.Bytes("show", "C:\\A\\é.SLDPRT", 1).Length == "1\tshow\tC:\\A\\é.SLDPRT\t1\n".Length + 1, "Not UTF-8 without a byte order mark.");
            });
            Case("the line refuses what ArmoryShell.exe refuses", () => {
                foreach (var p in new[] { "", null, "C:\\A\\\"x\".SLDPRT", "C:\\A\\x\t.SLDPRT", "C:\\A\\x\n.SLDPRT", "C:\\" + new string('a', 32767) }) Throws(() => ArmoryLine.Format("checkin", p, 1), "path " + (p == null ? "null" : p.Length > 40 ? "long" : p));
                foreach (var v in new[] { "forcecheckin", "uri", "delete", "", null, "CheckIn" }) Throws(() => ArmoryLine.Format(v, @"C:\A\x.SLDPRT", 1), "verb " + (v ?? "null"));
                Equal("checkin \"C:\\IDEA\\Armory\\A b\\x.SLDPRT\"", ArmoryLine.ShellArguments("checkin", @"C:\IDEA\Armory\A b\x.SLDPRT"), "arguments");
                Throws(() => ArmoryLine.ShellArguments("checkin", "C:\\a\"b"), "argument with a quote");
            });
            Case("card: hidden for a file outside the vault or never saved", () => {
                Require(!ArmoryCard.Decide(null).Visible, "Shown with no facts.");
                Require(!ArmoryCard.Decide(Facts(f => f.RelativePath = null)).Visible, "Shown outside the vault.");
            });
            Case("card: read-only file gets one Check out button that reopens it editable", () => {
                var v = ArmoryCard.Decide(Facts(f => f.ReadOnlyOnDisk = true));
                Equal("read-only", v.State, "state"); Equal("Read-only. Check out to change it.", v.Headline, "headline");
                Equal("Check out", v.ButtonLabel, "button"); Equal("checkoutopen", v.ButtonVerb, "verb"); Equal("show", v.LinkVerb, "link");
                Require(v.Note == "", "A note on a plain read-only card: " + v.Note);
            });
            Case("card: checked out and saved gets Check in, and says when it finishes", () => {
                var v = ArmoryCard.Decide(Facts());
                Equal("checked-out", v.State, "state"); Equal("Checked out to you here. You can change it.", v.Headline, "headline");
                Equal("Check in", v.ButtonLabel, "button"); Equal("checkin", v.ButtonVerb, "verb");
                Require(v.Note.Contains("close"), "Does not say the check in finishes when the file closes.");
            });
            Case("card: unsaved changes say Save first and offer no Check in", () => {
                var v = ArmoryCard.Decide(Facts(f => f.Dirty = true));
                Equal("unsaved", v.State, "state");
                Require(v.ButtonVerb == null && v.ButtonLabel == null, "A button beside unsaved changes.");
                Require(v.Detail.StartsWith("Save first", StringComparison.Ordinal), "Does not say Save first: " + v.Detail);
            });
            Case("card: writable on disk but SOLIDWORKS still read-only offers Make it editable", () => {
                var v = ArmoryCard.Decide(Facts(f => f.OpenedReadOnly = true));
                Equal("reopen", v.State, "state"); Equal("checkoutopen", v.ButtonVerb, "verb"); Equal("Make it editable", v.ButtonLabel, "button");
                var dirty = ArmoryCard.Decide(Facts(f => { f.OpenedReadOnly = true; f.Dirty = true; }));
                Equal("reopen", dirty.State, "a dirty read-only document still needs a check out, not a save");
            });
            Case("card: Armory missing says so in one line, with no button and no link", () => {
                var v = ArmoryCard.Decide(Facts(f => { f.ArmoryInstalled = false; f.ArmoryRunning = false; f.ReadOnlyOnDisk = true; }));
                Equal("missing", v.State, "state");
                Require(v.ButtonVerb == null && v.LinkVerb == null && v.Detail == "" && v.Note == "", "Armory missing still offered something.");
                Require(v.Headline.Contains("not on this computer"), v.Headline);
            });
            Case("card: Armory not running adds one line and keeps the button", () => {
                foreach (var ro in new[] { true, false })
                {
                    var v = ArmoryCard.Decide(Facts(f => { f.ArmoryRunning = false; f.ReadOnlyOnDisk = ro; }));
                    Require(v.Note == "IDEA Armory is not running. A button here starts it.", "Note: " + v.Note);
                    Require(v.ButtonVerb != null, "The button went away while Armory is not running.");
                }
            });
            Case("card: file gone or unreadable offers only Show in Armory", () => {
                var gone = ArmoryCard.Decide(Facts(f => f.FileExists = false));
                Equal("absent", gone.State, "gone"); Require(gone.ButtonVerb == null && gone.LinkVerb == "show", "Gone file offered a button.");
                var unknown = ArmoryCard.Decide(Facts(f => f.ReadOnlyOnDisk = null));
                Equal("unknown", unknown.State, "unknown"); Require(unknown.ButtonVerb == null && unknown.LinkVerb == "show", "Unread file offered a button.");
            });
            Case("card: every state has at most one button, a known verb, and changes its key", () => {
                var keys = new HashSet<string>();
                var states = new HashSet<string>();
                foreach (bool installed in new[] { true, false })
                foreach (bool running in new[] { true, false })
                foreach (bool exists in new[] { true, false })
                foreach (bool? ro in new bool?[] { true, false, null })
                foreach (bool opened in new[] { true, false })
                foreach (bool dirty in new[] { true, false })
                {
                    var v = ArmoryCard.Decide(Facts(f => { f.ArmoryInstalled = installed; f.ArmoryRunning = running; f.FileExists = exists; f.ReadOnlyOnDisk = ro; f.OpenedReadOnly = opened; f.Dirty = dirty; }));
                    Require(v.Visible && v.Headline.Length > 0, "Blank card.");
                    Require((v.ButtonVerb == null) == (v.ButtonLabel == null), "Button without a verb or label.");
                    Require(v.ButtonVerb == null || v.ButtonVerb == "checkoutopen" || v.ButtonVerb == "checkin", "Unexpected verb " + v.ButtonVerb);
                    Require(v.ButtonVerb != "checkin" || (ro == false && !dirty && !opened && exists), "Check in offered when it can't work.");
                    keys.Add(v.Key); states.Add(v.State);
                }
                Require(states.SetEquals(new[] { "missing", "absent", "unknown", "read-only", "reopen", "unsaved", "checked-out" }), "States: " + string.Join(",", states));
                Require(keys.Count >= 11, "Different cards share a key: " + keys.Count);
            });
            Case("card words: plain, short, no dashes, no computer jargon", () => {
                var all = new List<string>();
                foreach (bool installed in new[] { true, false }) foreach (bool running in new[] { true, false }) foreach (bool? ro in new bool?[] { true, false, null }) foreach (bool opened in new[] { true, false }) foreach (bool dirty in new[] { true, false }) foreach (bool exists in new[] { true, false })
                    all.AddRange(Texts(ArmoryCard.Decide(Facts(f => { f.ArmoryInstalled = installed; f.ArmoryRunning = running; f.ReadOnlyOnDisk = ro; f.OpenedReadOnly = opened; f.Dirty = dirty; f.FileExists = exists; }))));
                foreach (var verb in ArmoryLine.Verbs) foreach (var d in new[] { true, false }) foreach (var i in new[] { true, false }) all.Add(ArmoryCard.SentWords(verb, d, i));
                all.Add(ArmoryCard.ShowLabel);
                foreach (var t in all.Distinct())
                {
                    Require(t.IndexOf('\u2014') < 0 && t.IndexOf('\u2013') < 0, "Dash in: " + t);
                    foreach (var word in new[] { "pipe", "attribute", "verb", "vault", "server", "process", "lock", "flag", "registry", "error" })
                        Require(t.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0, "Jargon '" + word + "' in: " + t);
                    foreach (var sentence in t.Split(new[] { ". " }, StringSplitOptions.RemoveEmptyEntries))
                        Require(sentence.Split(' ').Length <= 22, "Sentence too long for a grade 5 to 7 reader: " + sentence);
                }
            });
            Case("sent words follow what happened", () => {
                Require(ArmoryCard.SentWords("checkin", true, true).Contains("close"), "Check in sent does not mention closing.");
                Require(ArmoryCard.SentWords("checkoutopen", false, true).Contains("did not answer"), "A failed send reads as success.");
                Require(ArmoryCard.SentWords("show", true, false).Contains("not on this computer"), "Missing Armory reads as success.");
            });
            return list;
        }
    }
}
