using System;
using System.Collections.Generic;
using System.Linq;

namespace IdeaUnstuck.Core
{
    public sealed class Rules
    {
        public List<Diagnosis> Evaluate(StateSnapshot s)
        {
            var result = new List<Diagnosis>();
            void Add(string id, string title, string meaning, string next, string action = null, bool error = false) => result.Add(new Diagnosis { Id = id, Title = title, Meaning = meaning, NextClick = next, Action = action, IsError = error });
            if (s.DocumentType == 0) { Add("no-document", "Open a part.", "Start with a part file.", "Click File > New > Part."); return result; }
            if (s.DocumentType != 1) { Add("wrong-document", "You opened " + (s.DocumentType == 2 ? "an assembly." : "a drawing."), "This helper works on parts.", "Click File > Open. Choose your .SLDPRT part file."); return result; }
            if (s.ReadIssues.Count > 0) { Add("read-incomplete", "Some checks are unavailable.", "The helper could not read all of this part.", "Press Copy for AI, or ask a TA.", "copy"); return result; }
            if (s.Rollback && !s.InSketch) Add("rollback", "Your rollback bar is not at the bottom.", "Features are steps in your part. Steps below the bar are switched off.", "Press Roll to end.", "roll", true);
            var sk = s.InSketch ? s.Sketch : s.BodyCount == 0 ? s.LastSketch : null;
            if (s.FeatureTreeWidth == 0) Add("tree-gone", "The list on the left is hidden.", "That list holds your sketches and shapes.", "Press F9 to show the FeatureManager tree.");
            if (s.SelectionFilterActive) Add("wrong-select", "A selection filter is on.", "It limits which items you can click.", "Press F6 to turn selection filters off.");
            if (sk != null && sk.ConstraintCode >= 4 && sk.ConstraintCode <= 6) Add("over-defined", "Red means the rules conflict.", ErrorWords.Constraint(sk.ConstraintCode), s.SketchXpertAvailable ? "Click Tools > Sketch Tools > SketchXpert. It helps find conflicting rules." : "Press Undo.", "undo", true);
            if (s.InSketch && s.CommandActive && new[] { 43, 46, 79 }.Contains(s.ActiveCommand)) Add("still-drawing", "A drawing tool is still on.", "Each click can draw another shape.", "Press Esc to stop the tool.");
            if (s.InSketch && s.BodyCount == 0 && s.Sketch?.SupportKind == "plane" && s.FrontPlaneName.Length > 0 && s.Sketch.Support != s.FrontPlaneName && s.Features.Count(f => f.Kind == "ProfileFeature") <= 1)
                Add("wrong-plane", "This lesson starts on Front Plane.", "Your sketch is on " + s.Sketch.Support + ". Other planes work for other parts.", "Click Exit Sketch. Ask a TA to help change the sketch plane.");
            if (s.BodyCount > 0 && s.LastSketch != null && s.LastSketch.EntityCount > 0 && s.LastSketch.DimensionCount == 0) Add("no-dimensions", "Your sketch has no size labels.", "A dimension is a size label. Dragging can still change this shape.", "Press Get back into my sketch. Click Smart Dimension.", "edit");
            if (sk != null && sk.EntityCount == 1 && sk.FullCircleCount == 1 && sk.RadialDimensionCount > 0) Add("radius-not-dia", "R means half the circle's width.", "This lesson needs a diameter: the full width.", "Right-click the size label. Choose Display Options > Display as Diameter.");
            var firstBoss = s.Features.FirstOrDefault(f => (f.Kind == "Boss" || f.Kind == "Extrusion") && !f.Suppressed && !f.RolledBack && f.ErrorCode == 0);
            if (!s.InSketch && firstBoss != null && !firstBoss.MidPlane) Add("extrude-direction", "This lesson uses Mid Plane.", "Your first Extrude uses a different end setting.", "Right-click the first Extrude. Click Edit Feature. Choose Mid Plane.");
            if (s.RebuildStatus > 0) Add("rebuild", "Your part needs an update.", "Rebuild updates the shape after a change.", "Press Ctrl+B.");
            if (s.EmptyPartSeconds >= 300 && s.LastSketch == null && !s.InSketch && s.BodyCount == 0) Add("no-sketch", "Ready to draw your first shape?", "This part has no sketch yet.", "Press Start a sketch on the Front Plane.", "front");
            foreach (var f in s.Features.Where(f => f.ErrorCode != 0 && !f.Suppressed && !f.RolledBack))
                Add("feature:" + f.Name + ":" + f.ErrorCode, (f.Warning ? "A feature has a warning: " : "A feature failed: ") + f.Name + ".", f.ErrorMeaning, "Right-click " + f.Name + " in the left tree. Click Edit Feature.", null, !f.Warning);
            if (s.LengthUnit == 0) Add("millimeters", "You are in millimeters.", "One inch is 25.4 millimeters. Check sizes you already drew.", "Press Set units to inches.", "units", true);
            else if (s.LengthUnit >= 0 && s.LengthUnit != 3) Add("other-units", "Your units are not inches.", "This class uses inches.", "Press Set units to inches.", "units", true);
            if (sk != null && sk.OpenContours > 0) Add("open-contour", "Your shape is not closed.", "Extrude gives a sketch thickness. This lesson needs a closed outline.", "Drag one open end onto the other until they snap.", null, true);
            if (sk != null && sk.UsageCode != 0 && (new[] {1,2,4,8,12,22,23}.Contains(sk.UsageCode) || (sk.OpenContours == 0 && sk.ClosedContours <= 1)))
                Add("sketch-error:" + sk.UsageCode, "This sketch needs a check.", sk.UsageMeaning, "Click Tools > Sketch Tools > Check Sketch for Feature.", null, true);
            if (sk != null && sk.ClosedContours > 1) Add("multiple-outlines", "Your sketch has " + sk.ClosedContours + " closed outlines.", "An outline inside another can make a hole. Side-by-side outlines can make separate shapes.", "Delete any extra outline you did not intend.");
            if (!s.InSketch && s.LastSketch != null && s.BodyCount == 0 && !s.Rollback) Add("left-sketch", "You left your sketch.", "Open it to keep drawing or change a size.", "Press Get back into my sketch.", "edit");
            if (s.BodyCount > 1) Add("multiple-bodies", "This part has " + s.BodyCount + " separate 3D shapes.", "They are called solid bodies. This lesson needs one.", "Right-click the last Extrude in the left tree. Click Edit Feature.", null, true);
            // Extrude cannot use an open or conflicting outline, so "Click Extruded Boss/Base" would
            // contradict the open-contour or over-defined card shown beside it.
            bool sketchBlocksExtrude = sk != null && (sk.OpenContours > 0 || (sk.ConstraintCode >= 4 && sk.ConstraintCode <= 6));
            if (s.BodyCount == 0 && s.LastSketch != null && !s.InSketch && !s.Rollback && !sketchBlocksExtrude) Add("no-body", "No 3D shape yet.", "You have a sketch but no solid shape.", "Click Features > Extruded Boss/Base.");
            if (!s.Saved) Add("unsaved", "This part has never been saved.", "Give your work a name so you can find it.", "Press Ctrl+S. Put your last name in the file name.");
            return result;
        }
    }
    public sealed class DiagnosisTracker
    {
        readonly Telemetry log;
        readonly Dictionary<string, DateTime> live = new Dictionary<string, DateTime>();
        readonly Queue<DateTime> undos = new Queue<DateTime>();
        readonly HashSet<int> openedCommands = new HashSet<int>();
        readonly Queue<DateTime> cancels = new Queue<DateTime>();
        int canceledCommand;
        string signature = "", document = "";
        DateTime unchangedSince;
        bool triggered;
        public DiagnosisTracker(Telemetry log) { this.log = log; }
        public void Undo(DateTime now) { undos.Enqueue(now); }
        public void CommandOpened(int command) { if (openedCommands.Count > 128) openedCommands.Clear(); openedCommands.Add(command); }
        public void CommandClosed(int command, int reason, DateTime now)
        {
            if (!openedCommands.Remove(command)) return;
            // SOLIDWORKS 2025 CommandCloseNotify uses swCommands_PmCancel (-1),
            // not the unrelated PropertyManager custom-page close-reason enum.
            if (reason != -1) { if (command == canceledCommand) cancels.Clear(); return; }
            if (command != canceledCommand) { cancels.Clear(); canceledCommand = command; }
            cancels.Enqueue(now); while (cancels.Count > 3) cancels.Dequeue();
        }
        public void Reset(DateTime now)
        {
            foreach (var pair in live) log.Write("diagnosis_cleared", new { id = pair.Key, seconds = (now - pair.Value).TotalSeconds });
            live.Clear(); undos.Clear(); openedCommands.Clear(); cancels.Clear(); signature = ""; document = ""; triggered = false;
        }
        public void Update(StateSnapshot s, List<Diagnosis> diagnoses, DateTime now)
        {
            if (document != s.DocumentKey) { Reset(now); document = s.DocumentKey; }
            var errors = string.Join("|", diagnoses.Where(d => d.IsError).Select(d => d.Id));
            var next = string.Join("|", diagnoses.Select(d => d.Id + ":" + d.ToString()));
            if (next != signature) { signature = next; unchangedSince = now; triggered = false; }
            while (undos.Count > 0 && (now - undos.Peek()).TotalSeconds > 60) undos.Dequeue();
            while (cancels.Count > 0 && (now - cancels.Peek()).TotalSeconds > 120) cancels.Dequeue();
            bool stuck = (diagnoses.Count > 0 && (now - unchangedSince).TotalMinutes >= 2) || undos.Count >= 4 || cancels.Count >= 3;
            if (stuck)
            {
                diagnoses.Insert(0, new Diagnosis { Id = "stuck", Title = "Need a hand?", Meaning = cancels.Count >= 3 ? "You stopped the same tool three times. Try its More help steps." : undos.Count >= 4 ? "You used Undo several times. Pause and check the last change." : "This help card has stayed the same for two minutes. Try its next step.", NextClick = "Press Esc. Read More help. You can also press Copy for AI or ask a TA.", Action = "copy" });
                if (!triggered) log.Write("stuck_triggered", new { reason = cancels.Count >= 3 ? "three_cancels" : undos.Count >= 4 ? "four_undos" : "two_minutes", errors });
                triggered = true;
            }
            else triggered = false;
            foreach (var id in live.Keys.Except(diagnoses.Select(d => d.Id)).ToArray()) { log.Write("diagnosis_cleared", new { id, seconds = (now - live[id]).TotalSeconds }); live.Remove(id); }
            foreach (var d in diagnoses.Where(d => !live.ContainsKey(d.Id))) { live[d.Id] = now; log.Write("diagnosis_appeared", new { d.Id, d.Title }); }
        }
    }
}
