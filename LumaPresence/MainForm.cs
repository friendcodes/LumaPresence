using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LumaPresence
{
    /// <summary>The single window of the app. Sidebar on the left, one page at a time, live preview on the right.</summary>
    internal class MainForm : Form
    {
        // Fixed editor width. It deliberately leaves room for the page scrollbar and margins in
        // the narrowest supported window instead of creating a horizontal scroll position.
        private const int ContentWidth = 400;
        private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        private const string RunValue = "LumaPresence-FriendCodes";

        private readonly PresenceService service;
        private readonly Panel sidebar = new Panel();
        private TableLayoutPanel shellLayout;
        private readonly Panel workspace = new Panel();
        private readonly Panel contentHost = new Panel();
        private readonly Panel bottomBar = new Panel();
        private readonly Panel previewPanel = new Panel();
        private readonly PresencePreview preview = new PresencePreview();
        private readonly Label previewNote = new Label();
        private readonly Label statusLabel = new Label();
        private readonly Label statusDot = new Label();
        private readonly DsButton connectButton = new DsButton();
        private readonly DsButton updateButton = new DsButton();
        private readonly Timer clockTimer = new Timer();
        private readonly Timer saveTimer = new Timer();
        private readonly Timer previewTimer = new Timer();
        private readonly NotifyIcon tray = new NotifyIcon();
        private DsButton simpleButton;

        private readonly List<DsButton> navButtons = new List<DsButton>();
        private readonly List<Panel> pages = new List<Panel>();

        private bool loading = true;
        private bool reallyClose;
        private bool updateBusy;
        private bool updateNoticeShown;
        private bool applyingUpdate;
        private bool trayHintShown;
        private string lastClockText = "";
        private string statusOverride = "";

        // Presence page
        private DsTextBox appIdBox;
        private DsSuggestBox activityNameBox;
        private DsCombo activityTypeBox;
        private DsCombo statusDisplayBox;
        private DsSuggestBox detailsBox;
        private readonly List<int> activityTypeValues = new List<int>();
        private DsTextBox detailsUrlBox;
        private DsTextBox stateBox;
        private DsTextBox stateUrlBox;

        // Artwork page
        private DsTextBox largeImageBox;
        private DsTextBox largeTextBox;
        private DsTextBox largeLinkBox;
        private DsTextBox smallImageBox;
        private DsTextBox smallTextBox;
        private DsTextBox smallLinkBox;

        // Buttons and party page
        private DsTextBox button1TextBox;
        private DsTextBox button1UrlBox;
        private DsTextBox button2TextBox;
        private DsTextBox button2UrlBox;
        private DsNumber partySizeBox;
        private DsNumber partyMaxBox;

        // Timer page
        private DsCombo timerBox;
        private DateTimePicker customStartPicker;
        private DateTimePicker customEndPicker;
        private DsToggle customEndToggle;

        // Presets page
        private ListBox presetList;
        private DsTextBox presetNameBox;
        private DsTextBox presetSearchBox;
        private DsCombo presetSortBox;
        private DsCombo presetColorBox;
        private readonly List<PresenceProfile> visiblePresets = new List<PresenceProfile>();

        // Settings page
        private DsToggle startWithWindows;
        private DsToggle startMinimised;
        private DsToggle minimiseToTray;
        private DsToggle closeToTray;
        private DsToggle autoConnect;
        private DsToggle autoReconnect;
        private DsToggle livePreview;
        private DsToggle lowCpuMode;
        private DsToggle autoApplyPreset;
        private DsToggle rememberLastConfig;
        private DsToggle simpleModeToggle;
        private DsToggle checkForUpdatesToggle;
        private DsToggle autoInstallUpdatesToggle;
        private DsToggle prereleaseToggle;
        private DsTextBox updateRepositoryBox;
        private DsToggle autoSuggestToggle;
        private DsCombo suggestSourceBox;
        private DsToggle suggestFillLinks;
        private DsCombo pipeBox;
        private DsTextBox tmdbKeyBox;
        private DsCombo themeBox;
        private DsCombo accentPresetBox;
        private DsTextBox accentBox;
        private static readonly string[] AccentPresetHex = { "", "#5865F2", "#0EA5A4", "#22A06B", "#D98E04", "#E0526B", "#8B5CF6" };
        private DsCombo uiScaleBox;
        private DsToggle autofillEnabled;
        private DsCombo contentTypeBox;
        private DsNumber seasonBox;
        private DsNumber episodeBox;
        private DsTextBox editionBox;
        private DsTextBox chapterBox;
        private DsCombo platformProfileBox;
        private DsTextBox deviceLabelBox;
        private DsToggle showProgressPlatform;
        private DsTextBox appNameBox;
        private DsTextBox publisherNameBox;
        private DsToggle showPublisherCredit;
        private Label brandLabel;
        private Label bylineLabel;
        private DsTextBox templateDetails;
        private DsTextBox templateState;
        private DsTextBox templateLargeText;
        private DsTextBox templateButton;
        private DsToggle scraperFillImage;
        private DsToggle scraperFillButton;
        private DsToggle scraperSetName;

        public MainForm()
        {
            service = new PresenceService(this);
            service.StatusChanged += delegate { RefreshStatus(); };

            Text = Program.DisplayName;
            ClientSize = new Size(1040, 700);
            MinimumSize = new Size(860, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Base;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;

            TryLoadIcon();
            BuildShell();
            BuildPages();
            BuildTray();

            LoadFromState();
            loading = false;

            ShowPage(0);
            RefreshStatus();
            UpdatePreview();

            clockTimer.Interval = 1000;
            clockTimer.Tick += delegate { OnClockTick(); };
            clockTimer.Start();

            // Text and setting changes are saved once typing settles, not on every key press.
            saveTimer.Interval = 1000;
            saveTimer.Tick += delegate { saveTimer.Stop(); AppState.Save(); };

            previewTimer.Interval = 120;
            previewTimer.Tick += delegate { previewTimer.Stop(); UpdatePreview(); };

            Load += OnFormLoad;
            FormClosing += OnFormClosing;
            Resize += OnFormResize;
        }

        private void TryLoadIcon()
        {
            try
            {
                string path = Path.Combine(Application.StartupPath, "favicon.ico");

                if (File.Exists(path))
                    Icon = new Icon(path);
            }
            catch
            {
                // The default icon is fine.
            }
        }

        // ------------------------------------------------------------------
        // Shell
        // ------------------------------------------------------------------

        private void BuildShell()
        {
            // Use explicit table columns rather than overlapping DockStyle panels. With WinForms,
            // Fill + Left + Right docking depends on z-order and caused the editor to extend behind
            // the preview at some DPI/window sizes.
            shellLayout = new TableLayoutPanel();
            TableLayoutPanel shell = shellLayout;
            shell.Dock = DockStyle.Fill;
            shell.Margin = new Padding(0);
            shell.Padding = new Padding(0);
            shell.ColumnCount = 3;
            shell.RowCount = 1;
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 228));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(shell);

            sidebar.Dock = DockStyle.Fill;
            sidebar.Margin = new Padding(0);
            sidebar.BackColor = Theme.Darkest;
            shell.Controls.Add(sidebar, 0, 0);

            previewPanel.Dock = DockStyle.Fill;
            previewPanel.Margin = new Padding(0);
            previewPanel.BackColor = Theme.Base;
            previewPanel.Padding = new Padding(16, 20, 20, 16);
            shell.Controls.Add(previewPanel, 2, 0);

            workspace.Dock = DockStyle.Fill;
            workspace.Margin = new Padding(0);
            workspace.BackColor = Theme.Base;
            shell.Controls.Add(workspace, 1, 0);

            TableLayoutPanel editorLayout = new TableLayoutPanel();
            editorLayout.Dock = DockStyle.Fill;
            editorLayout.Margin = new Padding(0);
            editorLayout.Padding = new Padding(0);
            editorLayout.ColumnCount = 1;
            editorLayout.RowCount = 2;
            editorLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            workspace.Controls.Add(editorLayout);

            bottomBar.Dock = DockStyle.Fill;
            bottomBar.Margin = new Padding(0);
            bottomBar.BackColor = Theme.Card;
            editorLayout.Controls.Add(bottomBar, 0, 1);

            contentHost.Dock = DockStyle.Fill;
            contentHost.Margin = new Padding(0);
            contentHost.BackColor = Theme.Base;
            contentHost.Padding = new Padding(0);
            editorLayout.Controls.Add(contentHost, 0, 0);

            BuildSidebar();
            BuildBottomBar();
            BuildPreview();
        }

        private void BuildSidebar()
        {
            brandLabel = new Label();
            brandLabel.Text = Program.DisplayName;
            brandLabel.Font = Theme.FontTitle;
            brandLabel.ForeColor = Theme.TextPrimary;
            brandLabel.AutoSize = true;
            brandLabel.Location = new Point(20, 22);
            sidebar.Controls.Add(brandLabel);

            bylineLabel = new Label();
            bylineLabel.Font = Theme.FontSmall;
            bylineLabel.ForeColor = Theme.TextFaint;
            bylineLabel.AutoSize = true;
            bylineLabel.Location = new Point(22, 48);
            sidebar.Controls.Add(bylineLabel);
            ApplyBranding();

            string[] names = { "Presence", "Artwork", "Buttons and party", "Timer", "Import from web", "Presets", "Settings" };
            Ico[] icons = { Ico.Presence, Ico.Image, Ico.Link, Ico.Clock, Ico.Download, Ico.Star, Ico.Gear };
            string[] hints =
            {
                "The main text people see on your profile (Ctrl+1).",
                "Pick artwork by pasting an image link (Ctrl+2).",
                "Up to two link buttons, plus party size (Ctrl+3).",
                "Show an elapsed or remaining timer (Ctrl+4).",
                "Fill everything in automatically from IMDb, VNDB and more (Ctrl+5).",
                "Save and switch between complete setups (Ctrl+6).",
                "Startup, tray, performance, appearance and import templates (Ctrl+7)."
            };

            int y = 88;

            for (int i = 0; i < names.Length; i++)
            {
                DsButton nav = new DsButton();
                nav.Text = names[i];
                nav.Icon = icons[i];
                nav.Kind = DsButtonKind.Nav;
                nav.Align = ContentAlignment.MiddleLeft;
                nav.Size = new Size(204, 38);
                nav.Location = new Point(12, y);
                nav.ForeColor = Theme.TextSecondary;
                nav.AccessibleDescription = hints[i];
                nav.TabStop = true;

                int index = i;
                nav.Click += delegate { ShowPage(index); };

                Tips.Set(nav, hints[i]);
                sidebar.Controls.Add(nav);
                navButtons.Add(nav);

                y += 42;
            }

            simpleButton = new DsButton();
            simpleButton.Text = "Simple mode"; simpleButton.Icon = Ico.Gear; simpleButton.Kind = DsButtonKind.Ghost; simpleButton.Align = ContentAlignment.MiddleLeft;
            simpleButton.Size = new Size(204, 36); simpleButton.Location = new Point(12, y + 4); simpleButton.ForeColor = Theme.TextSecondary;
            simpleButton.Click += delegate { AppState.Options.SimpleMode = !AppState.Options.SimpleMode; ApplySimpleMode(); AppState.Save(); };
            Tips.Set(simpleButton, "Shows only the essential pages. Click again to restore every tool.");
            sidebar.Controls.Add(simpleButton); y += 42;

            DsButton clearMenuButton = new DsButton();
            clearMenuButton.Text = "Clear"; clearMenuButton.Icon = Ico.Trash; clearMenuButton.Kind = DsButtonKind.Ghost; clearMenuButton.Align = ContentAlignment.MiddleLeft;
            clearMenuButton.Size = new Size(204,36); clearMenuButton.Location = new Point(12,y+4); clearMenuButton.ForeColor=Theme.TextSecondary;
            ContextMenuStrip clearMenu = new ContextMenuStrip();
            clearMenu.Items.Add("Clear text and progress", null, delegate { ClearSection("text"); });
            clearMenu.Items.Add("Clear artwork", null, delegate { ClearSection("artwork"); });
            clearMenu.Items.Add("Clear links, buttons and party", null, delegate { ClearSection("links"); });
            clearMenu.Items.Add(new ToolStripSeparator()); clearMenu.Items.Add("Clear everything", null, delegate { ClearFields(); });
            clearMenuButton.Click += delegate { clearMenu.Show(clearMenuButton, new Point(clearMenuButton.Width,0)); }; sidebar.Controls.Add(clearMenuButton); y += 42;

            DsSeparator line = new DsSeparator();
            line.Location = new Point(20, y + 10);
            line.Width = 188;
            sidebar.Controls.Add(line);

            DsButton help = new DsButton();
            help.Text = "Help";
            help.Icon = Ico.Question;
            help.Kind = DsButtonKind.Ghost;
            help.Align = ContentAlignment.MiddleLeft;
            help.Size = new Size(204, 36);
            help.Location = new Point(12, y + 22);
            help.ForeColor = Theme.TextSecondary;
            help.Click += delegate { using (HelpForm form = new HelpForm()) form.ShowDialog(this); };
            Tips.Set(help, "Step by step setup and troubleshooting.");
            sidebar.Controls.Add(help);

            DsButton about = new DsButton();
            about.Text = "About";
            about.Icon = Ico.Info;
            about.Kind = DsButtonKind.Ghost;
            about.Align = ContentAlignment.MiddleLeft;
            about.Size = new Size(204, 36);
            about.Location = new Point(12, y + 60);
            about.ForeColor = Theme.TextSecondary;
            about.Click += delegate { using (AboutForm form = new AboutForm()) form.ShowDialog(this); };
            Tips.Set(about, "Version and credits.");
            sidebar.Controls.Add(about);
        }

        private void BuildBottomBar()
        {
            DsSeparator topLine = new DsSeparator();
            topLine.Dock = DockStyle.Top;
            bottomBar.Controls.Add(topLine);

            statusDot.Text = "\u25CF";
            statusDot.Font = new Font("Segoe UI", 10f);
            statusDot.ForeColor = Theme.TextFaint;
            statusDot.AutoSize = true;
            statusDot.Location = new Point(20, 25);
            bottomBar.Controls.Add(statusDot);

            statusLabel.Text = "Not connected";
            statusLabel.Font = Theme.FontMedium;
            statusLabel.ForeColor = Theme.TextSecondary;
            statusLabel.AutoSize = false;
            statusLabel.AutoEllipsis = true;
            statusLabel.AccessibleName = "Connection status";
            statusLabel.Location = new Point(40, 23);
            statusLabel.Height = 22;
            bottomBar.Controls.Add(statusLabel);

            connectButton.Text = "Connect";
            connectButton.Kind = DsButtonKind.Success;
            connectButton.Size = new Size(132, 38);
            connectButton.Click += delegate { ToggleConnection(); };
            Tips.Set(connectButton, "Start or stop sending your presence to Discord (Ctrl+Enter toggles the update).");
            bottomBar.Controls.Add(connectButton);

            updateButton.Text = "Update presence";
            updateButton.Kind = DsButtonKind.Primary;
            updateButton.Size = new Size(152, 38);
            updateButton.Click += delegate { PushPresence(true); };
            Tips.Set(updateButton, "Send the current fields to Discord straight away (Ctrl+Enter).");
            bottomBar.Controls.Add(updateButton);

            bottomBar.Resize += delegate { LayoutBottomBar(); };
            LayoutBottomBar();
        }

        private void LayoutBottomBar()
        {
            int right = bottomBar.ClientSize.Width - 18;
            int top = Math.Max(8, (bottomBar.ClientSize.Height - connectButton.Height) / 2);
            connectButton.Location = new Point(Math.Max(0, right - connectButton.Width), top);
            updateButton.Location = new Point(Math.Max(0, connectButton.Left - updateButton.Width - 8), top);
            statusLabel.Location = new Point(40, top + 8);
            statusLabel.Width = Math.Max(20, updateButton.Left - 52);
        }

        private void BuildPreview()
        {
            Label heading = new Label();
            heading.Text = "LIVE PREVIEW";
            heading.Font = Theme.FontLabel;
            heading.ForeColor = Theme.TextSecondary;
            heading.AutoSize = true;
            heading.Location = new Point(16, 16);
            previewPanel.Controls.Add(heading);

            preview.Location = new Point(16, 44);
            preview.Size = new Size(252, 210);
            preview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            previewPanel.Controls.Add(preview);

            previewNote.Text = "How your activity looks on your Discord profile. Buttons are visible only to other people.";
            previewNote.Font = Theme.FontSmall;
            previewNote.ForeColor = Theme.TextMuted;
            previewNote.Location = new Point(16, 266);
            previewNote.Size = new Size(252, 90);
            previewNote.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            previewPanel.Controls.Add(previewNote);

            DsButton copyPreset = new DsButton();
            copyPreset.Text = "Save as preset";
            copyPreset.Kind = DsButtonKind.Secondary;
            copyPreset.Size = new Size(252, 36);
            copyPreset.Location = new Point(16, 366);
            copyPreset.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            copyPreset.Click += delegate { ShowPage(5); QuickSavePreset(); };
            Tips.Set(copyPreset, "Store every field on every page under a name you choose.");
            previewPanel.Controls.Add(copyPreset);

            DsButton clearAll = new DsButton();
            clearAll.Text = "Clear all fields";
            clearAll.Kind = DsButtonKind.Ghost;
            clearAll.ForeColor = Theme.TextMuted;
            clearAll.Size = new Size(252, 32);
            clearAll.Location = new Point(16, 408);
            clearAll.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            clearAll.Click += delegate { ClearFields(); };
            Tips.Set(clearAll, "Empties everything except your application ID.");
            previewPanel.Controls.Add(clearAll);

            previewPanel.Resize += delegate { LayoutPreviewPanel(copyPreset, clearAll); };
            LayoutPreviewPanel(copyPreset, clearAll);
        }

        /// <summary>
        /// Keeps the preview column tidy at any window size: the two buttons sit on the bottom,
        /// and the explanation fills whatever room is left instead of sliding under them.
        /// </summary>
        private void LayoutPreviewPanel(Control savePreset, Control clearAll)
        {
            int usable = previewPanel.ClientSize.Width - 36;

            if (usable < 140)
                usable = 140;

            preview.Width = usable;
            previewNote.Width = usable;
            savePreset.Width = usable;
            clearAll.Width = usable;

            int bottom = previewPanel.ClientSize.Height - 18;

            clearAll.Location = new Point(16, Math.Max(preview.Bottom + 24, bottom - clearAll.Height));
            savePreset.Location = new Point(16, clearAll.Top - savePreset.Height - 8);

            int noteTop = preview.Bottom + 14;
            int noteRoom = savePreset.Top - 14 - noteTop;

            previewNote.Location = new Point(16, noteTop);
            previewNote.Height = noteRoom > 20 ? noteRoom : 20;
            previewNote.Visible = noteRoom > 30;
        }

        private void BuildTray()
        {
            tray.Text = Program.DisplayName;
            tray.Icon = Icon != null ? Icon : SystemIcons.Application;
            tray.Visible = true;
            tray.DoubleClick += delegate { RestoreFromTray(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Open " + Program.DisplayName, null, delegate { RestoreFromTray(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Update presence", null, delegate { PushPresence(true); });
            menu.Items.Add("Connect or disconnect", null, delegate { ToggleConnection(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { reallyClose = true; Close(); });

            tray.ContextMenuStrip = menu;
        }

        // ------------------------------------------------------------------
        // Pages
        // ------------------------------------------------------------------

        private Panel NewPage(string title, string description, out FieldStack stack)
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Theme.Base;
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(ContentWidth + 60, 0);
            page.Visible = false;
            page.Padding = new Padding(0, 0, 0, 30);

            Label heading = new Label();
            heading.Text = title;
            heading.Font = Theme.FontTitle;
            heading.ForeColor = Theme.TextPrimary;
            heading.AutoSize = true;
            heading.Location = new Point(30, 26);
            page.Controls.Add(heading);

            Label sub = new Label();
            sub.Text = description;
            sub.Font = Theme.FontSmall;
            sub.ForeColor = Theme.TextMuted;
            sub.MaximumSize = new Size(ContentWidth + 30, 0);
            sub.AutoSize = true;
            sub.Location = new Point(30, 54);
            page.Controls.Add(sub);

            stack = new FieldStack(page, 54 + sub.PreferredHeight + 18, 30, ContentWidth);

            contentHost.Controls.Add(page);
            pages.Add(page);

            return page;
        }

        private void BuildPages()
        {
            BuildPresencePage();
            BuildArtworkPage();
            BuildButtonsPage();
            BuildTimerPage();
            BuildImportPage();
            BuildPresetsPage();
            BuildSettingsPage();
        }

        private void BuildPresencePage()
        {
            FieldStack stack;
            NewPage("Presence", "Just start typing what you are watching, playing or reading. Matches from IMDb, MyAnimeList and VNDB appear underneath, and picking one fills in the title, artwork and link for you. No application ID and no accounts needed.", out stack);

            activityNameBox = stack.SuggestBox("Activity name (the big bold line)",
                "Start typing a title, e.g. Steins;Gate",
                "This is the bold title people see. Press Enter to search, then choose a match. Search-while-typing is available as an opt-in setting.", 128);
            activityNameBox.TextChanged += OnFieldChanged;
            activityNameBox.Chosen += new MediaChosenHandler(OnSuggestionChosen);

            activityTypeBox = stack.Combo("Activity type",
                "The small word in front of the title. Discord understands Playing, Listening to, Watching and Competing in. You can add your own labels, which are shown here and sent using the closest official word.",
                new object[] { "Playing" });
            activityTypeBox.SelectedIndexChanged += OnFieldChanged;

            RebuildActivityTypes(0);

            DsButton addType = stack.Button("Add a custom activity type", DsButtonKind.Secondary, 230,
                "Create your own label, such as Reading or Studying, and choose which official word Discord should use for it.");
            addType.Icon = Ico.Plus;
            addType.Click += delegate { AddCustomActivityType(); };

            stack.Space(6);

            statusDisplayBox = stack.Combo("Show in the member list",
                "Chooses which line appears next to your name in the member list.",
                new object[] { "The activity name", "The details line", "The state line" });
            statusDisplayBox.SelectedIndexChanged += OnFieldChanged;

            detailsBox = stack.SuggestBox("Details (first line)", "e.g. Spirited Away (2001)",
                "The first line under the activity title. Press Enter to search from this box too.", 128);
            detailsBox.TextChanged += OnFieldChanged;
            detailsBox.Chosen += new MediaChosenHandler(OnSuggestionChosen);

            detailsUrlBox = stack.TextBox("Details link (optional)", "https://...",
                "Turns the details line into a clickable link. Leave empty for plain text.", 512);
            detailsUrlBox.TextChanged += OnFieldChanged;

            stateBox = stack.TextBox("State (second line)", "e.g. Episode 4 of 12",
                "The second line under the activity title. Up to 128 characters.", 128);
            stateBox.TextChanged += OnFieldChanged;

            stateUrlBox = stack.TextBox("State link (optional)", "https://...",
                "Turns the state line into a clickable link.", 512);
            stateUrlBox.TextChanged += OnFieldChanged;

            stack.Space(8);
            stack.Heading("Episode, edition and platform", "Optional structured progress for TV, anime, games, software, books and visual novels.");
            contentTypeBox = stack.Combo("Content type", "Controls how progress is formatted.", new object[] { "General", "TV series", "Anime", "Movie", "Game", "Software", "Book", "Visual novel" });
            seasonBox = stack.Number("Season number", "Use 0 when the series has no seasons.", 0, 999);
            episodeBox = stack.Number("Episode number", "Shown as Episode 4 or S2 E4.", 0, 99999);
            editionBox = stack.TextBox("Edition or version", "Director's Cut, Deluxe, 2026.1...", "Useful for films, games and software.", 64);
            chapterBox = stack.TextBox("Chapter or volume", "Chapter 7, Volume 2...", "Useful for books, manga and visual novels.", 64);
            platformProfileBox = stack.Combo("Operating system or platform", "Choose the platform shown in the presence.", new object[] { "Automatic", "Windows", "macOS", "Linux", "Web", "Android", "iOS", "Console", "Other" });
            deviceLabelBox = stack.TextBox("Device or setup label", "Studio PC, MacBook, browser...", "An optional custom device label.", 64);
            showProgressPlatform = stack.Toggle("Show progress and platform", "Appends the configured episode, edition, chapter and platform to the state line.", "");
            contentTypeBox.SelectedIndexChanged += OnFieldChanged; seasonBox.ValueChanged += OnFieldChanged; episodeBox.ValueChanged += OnFieldChanged;
            editionBox.TextChanged += OnFieldChanged; chapterBox.TextChanged += OnFieldChanged; platformProfileBox.SelectedIndexChanged += OnFieldChanged; deviceLabelBox.TextChanged += OnFieldChanged; showProgressPlatform.CheckedChanged += OnFieldChanged;

            stack.Space(10);

            appIdBox = stack.TextBox("Discord application ID (optional)", "Leave empty to use the built in one",
                "You do not need this. Leave it empty and the app uses its own built in Discord application, while your activity name above is still what everyone sees. Fill it in only if you want your presence tied to an application you own, or if you want to use artwork you uploaded to it.", 32);
            appIdBox.TextChanged += OnFieldChanged;

            DsButton openPortal = stack.Button("Open the developer portal", DsButtonKind.Ghost, 230,
                "Opens discord.com/developers/applications in your browser.");
            openPortal.Icon = Ico.External;
            openPortal.Click += delegate { Net.OpenInBrowser("https://discord.com/developers/applications"); };

            stack.Note("Tip: press Update presence at the bottom whenever you change something while connected.");
        }

        /// <summary>Fills the activity type list with the four official verbs plus any custom labels.</summary>
        private void RebuildActivityTypes(int keepValue)
        {
            if (activityTypeBox == null)
                return;

            bool wasLoading = loading;
            loading = true;

            activityTypeBox.Items.Clear();
            activityTypeValues.Clear();

            activityTypeBox.Items.Add("Playing");
            activityTypeValues.Add(0);
            activityTypeBox.Items.Add("Listening to");
            activityTypeValues.Add(2);
            activityTypeBox.Items.Add("Watching");
            activityTypeValues.Add(3);
            activityTypeBox.Items.Add("Competing in");
            activityTypeValues.Add(5);

            foreach (CustomActivityType custom in AppState.Options.CustomTypes)
            {
                activityTypeBox.Items.Add(custom.Label + "   (sent as " + OfficialName(custom.BaseType) + ")");
                activityTypeValues.Add(custom.BaseType);
            }

            int index = activityTypeValues.IndexOf(keepValue);
            activityTypeBox.SelectedIndex = index < 0 ? 0 : index;

            loading = wasLoading;
        }

        private static string OfficialName(int type)
        {
            switch (type)
            {
                case 2: return "Listening to";
                case 3: return "Watching";
                case 5: return "Competing in";
                default: return "Playing";
            }
        }

        /// <summary>Asks for a label and which official verb it should be sent as.</summary>
        private void AddCustomActivityType()
        {
            using (CustomTypeDialog dialog = new CustomTypeDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                CustomActivityType created = new CustomActivityType();
                created.Label = dialog.Label;
                created.BaseType = dialog.BaseType;

                AppState.Options.CustomTypes.Add(created);
                AppState.Save();

                RebuildActivityTypes(created.BaseType);
                activityTypeBox.SelectedIndex = activityTypeBox.Items.Count - 1;
                AppState.Current.ActivityTypeLabel = created.Label;

                OnFieldChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>Runs when a web suggestion is picked from either search box.</summary>
        private void OnSuggestionChosen(MediaItem item)
        {
            ApplyImport(item);
        }

        private void BuildArtworkPage()
        {
            FieldStack stack;
            NewPage("Artwork", "Forget asset keys. Paste a direct image link and it is used exactly as it is. Uploaded asset names still work if you prefer them.", out stack);

            largeImageBox = stack.TextBox("Large image", "Paste an image link, e.g. https://.../poster.jpg",
                "Paste any direct image URL (ending in .png, .jpg, .gif or .webp). You can also type the name of an asset you uploaded to your Discord application.", 512);
            largeImageBox.TextChanged += OnFieldChanged;

            DsButton pasteLarge = stack.Button("Paste from clipboard", DsButtonKind.Secondary, 200,
                "Pastes whatever link is on your clipboard into the large image box.");
            pasteLarge.Click += delegate { PasteInto(largeImageBox); };

            largeTextBox = stack.TextBox("Large image tooltip", "Shown when someone hovers the big image",
                "Optional hover text for the large image.", 128);
            largeTextBox.TextChanged += OnFieldChanged;

            largeLinkBox = stack.TextBox("Large image link (optional)", "https://...",
                "Makes the large image clickable.", 512);
            largeLinkBox.TextChanged += OnFieldChanged;

            stack.Space(8);

            smallImageBox = stack.TextBox("Small image", "Paste an image link for the little badge",
                "The small circular badge in the corner of the large image. A link or an asset name both work.", 512);
            smallImageBox.TextChanged += OnFieldChanged;

            smallTextBox = stack.TextBox("Small image tooltip", "Shown when someone hovers the badge",
                "Optional hover text for the small image.", 128);
            smallTextBox.TextChanged += OnFieldChanged;

            smallLinkBox = stack.TextBox("Small image link (optional)", "https://...",
                "Makes the small image clickable.", 512);
            smallLinkBox.TextChanged += OnFieldChanged;

            stack.Note("A direct link points straight at the file. If opening it in a browser shows a web page instead of just the picture, it is not a direct link. Right clicking an image in Discord and choosing Copy Link always gives a direct one.");
        }

        private void BuildButtonsPage()
        {
            FieldStack stack;
            NewPage("Buttons and party", "Discord allows two buttons. Each needs a label and a full link. Party numbers show a 2 of 5 style counter and only work with the Playing activity type.", out stack);

            button1TextBox = stack.TextBox("Button 1 label", "e.g. Watch the trailer",
                "Up to 31 characters. Both the label and the link must be filled in for the button to appear.", 31);
            button1TextBox.TextChanged += OnFieldChanged;

            button1UrlBox = stack.TextBox("Button 1 link", "https://...",
                "Where the first button takes people.", 512);
            button1UrlBox.TextChanged += OnFieldChanged;

            button2TextBox = stack.TextBox("Button 2 label", "e.g. Read more",
                "Up to 31 characters.", 31);
            button2TextBox.TextChanged += OnFieldChanged;

            button2UrlBox = stack.TextBox("Button 2 link", "https://...",
                "Where the second button takes people.", 512);
            button2UrlBox.TextChanged += OnFieldChanged;

            stack.Space(8);
            stack.Heading("Party size", "Shows a counter such as 3 of 8 beside your state line.");

            partySizeBox = stack.Number("Current size", "Set both numbers to 0 to hide the counter.", 0, 9999);
            partySizeBox.ValueChanged += OnFieldChanged;

            partyMaxBox = stack.Number("Maximum size", "The counter only appears when the maximum is greater than zero.", 0, 9999);
            partyMaxBox.ValueChanged += OnFieldChanged;

            stack.Note("Discord never shows your own buttons back to you. Ask a friend to check, or look at your profile from another account.");
        }

        private void BuildTimerPage()
        {
            FieldStack stack;
            NewPage("Timer", "An optional clock under your activity. It can count up from a moment, or count down to one.", out stack);

            timerBox = stack.Combo("Timer mode", "Choose what the clock counts from.", new object[]
            {
                "No timer",
                "Since the app started",
                "Since connecting",
                "Since the last update",
                "Local clock",
                "Custom start and end"
            });
            timerBox.SelectedIndexChanged += delegate { UpdateTimerControls(); OnFieldChanged(null, EventArgs.Empty); };

            Label startLabel = new Label();
            startLabel.Text = "CUSTOM START";
            startLabel.Font = Theme.FontLabel;
            startLabel.ForeColor = Theme.TextSecondary;
            startLabel.AutoSize = true;

            customStartPicker = new DateTimePicker();
            customStartPicker.Format = DateTimePickerFormat.Custom;
            customStartPicker.CustomFormat = "dd MMM yyyy  HH:mm";
            customStartPicker.Width = 220;
            customStartPicker.ValueChanged += OnFieldChanged;

            stack.Inline(startLabel);
            stack.Inline(customStartPicker);
            Tips.Set(customStartPicker, "The moment the timer counts from.");

            customEndToggle = stack.Toggle("Count down to an end time",
                "Turns the clock into a countdown instead of a stopwatch.",
                "Useful for film runtimes and study sessions.");
            customEndToggle.CheckedChanged += delegate { UpdateTimerControls(); OnFieldChanged(null, EventArgs.Empty); };

            Label endLabel = new Label();
            endLabel.Text = "CUSTOM END";
            endLabel.Font = Theme.FontLabel;
            endLabel.ForeColor = Theme.TextSecondary;
            endLabel.AutoSize = true;

            customEndPicker = new DateTimePicker();
            customEndPicker.Format = DateTimePickerFormat.Custom;
            customEndPicker.CustomFormat = "dd MMM yyyy  HH:mm";
            customEndPicker.Width = 220;
            customEndPicker.ValueChanged += OnFieldChanged;

            stack.Inline(endLabel);
            stack.Inline(customEndPicker);
            Tips.Set(customEndPicker, "The moment the countdown reaches zero.");

            stack.Note("The Competing activity type does not support timers, so the clock is skipped automatically in that mode.");
        }

        private void BuildImportPage()
        {
            FieldStack stack;
            NewPage("Import from web", "Search public catalogues and fill in the title, subtitle, poster and a link button in one click. No API keys and no accounts are needed.", out stack);

            stack.Heading("Where the data comes from", "IMDb for films and TV, TVmaze for shows, MyAnimeList for anime and manga, VNDB for visual novels, and the Apple Music catalogue for albums.");

            DsButton openPicker = stack.Button("Search and import...", DsButtonKind.Primary, 240,
                "Opens the search window. Pick a result and the fields are filled in for you.");
            openPicker.Click += delegate { OpenImportDialog(); };
            DsButton appCatalog = stack.Button("Browse 1,800+ app profiles...", DsButtonKind.Secondary, 280, "Local catalog for streaming, music production, creative, development and websites.");
            appCatalog.Click += delegate { OpenAppCatalog(); };

            stack.Space(10);
            stack.Heading("What gets filled in", "Change any of this on the Settings page using the import templates.");

            stack.Note(
                "Details: " + AppState.Options.TemplateDetails + "\r\n" +
                "State: " + AppState.Options.TemplateState + "\r\n" +
                "Large image: the poster or cover art\r\n" +
                "Large image tooltip: " + AppState.Options.TemplateLargeText + "\r\n" +
                "Button 1: " + AppState.Options.TemplateButton + " linking to the source page");

            stack.Note("Placeholders you can use in the templates: {title}, {subtitle}, {year}, {rating}, {kind}, {source}, {url}.");
        }

        private void BuildPresetsPage()
        {
            FieldStack stack;
            Panel page = NewPage("Presets", "Save your whole setup under a name and switch between them instantly. Presets can be shared as small .json files.", out stack);

            presetSearchBox = stack.TextBox("Find presets", "Type to filter...", "Filters by preset name, activity, details or state.", 80);
            presetSearchBox.TextChanged += delegate { RefreshPresetList(); };
            presetSortBox = stack.Combo("Sort", "Favourites stay easy to find.", new object[] { "Favourites first", "Name A-Z", "Recently saved", "Recently used", "Content type", "Colour tag" });
            presetSortBox.SelectedIndex = 0;
            presetSortBox.SelectedIndexChanged += delegate { RefreshPresetList(); };
            presetColorBox = stack.Combo("Colour tag", "Add a visual label to the selected preset.", new object[] { "None", "Blue", "Green", "Amber", "Red", "Purple" });
            presetColorBox.SelectedIndexChanged += delegate { ApplySelectedColourTag(); };

            presetList = new ListBox();
            presetList.Location = new Point(30, stack.Bottom);
            presetList.Size = new Size(ContentWidth, 220);
            presetList.BackColor = Theme.Card;
            presetList.ForeColor = Theme.TextPrimary;
            presetList.BorderStyle = BorderStyle.None;
            presetList.IntegralHeight = false;
            presetList.DrawMode = DrawMode.OwnerDrawFixed;
            presetList.ItemHeight = 28;
            presetList.DrawItem += DrawPresetItem;
            presetList.SelectedIndexChanged += delegate
            {
                SyncSelectedColourTag();

                PresenceProfile chosen = SelectedPreset();
                if (!loading && chosen != null && presetNameBox != null)
                    presetNameBox.Text = chosen.Name;
            };
            presetList.DoubleClick += delegate { ApplySelectedPreset(); };
            presetList.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    ApplySelectedPreset();
                }
                else if (e.KeyCode == Keys.Delete)
                {
                    e.Handled = true;
                    DeleteSelectedPreset();
                }
            };
            page.Controls.Add(presetList);

            FieldStack lower = new FieldStack(page, stack.Bottom + 234, 30, ContentWidth);

            presetNameBox = lower.TextBox("Preset name", "e.g. Movie night",
                "The name this setup is saved under. Saving with an existing name overwrites it.", 64);

            DsButton save = new DsButton();
            save.Text = "Save current";
            save.Kind = DsButtonKind.Success;
            save.Width = 140;
            save.Click += delegate { QuickSavePreset(); };
            Tips.Set(save, "Stores every field from every page under the name above.");

            DsButton apply = new DsButton();
            apply.Text = "Load selected";
            apply.Kind = DsButtonKind.Primary;
            apply.Width = 140;
            apply.Click += delegate { ApplySelectedPreset(); };
            Tips.Set(apply, "Replaces the current fields with the selected preset.");

            DsButton favourite = new DsButton();
            favourite.Text = "Favourite";
            favourite.Kind = DsButtonKind.Secondary;
            favourite.Width = 110;
            favourite.Click += delegate { ToggleSelectedFavourite(); };
            Tips.Set(favourite, "Pins or unpins the selected preset.");

            DsButton delete = new DsButton();
            delete.Text = "Delete";
            delete.Kind = DsButtonKind.Danger;
            delete.Width = 110;
            delete.Click += delegate { DeleteSelectedPreset(); };
            Tips.Set(delete, "Removes the selected preset.");

            lower.Inline(save, apply);
            lower.Inline(favourite, delete);

            DsButton export = new DsButton();
            export.Text = "Export selected...";
            export.Kind = DsButtonKind.Secondary;
            export.Width = 180;
            export.Click += delegate { ExportPreset(); };
            Tips.Set(export, "Saves the selected preset as a .json file you can share.");

            DsButton import = new DsButton();
            import.Text = "Import file...";
            import.Kind = DsButtonKind.Secondary;
            import.Width = 160;
            import.Click += delegate { ImportPreset(); };
            Tips.Set(import, "Loads a preset .json file someone shared with you.");

            lower.Inline(export, import);
        }

        private void BuildSettingsPage()
        {
            FieldStack stack;
            NewPage("Settings", "Startup behaviour, performance and how the web import fills things in.", out stack);

            stack.Heading("Windows and startup", "");

            startWithWindows = stack.Toggle("Start with Windows", "Adds LumaPresence to your account's startup items.", "Launches automatically when you sign in.");
            startMinimised = stack.Toggle("Start minimised", "Opens straight to the notification area.", "No window appears at startup.");
            minimiseToTray = stack.Toggle("Minimise to the notification area", "Hides the taskbar entry when minimised.", "Keeps your taskbar tidy.");
            closeToTray = stack.Toggle("Keep running when the window is closed", "Closing the window hides it instead of quitting.", "Use Exit in the tray menu to quit properly.");

            stack.Space(6);
            stack.Heading("Connection", "");

            autoConnect = stack.Toggle("Connect automatically at startup", "Connects as soon as the app opens, if an application ID is saved.", "");
            autoReconnect = stack.Toggle("Reconnect automatically", "Retries with a widening delay if Discord closes or restarts.", "Gentle retries keep CPU use near zero.");

            pipeBox = stack.Combo("Discord pipe", "Leave on automatic unless you run more than one Discord client, such as stable and PTB together.",
                new object[] { "Automatic", "Pipe 0", "Pipe 1", "Pipe 2", "Pipe 3", "Pipe 4", "Pipe 5", "Pipe 6", "Pipe 7", "Pipe 8", "Pipe 9" });

            stack.Space(6);
            stack.Heading("Performance", "");

            livePreview = stack.Toggle("Live preview", "Redraws the preview card as you type.", "Turn off for the absolute minimum work.");
            lowCpuMode = stack.Toggle("Low CPU mode", "Stops downloading artwork for the preview and slows the clock.", "Recommended on laptops and older machines.");

            stack.Space(6);
            stack.Heading("Presets", "");

            autoApplyPreset = stack.Toggle("Reload the last preset at startup", "Restores whichever preset you used last time.", "");
            simpleModeToggle = stack.Toggle("Simple mode", "Shows Presence, Presets and Settings while hiding advanced pages.", "All saved data remains available.");
            rememberLastConfig = stack.Toggle("Remember my last setup", "Reopens the app exactly as you left it, including the window size and the page you were on.", "");

            stack.Space(6);
            stack.Heading("Updates", "Checks GitHub Releases, downloads the right package for this copy and updates the app automatically.");
            checkForUpdatesToggle = stack.Toggle("Check for updates at startup", "Runs a quiet update check after the window opens.", "No background service is installed.");
            autoInstallUpdatesToggle = stack.Toggle("Install updates automatically", "Downloads a new version in the background, then restarts LumaPresence when it is ready.", "Portable copies update in place. Installed copies run the setup silently.");
            prereleaseToggle = stack.Toggle("Include preview releases", "Also offers GitHub prereleases.", "Leave off for stable releases only.");
            updateRepositoryBox = stack.TextBox("GitHub repository", "owner/repository", "The public repository used for update checks, for example friendcodes/LumaPresence.", 120);
            DsButton checkNow = stack.Button("Check for updates", DsButtonKind.Secondary, 200, "Checks GitHub Releases now.");
            checkNow.Click += delegate { CheckForUpdates(true); };

            stack.Space(6);
            stack.Heading("Search and autofill", "Press Enter in Activity name or Details to search. Automatic mode is optional.");

            autofillEnabled = stack.Toggle("Enable autofill suggestions", "Controls automatic and Enter-triggered suggestions.", "Manual catalog and website choices always remain available.");
            autoSuggestToggle = stack.Toggle("Search automatically while I type", "Off by default for predictable behaviour and lower network/CPU use.", "When off, press Enter to search.");

            suggestSourceBox = stack.Combo("Where to search",
                "Search everything looks in IMDb, MyAnimeList and VNDB at the same time. Pick a single catalogue if you always use the same one.",
                new object[]
                {
                    "Search everything (IMDb, MyAnimeList, VNDB)",
                    "Films and TV (IMDb)",
                    "TV shows (TVmaze)",
                    "Anime (MyAnimeList)",
                    "Manga (MyAnimeList)",
                    "Visual novels (VNDB)",
                    "Music (Apple Music)"
                });

            suggestFillLinks = stack.Toggle("Fill in the source link automatically",
                "Picking a match also sets the details link, the artwork link and the link button to the IMDb, VNDB or MyAnimeList page.", "");

            stack.Space(6);
            stack.Heading("Branding", "Customise the displayed app and publisher names. The About menu always stays available.");
            appNameBox = stack.TextBox("Application name", BrandDefaults.AppName, "Shown in the title bar, sidebar and notification area.", 48);
            publisherNameBox = stack.TextBox("Publisher / username", BrandDefaults.PublisherName, "Shown as the optional credit line. Defaults to friendcodes on first install.", 48);
            showPublisherCredit = stack.Toggle("Show publisher credit", "Turn this off to hide the publisher line while keeping About, version, licence and open-source notices.", "");

            stack.Space(6);
            stack.Heading("Appearance", "Choose a built-in theme, an accent and a text size. Use Apply and restart to see the change.");
            themeBox = stack.Combo("Theme", "Midnight is the default. Light and high contrast improve readability.", new object[] { "Midnight", "Graphite", "Light", "High contrast" });
            accentPresetBox = stack.Combo("Accent preset", "Pick a ready made accent colour, or choose Custom and type your own hex value below.", new object[] { "Custom", "Blurple", "Teal", "Green", "Amber", "Rose", "Purple" });
            accentBox = stack.TextBox("Accent colour", "#5865F2", "A six-digit hex colour such as #2783DE.", 7);
            uiScaleBox = stack.Combo("UI scale", "Scales typography while Windows DPI handling looks after layout. Affects screen readers and low vision users.", new object[] { "85%", "100%", "110%", "125%", "150%" });

            DsButton applyAppearance = stack.Button("Apply appearance and restart", DsButtonKind.Primary, 260, "Saves everything and restarts LumaPresence so the theme, accent and text size take effect.");
            applyAppearance.Icon = Ico.Refresh;
            applyAppearance.Click += delegate { RestartToApplyAppearance(); };

            stack.Space(6);
            stack.Heading("Web import", "Decide what an imported result fills in. Placeholders: {title}, {subtitle}, {year}, {rating}, {kind}, {source}, {url}.");

            templateDetails = stack.TextBox("Details template", "{title}", "What goes into the details line when you import something.", 128);
            templateState = stack.TextBox("State template", "{subtitle}", "What goes into the state line when you import something.", 128);
            templateLargeText = stack.TextBox("Image tooltip template", "{title} ({year})", "Hover text for the imported poster.", 128);
            templateButton = stack.TextBox("Button label template", "View on {source}", "Label of the button that links back to the source page.", 31);

            scraperFillImage = stack.Toggle("Import the poster too", "Fills the large image with the poster or cover art.", "");
            scraperFillButton = stack.Toggle("Add a link button", "Adds a button pointing at the IMDb, VNDB or MyAnimeList page.", "");
            scraperSetName = stack.Toggle("Set the activity type to match", "Watching for films and shows, Playing for visual novels, Listening for albums.", "");

            tmdbKeyBox = stack.TextBox("TMDB key (completely optional)", "Leave empty - nothing here needs a key",
                "Everything works without this. If you happen to have a free TMDB key, pasting it adds extra ratings and higher quality posters for films.", 64);

            stack.Space(4);

            DsButton resetTemplates = stack.Button("Reset import templates", DsButtonKind.Secondary, 220, "Puts the four templates back to their defaults.");
            resetTemplates.Click += delegate
            {
                templateDetails.Text = "{title}";
                templateState.Text = "{subtitle}";
                templateLargeText.Text = "{title} ({year})";
                templateButton.Text = "View on {source}";
                SaveOptions();
            };

            // Persist option changes as they happen.
            startWithWindows.CheckedChanged += OnOptionChanged;
            startMinimised.CheckedChanged += OnOptionChanged;
            minimiseToTray.CheckedChanged += OnOptionChanged;
            closeToTray.CheckedChanged += OnOptionChanged;
            autoConnect.CheckedChanged += OnOptionChanged;
            autoReconnect.CheckedChanged += OnOptionChanged;
            livePreview.CheckedChanged += OnOptionChanged;
            lowCpuMode.CheckedChanged += OnOptionChanged;
            autoApplyPreset.CheckedChanged += OnOptionChanged;
            rememberLastConfig.CheckedChanged += OnOptionChanged;
            simpleModeToggle.CheckedChanged += OnOptionChanged;
            checkForUpdatesToggle.CheckedChanged += OnOptionChanged;
            autoInstallUpdatesToggle.CheckedChanged += OnOptionChanged;
            prereleaseToggle.CheckedChanged += OnOptionChanged;
            updateRepositoryBox.TextChanged += OnOptionChanged;
            autoSuggestToggle.CheckedChanged += OnOptionChanged;
            suggestSourceBox.SelectedIndexChanged += OnOptionChanged;
            suggestFillLinks.CheckedChanged += OnOptionChanged;
            scraperFillImage.CheckedChanged += OnOptionChanged;
            scraperFillButton.CheckedChanged += OnOptionChanged;
            scraperSetName.CheckedChanged += OnOptionChanged;
            pipeBox.SelectedIndexChanged += OnOptionChanged;
            templateDetails.TextChanged += OnOptionChanged;
            templateState.TextChanged += OnOptionChanged;
            templateLargeText.TextChanged += OnOptionChanged;
            templateButton.TextChanged += OnOptionChanged;
            tmdbKeyBox.TextChanged += OnOptionChanged;
            themeBox.SelectedIndexChanged += OnOptionChanged;
            accentPresetBox.SelectedIndexChanged += OnAccentPresetChanged;
            accentBox.TextChanged += OnOptionChanged;
            uiScaleBox.SelectedIndexChanged += OnOptionChanged;
            autofillEnabled.CheckedChanged += OnOptionChanged;
            appNameBox.TextChanged += OnOptionChanged;
            publisherNameBox.TextChanged += OnOptionChanged;
            showPublisherCredit.CheckedChanged += OnOptionChanged;
        }

        private void ShowPage(int index)
        {
            if (index < 0 || index >= pages.Count)
                return;

            // Simple mode hides the advanced pages, so any request for one opens Presence instead.
            if (AppState.Options.SimpleMode && index >= 1 && index <= 4)
                index = 0;

            for (int i = 0; i < pages.Count; i++)
                pages[i].Visible = i == index;

            for (int i = 0; i < navButtons.Count; i++)
            {
                navButtons[i].Active = i == index;
                navButtons[i].ForeColor = i == index ? Theme.TextPrimary : Theme.TextSecondary;
            }

            if (index == 5)
                RefreshPresetList();
        }

        private void CyclePage(int step)
        {
            int current = 0;

            for (int i = 0; i < navButtons.Count; i++)
            {
                if (navButtons[i].Active)
                {
                    current = i;
                    break;
                }
            }

            for (int attempt = 0; attempt < navButtons.Count; attempt++)
            {
                current = (current + step + navButtons.Count) % navButtons.Count;

                if (navButtons[current].Visible)
                {
                    ShowPage(current);
                    return;
                }
            }
        }

        /// <summary>Keyboard shortcuts: F1 help, Ctrl+Tab pages, Ctrl+1..7 pages, Ctrl+S save preset, Ctrl+Enter push.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F1)
            {
                using (HelpForm form = new HelpForm())
                    form.ShowDialog(this);
                return true;
            }

            if (keyData == (Keys.Control | Keys.S))
            {
                QuickSavePreset();
                return true;
            }

            if (keyData == (Keys.Control | Keys.Enter))
            {
                if (service.Status == RpcStatus.Connected)
                    PushPresence(true);
                return true;
            }

            if (keyData == (Keys.Control | Keys.Tab))
            {
                CyclePage(1);
                return true;
            }

            if (keyData == (Keys.Control | Keys.Shift | Keys.Tab))
            {
                CyclePage(-1);
                return true;
            }

            if ((keyData & Keys.Control) == Keys.Control && (keyData & Keys.Alt) == 0)
            {
                Keys code = keyData & Keys.KeyCode;

                if (code >= Keys.D1 && code <= Keys.D7)
                {
                    ShowPage((int)(code - Keys.D1));
                    return true;
                }

                if (code >= Keys.NumPad1 && code <= Keys.NumPad7)
                {
                    ShowPage((int)(code - Keys.NumPad1));
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ------------------------------------------------------------------
        // State binding
        // ------------------------------------------------------------------

        private void LoadFromState()
        {
            loading = true;

            AppOptions o = AppState.Options;

            startWithWindows.SetSilently(o.StartWithWindows);
            startMinimised.SetSilently(o.StartMinimised);
            minimiseToTray.SetSilently(o.MinimiseToTray);
            closeToTray.SetSilently(o.CloseToTray);
            autoConnect.SetSilently(o.AutoConnect);
            autoReconnect.SetSilently(o.AutoReconnect);
            livePreview.SetSilently(o.LivePreview);
            lowCpuMode.SetSilently(o.LowCpuMode);
            autoApplyPreset.SetSilently(o.AutoApplyLastPreset);
            rememberLastConfig.SetSilently(o.RememberLastConfig);
            simpleModeToggle.SetSilently(o.SimpleMode);
            checkForUpdatesToggle.SetSilently(o.CheckForUpdates);
            autoInstallUpdatesToggle.SetSilently(o.AutoInstallUpdates);
            prereleaseToggle.SetSilently(o.IncludePrereleases);
            updateRepositoryBox.Text = o.UpdateRepository;
            autoSuggestToggle.SetSilently(o.AutoSuggest);
            suggestFillLinks.SetSilently(o.SuggestFillLinks);
            suggestSourceBox.SelectedIndex = Clamp(o.SuggestSource, 0, suggestSourceBox.Items.Count - 1);
            themeBox.SelectedIndex = Math.Max(0, themeBox.FindStringExact(o.ThemeName));
            accentBox.Text = o.AccentColor;
            accentPresetBox.SelectedIndex = AccentPresetIndexFor(o.AccentColor);
            int[] scales = { 85, 100, 110, 125, 150 };
            uiScaleBox.SelectedIndex = Array.IndexOf(scales, o.UiScale);
            if (uiScaleBox.SelectedIndex < 0) uiScaleBox.SelectedIndex = 1;
            autofillEnabled.SetSilently(o.AutofillEnabled);
            appNameBox.Text = o.AppDisplayName;
            publisherNameBox.Text = o.PublisherName;
            showPublisherCredit.SetSilently(o.ShowPublisherCredit);
            scraperFillImage.SetSilently(o.ScraperFillImage);
            scraperFillButton.SetSilently(o.ScraperFillButton);
            scraperSetName.SetSilently(o.ScraperSetActivityName);

            pipeBox.SelectedIndex = o.Pipe < 0 ? 0 : Math.Min(o.Pipe + 1, pipeBox.Items.Count - 1);
            templateDetails.Text = o.TemplateDetails;
            templateState.Text = o.TemplateState;
            templateLargeText.Text = o.TemplateLargeText;
            templateButton.Text = o.TemplateButton;

            ApplySuggestOptions();

            if (o.AutoApplyLastPreset && !string.IsNullOrEmpty(o.LastPreset))
            {
                PresenceProfile saved = AppState.FindPreset(o.LastPreset);

                if (saved != null)
                {
                    string id = AppState.Current.ApplicationId;
                    AppState.Current = saved.Clone();

                    if (string.IsNullOrEmpty(AppState.Current.ApplicationId))
                        AppState.Current.ApplicationId = id;
                }
            }

            LoadProfileIntoFields(AppState.Current);
            RefreshPresetList();

            loading = false;
        }

        private void LoadProfileIntoFields(PresenceProfile p)
        {
            bool previous = loading;
            loading = true;

            appIdBox.Text = p.ApplicationId;
            activityNameBox.SetTextSilently(p.ActivityName);
            SelectActivityType(p.ActivityType, p.ActivityTypeLabel);
            statusDisplayBox.SelectedIndex = Clamp(p.StatusDisplay, 0, 2);
            detailsBox.SetTextSilently(p.Details);
            detailsUrlBox.Text = p.DetailsUrl;
            stateBox.Text = p.State;
            stateUrlBox.Text = p.StateUrl;
            contentTypeBox.SelectedIndex = Math.Max(0, contentTypeBox.FindStringExact(p.ContentType)); seasonBox.Value = Clamp(p.SeasonNumber,0,999); episodeBox.Value = Clamp(p.EpisodeNumber,0,99999);
            editionBox.Text = p.Edition; chapterBox.Text = p.Chapter; platformProfileBox.SelectedIndex = Math.Max(0, platformProfileBox.FindStringExact(p.Platform)); deviceLabelBox.Text = p.DeviceLabel; showProgressPlatform.SetSilently(p.ShowProgressAndPlatform);

            largeImageBox.Text = p.LargeImage;
            largeTextBox.Text = p.LargeImageText;
            largeLinkBox.Text = p.LargeImageLink;
            smallImageBox.Text = p.SmallImage;
            smallTextBox.Text = p.SmallImageText;
            smallLinkBox.Text = p.SmallImageLink;

            button1TextBox.Text = p.Button1Text;
            button1UrlBox.Text = p.Button1Url;
            button2TextBox.Text = p.Button2Text;
            button2UrlBox.Text = p.Button2Url;

            partySizeBox.Value = Clamp(p.PartySize, 0, 9999);
            partyMaxBox.Value = Clamp(p.PartyMax, 0, 9999);

            timerBox.SelectedIndex = Clamp(p.Timestamp, 0, 5);
            customStartPicker.Value = SafeDate(p.CustomStartValue);
            customEndPicker.Value = SafeDate(p.CustomEndValue);
            customEndToggle.SetSilently(p.UseCustomEnd);

            UpdateTimerControls();

            loading = previous;
            UpdatePreview();
        }

        private void CollectFields()
        {
            PresenceProfile p = AppState.Current;

            p.ApplicationId = appIdBox.Text.Trim();
            p.ActivityName = activityNameBox.Text;
            p.ActivityType = SelectedActivityValue();
            p.ActivityTypeLabel = SelectedActivityLabel();
            p.StatusDisplay = Math.Max(0, statusDisplayBox.SelectedIndex);
            p.Details = detailsBox.Text;
            p.DetailsUrl = detailsUrlBox.Text.Trim();
            p.State = stateBox.Text;
            p.StateUrl = stateUrlBox.Text.Trim();
            p.ContentType = contentTypeBox.SelectedItem == null ? "General" : contentTypeBox.SelectedItem.ToString(); p.SeasonNumber=(int)seasonBox.Value; p.EpisodeNumber=(int)episodeBox.Value;
            p.Edition=editionBox.Text.Trim(); p.Chapter=chapterBox.Text.Trim(); p.Platform=platformProfileBox.SelectedItem==null?"Automatic":platformProfileBox.SelectedItem.ToString(); p.DeviceLabel=deviceLabelBox.Text.Trim(); p.ShowProgressAndPlatform=showProgressPlatform.Checked;

            p.LargeImage = largeImageBox.Text.Trim();
            p.LargeImageText = largeTextBox.Text;
            p.LargeImageLink = largeLinkBox.Text.Trim();
            p.SmallImage = smallImageBox.Text.Trim();
            p.SmallImageText = smallTextBox.Text;
            p.SmallImageLink = smallLinkBox.Text.Trim();

            p.Button1Text = button1TextBox.Text;
            p.Button1Url = button1UrlBox.Text.Trim();
            p.Button2Text = button2TextBox.Text;
            p.Button2Url = button2UrlBox.Text.Trim();

            p.PartySize = (int)partySizeBox.Value;
            p.PartyMax = (int)partyMaxBox.Value;

            p.Timestamp = Math.Max(0, timerBox.SelectedIndex);
            p.CustomStartValue = customStartPicker.Value;
            p.CustomEndValue = customEndPicker.Value;
            p.UseCustomEnd = customEndToggle.Checked;
        }

        private void SaveOptions()
        {
            AppOptions o = AppState.Options;

            o.StartWithWindows = startWithWindows.Checked;
            o.StartMinimised = startMinimised.Checked;
            o.MinimiseToTray = minimiseToTray.Checked;
            o.CloseToTray = closeToTray.Checked;
            o.AutoConnect = autoConnect.Checked;
            o.AutoReconnect = autoReconnect.Checked;
            o.LivePreview = livePreview.Checked;
            o.LowCpuMode = lowCpuMode.Checked;
            o.AutoApplyLastPreset = autoApplyPreset.Checked;
            o.RememberLastConfig = rememberLastConfig.Checked;
            o.SimpleMode = simpleModeToggle.Checked;
            o.CheckForUpdates = checkForUpdatesToggle.Checked;
            o.AutoInstallUpdates = autoInstallUpdatesToggle.Checked;
            o.IncludePrereleases = prereleaseToggle.Checked;
            o.UpdateRepository = updateRepositoryBox.Text.Trim();
            o.AutoSuggest = autoSuggestToggle.Checked;
            o.SuggestSource = Math.Max(0, suggestSourceBox.SelectedIndex);
            o.SuggestFillLinks = suggestFillLinks.Checked;
            o.ThemeName = themeBox.SelectedItem == null ? "Midnight" : themeBox.SelectedItem.ToString();
            o.AccentColor = accentBox.Text.Trim();
            int accentPreset = AccentPresetIndexFor(o.AccentColor);
            if (accentPresetBox.SelectedIndex != accentPreset)
                accentPresetBox.SelectedIndex = accentPreset;
            int[] scales = { 85, 100, 110, 125, 150 };
            o.UiScale = scales[Clamp(uiScaleBox.SelectedIndex, 0, scales.Length - 1)];
            o.AutofillEnabled = autofillEnabled.Checked;
            o.AppDisplayName = string.IsNullOrWhiteSpace(appNameBox.Text) ? BrandDefaults.AppName : appNameBox.Text.Trim();
            o.PublisherName = string.IsNullOrWhiteSpace(publisherNameBox.Text) ? BrandDefaults.PublisherName : publisherNameBox.Text.Trim();
            o.ShowPublisherCredit = showPublisherCredit.Checked;
            o.ScraperFillImage = scraperFillImage.Checked;
            o.ScraperFillButton = scraperFillButton.Checked;
            o.ScraperSetActivityName = scraperSetName.Checked;
            o.Pipe = pipeBox.SelectedIndex - 1;
            o.TemplateDetails = templateDetails.Text;
            o.TemplateState = templateState.Text;
            o.TemplateLargeText = templateLargeText.Text;
            o.TemplateButton = templateButton.Text;

            MediaSearch.OptionalTmdbKey = tmdbKeyBox.Text.Trim();

            ApplySuggestOptions();
            ApplyBranding();
            ApplySimpleMode();

            ApplyStartupRegistry(o.StartWithWindows);

            int idleInterval = o.LowCpuMode ? 5000 : 1000;
            if (clockTimer.Interval != idleInterval)
                clockTimer.Interval = idleInterval;

            ScheduleSave();
        }

        private void OnAccentPresetChanged(object sender, EventArgs e)
        {
            if (loading || accentPresetBox == null || accentBox == null)
                return;

            int index = accentPresetBox.SelectedIndex;
            if (index <= 0 || index >= AccentPresetHex.Length)
                return;

            string hex = AccentPresetHex[index];
            if (!string.Equals(accentBox.Text.Trim(), hex, StringComparison.OrdinalIgnoreCase))
                accentBox.Text = hex;
        }

        private static int AccentPresetIndexFor(string hex)
        {
            string value = (hex ?? "").Trim();

            for (int i = 1; i < AccentPresetHex.Length; i++)
            {
                if (string.Equals(AccentPresetHex[i], value, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return 0;
        }

        /// <summary>Restarts the app so a new theme, accent or text size takes effect.</summary>
        private void RestartToApplyAppearance()
        {
            if (MessageBox.Show(this, "Save your settings and restart LumaPresence now?", "Apply appearance",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            CollectFields();
            RememberWindow();
            AppState.Save();
            reallyClose = true;

            try
            {
                Application.Restart();
            }
            catch
            {
                MessageBox.Show(this, "Close and open LumaPresence again to see the new appearance.", "Apply appearance",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                reallyClose = false;
            }
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (loading)
                return;

            SaveOptions();
        }

        private void OnFieldChanged(object sender, EventArgs e)
        {
            if (loading)
                return;

            CollectFields();
            ScheduleSave();
            SchedulePreview();
        }

        /// <summary>Writes the settings file once the user stops changing things.</summary>
        private void ScheduleSave()
        {
            if (loading || IsDisposed)
                return;

            saveTimer.Stop();
            saveTimer.Start();
        }

        /// <summary>Redraws the preview at a calm pace while typing.</summary>
        private void SchedulePreview()
        {
            if (!AppState.Options.LivePreview || IsDisposed)
                return;

            previewTimer.Stop();
            previewTimer.Start();
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static DateTime SafeDate(DateTime value)
        {
            if (value < new DateTime(1900, 1, 1))
                return DateTime.Now;

            if (value > new DateTime(2100, 1, 1))
                return DateTime.Now;

            return value;
        }

        /// <summary>Picks the matching entry in the type list, preferring a saved custom label.</summary>
        private void SelectActivityType(int type, string label)
        {
            if (activityTypeBox == null || activityTypeBox.Items.Count == 0)
                return;

            if (!string.IsNullOrEmpty(label))
            {
                for (int i = 0; i < activityTypeBox.Items.Count; i++)
                {
                    string text = Convert.ToString(activityTypeBox.Items[i]);

                    if (text.StartsWith(label, StringComparison.OrdinalIgnoreCase))
                    {
                        activityTypeBox.SelectedIndex = i;
                        return;
                    }
                }
            }

            int index = activityTypeValues.IndexOf(type);
            activityTypeBox.SelectedIndex = index < 0 ? 0 : index;
        }

        /// <summary>The official Discord value behind whatever entry is selected.</summary>
        private int SelectedActivityValue()
        {
            int index = activityTypeBox == null ? 0 : activityTypeBox.SelectedIndex;

            if (index < 0 || index >= activityTypeValues.Count)
                return 0;

            return activityTypeValues[index];
        }

        /// <summary>The custom label behind the selected entry, or empty for the official four.</summary>
        private string SelectedActivityLabel()
        {
            int index = activityTypeBox == null ? 0 : activityTypeBox.SelectedIndex;

            if (index < 4 || index - 4 >= AppState.Options.CustomTypes.Count)
                return "";

            return AppState.Options.CustomTypes[index - 4].Label;
        }

        private static int IndexForActivityType(int type)
        {
            switch (type)
            {
                case 2: return 1;
                case 3: return 2;
                case 5: return 3;
                default: return 0;
            }
        }

        private static int ActivityTypeForIndex(int index)
        {
            switch (index)
            {
                case 1: return 2;
                case 2: return 3;
                case 3: return 5;
                default: return 0;
            }
        }

        private void UpdateTimerControls()
        {
            bool custom = timerBox.SelectedIndex == (int)TimestampMode.Custom;

            customStartPicker.Enabled = custom;
            customEndToggle.Enabled = custom;
            customEndPicker.Enabled = custom && customEndToggle.Checked;
        }

        // ------------------------------------------------------------------
        // Preview and status
        // ------------------------------------------------------------------

        private void UpdatePreview()
        {
            if (!AppState.Options.LivePreview)
                return;

            PresenceProfile p = AppState.Current;
            lastClockText = BuildElapsedText(p);

            string[] headers = { "PLAYING A GAME", "", "LISTENING TO", "WATCHING", "", "COMPETING IN" };
            int type = Clamp(p.ActivityType, 0, 5);

            preview.HeaderText = string.IsNullOrEmpty(headers[type]) ? "PLAYING A GAME" : headers[type];
            preview.AppName = string.IsNullOrEmpty(p.ActivityName) ? "Your application name" : p.ActivityName;
            preview.Details = p.Details;
            preview.State = BuildStateLine(p);
            preview.ElapsedText = BuildElapsedText(p);
            preview.LargeImageUrl = AppState.Options.LowCpuMode ? "" : ImageForPreview(p.LargeImage);
            preview.SmallImageUrl = AppState.Options.LowCpuMode ? "" : ImageForPreview(p.SmallImage);
            preview.Button1 = string.IsNullOrEmpty(p.Button1Url) ? "" : p.Button1Text;
            preview.Button2 = string.IsNullOrEmpty(p.Button2Url) ? "" : p.Button2Text;

            preview.Invalidate();
        }

        private static string ImageForPreview(string value)
        {
            return Net.LooksLikeImageUrl(value) ? value.Trim() : "";
        }

        private static string BuildStateLine(PresenceProfile p)
        {
            string state = PresenceService.ComposeState(p);
            if (p.ActivityType == 0 && p.PartyMax > 0)
                return (string.IsNullOrEmpty(state) ? "" : state + "  ") + "(" + p.PartySize + " of " + p.PartyMax + ")";
            return state;
        }

        private string BuildElapsedText(PresenceProfile p)
        {
            DateTime start;

            switch ((TimestampMode)p.Timestamp)
            {
                case TimestampMode.SinceAppStart:
                    start = service.AppStarted.ToLocalTime();
                    break;
                case TimestampMode.SinceConnected:
                    start = service.ConnectedAt.ToLocalTime();
                    break;
                case TimestampMode.SinceLastUpdate:
                    start = service.LastUpdatedAt.ToLocalTime();
                    break;
                case TimestampMode.LocalClock:
                    return DateTime.Now.ToString("HH:mm", CultureInfo.CurrentCulture) + " local time";
                case TimestampMode.Custom:
                    if (p.UseCustomEnd)
                    {
                        TimeSpan left = p.CustomEndValue - DateTime.Now;

                        if (left.TotalSeconds <= 0)
                            return "00:00 left";

                        return Format(left) + " left";
                    }

                    start = p.CustomStartValue;
                    break;
                default:
                    return "";
            }

            TimeSpan elapsed = DateTime.Now - start;

            if (elapsed.TotalSeconds < 0)
                elapsed = TimeSpan.Zero;

            return Format(elapsed) + " elapsed";
        }

        private static string Format(TimeSpan span)
        {
            if (span.TotalHours >= 1)
                return ((int)span.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" + span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00");

            return span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00");
        }

        private void OnClockTick()
        {
            // Nothing to redraw while hidden, which keeps the app effectively asleep in the tray.
            if (WindowState == FormWindowState.Minimized || !Visible || !AppState.Options.LivePreview)
                return;

            if (AppState.Current.Timestamp == (int)TimestampMode.None)
                return;

            string text = BuildElapsedText(AppState.Current);
            if (text == lastClockText)
                return;

            lastClockText = text;
            preview.ElapsedText = text;
            preview.Invalidate();
        }

        /// <summary>
        /// Windows refuses a tray tooltip of 64 characters or more, so long status messages
        /// ("Could not reach Discord...") are shortened before they ever reach the icon.
        /// </summary>
        private void SetTrayTooltip(string text)
        {
            if (tray == null)
                return;

            if (text == null)
                text = Program.DisplayName;

            text = text.Replace("\r", " ").Replace("\n", " ").Trim();

            if (text.Length > 60)
                text = text.Substring(0, 59).TrimEnd() + "...";

            try
            {
                tray.Text = text;
            }
            catch
            {
                // Never let a tooltip stop the app working.
                try { tray.Text = Program.DisplayName; }
                catch { }
            }
        }

        private void RefreshStatus()
        {
            switch (service.Status)
            {
                case RpcStatus.Connected:
                    statusDot.ForeColor = Theme.Green;
                    connectButton.Text = "Disconnect";
                    connectButton.Kind = DsButtonKind.Danger;
                    break;
                case RpcStatus.Connecting:
                    statusDot.ForeColor = Theme.Yellow;
                    connectButton.Text = "Cancel";
                    connectButton.Kind = DsButtonKind.Secondary;
                    break;
                case RpcStatus.Error:
                    statusDot.ForeColor = Theme.Red;
                    connectButton.Text = "Try again";
                    connectButton.Kind = DsButtonKind.Success;
                    break;
                default:
                    statusDot.ForeColor = Theme.TextFaint;
                    connectButton.Text = "Connect";
                    connectButton.Kind = DsButtonKind.Success;
                    break;
            }

            statusLabel.Text = string.IsNullOrEmpty(statusOverride) ? service.StatusMessage : statusOverride;
            updateButton.Enabled = service.Status == RpcStatus.Connected;
            SetTrayTooltip(Program.DisplayName + " - " + service.StatusMessage);
        }

        private static string Trim(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            return text.Length <= max ? text : text.Substring(0, max);
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void ToggleConnection()
        {
            CollectFields();
            AppState.Save();

            // In an error state the old client may still own a dead pipe. "Try again" must create
            // a fresh connection instead of merely stopping the failed one.
            if (service.Status == RpcStatus.Connected || service.Status == RpcStatus.Connecting)
            {
                service.Stop();
                return;
            }

            // No application ID is needed. If the box is empty the built in application is used,
            // and the activity name you typed is still what everybody sees.
            if (!LocalDiscord.AnyClientRunning())
            {
                using (DiscordPromptForm prompt = new DiscordPromptForm())
                    if (prompt.ShowDialog(this) != DialogResult.OK) return;
            }
            service.Connect(AppState.EffectiveApplicationId, AppState.Options.Pipe);
        }

        private void PushPresence(bool showErrors)
        {
            CollectFields();
            AppState.Save();

            string error = service.Apply(AppState.Current);

            if (error != null && showErrors)
            {
                MessageBox.Show(this, error, "Could not update your presence", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            UpdatePreview();
        }

        private void PasteInto(DsTextBox box)
        {
            try
            {
                if (Clipboard.ContainsText())
                    box.Text = Clipboard.GetText().Trim();
            }
            catch
            {
                // The clipboard can be locked by another app.
            }
        }

        private void ClearSection(string section)
        {
            if (section == "text") { activityNameBox.SetTextSilently(""); detailsBox.SetTextSilently(""); stateBox.Text=""; seasonBox.Value=0; episodeBox.Value=0; editionBox.Text=""; chapterBox.Text=""; deviceLabelBox.Text=""; }
            else if (section == "artwork") { largeImageBox.Text=""; largeTextBox.Text=""; largeLinkBox.Text=""; smallImageBox.Text=""; smallTextBox.Text=""; smallLinkBox.Text=""; }
            else if (section == "links") { detailsUrlBox.Text=""; stateUrlBox.Text=""; button1TextBox.Text=""; button1UrlBox.Text=""; button2TextBox.Text=""; button2UrlBox.Text=""; partySizeBox.Value=0; partyMaxBox.Value=0; }
            CollectFields(); AppState.Save(); UpdatePreview();
        }

        private void ClearFields()
        {
            if (MessageBox.Show(this, "Clear every field except your application ID?", "Clear fields",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string id = AppState.Current.ApplicationId;

            AppState.Current = new PresenceProfile();
            AppState.Current.ApplicationId = id;

            LoadProfileIntoFields(AppState.Current);
            AppState.Save();
        }

        private void OpenImportDialog()
        {
            using (MediaPickerForm picker = new MediaPickerForm())
            {
                if (picker.ShowDialog(this) != DialogResult.OK || picker.Selected == null)
                    return;

                ApplyImport(picker.Selected);
            }
        }

        private void OpenAppCatalog()
        {
            using (AppCatalogPickerForm picker = new AppCatalogPickerForm())
                if (picker.ShowDialog(this) == DialogResult.OK && picker.Selected != null) ApplyImport(picker.Selected);
        }

        private void ApplyImport(MediaItem item)
        {
            if (item == null)
                return;

            AppOptions o = AppState.Options;

            activityNameBox.HideSuggestions();
            detailsBox.HideSuggestions();

            // The bold line is the name of the thing itself, not a template.
            if (o.ScraperSetActivityName && !string.IsNullOrEmpty(item.Title))
                activityNameBox.SetTextSilently(item.Title);

            detailsBox.SetTextSilently(item.Fill(o.TemplateDetails));
            stateBox.Text = item.Fill(o.TemplateState);
            largeTextBox.Text = item.Fill(o.TemplateLargeText);

            if (o.ScraperFillImage && !string.IsNullOrEmpty(item.ImageUrl))
                largeImageBox.Text = item.ImageUrl;

            // Every link we know about points back at the IMDb, VNDB or MyAnimeList page.
            if (!string.IsNullOrEmpty(item.PageUrl))
            {
                if (o.ScraperFillButton)
                {
                    button1TextBox.Text = item.Fill(o.TemplateButton);
                    button1UrlBox.Text = item.PageUrl;
                }

                if (o.SuggestFillLinks)
                {
                    detailsUrlBox.Text = item.PageUrl;
                    largeLinkBox.Text = item.PageUrl;

                    if (string.IsNullOrEmpty(stateUrlBox.Text))
                        stateUrlBox.Text = item.PageUrl;
                }
            }

            if (!string.IsNullOrEmpty(item.Platform)) { int pi=platformProfileBox.FindStringExact(item.Platform); if(pi>=0) platformProfileBox.SelectedIndex=pi; }
            if (!string.IsNullOrEmpty(item.SessionLabel) && string.IsNullOrEmpty(stateBox.Text)) stateBox.Text=item.SessionLabel;
            // Match the verb to what was found, unless a custom type is already selected.
            if (o.ScraperSetActivityName && activityTypeBox.SelectedIndex < 4)
                SelectActivityType(TypeForItem(item), "");

            OnFieldChanged(null, EventArgs.Empty);
            ShowPage(0);

            if (service.Status == RpcStatus.Connected)
                PushPresence(false);
        }

        /// <summary>Chooses a sensible activity verb for whatever was found.</summary>
        private static int TypeForItem(MediaItem item)
        {
            if (item.SuggestedActivityType >= 0) return item.SuggestedActivityType;
            if (item.Kind == "Album" || item.Source == "Apple Music")
                return 2; // Listening to

            if (item.Kind == "Visual novel" || item.Kind == "Game")
                return 0; // Playing

            return 3; // Watching
        }

        private void RefreshPresetList()
        {
            if (presetList == null)
                return;

            string filter = presetSearchBox == null ? "" : presetSearchBox.Text.Trim();
            visiblePresets.Clear();
            foreach (PresenceProfile preset in AppState.Presets)
            {
                string searchable = preset.Name + " " + preset.ActivityName + " " + preset.Details + " " + preset.State;
                if (filter.Length == 0 || searchable.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    visiblePresets.Add(preset);
            }
            int mode = presetSortBox == null ? 0 : presetSortBox.SelectedIndex;
            if (mode == 1)
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            else if (mode == 0)
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { int f = b.Favorite.CompareTo(a.Favorite); return f != 0 ? f : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            else if (mode == 2)
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { return string.Compare(b.ModifiedUtc, a.ModifiedUtc, StringComparison.Ordinal); });
            else if (mode == 3)
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { return string.Compare(b.LastUsedUtc, a.LastUsedUtc, StringComparison.Ordinal); });
            else if (mode == 4)
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { int c = string.Compare(a.ContentType, b.ContentType, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            else
                visiblePresets.Sort(delegate(PresenceProfile a, PresenceProfile b) { int c = string.Compare(a.ColorTag, b.ColorTag, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });

            presetList.BeginUpdate();
            presetList.Items.Clear();
            foreach (PresenceProfile preset in visiblePresets)
                presetList.Items.Add((preset.Favorite ? "[F]  " : "    ") + preset.Name + "  [" + preset.ContentType + "]");
            presetList.EndUpdate();

            if (presetList.Items.Count > 0)
                presetList.SelectedIndex = 0;
        }

        private PresenceProfile SelectedPreset()
        {
            int index = presetList == null ? -1 : presetList.SelectedIndex;
            return index >= 0 && index < visiblePresets.Count ? visiblePresets[index] : null;
        }

        private void ToggleSelectedFavourite()
        {
            PresenceProfile selected = SelectedPreset();
            if (selected == null) return;
            selected.Favorite = !selected.Favorite;
            AppState.Save();
            RefreshPresetList();
        }

        private void QuickSavePreset()
        {
            CollectFields();

            string name = presetNameBox.Text.Trim();

            if (name.Length == 0)
            {
                name = string.IsNullOrEmpty(AppState.Current.Details)
                    ? "Preset " + (AppState.Presets.Count + 1)
                    : AppState.Current.Details;

                presetNameBox.Text = name;
            }

            AppState.SavePreset(name);
            RefreshPresetList();

            statusLabel.Text = "Saved preset: " + name;
        }

        private void ApplySelectedPreset()
        {
            PresenceProfile chosen = SelectedPreset();
            if (chosen == null) return;
            string id = AppState.Current.ApplicationId;

            AppState.Current = chosen.Clone();

            if (string.IsNullOrEmpty(AppState.Current.ApplicationId))
                AppState.Current.ApplicationId = id;

            AppState.Options.LastPreset = chosen.Name;
            chosen.LastUsedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            presetNameBox.Text = chosen.Name;

            LoadProfileIntoFields(AppState.Current);
            AppState.Save();

            if (service.Status == RpcStatus.Connected)
                PushPresence(false);

            statusLabel.Text = "Loaded preset: " + chosen.Name;
        }

        private void DeleteSelectedPreset()
        {
            PresenceProfile chosen = SelectedPreset();
            if (chosen == null) return;

            if (AppState.Options.ConfirmOnDelete)
            {
                if (MessageBox.Show(this, "Delete the preset \"" + chosen.Name + "\"?", "Delete preset",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            AppState.DeletePreset(chosen.Name);
            RefreshPresetList();
        }

        private void ExportPreset()
        {
            PresenceProfile chosen = SelectedPreset();
            if (chosen == null) return;

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "LumaPresence preset (*.json)|*.json";
                dialog.FileName = MakeSafeFileName(chosen.Name) + ".json";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    File.WriteAllText(dialog.FileName, Json.SerializePretty(chosen.ToDictionary()));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Could not export the preset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ImportPreset()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "LumaPresence preset (*.json)|*.json|All files (*.*)|*.*";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    Dictionary<string, object> root = Json.ParseObject(File.ReadAllText(dialog.FileName));
                    PresenceProfile imported = PresenceProfile.FromDictionary(root);

                    if (string.IsNullOrEmpty(imported.Name))
                        imported.Name = Path.GetFileNameWithoutExtension(dialog.FileName);

                    PresenceProfile existing = AppState.FindPreset(imported.Name);

                    if (existing != null)
                        imported.Name = imported.Name + " (imported)";

                    AppState.Presets.Add(imported);
                    AppState.Save();
                    RefreshPresetList();

                    statusLabel.Text = "Imported preset: " + imported.Name;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Could not read that file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private static string MakeSafeFileName(string name)
        {
            string safe = name == null ? "preset" : name;

            foreach (char bad in Path.GetInvalidFileNameChars())
                safe = safe.Replace(bad, '-');

            return safe.Length == 0 ? "preset" : safe;
        }

        private void ApplyStartupRegistry(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null)
                        return;

                    string wanted = "\"" + Application.ExecutablePath + "\"";
                    object current = key.GetValue(RunValue);

                    if (enabled)
                    {
                        if (!string.Equals(current as string, wanted, StringComparison.Ordinal))
                            key.SetValue(RunValue, wanted);
                    }
                    else if (current != null)
                    {
                        key.DeleteValue(RunValue, false);
                    }

                    // Remove the entry left by older builds with the old author name.
                    if (key.GetValue(AppState.LegacyRunValue) != null)
                        key.DeleteValue(AppState.LegacyRunValue, false);
                }
            }
            catch
            {
                // Some machines block writes to the Run key; not worth interrupting the user.
            }
        }

        private void ApplyBranding()
        {
            string appName = Program.DisplayName;
            string publisher = AppState.Options.PublisherName == null ? "" : AppState.Options.PublisherName.Trim();
            Text = AppState.Options.ShowPublisherCredit && publisher.Length > 0 ? appName + "  \u00B7  by " + publisher : appName;
            if (brandLabel != null) brandLabel.Text = appName;
            if (bylineLabel != null)
            {
                bylineLabel.Text = AppState.Options.ShowPublisherCredit && publisher.Length > 0 ? "by " + publisher : "";
                bylineLabel.Visible = bylineLabel.Text.Length > 0;
            }
            try { tray.Text = appName.Length > 63 ? appName.Substring(0, 63) : appName; } catch { }
        }

        // ------------------------------------------------------------------
        // Window behaviour
        // ------------------------------------------------------------------

        /// <summary>Pushes the search as you type settings into both search boxes.</summary>
        private void ApplySuggestOptions()
        {
            AppOptions o = AppState.Options;

            DsSuggestBox[] boxes = { activityNameBox, detailsBox };

            foreach (DsSuggestBox box in boxes)
            {
                if (box == null)
                    continue;

                box.SuggestEnabled = o.AutofillEnabled;
                box.AutomaticMode = o.AutofillEnabled && o.AutoSuggest;
                box.Source = o.SuggestSource;
                box.DelayMs = o.SuggestDelayMs;

                if (!o.AutofillEnabled || !o.AutoSuggest)
                    box.HideSuggestions();
            }
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            Theme.ApplyDarkTitleBar(this);
            ApplySimpleMode();
            if (AppState.Options.CheckForUpdates) BeginUpdateCheck();

            // Come back exactly as the app was left last time.
            if (AppState.Options.RememberLastConfig)
            {
                if (AppState.Options.WindowWidth >= MinimumSize.Width && AppState.Options.WindowHeight >= MinimumSize.Height)
                    ClientSize = new Size(AppState.Options.WindowWidth, AppState.Options.WindowHeight);

                if (AppState.Options.WindowMaximised)
                    WindowState = FormWindowState.Maximized;

                ShowPageNamed(AppState.Options.LastPage);
            }

            ApplySuggestOptions();

            if (AppState.Options.StartMinimised)
            {
                WindowState = FormWindowState.Minimized;

                if (AppState.Options.MinimiseToTray)
                {
                    Hide();
                    ShowInTaskbar = false;
                    clockTimer.Stop();
                }
            }

            // There is always an application to connect with: yours, or the built in one.
            // Connecting quietly at startup keeps launch instant. If Discord is not open yet, the
            // reconnect timer keeps trying and connects as soon as Discord starts.
            if (AppState.Options.AutoConnect)
                service.Connect(AppState.EffectiveApplicationId, AppState.Options.Pipe);

        }

        /// <summary>Opens the page with the given sidebar name, if it still exists.</summary>
        private void ApplySimpleMode()
        {
            if (navButtons.Count < 7) return;
            bool simple = AppState.Options.SimpleMode;
            for (int i = 1; i <= 4; i++) navButtons[i].Visible = !simple;
            int nextTop = 88;
            foreach (DsButton button in navButtons)
            {
                if (!button.Visible) continue;
                button.Top = nextTop;
                nextTop += 42;
            }
            if (simple)
            {
                int visiblePage = pages.FindIndex(delegate(Panel panel) { return panel.Visible; });
                if (visiblePage >= 1 && visiblePage <= 4) ShowPage(0);
            }
            if (simpleButton != null)
                simpleButton.Text = simple ? "Simple mode: on" : "Simple mode";
            if (simpleModeToggle != null) simpleModeToggle.SetSilently(simple);
        }

        private void RunOnUi(MethodInvoker action)
        {
            try
            {
                if (IsDisposed)
                    return;

                if (InvokeRequired)
                {
                    if (IsHandleCreated)
                        BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch
            {
                // The window closed while the work was running.
            }
        }

        /// <summary>Quiet check after the window opens. Updates install automatically when enabled.</summary>
        private void BeginUpdateCheck()
        {
            if (updateBusy || applyingUpdate)
                return;

            updateBusy = true;
            string repository = AppState.Options.UpdateRepository;
            bool includePrereleases = AppState.Options.IncludePrereleases;
            bool autoInstall = AppState.Options.AutoInstallUpdates;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                ReleaseInfo release = null;
                try { release = UpdateService.Check(repository, includePrereleases); }
                catch { release = null; }

                RunOnUi(delegate
                {
                    updateBusy = false;

                    if (release == null || IsDisposed || applyingUpdate)
                        return;

                    if (autoInstall)
                    {
                        StartUpdate(release, true);
                        return;
                    }

                    if (updateNoticeShown)
                        return;

                    updateNoticeShown = true;
                    DialogResult answer = MessageBox.Show(this,
                        Program.DisplayName + " " + release.Version + " is available. Open the release page?",
                        "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (answer == DialogResult.Yes)
                        Net.OpenInBrowser(release.PageUrl);
                });
            });
        }

        /// <summary>Manual update check from Settings. Runs off the UI thread so the window never freezes.</summary>
        private void CheckForUpdates(bool showCurrent)
        {
            if (updateBusy || applyingUpdate)
                return;

            updateBusy = true;
            statusOverride = "Checking for updates...";
            RefreshStatus();

            string repository = AppState.Options.UpdateRepository;
            bool includePrereleases = AppState.Options.IncludePrereleases;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                ReleaseInfo release = null;
                string error = null;
                try { release = UpdateService.Check(repository, includePrereleases); }
                catch (Exception ex) { error = ex.Message; }

                RunOnUi(delegate
                {
                    updateBusy = false;
                    statusOverride = "";
                    RefreshStatus();

                    if (IsDisposed)
                        return;

                    if (error != null)
                    {
                        if (showCurrent)
                            MessageBox.Show(this, error, "Could not check for updates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    if (release == null)
                    {
                        if (showCurrent)
                            MessageBox.Show(this, Program.DisplayName + " " + Program.VersionText + " is up to date.", "Updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    DialogResult answer = MessageBox.Show(this,
                        Program.DisplayName + " " + release.Version + " is available. Download and install it now?",
                        "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (answer == DialogResult.Yes)
                        StartUpdate(release, false);
                });
            });
        }

        /// <summary>Downloads an update in the background, then installs it and restarts the app.</summary>
        private void StartUpdate(ReleaseInfo release, bool automatic)
        {
            if (updateBusy || applyingUpdate)
                return;

            updateBusy = true;
            statusOverride = "Downloading " + Program.DisplayName + " " + release.Version + "...";
            RefreshStatus();

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateDownload download = null;
                string error = null;
                try { download = UpdateService.Download(release); }
                catch (Exception ex) { error = ex.Message; }

                RunOnUi(delegate
                {
                    updateBusy = false;
                    statusOverride = "";
                    RefreshStatus();

                    if (IsDisposed || applyingUpdate)
                        return;

                    if (error != null || download == null)
                    {
                        string text = error ?? "The update could not be downloaded.";
                        if (automatic)
                            SetTrayTooltip(Program.DisplayName + " - update failed");
                        else
                            MessageBox.Show(this, text, "Update did not finish", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    InstallUpdate(download);
                });
            });
        }

        private void InstallUpdate(UpdateDownload download)
        {
            if (applyingUpdate)
                return;

            applyingUpdate = true;
            CollectFields();
            RememberWindow();
            AppState.Save();

            try { service.Stop(); } catch { }
            clockTimer.Stop();
            previewTimer.Stop();
            saveTimer.Stop();

            string error = UpdateService.Apply(download.Path, download.UseInstaller);

            if (error != null)
            {
                applyingUpdate = false;
                RefreshStatus();
                MessageBox.Show(this,
                    "The update could not start: " + error + Environment.NewLine + Environment.NewLine
                    + "You can download it from https://github.com/" + BrandDefaults.Repository + "/releases",
                    "Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // The helper script waits for this process to exit, then installs and restarts it.
            reallyClose = true;
            Close();
        }

        private void ApplySelectedColourTag()
        {
            if (loading || presetColorBox == null || presetColorBox.SelectedItem == null) return;
            PresenceProfile selected = SelectedPreset();
            if (selected == null) return;
            selected.ColorTag = presetColorBox.SelectedItem.ToString();
            AppState.Save();
            presetList.Invalidate();
        }

        private void SyncSelectedColourTag()
        {
            PresenceProfile selected = SelectedPreset();
            if (selected == null || presetColorBox == null) return;
            bool wasLoading = loading; loading = true;
            int index = presetColorBox.FindStringExact(string.IsNullOrEmpty(selected.ColorTag) ? "None" : selected.ColorTag);
            presetColorBox.SelectedIndex = index < 0 ? 0 : index;
            loading = wasLoading;
        }

        private void DrawPresetItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= presetList.Items.Count) return;
            e.DrawBackground();
            PresenceProfile preset = e.Index < visiblePresets.Count ? visiblePresets[e.Index] : null;
            Color tag = TagColor(preset == null ? "None" : preset.ColorTag);
            using (SolidBrush brush = new SolidBrush(tag)) e.Graphics.FillRectangle(brush, e.Bounds.X + 8, e.Bounds.Y + 7, 8, 14);
            Color text = (e.State & DrawItemState.Selected) != 0 ? SystemColors.HighlightText : Theme.TextPrimary;
            TextRenderer.DrawText(e.Graphics, presetList.Items[e.Index].ToString(), presetList.Font, new Rectangle(e.Bounds.X + 24, e.Bounds.Y, e.Bounds.Width - 28, e.Bounds.Height), text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }

        private static Color TagColor(string name)
        {
            switch (name)
            {
                case "Blue": return Color.FromArgb(94, 159, 232);
                case "Green": return Color.FromArgb(114, 188, 143);
                case "Amber": return Color.FromArgb(234, 194, 107);
                case "Red": return Color.FromArgb(233, 115, 102);
                case "Purple": return Color.FromArgb(191, 142, 218);
                default: return Theme.Border;
            }
        }

        private void ShowPageNamed(string name)
        {
            if (string.IsNullOrEmpty(name))
                return;

            for (int i = 0; i < navButtons.Count; i++)
            {
                if (string.Equals(navButtons[i].Text, name, StringComparison.OrdinalIgnoreCase))
                {
                    ShowPage(i);
                    return;
                }
            }
        }

        /// <summary>Remembers the window size and the page in view.</summary>
        private void RememberWindow()
        {
            AppOptions o = AppState.Options;

            o.WindowMaximised = WindowState == FormWindowState.Maximized;

            if (WindowState == FormWindowState.Normal)
            {
                o.WindowWidth = ClientSize.Width;
                o.WindowHeight = ClientSize.Height;
            }

            for (int i = 0; i < navButtons.Count; i++)
            {
                if (navButtons[i].Active)
                {
                    o.LastPage = navButtons[i].Text;
                    break;
                }
            }
        }

        private void ApplyResponsiveLayout()
        {
            if (shellLayout == null || shellLayout.ColumnStyles.Count < 3) return;
            bool compact = ClientSize.Width < 1000;
            int sidebarWidth = compact ? 208 : 224;
            int previewWidth = compact ? 0 : 296;

            if ((int)shellLayout.ColumnStyles[0].Width == sidebarWidth
                && (int)shellLayout.ColumnStyles[2].Width == previewWidth
                && previewPanel.Visible == !compact)
                return;

            shellLayout.ColumnStyles[0].Width = sidebarWidth;
            shellLayout.ColumnStyles[2].Width = previewWidth;
            previewPanel.Visible = !compact;
            LayoutBottomBar();
        }

        private void OnFormResize(object sender, EventArgs e)
        {
            ApplyResponsiveLayout();

            if (WindowState != FormWindowState.Minimized || !AppState.Options.MinimiseToTray)
                return;

            Hide();
            ShowInTaskbar = false;
            clockTimer.Stop();
        }

        private void RestoreFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
            clockTimer.Start();
            UpdatePreview();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (applyingUpdate)
            {
                // The update helper is already waiting for this process to exit.
                clockTimer.Stop();
                saveTimer.Stop();
                previewTimer.Stop();
                tray.Visible = false;
                tray.Dispose();
                service.Dispose();
                return;
            }

            CollectFields();
            RememberWindow();
            AppState.Save();

            if (!reallyClose && AppState.Options.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                clockTimer.Stop();

                if (!trayHintShown)
                {
                    trayHintShown = true;
                    tray.BalloonTipTitle = Program.DisplayName + " is still running";
                    tray.BalloonTipText = "Your presence stays live. Right click this icon and choose Exit to quit.";
                    tray.ShowBalloonTip(2500);
                }

                return;
            }

            clockTimer.Stop();
            saveTimer.Stop();
            previewTimer.Stop();
            tray.Visible = false;
            tray.Dispose();
            service.Dispose();
        }
    }
}
