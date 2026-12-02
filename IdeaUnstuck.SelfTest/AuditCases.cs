using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IdeaUnstuck.Core;

namespace IdeaUnstuck.SelfTest
{
    // Cases for the 2026-12-02 audit fixes (docs/AUDIT-2026-12-02.md). Pure Core, no SOLIDWORKS.
    static partial class Program
    {
        static string TempFolder() { var f = Path.Combine(Path.GetTempPath(), "IdeaUnstuckAudit-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(f); return f; }
        static void AuditCases()
        {
            Case("audit: old daily logs are deleted, recent and other files kept", () => {
                var folder = TempFolder();
                try {
                    var today = new DateTime(2026, 12, 2, 10, 0, 0);
                    File.WriteAllText(Path.Combine(folder, "log-20261001.jsonl"), "old\n");
                    File.WriteAllText(Path.Combine(folder, "log-20261102.jsonl"), "edge\n");
                    File.WriteAllText(Path.Combine(folder, "log-20261120.jsonl"), "recent\n");
                    File.WriteAllText(Path.Combine(folder, "log-notadate.jsonl"), "other\n");
                    File.WriteAllText(Path.Combine(folder, "settings.json"), "{}");
                    var t = new Telemetry(folder, () => today);
                    t.Write("probe");
                    var names = Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n).ToArray();
                    Require(!names.Contains("log-20261001.jsonl"), "A 62-day-old log was kept.");
                    Require(names.Contains("log-20261102.jsonl") && names.Contains("log-20261120.jsonl"), "A log inside 30 days was deleted.");
                    Require(names.Contains("log-notadate.jsonl") && names.Contains("settings.json"), "A file that is not a daily log was deleted.");
                    Require(names.Contains("log-20261202.jsonl"), "Today's log was not written: " + string.Join(",", names));
                } finally { Directory.Delete(folder, true); }
            });
            Case("audit: a day's log stops at its size cap with one marker row", () => {
                var folder = TempFolder();
                try {
                    var today = new DateTime(2026, 12, 2, 10, 0, 0);
                    var t = new Telemetry(folder, () => today);
                    var file = t.TodayFile;
                    using (var fs = new FileStream(file, FileMode.Create)) fs.SetLength(Telemetry.MaxDailyBytes - 50);
                    for (int i = 0; i < 200; i++) t.Exception("probe", new InvalidOperationException("repeat " + i));
                    var length = new FileInfo(file).Length;
                    var tail = File.ReadAllText(file).Substring((int)(Telemetry.MaxDailyBytes - 50)).Replace("\0", "");
                    Require(length < Telemetry.MaxDailyBytes + 1024, "The log grew past its cap: " + length);
                    Require(tail.Split('\n').Count(l => l.Contains("\"log_full\"")) == 1, "Expected exactly one log_full row, got: " + tail);
                    Require(t.ExceptionCount == 200, "Exceptions stopped counting when the log was full.");
                    var tomorrow = new Telemetry(folder, () => today.AddDays(1)); tomorrow.Write("next_day");
                    Require(File.ReadAllText(tomorrow.TodayFile).Contains("next_day"), "The next day's log did not start fresh.");
                } finally { Directory.Delete(folder, true); }
            });
            Case("audit: export with no log leaves no ZIP; with a log makes one", () => {
                var folder = TempFolder(); var desk = TempFolder();
                try {
                    var t = new Telemetry(folder, () => new DateTime(2026, 12, 2, 10, 0, 0));
                    Require(t.ExportToday(desk) == null && Directory.GetFiles(desk).Length == 0, "An export with no log left a file behind.");
                    t.Write("button_pressed", new { action = "export" });
                    var zip = t.ExportToday(desk);
                    Require(zip != null && File.Exists(zip) && Path.GetDirectoryName(zip) == desk, "Export did not make a ZIP in the given folder.");
                    using (var archive = ZipFile.OpenRead(zip)) Require(archive.Entries.Single().Name == "log-20261202.jsonl", "ZIP holds the wrong file.");
                    var fallback = t.ExportToday(Path.Combine(desk, "missing-folder"));
                    Require(fallback != null && Path.GetDirectoryName(fallback) == folder, "A missing Desktop did not fall back to the log folder.");
                } finally { Directory.Delete(folder, true); Directory.Delete(desk, true); }
            });
            Case("audit: renamed Front Plane ticks both first-part steps; another plane ticks neither", () => {
                var log = new Telemetry(TempFolder());
                foreach (var plane in new[] { "Front Plane", "Plan de face" })
                {
                    var p = new GuidedPaths(log);
                    p.Update(new StateSnapshot { DocumentType = 1, DocumentKey = "plane-" + plane, FrontPlaneName = plane, InSketch = true, Sketch = new SketchState { SupportKind = "plane", Support = plane } });
                    var steps = p.Paths.SelectMany(x => x.Steps).ToDictionary(x => x.Id);
                    Require(steps["a3"].Done && steps["e3"].Done, "Sketch on the first plane (" + plane + ") did not tick a3 and e3.");
                    var q = new GuidedPaths(log);
                    q.Update(new StateSnapshot { DocumentType = 1, DocumentKey = "top-" + plane, FrontPlaneName = plane, InSketch = true, Sketch = new SketchState { SupportKind = "plane", Support = "Top Plane" } });
                    var other = q.Paths.SelectMany(x => x.Steps).ToDictionary(x => x.Id);
                    Require(!other["a3"].Done && !other["e3"].Done, "Top Plane ticked a Front Plane step.");
                }
                Directory.Delete(log.Folder, true);
            });
            Case("audit 2: an open or red sketch with no body does not also say Extrude", () => {
                Func<SketchState, StateSnapshot> part = sk => new StateSnapshot { DocumentType = 1, DocumentKey = "nb", Path = "C:\\p.SLDPRT", LengthUnit = 3, FeatureTreeWidth = 200, BodyCount = 0, LastSketch = sk };
                var closed = new Rules().Evaluate(part(new SketchState { Name = "Sketch1", EntityCount = 4, ClosedContours = 1, ConstraintCode = 2 })).Select(d => d.Id).ToList();
                Require(closed.Contains("no-body") && closed.Contains("left-sketch"), "A closed sketch lost its Extrude card: " + string.Join(",", closed));
                var open = new Rules().Evaluate(part(new SketchState { Name = "Sketch1", EntityCount = 3, OpenContours = 1, ConstraintCode = 2 })).Select(d => d.Id).ToList();
                Require(open.Contains("open-contour") && !open.Contains("no-body"), "An open sketch said both close it and extrude it: " + string.Join(",", open));
                var red = new Rules().Evaluate(part(new SketchState { Name = "Sketch1", EntityCount = 4, ClosedContours = 1, ConstraintCode = 4 })).Select(d => d.Id).ToList();
                Require(red.Contains("over-defined") && !red.Contains("no-body"), "A red sketch said both undo and extrude: " + string.Join(",", red));
            });
            Case("audit 2: Copy for AI survives an unread version and a null card", () => {
                var text = RescueActions.AiPrompt(new StateSnapshot { DocumentType = 1, Version = null }, new Diagnosis[] { null, new Diagnosis { Id = "x", Title = "T.", Meaning = "M.", NextClick = "N." } });
                Require(text.Contains("SOLIDWORKS unknown") && text.Contains("T. M. N."), "Prompt text was wrong: " + text);
                Require(RescueActions.AiPrompt(new StateSnapshot { Version = "33.1.0" }, null).Contains("SOLIDWORKS 2025"), "Revision 33 did not read as 2025.");
            });
            Case("audit 2: a blank word in the word list is skipped, not a crash", () => {
                var g = new Glossary(new System.Collections.Generic.Dictionary<string, string> { [""] = "nothing", ["Sketch"] = "A flat drawing.", ["Plane"] = " " });
                Require(g.Count == 1 && g.Tip("Open the Sketch on a Plane") == "Sketch: A flat drawing.", "Glossary kept a blank entry: " + g.Count);
            });
        }
    }
}
