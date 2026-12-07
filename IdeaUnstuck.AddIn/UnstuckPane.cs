using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using IdeaUnstuck.AddIn.Ui;
using IdeaUnstuck.Core;

namespace IdeaUnstuck.AddIn
{
    /// <summary>
    /// The task pane. Top to bottom: header (icon, name, text size), Help | Practice
    /// tabs, then the Help view: search box, live results, the "Right now" card,
    /// common problems and the full library. Opening an answer replaces the list
    /// in place. Rules this class keeps:
    ///  * It never takes keyboard focus on its own. Only a student's click or Tab
    ///    moves focus here; Esc in the search box hands it back to SOLIDWORKS.
    ///  * Render() (the 1.5 s poll) touches only the live status panel and the
    ///    practice ticks, and only when they changed. Search text, the open
    ///    answer, the selection and the scroll position are left alone.
    /// </summary>
    [ComVisible(true), Guid("73B7229D-3403-4476-B3D0-67B7A5781BA2"), ProgId("IdeaUnstuck.Pane"), ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class UnstuckPane : UserControl
    {
        /// <summary>
        /// Practice "Do it for me" is a small link under a step, so a student tries the
        /// step first. Set to false to go back to the v0.2 full-size button.
        /// </summary>
        public static bool DoItForMeIsSmallLink = true;

        public const string Placeholder = "Type what's happening, in your own words";
        Telemetry log;
        Action<string> action;
        IPaneSettings settings;
        readonly Skin skin;
        float scaleOverride, fontScale = 1f;
        readonly ToolTip tips = new ToolTip { InitialDelay = 800, ReshowDelay = 400, AutoPopDelay = 20000, ShowAlways = true };
        KnowledgeBase help;
        Glossary words;
        internal int HelpEntryCount => help?.Entries.Count ?? 0;

        // Fixed chrome
        readonly Panel header;
        readonly PictureBox logo;
        readonly Label title;
        readonly Tile[] sizeButtons = new Tile[3];
        readonly Panel tabBar;
        readonly Tile helpTab, practiceTab;
        // Scrolling body
        readonly Column body, helpView, practiceView;
        readonly Column message;
        readonly Words messageText;
        readonly Column welcome;
        readonly SearchBox search;
        readonly Column results, rightNow, noDocument, home, browse, answer;
        readonly Words rightNowText, statusText, sketchText;
        readonly Column issues;
        readonly Tile rightNowButton;
        // IDEA Armory card (Core/Armory.cs decides; this only draws it).
        readonly Column armoryCard;
        readonly Words armoryHeadline, armoryDetail, armoryNote;
        readonly Tile armoryButton, armoryShow;
        ArmoryCardView armoryView = new ArmoryCardView();
        string armoryKey = "";
        Tile browseToggle;
        readonly Tile export;
        readonly Dictionary<string, Tile> groupToggles = new Dictionary<string, Tile>();
        readonly Dictionary<string, Column> groupLists = new Dictionary<string, Column>();

        HelpEntry openEntry;
        readonly Stack<HelpEntry> history = new Stack<HelpEntry>();
        string cardKey = "", pathKey = "";
        Diagnosis cardDiagnosis;
        int documentType = -1;
        List<GuidedPath> paths;
        string openPath = "First 10 minutes";
        bool teacherMode;
        System.Speech.Synthesis.SpeechSynthesizer speech;
        Tile speakingButton;

        public UnstuckPane() : this(new Telemetry(), id => { }) { }
        internal void Initialize(Telemetry logger, Action<string> handler) { log = logger; action = handler; }

        public UnstuckPane(Telemetry log, Action<string> action, IPaneSettings settings = null, float scale = 0, bool? highContrast = null)
        {
            this.log = log; this.action = action; this.settings = settings ?? new RegistryPaneSettings();
            scaleOverride = scale;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            skin = new Skin(MakeTheme(highContrast));
            MinimumSize = new Size(200, 120);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            Guard("help_load", () => help = KnowledgeBase.Embedded);
            Guard("words_load", () => words = Glossary.Embedded);

            // Body first, then the docked bars above it (WinForms docks in reverse z-order).
            body = new Column(skin, scrolls: true) { Dock = DockStyle.Fill, Gap = 10, Name = "Body" };
            Controls.Add(body);
            tabBar = new Panel { Dock = DockStyle.Top, Name = "Tabs" };
            helpTab = new Tile(skin, "Help", TileStyle.Tab) { Selected = true, Name = "HelpTab" };
            practiceTab = new Tile(skin, "Practice", TileStyle.Tab) { Name = "PracticeTab" };
            tabBar.Controls.Add(helpTab); tabBar.Controls.Add(practiceTab);
            tabBar.Layout += (s, e) => { int w = tabBar.Width / 2; helpTab.SetBounds(0, 0, w, tabBar.Height); practiceTab.SetBounds(w, 0, tabBar.Width - w, tabBar.Height); };
            helpTab.Click += (s, e) => Guard("tab_help", () => ShowTab(true));
            practiceTab.Click += (s, e) => Guard("tab_practice", () => ShowTab(false));
            Tip(helpTab, "Search for help and see what SOLIDWORKS is showing right now.");
            Tip(practiceTab, "Step-by-step practice parts. The boxes tick themselves when SOLIDWORKS shows the step is done.");
            Controls.Add(tabBar);
            header = new Panel { Dock = DockStyle.Top, Name = "Header" };
            logo = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "IDEA Unstuck icon", TabStop = false };
            Guard("icon_load", () => { using (var st = typeof(UnstuckPane).Assembly.GetManifestResourceStream("IdeaUnstuck.AddIn.icon-64.png")) if (st != null) using (var src = Image.FromStream(st)) logo.Image = new Bitmap(src); });
            title = new Label { Text = "IDEA Unstuck", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, AccessibleName = "IDEA Unstuck" };
            title.Click += (s, e) => Guard("teacher_reveal", () => { if ((ModifierKeys & Keys.Control) != 0) { teacherMode = !teacherMode; export.Visible = teacherMode; Reflow(); } });
            header.Controls.Add(logo); header.Controls.Add(title);
            for (int i = 0; i < 3; i++)
            {
                int size = i;
                var b = new Tile(skin, Theme.TextSizeNames[i], TileStyle.HeaderToggle) { Name = "TextSize" + i };
                b.AccessibleName = new[] { "Normal text", "Bigger text", "Biggest text" }[i];
                b.Click += (s, e) => Guard("text_size", () => SetTextSize(size));
                Tip(b, new[] { "Normal text size.", "Bigger text.", "Biggest text." }[i] + " Remembered for your Windows account.");
                sizeButtons[i] = b; header.Controls.Add(b);
            }
            header.Layout += (s, e) => LayoutHeader();
            Controls.Add(header);

            // Help view
            helpView = new Column(skin) { Gap = 10, Name = "HelpView" };
            message = new Column(skin) { Visible = false, Padding = new Padding(10), Name = "Message" };
            messageText = new Words(skin, "");
            var messageOk = new Tile(skin, "OK", TileStyle.Link);
            messageOk.Click += (s, e) => Guard("message_ok", () => { message.Visible = false; Reflow(); });
            message.Controls.Add(messageText); message.Controls.Add(messageOk);
            welcome = new Column(skin) { Card = true, Padding = new Padding(10), Gap = 4, Name = "Welcome" };
            welcome.Controls.Add(new Words(skin, "Welcome to IDEA Unstuck", TextRole.Bold));
            welcome.Controls.Add(new Words(skin, "1. Stuck? Type what is happening in the box above, in your own words."));
            welcome.Controls.Add(new Words(skin, "2. Or pick one of the common problems."));
            welcome.Controls.Add(new Words(skin, "3. The Practice tab walks you through your first part."));
            var gotIt = new Tile(skin, "Got it", TileStyle.Secondary) { Name = "WelcomeOk" };
            gotIt.Click += (s, e) => Guard("welcome_ok", () => { this.settings.WelcomeDismissed = true; welcome.Visible = false; log.Write("button_pressed", new { action = "welcome_dismissed" }); Reflow(); });
            welcome.Controls.Add(gotIt);
            welcome.Visible = !this.settings.WelcomeDismissed;
            search = new SearchBox(skin, Placeholder) { Name = "SearchBox" };
            Tip(search.Box, "Type a few words, like: my lines are red. Press Enter to open the top answer. Press Esc to go back to SOLIDWORKS.");
            search.Box.TextChanged += (s, e) => Guard("help_search", SearchChanged);
            search.Box.KeyDown += (s, e) => Guard("search_key", () => SearchKey(e));
            search.Box.GotFocus += (s, e) => search.Invalidate();
            search.Box.LostFocus += (s, e) => search.Invalidate();
            search.Box.Hint = Placeholder;
            results = new Column(skin) { Gap = 4, Visible = false, Name = "Results" };
            // Live check of the open part, as in v0.1 and v0.2: redrawn whenever SOLIDWORKS
            // reports something different, never otherwise.
            rightNow = new Column(skin) { Padding = new Padding(14, 10, 10, 10), Gap = 6, Visible = false, Name = "RightNow" };
            rightNow.Controls.Add(new Words(skin, "Your part right now", TextRole.SmallBold) { Soft = true });
            rightNowText = new Words(skin, "", TextRole.Bold) { Name = "RightNowText" };
            statusText = new Words(skin, "") { Soft = true, Name = "StatusLine" };
            sketchText = new Words(skin, "") { Soft = true, Name = "SketchLine" };
            rightNowButton = new Tile(skin, "", TileStyle.Primary) { Name = "RightNowButton", Visible = false };
            rightNowButton.Click += (s, e) => Guard("right_now", RightNowPressed);
            issues = new Column(skin) { Gap = 6, Name = "Issues" };
            rightNow.Controls.Add(rightNowText); rightNow.Controls.Add(statusText); rightNow.Controls.Add(sketchText); rightNow.Controls.Add(rightNowButton); rightNow.Controls.Add(issues);
            noDocument = new Column(skin) { Padding = new Padding(14, 10, 10, 10), Gap = 8, Visible = false, Name = "NoDocument" };
            noDocument.Controls.Add(new Words(skin, "Open or start a part", TextRole.Bold));
            noDocument.Controls.Add(new Words(skin, "This helper reads your part while you work. Start a new part, or open yours with File > Open.") { Soft = true });
            var newPart = new Tile(skin, "New part", TileStyle.Primary) { Name = "NewPart" };
            newPart.Click += (s, e) => Guard("new_part", () => Act("newpart"));
            Tip(newPart, "Starts a new, empty part, the same as File > New > Part.");
            noDocument.Controls.Add(newPart);
            // IDEA Armory: only for a file inside the Armory folder. One button, chosen by the file's state.
            armoryCard = new Column(skin) { Padding = new Padding(14, 10, 10, 10), Gap = 6, Visible = false, Name = "ArmoryCard" };
            armoryCard.Controls.Add(new Words(skin, "IDEA Armory", TextRole.SmallBold) { Soft = true });
            armoryHeadline = new Words(skin, "", TextRole.Bold) { Name = "ArmoryHeadline" };
            armoryDetail = new Words(skin, "") { Soft = true, Name = "ArmoryDetail" };
            armoryButton = new Tile(skin, "", TileStyle.Primary) { Name = "ArmoryButton", Visible = false };
            armoryButton.Click += (s, e) => Guard("armory_button", () => ArmoryPressed(armoryView.ButtonVerb));
            armoryNote = new Words(skin, "") { Soft = true, Name = "ArmoryNote" };
            armoryShow = new Tile(skin, ArmoryCard.ShowLabel, TileStyle.Link) { Name = "ArmoryShow", Visible = false };
            armoryShow.Click += (s, e) => Guard("armory_show", () => ArmoryPressed(armoryView.LinkVerb));
            Tip(armoryShow, "Opens IDEA Armory on this file, so you can see who has it and its history.");
            foreach (Control c in new Control[] { armoryHeadline, armoryDetail, armoryButton, armoryNote, armoryShow }) armoryCard.Controls.Add(c);
            home = new Column(skin) { Gap = 4, Name = "Home" };
            browse = new Column(skin) { Gap = 4, Visible = false, Name = "Browse" };
            answer = new Column(skin) { Gap = 8, Visible = false, Name = "Answer" };
            export = new Tile(skin, "Teacher export", TileStyle.Secondary) { Visible = false, Name = "TeacherExport" };
            export.Click += (s, e) => Guard("export", () => Act("export"));
            Tip(export, "Saves today's local log to the Desktop as a ZIP. Nothing is sent anywhere.");
            BuildHome();
            foreach (Control c in new Control[] { message, search, welcome, results, rightNow, noDocument, armoryCard, home, answer, export }) helpView.Controls.Add(c);
            if (help == null) { search.Enabled = false; home.Controls.Clear(); home.Controls.Add(new Words(skin, "Help could not load. Raise your hand.")); }

            practiceView = new Column(skin) { Gap = 6, Visible = false, Name = "PracticeView" };
            body.Controls.Add(helpView); body.Controls.Add(practiceView);
            ApplyTheme();
            Resize += (s, e) => Guard("pane_resize", () => { LayoutHeader(); Reflow(); });
        }

        Theme MakeTheme(bool? highContrast = null)
        {
            float scale = scaleOverride > 0 ? scaleOverride : DeviceDpi / 96f;
            // In the harness the scale is simulated, so the fonts are scaled with it.
            fontScale = scaleOverride > 0 ? scaleOverride : 1f;
            return new Theme(scale, settings.TextSize, highContrast ?? skin?.T.HighContrast, fontScale);
        }

        void ApplyTheme()
        {
            var t = skin.T;
            BackColor = t.Page; body.BackColor = t.Page; helpView.BackColor = t.Page; practiceView.BackColor = t.Page;
            body.Padding = new Padding(t.Px(10), t.Px(10), t.Px(10), t.Px(14));
            header.BackColor = t.Header; title.ForeColor = t.HeaderInk; title.Font = t.HeaderFont; title.BackColor = t.Header;
            header.Height = t.Px(40);
            tabBar.Height = t.Px(38); tabBar.BackColor = t.Panel;
            message.BackColor = t.Message; welcome.BackColor = t.Row; rightNow.BackColor = t.Row; rightNow.Edge = t.CardEdge;
            noDocument.BackColor = t.Row; noDocument.Edge = t.CardEdge; answer.BackColor = t.Page;
            armoryCard.BackColor = t.Row; armoryCard.Edge = t.PanelBorder;
            search.ApplyTheme();
            for (int i = 0; i < 3; i++) sizeButtons[i].Selected = t.TextSize == i;
            ForEachDeep(this, c => c.Invalidate());
            LayoutHeader();
            Reflow();
        }

        void LayoutHeader()
        {
            var t = skin.T; int h = header.Height; int pad = t.Px(8);
            int icon = t.Px(22);
            logo.SetBounds(pad, (h - icon) / 2, icon, icon);
            int bh = t.Px(26), gap = t.Px(3);
            var widths = sizeButtons.Select(b => Math.Max(t.Px(28), TextRenderer.MeasureText(b.Text, t.HeaderSmall).Width + t.Px(10))).ToArray();
            int x = header.Width - pad - widths.Sum() - gap * 2;
            int bx = x;
            for (int i = 0; i < 3; i++) { sizeButtons[i].SetBounds(bx, (h - bh) / 2, widths[i], bh); bx += widths[i] + gap; }
            title.SetBounds(pad + icon + t.Px(6), 0, Math.Max(10, x - (pad + icon + t.Px(6)) - gap), h);
        }

        void SetTextSize(int size)
        {
            settings.TextSize = size;
            log.Write("button_pressed", new { action = "text_size", size = Theme.TextSizeNames[size] });
            skin.T = MakeTheme();
            ApplyTheme();
            // Rebuild what is on screen, so every line is measured in the new size.
            if (openEntry != null) { var e = openEntry; var back = history.ToArray(); openEntry = null; OpenEntry(e, "text_size"); history.Clear(); foreach (var h in back.Reverse()) history.Push(h); }
            if (paths != null) { BuildPractice(); Reflow(); }
        }

        /// <summary>Harness hook: same as the student pressing A, A+ or A++.</summary>
        internal void UseTextSize(int size) => SetTextSize(size);

        static void ForEachDeep(Control c, Action<Control> f) { foreach (Control child in c.Controls) { f(child); ForEachDeep(child, f); } }

        /// <summary>Lays out every nested stack from the inside out, keeping the reader's scroll position.</summary>
        void Reflow()
        {
            var keep = body.AutoScrollPosition;
            // Top down, visible parts only: each container places its children at
            // the width it was just given. Hidden lists (the full library) cost nothing.
            void Down(Control c)
            {
                if (c is Column || c is Row || c is CheckRow) c.PerformLayout();
                foreach (Control child in c.Controls) if (Column.IsShown(child) && child.Controls.Count > 0 && !(child is SearchBox)) Down(child);
            }
            Down(body);
            body.AutoScrollPosition = new Point(0, -keep.Y);
            body.Invalidate(true);
        }

        void Guard(string name, Action call) { try { call(); } catch (Exception ex) { log?.Exception(name, ex); } }
        void Tip(Control c, string text) { if (!string.IsNullOrEmpty(text)) tips.SetToolTip(c, text); }
        void Act(string id) { try { action?.Invoke(id); } catch (Exception ex) { log.Exception("pane_action." + id, ex); } }

        // ---------- Help: home ----------
        void BuildHome()
        {
            if (help == null) return;
            home.Controls.Add(new Words(skin, "Common problems", TextRole.Bold) { Name = "CommonHeading" });
            foreach (var id in KnowledgeBase.CommonProblems) { var e = help.Find(id); if (e != null) home.Controls.Add(EntryTile(e, "common")); }
            browseToggle = new Tile(skin, "Browse all answers", TileStyle.Group) { Expander = true, Name = "BrowseAll" };
            browseToggle.Detail = help.Entries.Count + " answers, grouped by kind";
            browseToggle.Click += (s, e) => Guard("browse", () => {
                browse.Visible = !browse.Visible; browseToggle.Expanded = browse.Visible; browseToggle.UpdateName(); browseToggle.Invalidate();
                log.Write("button_pressed", new { action = "browse", open = browse.Visible }); Reflow(); });
            Tip(browseToggle, "Every answer in the library, in three groups.");
            home.Controls.Add(browseToggle);
            foreach (var kind in KnowledgeBase.Kinds)
            {
                var list = help.Entries.Where(x => x.Kind == kind).ToList();
                var toggle = new Tile(skin, KnowledgeBase.KindLabel(kind) + " (" + list.Count + ")", TileStyle.Group) { Expander = true, Name = "Group_" + kind };
                var box = new Column(skin) { Gap = 4, Visible = false, Name = "GroupList_" + kind };
                foreach (var e in list) box.Controls.Add(EntryTile(e, "browse", showTag: false));
                toggle.Click += (s, e) => Guard("group", () => { box.Visible = !box.Visible; toggle.Expanded = box.Visible; toggle.UpdateName(); toggle.Invalidate(); Reflow(); });
                groupToggles[kind] = toggle; groupLists[kind] = box;
                browse.Controls.Add(toggle); browse.Controls.Add(box);
            }
            home.Controls.Add(browse);
        }

        Tile EntryTile(HelpEntry e, string source, bool showTag = true)
        {
            var tile = new Tile(skin, e.Title, TileStyle.Row) { Name = "Entry_" + e.Id };
            if (showTag) { tile.Tag2 = KnowledgeBase.KindLabel(e.Kind); tile.TagKind = e.Kind; }
            tile.UpdateName();
            Tip(tile, e.Fix);
            tile.Click += (s, ev) => Guard("open_entry", () => OpenEntry(e, source));
            return tile;
        }

        // ---------- Help: search ----------
        IReadOnlyList<HelpResult> shown = new HelpResult[0];
        void SearchChanged()
        {
            if (help == null) return;
            var q = search.Box.Text;
            if (openEntry != null) CloseAnswer(false);
            ClearChildren(results);
            if (string.IsNullOrWhiteSpace(q)) { results.Visible = false; home.Visible = true; shown = new HelpResult[0]; Reflow(); return; }
            var watch = Stopwatch.StartNew();
            shown = help.Search(q);
            results.SuspendLayout();
            results.Visible = true; home.Visible = false;
            if (shown.Count == 0)
            {
                results.Controls.Add(new Words(skin, "No answer matched those words. Try one short word you can see on the screen, like sketch, extrude, red, tree or units. Or pick a common problem below.") { Name = "NoMatch" });
                var back = new Tile(skin, "Show common problems", TileStyle.Link) { Name = "ShowCommon" };
                back.Click += (s, e) => Guard("show_common", () => { home.Visible = true; Reflow(); });
                results.Controls.Add(back);
            }
            else foreach (var r in shown) results.Controls.Add(EntryTile(r.Entry, "search"));
            results.ResumeLayout(false);
            LastSearchMs = watch.Elapsed.TotalMilliseconds;
            Reflow();
            LastSearchMs = watch.Elapsed.TotalMilliseconds;
        }
        internal double LastSearchMs { get; private set; }
        internal double LastOpenBuildMs { get; private set; }
        internal double LastOpenLayoutMs { get; private set; }

        void SearchKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = e.SuppressKeyPress = true;
                if (shown.Count > 0) OpenEntry(shown[0].Entry, "enter");
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = e.SuppressKeyPress = true;
                search.Box.Text = "";
                log.Write("button_pressed", new { action = "escape_to_solidworks" });
                Act("focus-sw");
            }
        }

        // ---------- Help: answer ----------
        void OpenEntry(HelpEntry e, string source)
        {
            if (openEntry != null && openEntry != e) history.Push(openEntry);
            openEntry = e;
            log.Write("help_opened", new { id = e.Id, source, query = source == "search" || source == "enter" ? search.Box.Text : null });
            StopSpeech();
            var watch = Stopwatch.StartNew();
            answer.SuspendLayout(); helpView.SuspendLayout();
            try { BuildAnswer(e); } finally { answer.ResumeLayout(false); helpView.ResumeLayout(false); }
            double built = watch.Elapsed.TotalMilliseconds;
            results.Visible = false; home.Visible = false; rightNow.Visible = false; noDocument.Visible = false; armoryCard.Visible = false; welcome.Visible = false;
            answer.Visible = true;
            Reflow();
            body.AutoScrollPosition = new Point(0, 0);
            LastOpenBuildMs = built; LastOpenLayoutMs = watch.Elapsed.TotalMilliseconds - built;
        }

        void BuildAnswer(HelpEntry e)
        {
            ClearChildren(answer);
            var t = skin.T;
            var back = new Tile(skin, history.Count > 0 ? "< Back" : string.IsNullOrWhiteSpace(search.Box.Text) ? "< Back to the list" : "< Back to results", TileStyle.Link) { Name = "Back" };
            back.Click += (s, ev) => Guard("answer_back", GoBack);
            Tip(back, "Go back.");
            answer.Controls.Add(back);
            answer.Controls.Add(new Words(skin, KnowledgeBase.KindLabel(e.Kind), TextRole.SmallBold) { Soft = true });
            answer.Controls.Add(new Words(skin, e.Title, TextRole.Title) { Name = "AnswerTitle" });
            var fix = new Words(skin, e.Fix, TextRole.Bold) { Name = "AnswerFix" };
            Tip(fix, words?.Tip(e.Fix));
            answer.Controls.Add(fix);
            var steps = new Column(skin) { Gap = 8, Name = "Steps" };
            for (int i = 0; i < e.Steps.Count; i++)
            {
                var st = e.Steps[i];
                var view = new StepView(skin, i + 1, st.T, WhereTag(st.W)) { Name = "Step" + (i + 1) };
                var tip = "Where: " + WhereLong(st.W) + "." + (words?.Tip(st.T) is string g ? "\r\n\r\n" + g : "");
                Tip(view, tip);
                steps.Controls.Add(view);
            }
            if (e.Steps.Count > 0) answer.Controls.Add(steps); else steps.Dispose();
            var doIt = RescueFor(e.Id);
            if (doIt != null)
            {
                var link = new Tile(skin, "Tried the steps? " + doIt.Item2, TileStyle.Link) { Name = "AnswerDoIt" };
                link.Click += (s, ev) => Guard("answer_do_it", () => { log.Write("do_it_for_me", new { source = "answer", id = e.Id, action = doIt.Item1 }); Act(doIt.Item1); });
                Tip(link, "The helper does this one step in SOLIDWORKS for you.");
                answer.Controls.Add(link);
            }
            var why = new Words(skin, "Why: " + e.Why) { Soft = true, Name = "AnswerWhy" };
            Tip(why, words?.Tip(e.Why));
            answer.Controls.Add(why);
            answer.Controls.Add(new Words(skin, "Did that fix it?", TextRole.Bold) { Name = "FixedQuestion" });
            var row = new Row(skin) { Name = "FixedRow" };
            var yes = new Tile(skin, "Yes", TileStyle.Success) { Name = "FixedYes" };
            var no = new Tile(skin, "Not yet", TileStyle.Secondary) { Name = "FixedNo" };
            row.Controls.Add(yes); row.Controls.Add(no);
            answer.Controls.Add(row);
            var after = new Column(skin) { Gap = 4, Visible = false, Name = "AfterFeedback" };
            answer.Controls.Add(after);
            yes.Click += (s, ev) => Guard("fixed_yes", () => {
                log.Write("help_feedback", new { id = e.Id, fixedIt = true });
                ClearChildren(after); after.Controls.Add(new Words(skin, "Nice work. Keep going.", TextRole.Bold)); after.Visible = true; Reflow(); });
            no.Click += (s, ev) => Guard("fixed_no", () => {
                log.Write("help_feedback", new { id = e.Id, fixedIt = false });
                ClearChildren(after);
                if (e.Related.Count > 0) after.Controls.Add(new Words(skin, "Try one of these:", TextRole.Bold));
                foreach (var id in e.Related) { var r = help.Find(id); if (r != null) after.Controls.Add(EntryTile(r, "related")); }
                after.Controls.Add(new Words(skin, "Still stuck? Raise your hand.", TextRole.Bold) { Name = "RaiseHand" });
                after.Visible = true; Reflow(); });
            Tip(yes, "Tell the helper this answer worked.");
            Tip(no, "Shows answers to related problems.");
            var read = new Tile(skin, "Read it to me", TileStyle.Secondary) { Name = "ReadAloud" };
            read.Click += (s, ev) => Guard("read_aloud", () => ReadAloud(e, read));
            Tip(read, "Reads this answer out loud. Press again to stop.");
            answer.Controls.Add(read);
            var copy = new Tile(skin, "Copy for AI", TileStyle.Link) { Name = "CopyForAi" };
            copy.Click += (s, ev) => Guard("copy_ai", () => Act("copy:" + e.Id));
            Tip(copy, "Copies a description of your part and this problem, so you can paste it into an AI chat if you choose. Nothing is sent.");
            answer.Controls.Add(copy);
        }

        static Tuple<string, string> RescueFor(string id)
        {
            switch (id)
            {
                case "lost-part": return Tuple.Create("find", "Find my part");
                case "units-mm": return Tuple.Create("units", "Set units to inches");
                case "left-sketch": return Tuple.Create("edit", "Get back into my sketch");
                case "rollback": return Tuple.Create("roll", "Roll to end");
                default: return null;
            }
        }

        void GoBack()
        {
            if (history.Count > 0) { var prev = history.Pop(); openEntry = null; OpenEntry(prev, "back"); return; }
            CloseAnswer(true);
        }

        void CloseAnswer(bool relayout)
        {
            StopSpeech();
            openEntry = null; history.Clear();
            ClearChildren(answer); answer.Visible = false;
            bool typing = !string.IsNullOrWhiteSpace(search.Box.Text);
            results.Visible = typing; home.Visible = !typing;
            welcome.Visible = !settings.WelcomeDismissed;
            ShowCard();
            if (relayout) Reflow();
        }

        void ReadAloud(HelpEntry e, Tile button)
        {
            if (speech != null && speech.State == System.Speech.Synthesis.SynthesizerState.Speaking) { StopSpeech(); button.Text = "Read it to me"; return; }
            // The completed handler resets whichever button started the reading. It used to
            // keep the first answer's button, so a later answer stayed on "Stop reading".
            if (speech == null) { speech = new System.Speech.Synthesis.SpeechSynthesizer(); speech.Rate = -1; speech.SpeakCompleted += (s, a) => Guard("speech_done", () => { var b = speakingButton; if (b != null && !b.IsDisposed) b.Text = "Read it to me"; }); }
            speakingButton = button;
            var text = e.Title + ". " + e.Fix + " " + string.Join(" ", e.Steps.Select((st, i) => "Step " + (i + 1) + ". " + st.T)) + (e.Steps.Count == 0 ? " " + e.Why : "");
            log.Write("button_pressed", new { action = "read_aloud", id = e.Id });
            speech.SpeakAsync(text);
            button.Text = "Stop reading";
        }
        void StopSpeech() { try { speech?.SpeakAsyncCancelAll(); } catch (Exception ex) { log?.Exception("speech_stop", ex); } }

        static string WhereTag(string w)
        {
            switch (w)
            {
                case "tree": case "property": case "rollback": return "Left panel";
                case "ribbon": return "Top ribbon";
                case "tabs": return "Top tabs";
                case "menu": return "Top menu";
                case "units": return "Bottom-right corner";
                case "status": return "Bottom bar";
                case "corner": return "Top-right corner";
                case "headsup": return "Above the part";
                case "graphics": return "Middle of the screen";
                case "taskpane": return "Right panel";
                case "keyboard": return "Keyboard";
                case "mouse": return "Mouse";
                default: return "";
            }
        }
        static string WhereLong(string w)
        {
            switch (w)
            {
                case "menu": return "the menus at the very top"; case "tabs": return "the tabs at the top (Features, Sketch, Evaluate)";
                case "ribbon": return "the tool buttons under the tabs"; case "tree": return "the tree on the left";
                case "property": return "the settings panel on the left, with the green check"; case "rollback": return "the yellow and black bar in the tree";
                case "graphics": return "the big part area"; case "headsup": return "the small view tools above the part";
                case "corner": return "the top-right corner of the part area"; case "taskpane": return "the panel on the far right";
                case "status": return "the bar along the bottom"; case "units": return "the bottom-right corner";
                case "keyboard": return "your keyboard"; case "mouse": return "your mouse";
                default: return "the SOLIDWORKS window";
            }
        }

        // ---------- Your part right now (live status) ----------
        static readonly HashSet<string> CardActions = new HashSet<string> { "units", "edit", "roll", "undo", "front" };
        static readonly HashSet<string> CardIds = new HashSet<string> { "wrong-document", "still-drawing", "tree-gone", "wrong-select", "rebuild" };
        /// <summary>The first diagnosis the helper can act on or is sure about, or null.</summary>
        public static Diagnosis Confident(IEnumerable<Diagnosis> list) => list?.FirstOrDefault(d => d.Id != "stuck" && d.Id != "read-incomplete" && d.Id != "unsaved" &&
            (d.IsError || (d.Action != null && CardActions.Contains(d.Action)) || CardIds.Contains(d.Id)));
        static string ActionLabel(string a) => a == "units" ? "Set units to inches" : a == "roll" ? "Roll to end" : a == "undo" ? "Undo" : a == "front" ? "Start a sketch on the Front Plane" : a == "edit" ? "Get back into my sketch" : null;

        void ShowCard()
        {
            bool answerOpen = openEntry != null;
            noDocument.Visible = !answerOpen && documentType == 0;
            rightNow.Visible = !answerOpen && documentType != 0;
            armoryCard.Visible = !answerOpen && documentType != 0 && armoryView.Visible;
        }

        void ArmoryPressed(string verb)
        {
            if (string.IsNullOrEmpty(verb)) return;
            log.Write("button_pressed", new { action = "armory", verb, state = armoryView.State });
            Act("armory:" + verb);
        }

        void BuildArmory(ArmoryCardView v)
        {
            armoryHeadline.Text = v.Headline;
            armoryDetail.Text = v.Detail; armoryDetail.Visible = v.Detail.Length > 0;
            armoryNote.Text = v.Note; armoryNote.Visible = v.Note.Length > 0;
            armoryButton.Visible = v.ButtonLabel != null;
            if (v.ButtonLabel != null) { armoryButton.Text = v.ButtonLabel; armoryButton.UpdateName(); tips.SetToolTip(armoryButton, v.ButtonTip); }
            armoryShow.Visible = v.LinkVerb != null;
        }

        void RightNowPressed()
        {
            var d = cardDiagnosis; if (d == null) return;
            log.Write("right_now_pressed", new { d.Id, d.Action });
            if (d.Action != null && CardActions.Contains(d.Action)) Act(d.Action);
            else { var e = help?.ForDiagnosis(d.Id); if (e != null) OpenEntry(e, "right_now"); }
        }

        void BuildStatus(StateSnapshot state, List<Diagnosis> list)
        {
            var t = skin.T;
            var ordered = (list ?? new List<Diagnosis>()).OrderByDescending(x => x.IsError).ToList();
            int errors = ordered.Count(x => x.IsError);
            if (ordered.Count == 0) { rightNowText.Text = "Looks good. Nothing to fix right now."; rightNowText.InkColor = t.Green; }
            else if (errors > 0) { rightNowText.Text = errors == 1 ? "1 thing to fix" + (ordered.Count > 1 ? ", " + (ordered.Count - 1) + " to check" : "") : errors + " things to fix" + (ordered.Count > errors ? ", " + (ordered.Count - errors) + " to check" : ""); rightNowText.InkColor = System.Drawing.Color.FromArgb(0xa3, 0x2a, 0x2a); }
            else { rightNowText.Text = ordered.Count == 1 ? "1 thing to check" : ordered.Count + " things to check"; rightNowText.InkColor = null; }
            statusText.Text = state?.StatusLine ?? "";
            var sketch = state == null || state.DocumentType != 1 ? null : state.InSketch ? state.Sketch : state.BodyCount == 0 ? state.LastSketch : null;
            sketchText.Text = sketch == null ? "" : sketch.Describe();
            sketchText.Visible = sketchText.Text.Length > 0;
            Tip(sketchText, "What SOLIDWORKS reports about the sketch: its drawing items, closed and open outlines, and whether its sizes are locked.");
            cardDiagnosis = Confident(ordered.Where(x => x.Action == null || CardActions.Contains(x.Action)));
            var label = cardDiagnosis?.Action != null ? ActionLabel(cardDiagnosis.Action) : null;
            rightNowButton.Visible = label != null;
            if (label != null)
            {
                rightNowButton.Text = label; rightNowButton.UpdateName();
                tips.SetToolTip(rightNowButton, "The helper does this for you in SOLIDWORKS: " + label + ". Fixes: " + cardDiagnosis.Title);
            }
            issues.SuspendLayout();
            try
            {
                ClearChildren(issues);
                foreach (var d in ordered)
                {
                    var row = new Column(skin) { Padding = new Padding(t.Px(10), t.Px(6), t.Px(8), t.Px(6)), Gap = 2, Edge = d.IsError ? System.Drawing.Color.FromArgb(0xa3, 0x2a, 0x2a) : t.PanelBorder, BackColor = t.Page, Name = "Issue_" + d.Id.Split(':')[0] };
                    row.Controls.Add(new Words(skin, d.Title, TextRole.Bold));
                    row.Controls.Add(new Words(skin, d.Meaning));
                    row.Controls.Add(new Words(skin, "Next: " + d.NextClick) { Soft = true });
                    var entry = help?.ForDiagnosis(d.Id);
                    if (entry != null)
                    {
                        var how = new Tile(skin, "Show me how", TileStyle.Link);
                        var target = entry;
                        how.Click += (s, e) => Guard("issue_help", () => OpenEntry(target, "status"));
                        Tip(how, target.Title);
                        row.Controls.Add(how);
                    }
                    issues.Controls.Add(row);
                }
            }
            finally { issues.ResumeLayout(false); }
            issues.Visible = ordered.Count > 0;
        }

        public void ShowMessage(string text)
        {
            messageText.Text = text; message.Visible = true;
            if (!helpView.Visible) ShowTab(true);
            Reflow();
        }

        /// <summary>
        /// Called by the 1.5 s poll. Changes only the card and the practice ticks,
        /// and only when they changed, so nothing moves under a reading student.
        /// </summary>
        public void Render(StateSnapshot state, List<Diagnosis> diagnoses, List<GuidedPath> guided) => Render(state, diagnoses, guided, null);

        /// <summary>The poll, with the IDEA Armory card's facts (null: no card).</summary>
        internal void Render(StateSnapshot state, List<Diagnosis> diagnoses, List<GuidedPath> guided, ArmoryFacts armory)
        {
            var watch = Stopwatch.StartNew();
            bool changed = false;
            int type = state?.DocumentType ?? 0;
            var sk = state == null ? null : state.InSketch ? state.Sketch : state.LastSketch;
            string key = type + "|" + state?.StatusLine + "|" + sk?.Describe() + "|" + string.Join("|", (diagnoses ?? new List<Diagnosis>()).Select(x => x.Id + ":" + x));
            if (key != cardKey)
            {
                cardKey = key; documentType = type; changed = true;
                if (type != 0) BuildStatus(state, diagnoses);
                ShowCard();
            }
            var view = ArmoryCard.Decide(armory);
            if (view.Key != armoryKey)
            {
                armoryKey = view.Key; armoryView = view; changed = true;
                BuildArmory(view);
                ShowCard();
            }
            string pk = guided == null ? "" : string.Join("|", guided.Select(p => p.Title + ":" + string.Concat(p.Steps.Select(s => s.Done ? "1" : "0"))));
            if (pk != pathKey) { pathKey = pk; paths = guided; BuildPractice(); changed = true; }
            if (changed) Reflow();
            LastRenderMs = watch.Elapsed.TotalMilliseconds;
            RenderCount++;
            if (changed) ChangedRenders++;
        }
        internal double LastRenderMs { get; private set; }
        internal int RenderCount { get; private set; }
        internal int ChangedRenders { get; private set; }

        // ---------- Practice ----------
        void ShowTab(bool helpTabShown)
        {
            helpView.Visible = helpTabShown; practiceView.Visible = !helpTabShown;
            helpTab.Selected = helpTabShown; practiceTab.Selected = !helpTabShown;
            helpTab.UpdateName(); practiceTab.UpdateName(); helpTab.Invalidate(); practiceTab.Invalidate();
            log.Write("button_pressed", new { action = helpTabShown ? "tab_help" : "tab_practice" });
            Reflow();
            body.AutoScrollPosition = new Point(0, 0);
        }
        /// <summary>Harness hook: same as clicking the tab.</summary>
        internal void ShowPractice(bool practice) => ShowTab(!practice);

        void BuildPractice()
        {
            practiceView.SuspendLayout();
            try { BuildPracticeInner(); } finally { practiceView.ResumeLayout(false); }
        }
        void BuildPracticeInner()
        {
            ClearChildren(practiceView);
            practiceView.Controls.Add(new Words(skin, "Practice parts", TextRole.Bold));
            practiceView.Controls.Add(new Words(skin, "Open one path. Do each step in SOLIDWORKS. Each box ticks itself when SOLIDWORKS shows the step is done.") { Soft = true });
            if (paths == null) return;
            foreach (var path in paths.OrderByDescending(p => p.Title == "First 10 minutes"))
            {
                bool open = path.Title == openPath;
                int done = path.Steps.Count(s => s.Done);
                var head = new Tile(skin, path.Title, TileStyle.Group) { Expander = true, Expanded = open, Detail = done + " of " + path.Steps.Count + " done", Name = "Path_" + path.Title.Replace(' ', '_') };
                head.UpdateName();
                var p = path;
                head.Click += (s, e) => Guard("path_expand", () => {
                    openPath = openPath == p.Title ? null : p.Title;
                    log.Write("button_pressed", new { action = "path_toggle", path = p.Title, open = openPath == p.Title });
                    BuildPractice(); Reflow(); });
                Tip(head, open ? "Close this path." : "Open this path. Only one path is open at a time.");
                practiceView.Controls.Add(head);
                if (!open) continue;
                var list = new Column(skin) { Gap = 10, Padding = new Padding(skin.T.Px(4), skin.T.Px(4), 0, skin.T.Px(8)) };
                foreach (var step in path.Steps)
                {
                    var row = new CheckRow(skin, step.Text, step.Done) { Name = "Step_" + step.Id };
                    var st = step;
                    row.Box.Click += (s, e) => Guard("check_click", () => ShowMessage(st.Done ? "Done. SOLIDWORKS shows this step is finished." : "This box ticks itself when SOLIDWORKS shows the step is done. Do the step in SOLIDWORKS."));
                    Tip(row.Box, "Ticks itself when SOLIDWORKS shows the step is done.");
                    Tip(row.Label, words?.Tip(step.Text));
                    if (step.Hint != null)
                    {
                        var hint = new Words(skin, step.Hint) { Soft = true, Visible = false };
                        var where = new Tile(skin, "Show me where", TileStyle.Link);
                        where.Click += (s, e) => Guard("show_where", () => { hint.Visible = !hint.Visible; where.Text = hint.Visible ? "Hide where" : "Show me where"; log.Write("button_pressed", new { action = "show_where", step = st.Id, open = hint.Visible }); Reflow(); });
                        Tip(where, "Shows where on the SOLIDWORKS screen to look.");
                        row.AddLink(where); row.AddLink(hint);
                    }
                    if (!step.Done && step.Action != null)
                    {
                        var doIt = new Tile(skin, "Do it for me", DoItForMeIsSmallLink ? TileStyle.Link : TileStyle.Secondary);
                        doIt.Click += (s, e) => Guard("do_it_for_me", () => { log.Write("do_it_for_me", new { source = "practice", step = st.Id, action = st.Action, path = p.Title }); Act(st.Action); });
                        Tip(doIt, "Try the step yourself first. This does it in SOLIDWORKS for you.");
                        row.AddLink(doIt);
                    }
                    list.Controls.Add(row);
                }
                practiceView.Controls.Add(list);
            }
        }

        void ClearChildren(Control parent)
        {
            while (parent.Controls.Count > 0)
            {
                var c = parent.Controls[0];
                ForEachDeep(c, x => tips.SetToolTip(x, null)); tips.SetToolTip(c, null);
                parent.Controls.Remove(c); c.Dispose();
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Guard("dpi_check", RescaleIfNeeded); }
        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Guard("dpi_change", RescaleIfNeeded); }
        void RescaleIfNeeded()
        {
            if (scaleOverride > 0 || Math.Abs(skin.T.Scale - DeviceDpi / 96f) < 0.01f) return;
            skin.T = MakeTheme(); ApplyTheme();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { speech?.Dispose(); } catch { } tips.Dispose(); var img = logo?.Image; if (logo != null) logo.Image = null; img?.Dispose(); }
            base.Dispose(disposing);
        }

        // ---------- Harness and test hooks (internal: not part of the COM surface) ----------
        internal Control Find(string name) => Controls.Find(name, true).FirstOrDefault();
        internal void TypeSearch(string text) => search.Box.Text = text;
        internal void PressEnter() => SearchKey(new KeyEventArgs(Keys.Enter));
        internal void PressEscape() => SearchKey(new KeyEventArgs(Keys.Escape));
        internal HelpEntry OpenAnswer => openEntry;
        internal string SearchText => search.Box.Text;
        internal Point ScrollPosition { get => body.AutoScrollPosition; set => body.AutoScrollPosition = value; }
        internal bool HorizontalScrollShown => body.HorizontalScroll.Visible;
        internal int BodyContentHeight => body.DisplayRectangle.Height;
        internal Control BodyPanel => body;
        internal void OpenEntryById(string id) { var e = help?.Find(id); if (e != null) OpenEntry(e, "harness"); }
        internal void SetWelcome(bool show) { welcome.Visible = show && openEntry == null; Reflow(); }
    }
}
