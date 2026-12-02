using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;

namespace IdeaUnstuck.Core
{
    public sealed class Telemetry
    {
        // Logs live in the student's profile. Without limits they grew forever: one file
        // per day, never deleted, and a COM call failing on every 1.5 s poll writes a stack
        // trace each time. So each day's file stops at MaxDailyBytes (one "log_full" row
        // marks the cut), and files older than KeepDays are deleted once per session.
        public const long MaxDailyBytes = 8L * 1024 * 1024;
        public const int KeepDays = 30;
        readonly object gate = new object();
        readonly string session = Guid.NewGuid().ToString("N");
        readonly Func<DateTime> clock;
        bool pruned;
        string fullDay;
        int exceptionCount;
        public string Folder { get; }
        public int ExceptionCount => System.Threading.Volatile.Read(ref exceptionCount);
        public string LastWriteError { get; private set; }
        public Telemetry(string folder = null, Func<DateTime> clock = null)
        {
            Folder = folder ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IDEA", "Unstuck");
            this.clock = clock ?? (() => DateTime.Now);
        }
        public string TodayFile => System.IO.Path.Combine(Folder, "log-" + clock().ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture) + ".jsonl");
        public void Write(string eventName, object data = null)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Folder);
                    if (!pruned) { pruned = true; Prune(); }
                    var file = TodayFile;
                    if (fullDay == file) return;
                    var row = new { schema = 1, utc = DateTime.UtcNow.ToString("o"), session, eventName, data };
                    var text = new JavaScriptSerializer().Serialize(row) + "\n";
                    var info = new FileInfo(file);
                    if (info.Exists && info.Length + text.Length > MaxDailyBytes)
                    {
                        fullDay = file;
                        text = new JavaScriptSerializer().Serialize(new { schema = 1, utc = DateTime.UtcNow.ToString("o"), session, eventName = "log_full", data = new { maxBytes = MaxDailyBytes } }) + "\n";
                    }
                    File.AppendAllText(file, text, new UTF8Encoding(false));
                }
            }
            catch (Exception ex) { LastWriteError = ex.Message; System.Diagnostics.Debug.WriteLine(ex); }
        }
        // Deletes only this tool's own daily logs (log-yyyyMMdd.jsonl) older than KeepDays.
        void Prune()
        {
            var cutoff = clock().Date.AddDays(-KeepDays);
            foreach (var path in Directory.GetFiles(Folder, "log-*.jsonl"))
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (name.Length == 12 && DateTime.TryParseExact(name.Substring(4), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) && day < cutoff)
                    try { File.Delete(path); } catch (Exception ex) { LastWriteError = ex.Message; }
            }
        }
        public void Exception(string operation, Exception ex) { System.Threading.Interlocked.Increment(ref exceptionCount); Write("exception", new { operation, type = ex.GetType().FullName, ex.Message, ex.StackTrace }); }
        // Copies today's log into a ZIP. Returns null, and leaves no half-written ZIP behind,
        // when there is no log yet or the copy fails. A missing Desktop (redirected or
        // locked-down profile) falls back to the log folder instead of the working directory.
        public string ExportToday(string targetFolder = null)
        {
            string target = null;
            try
            {
                lock (gate)
                {
                    var file = TodayFile;
                    if (!File.Exists(file)) { LastWriteError = "No log for today yet."; return null; }
                    var folder = targetFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) folder = Folder;
                    target = System.IO.Path.Combine(folder, "IDEA-Unstuck-" + clock().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".zip");
                    using (var zip = ZipFile.Open(target, ZipArchiveMode.Create)) zip.CreateEntryFromFile(file, System.IO.Path.GetFileName(file));
                    return target;
                }
            }
            catch (Exception ex)
            {
                if (target != null) try { File.Delete(target); } catch { }
                Exception("teacher_export", ex); return null;
            }
        }
    }
    public sealed class ApiGuard
    {
        readonly Telemetry log;
        public ApiGuard(Telemetry log) { this.log = log; }
        public T Get<T>(string name, Func<T> call, T fallback = default(T), List<string> issues = null)
        {
            try { return call(); }
            catch (Exception ex) { log.Exception(name, ex); issues?.Add(name); return fallback; }
        }
        public bool Run(string name, Action call) => Get(name, () => { call(); return true; });
    }
}
