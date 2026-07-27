using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>
    /// A collapsible block: a clickable header with a body that opens and closes.
    /// Used for the questions in the help window.
    /// </summary>
    internal class HelpExpander : Panel
    {
        private readonly DsButton header = new DsButton();
        private readonly Label body = new Label();
        private readonly Panel actions = new Panel();
        private bool open;

        public HelpExpander(string question, string answer)
        {
            BackColor = Theme.Card;
            Padding = new Padding(0);

            header.Text = question;
            header.Kind = DsButtonKind.Ghost;
            header.Align = ContentAlignment.MiddleLeft;
            header.Icon = Ico.Chevron;
            header.ForeColor = Theme.TextPrimary;
            header.Dock = DockStyle.Top;
            header.Height = 40;
            header.Click += new EventHandler(OnHeaderClick);

            body.Text = answer;
            body.Font = Theme.FontRegular;
            body.ForeColor = Theme.TextSecondary;
            body.AutoSize = false;
            body.Dock = DockStyle.Top;
            body.Padding = new Padding(40, 2, 16, 10);
            body.Visible = false;

            actions.Dock = DockStyle.Top;
            actions.Height = 0;
            actions.BackColor = Theme.Card;
            actions.Visible = false;

            Controls.Add(actions);
            Controls.Add(body);
            Controls.Add(header);

            Height = header.Height + 6;
        }

        /// <summary>Adds a button that actually does the thing being described.</summary>
        public DsButton AddAction(string text, Ico icon, EventHandler onClick)
        {
            DsButton button = new DsButton();
            button.Text = text;
            button.Kind = DsButtonKind.Secondary;
            button.Icon = icon;
            button.Size = new Size(Math.Max(150, TextRenderer.MeasureText(text, Theme.FontRegular).Width + 60), 32);
            button.Location = new Point(40 + actions.Controls.Count * 0, 4);
            button.Click += onClick;

            // Lay the buttons out in a row.
            int x = 40;

            foreach (Control existing in actions.Controls)
                x += existing.Width + 8;

            button.Location = new Point(x, 4);

            actions.Controls.Add(button);
            actions.Height = 44;

            return button;
        }

        private void OnHeaderClick(object sender, EventArgs e)
        {
            SetOpen(!open);
        }

        public void SetOpen(bool value)
        {
            open = value;
            header.Icon = open ? Ico.Chevron : Ico.Chevron;
            header.Active = open;

            using (Graphics g = CreateGraphics())
            {
                Size measured = TextRenderer.MeasureText(g, body.Text, body.Font,
                    new Size(Math.Max(200, Width - 60), 0), TextFormatFlags.WordBreak);

                body.Height = measured.Height + 14;
            }

            body.Visible = open;
            actions.Visible = open && actions.Controls.Count > 0;

            Height = header.Height + (open ? body.Height : 0) + (actions.Visible ? actions.Height : 0) + 6;
        }

        public bool Matches(string term)
        {
            if (string.IsNullOrEmpty(term))
                return true;

            return header.Text.ToLowerInvariant().Contains(term)
                || body.Text.ToLowerInvariant().Contains(term);
        }
    }

    /// <summary>
    /// The help window: topics down the left, live content on the right, a search box,
    /// a tickable setup checklist and buttons that carry out each step for you.
    /// </summary>
    internal class HelpForm : Form
    {
        private readonly Panel topicBar = new Panel();
        private readonly Panel content = new Panel();
        private readonly DsTextBox searchBox = new DsTextBox();
        private readonly List<DsButton> topicButtons = new List<DsButton>();
        private readonly List<HelpExpander> expanders = new List<HelpExpander>();
        private readonly Label checkResult = new Label();

        private static readonly string[] TopicNames =
        {
            "Start here",
            "Search and autofill",
            "Artwork",
            "Buttons and timer",
            "Presets",
            "Activity types",
            "Something is wrong"
        };

        private static readonly Ico[] TopicIcons =
        {
            Ico.Bolt,
            Ico.Search,
            Ico.Image,
            Ico.Link,
            Ico.Star,
            Ico.User,
            Ico.Warning
        };

        private int currentTopic;

        public HelpForm()
        {
            Text = "Help";
            ClientSize = new Size(880, 640);
            MinimumSize = new Size(760, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Base;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            ShowInTaskbar = false;

            BuildShell();
            ShowTopic(0);

            Load += new EventHandler(OnLoaded);
        }

        private void OnLoaded(object sender, EventArgs e)
        {
            Theme.ApplyDarkTitleBar(this);
        }

        private void BuildShell()
        {
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Base;
            content.AutoScroll = true;
            content.Padding = new Padding(28, 20, 24, 24);
            Controls.Add(content);

            topicBar.Dock = DockStyle.Left;
            topicBar.Width = 210;
            topicBar.BackColor = Theme.Card;
            Controls.Add(topicBar);

            Label title = new Label();
            title.Text = "Help";
            title.Font = Theme.FontTitle;
            title.ForeColor = Theme.TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(20, 18);
            topicBar.Controls.Add(title);

            searchBox.Placeholder = "Search help";
            searchBox.Location = new Point(16, 52);
            searchBox.Width = 178;
            searchBox.Inner.TextChanged += new EventHandler(OnSearchChanged);
            topicBar.Controls.Add(searchBox);

            int y = 100;

            for (int i = 0; i < TopicNames.Length; i++)
            {
                DsButton topic = new DsButton();
                topic.Text = TopicNames[i];
                topic.Icon = TopicIcons[i];
                topic.Kind = DsButtonKind.Nav;
                topic.Align = ContentAlignment.MiddleLeft;
                topic.Size = new Size(186, 38);
                topic.Location = new Point(12, y);
                topic.ForeColor = Theme.TextSecondary;

                int index = i;
                topic.Click += delegate { ShowTopic(index); };

                topicBar.Controls.Add(topic);
                topicButtons.Add(topic);

                y += 42;
            }

            DsButton close = new DsButton();
            close.Text = "Close";
            close.Kind = DsButtonKind.Secondary;
            close.Size = new Size(186, 36);
            close.Location = new Point(12, y + 16);
            close.Click += delegate { Close(); };
            topicBar.Controls.Add(close);
        }

        private void OnSearchChanged(object sender, EventArgs e)
        {
            string term = searchBox.Text.Trim().ToLowerInvariant();

            if (term.Length == 0)
            {
                ShowTopic(currentTopic);
                return;
            }

            ShowSearchResults(term);
        }

        private void ShowSearchResults(string term)
        {
            content.SuspendLayout();
            content.Controls.Clear();
            expanders.Clear();

            FieldStack stack = new FieldStack(content, 8, 8, 560);
            stack.Heading("Search results", "Everything matching \"" + term + "\".");

            int found = 0;

            for (int topic = 0; topic < TopicNames.Length; topic++)
            {
                List<HelpExpander> matches = BuildTopicExpanders(topic);

                foreach (HelpExpander expander in matches)
                {
                    if (!expander.Matches(term))
                        continue;

                    AddExpander(stack, expander);
                    expander.SetOpen(true);
                    found++;
                }
            }

            if (found == 0)
                stack.Note("Nothing matched. Try a shorter word, such as image, button, timer or preset.");

            content.ResumeLayout();
        }

        private void ShowTopic(int index)
        {
            currentTopic = index;

            for (int i = 0; i < topicButtons.Count; i++)
                topicButtons[i].Active = i == index;

            content.SuspendLayout();
            content.Controls.Clear();
            expanders.Clear();

            FieldStack stack = new FieldStack(content, 8, 8, 560);

            switch (index)
            {
                case 0:
                    BuildStartHere(stack);
                    break;
                case 1:
                    stack.Heading("Search and autofill", "Let the app fill everything in for you.");
                    break;
                case 2:
                    stack.Heading("Artwork", "Paste a picture link, that is all there is to it.");
                    break;
                case 3:
                    stack.Heading("Buttons and timer", "Two link buttons and an optional clock.");
                    break;
                case 4:
                    stack.Heading("Presets", "Save a whole setup and switch between them.");
                    break;
                case 5:
                    stack.Heading("Activity types", "Playing, Watching, and labels you invent yourself.");
                    break;
                default:
                    stack.Heading("Something is wrong", "The usual causes, with a button to check each one.");
                    BuildSelfCheck(stack);
                    break;
            }

            foreach (HelpExpander expander in BuildTopicExpanders(index))
                AddExpander(stack, expander);

            content.ResumeLayout();
        }

        private void AddExpander(FieldStack stack, HelpExpander expander)
        {
            expander.Location = new Point(8, stack.Bottom);
            expander.Width = 580;
            expander.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            content.Controls.Add(expander);
            expanders.Add(expander);

            stack.Space(expander.Height + 6);

            expander.Click += new EventHandler(OnExpanderToggled);
        }

        private void OnExpanderToggled(object sender, EventArgs e)
        {
            Relayout();
        }

        /// <summary>Keeps the blocks stacked neatly when one opens or closes.</summary>
        private void Relayout()
        {
            int y = -1;

            foreach (Control control in content.Controls)
            {
                if (control is HelpExpander)
                    continue;

                y = Math.Max(y, control.Bottom);
            }

            if (y < 0)
                y = 8;

            foreach (HelpExpander expander in expanders)
            {
                expander.Location = new Point(8, y);
                y += expander.Height + 6;
            }
        }

        // ------------------------------------------------------------------
        // Interactive pieces
        // ------------------------------------------------------------------

        private void BuildStartHere(FieldStack stack)
        {
            stack.Heading("Start here", "Three steps and you are live. Tick them off as you go.");

            DsToggle step1 = stack.Toggle("1. Discord is open on this computer",
                "Rich presence talks to the Discord app on your machine, so it needs to be running. "
                + "Equibop, Vesktop, Legcord and ArmCord work too, as long as Rich Presence is enabled in them.", "");

            DsToggle step2 = stack.Toggle("2. I typed what I am doing on the Presence page",
                "Type a title in the Activity name box, press Enter, then pick a suggestion.", "");

            DsToggle step3 = stack.Toggle("3. I pressed Connect at the bottom",
                "The dot turns green and your profile updates within a second or two.", "");

            step1.SetSilently(IsDiscordRunning());

            stack.Note("You do not need a Discord application ID, an account anywhere, or an API key. "
                + "The app ships with its own Discord application, and the bold line on your profile is whatever you type in the Activity name box.");

            DsButton openDiscord = stack.Button("Check whether Discord is running", DsButtonKind.Secondary, 260,
                "Looks for the Discord app on this computer.");
            openDiscord.Icon = Ico.Refresh;
            openDiscord.Click += delegate
            {
                bool running = IsDiscordRunning();
                step1.SetSilently(running);

                MessageBox.Show(this,
                    running
                        ? "A Discord client is running. " + LocalDiscord.Describe()
                        : "No Discord client answered. " + LocalDiscord.Describe() + Environment.NewLine + Environment.NewLine
                            + "Start the Discord desktop app, or if you use Equibop, Vesktop, Legcord or ArmCord, "
                            + "turn on Settings \u2192 Discord Rich Presence in that client and restart it.",
                    "Discord check", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            stack.Space(4);

            DsButton openFolder = stack.Button("Open my settings folder", DsButtonKind.Ghost, 240,
                "Opens the folder holding config.json, where presets and options live.");
            openFolder.Icon = Ico.External;
            openFolder.Click += delegate { OpenSettingsFolder(); };

            stack.Space(10);
        }

        private void BuildSelfCheck(FieldStack stack)
        {
            DsButton run = stack.Button("Run a quick check", DsButtonKind.Primary, 220,
                "Checks Discord, your internet connection and the catalogues used for search.");
            run.Icon = Ico.Bolt;
            run.Click += new EventHandler(OnRunCheck);

            checkResult.Text = "The check looks for the Discord app, then tries a real search against IMDb, MyAnimeList and VNDB.";
            checkResult.Font = Theme.FontSmall;
            checkResult.ForeColor = Theme.TextMuted;
            checkResult.AutoSize = false;
            checkResult.Size = new Size(560, 60);
            checkResult.Location = new Point(8, stack.Bottom);
            content.Controls.Add(checkResult);

            stack.Space(70);
        }

        private void OnRunCheck(object sender, EventArgs e)
        {
            checkResult.ForeColor = Theme.TextSecondary;
            checkResult.Text = "Checking...";

            System.Threading.Thread thread = new System.Threading.Thread(new System.Threading.ThreadStart(RunCheckWorker));
            thread.IsBackground = true;
            thread.Start();
        }

        private void RunCheckWorker()
        {
            bool discord = IsDiscordRunning();
            bool web;

            try
            {
                List<MediaItem> probe = MediaSearch.Suggest(0, "spirited away", 1);
                web = probe.Count > 0;
            }
            catch
            {
                web = false;
            }

            string message = (discord ? "Discord app: found." : "Discord app: not running. Start Discord, then press Connect.")
                + "\r\n"
                + (web ? "Web search: working." : "Web search: no results came back. Check your internet connection or a firewall.")
                + "\r\nIcon font in use: " + Icons.SourceName + ".";

            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action<string>(ShowCheckResult), new object[] { message });
            }
            catch
            {
                // Window closed while the check was running.
            }
        }

        private void ShowCheckResult(string message)
        {
            checkResult.ForeColor = Theme.TextSecondary;
            checkResult.Text = message;
        }

        private static bool IsDiscordRunning()
        {
            // Checks live pipes and arRPC ports as well as process names, so custom clients such as
            // Equibop and Vesktop are no longer reported as "Discord is not running".
            return LocalDiscord.AnyClientRunning();
        }

        private void OpenSettingsFolder()
        {
            try
            {
                System.IO.Directory.CreateDirectory(AppState.FolderPath);
                Process.Start("explorer.exe", "\"" + AppState.FolderPath + "\"");
            }
            catch
            {
                MessageBox.Show(this, AppState.FolderPath, "Settings folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // ------------------------------------------------------------------
        // Topic content
        // ------------------------------------------------------------------

        private List<HelpExpander> BuildTopicExpanders(int topic)
        {
            List<HelpExpander> list = new List<HelpExpander>();

            switch (topic)
            {
                case 0:
                    list.Add(new HelpExpander("Do I need a Discord application ID?",
                        "No. The app carries its own built in Discord application, so it works the moment you open it. "
                        + "Whatever you type in the Activity name box is the bold line people see, so nothing looks generic. "
                        + "Add your own ID on the Presence page only if you want the presence tied to an application you control, "
                        + "or you want to use artwork you uploaded to it."));

                    HelpExpander portal = new HelpExpander("How do I make my own application anyway?",
                        "Open the Discord developer portal, press New Application, name it, then copy the Application ID from the "
                        + "General Information page into the box at the bottom of the Presence page. It takes about two minutes and is completely free.");
                    portal.AddAction("Open the portal", Ico.External,
                        delegate { Net.OpenInBrowser("https://discord.com/developers/applications"); });
                    list.Add(portal);

                    list.Add(new HelpExpander("Nothing shows on my profile",
                        "Check three things: Discord is running, the dot at the bottom of LumaPresence is green, and "
                        + "Settings, Activity Privacy, Share your detected activities with others is switched on inside Discord itself. "
                        + "You will never see the two link buttons on your own profile, only other people can."));
                    break;

                case 1:
                    list.Add(new HelpExpander("How does the search work?",
                        "Start typing in Activity name or Details. After a short pause the app quietly asks IMDb, MyAnimeList and VNDB "
                        + "after you press Enter and shows the matches underneath. Use the arrow keys and Enter, or click one. Enable automatic mode in Settings if preferred. "
                        + "Press Ctrl+Space to search immediately instead of waiting."));

                    list.Add(new HelpExpander("What gets filled in when I pick a match?",
                        "The activity name becomes the title of the thing itself, the details and state lines follow your templates, "
                        + "the poster goes into the large image, and the IMDb, VNDB or MyAnimeList link is used for the details link, "
                        + "the artwork link and the first button. You can change any of it afterwards."));

                    list.Add(new HelpExpander("Can I limit it to one catalogue?",
                        "Yes. Settings, Search and autofill, Where to search. Pick Visual novels for VNDB only, Anime for MyAnimeList, "
                        + "Films and TV for IMDb, and so on. You can also switch the suggestions off entirely and use the Import from web page instead."));

                    list.Add(new HelpExpander("Are any API keys needed?",
                        "None. Every catalogue used here is a public endpoint. The optional TMDB key in Settings only adds extra ratings "
                        + "and larger posters for films, and everything works perfectly without it."));
                    break;

                case 2:
                    list.Add(new HelpExpander("How do I set a picture?",
                        "Paste a direct image link into the Large image box on the Artwork page, for example a link ending in .png or .jpg. "
                        + "There is no need to upload anything or remember asset keys. Right click, Copy image address in your browser gives you the link."));

                    list.Add(new HelpExpander("My picture does not appear",
                        "Discord only accepts links to real image files over https. A page containing an image is not enough, the link itself "
                        + "must end in an image extension. Very large images can take a moment the first time."));

                    list.Add(new HelpExpander("What is the small image for?",
                        "It sits in the corner of the big one, and is handy for a status badge such as a platform logo or an episode marker. "
                        + "It works exactly the same way: paste a link."));
                    break;

                case 3:
                    list.Add(new HelpExpander("Adding link buttons",
                        "Discord allows two. Each needs a label of up to 31 characters and a full link starting with https. "
                        + "Importing something from the web fills the first button in for you, pointing at the source page."));

                    list.Add(new HelpExpander("The party counter",
                        "The 2 of 5 style counter only appears with the Playing activity type. Leave both numbers at zero to hide it."));

                    list.Add(new HelpExpander("Timers",
                        "Count up from when you connected, from when you last pressed Update, from a moment you choose, "
                        + "or count down to a time in the future. Competing in does not support timers, that is a Discord limitation."));
                    break;

                case 4:
                    list.Add(new HelpExpander("Saving a preset",
                        "Everything on every page is saved together: text, artwork, buttons, party and timer. "
                        + "Use Save as preset next to the preview, or the Presets page for renaming and deleting."));

                    list.Add(new HelpExpander("Sharing presets",
                        "Export writes a small .json file you can send to a friend, and Import reads one back in. "
                        + "Presets never contain anything private."));

                    HelpExpander folder = new HelpExpander("Where is everything stored?",
                        "In config.json inside your AppData folder, in plain readable text. Deleting that file resets the app completely.");
                    folder.AddAction("Open the folder", Ico.External, delegate { OpenSettingsFolder(); });
                    list.Add(folder);
                    break;

                case 5:
                    list.Add(new HelpExpander("What the activity type does",
                        "It is the small word in front of your title: Playing, Listening to, Watching or Competing in. "
                        + "Those four are the only verbs Discord itself understands."));

                    list.Add(new HelpExpander("Adding my own type",
                        "Press Add a custom activity type on the Presence page. Give it any label you like, such as Reading or Studying, "
                        + "and choose which official verb it should be sent as. Your label appears in the list from then on, and the dialog "
                        + "shows you exactly how it will look to other people before you save it."));

                    list.Add(new HelpExpander("Why can Discord not show my own word?",
                        "Discord validates the verb on its side and rejects anything outside its four options, so no app can show a truly custom one. "
                        + "Pairing your label with the closest official verb is the honest way to get as near as possible."));
                    break;

                default:
                    list.Add(new HelpExpander("The dot stays grey or red",
                        "Discord is probably not running, or it started after LumaPresence did. Start Discord first, then press Connect. "
                        + "If you run more than one Discord client at once, choose the matching pipe in Settings."));

                    list.Add(new HelpExpander("Search returns nothing",
                        "That is almost always the network. Corporate networks, VPNs and some antivirus tools block the catalogue endpoints. "
                        + "Run the quick check above to see whether a real lookup succeeds."));

                    list.Add(new HelpExpander("The icons look wrong",
                        "The app uses the icon font built into Windows. To use Font Awesome instead, drop fa-solid-900.ttf into a folder "
                        + "called Fonts next to LumaPresence.exe and restart. The included GET-FONTAWESOME.bat downloads it for you."));

                    HelpExpander reset = new HelpExpander("Start completely fresh",
                        "Close the app, delete config.json from the settings folder, and open it again. Everything returns to defaults.");
                    reset.AddAction("Open the folder", Ico.External, delegate { OpenSettingsFolder(); });
                    list.Add(reset);
                    break;
            }

            return list;
        }
    }
}
