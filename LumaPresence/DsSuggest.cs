using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LumaPresence
{
    internal delegate void MediaChosenHandler(MediaItem item);

    /// <summary>
    /// The floating list of matches that appears while you type.
    /// It never takes focus, so typing carries on uninterrupted.
    /// </summary>
    internal class SuggestPopup : Form
    {
        public event MediaChosenHandler Chosen;

        private const int RowHeight = 52;
        private const int MaxRows = 6;

        private List<MediaItem> items = new List<MediaItem>();
        private int highlight;
        private bool loading;

        public SuggestPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Elevated;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                parameters.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return parameters;
            }
        }

        public bool HasItems
        {
            get { return Visible && items.Count > 0; }
        }

        /// <summary>True while the pointer is over the popup, including its result rows.</summary>
        public bool IsPointerInside
        {
            get { return Visible && Bounds.Contains(Cursor.Position); }
        }

        public void ShowLoading(Control anchor)
        {
            loading = true;
            items = new List<MediaItem>();
            highlight = 0;
            Place(anchor, 1);
            Invalidate();
        }

        public void ShowItems(Control anchor, List<MediaItem> results)
        {
            loading = false;
            items = results ?? new List<MediaItem>();
            highlight = 0;

            if (items.Count == 0)
            {
                HideList();
                return;
            }

            Place(anchor, Math.Min(items.Count, MaxRows));
            Invalidate();
        }

        private void Place(Control anchor, int rows)
        {
            if (anchor == null || !anchor.IsHandleCreated)
                return;

            Point origin = anchor.PointToScreen(new Point(0, anchor.Height + 3));
            int width = Math.Max(anchor.Width, 340);
            int height = (rows * RowHeight) + 8;

            Rectangle screen = Screen.FromControl(anchor).WorkingArea;

            if (origin.Y + height > screen.Bottom)
                origin = anchor.PointToScreen(new Point(0, -height - 3));

            if (origin.X + width > screen.Right)
                origin.X = screen.Right - width - 8;

            Bounds = new Rectangle(origin, new Size(width, height));

            if (!Visible)
                Show();
            else
                BringToFront();
        }

        public void HideList()
        {
            loading = false;

            if (Visible)
                Hide();
        }

        public void MoveHighlight(int delta)
        {
            if (items.Count == 0)
                return;

            highlight += delta;

            if (highlight < 0)
                highlight = items.Count - 1;

            if (highlight >= items.Count)
                highlight = 0;

            Invalidate();
        }

        public void ChooseHighlighted()
        {
            if (items.Count == 0 || highlight < 0 || highlight >= items.Count)
                return;

            MediaItem item = items[highlight];
            HideList();

            if (Chosen != null)
                Chosen(item);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = (e.Y - 4) / RowHeight;

            if (index >= 0 && index < items.Count && index != highlight)
            {
                highlight = index;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            int index = (e.Y - 4) / RowHeight;

            if (index >= 0 && index < items.Count)
            {
                highlight = index;
                ChooseHighlighted();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Elevated);

            Rectangle border = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.DrawRounded(g, border, 8, Theme.Border);

            if (loading)
            {
                Rectangle iconBox = new Rectangle(12, 4, 28, RowHeight);
                Icons.Draw(g, Ico.Search, iconBox, Theme.TextMuted, 11f);

                TextRenderer.DrawText(g, "Searching IMDb, MyAnimeList and VNDB...", Theme.FontRegular,
                    new Rectangle(46, 4, Width - 56, RowHeight), Theme.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                return;
            }

            int visible = Math.Min(items.Count, MaxRows);

            for (int index = 0; index < visible; index++)
                PaintRow(g, items[index], index);
        }

        private void PaintRow(Graphics g, MediaItem item, int index)
        {
            Rectangle row = new Rectangle(4, 4 + (index * RowHeight), Width - 8, RowHeight);

            if (index == highlight)
                Theme.FillRounded(g, row, 6, Theme.CardHover);

            // Thumbnail
            Rectangle thumb = new Rectangle(row.X + 8, row.Y + 6, 30, RowHeight - 12);
            Theme.FillRounded(g, thumb, 4, Theme.Input);

            if (!string.IsNullOrEmpty(item.ImageUrl))
            {
                Image image = ImageCache.TryGet(item.ImageUrl);

                if (image != null)
                {
                    Region clip = g.Clip;
                    using (GraphicsPath path = Theme.RoundedPath(thumb, 4))
                    {
                        g.SetClip(path);
                        g.DrawImage(image, thumb);
                        g.Clip = clip;
                    }
                }
                else
                {
                    ImageCache.Request(item.ImageUrl, this, new Action(Invalidate));
                }
            }
            else
            {
                Icons.Draw(g, IconFor(item), thumb, Theme.TextFaint, 10f);
            }

            int textLeft = thumb.Right + 10;
            int textWidth = row.Right - textLeft - 12;

            TextRenderer.DrawText(g, item.Title, Theme.FontMedium,
                new Rectangle(textLeft, row.Y + 7, textWidth, 18), Theme.TextPrimary,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);

            string meta = item.Source;

            if (!string.IsNullOrEmpty(item.Year))
                meta += "  \u00B7  " + item.Year;

            if (!string.IsNullOrEmpty(item.Kind))
                meta += "  \u00B7  " + item.Kind;

            if (!string.IsNullOrEmpty(item.Rating))
                meta += "  \u00B7  " + item.Rating;

            TextRenderer.DrawText(g, meta, Theme.FontSmall,
                new Rectangle(textLeft, row.Y + 26, textWidth, 16), Theme.TextMuted,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);

            if (index == highlight)
            {
                Rectangle enterBox = new Rectangle(row.Right - 26, row.Y, 20, RowHeight);
                Icons.Draw(g, Ico.Chevron, enterBox, Theme.TextSecondary, 9f);
            }
        }

        private static Ico IconFor(MediaItem item)
        {
            switch (item.Source)
            {
                case "VNDB": return Ico.Book;
                case "MyAnimeList": return Ico.Tv;
                case "Apple Music": return Ico.Music;
                default: return Ico.Film;
            }
        }
    }

    /// <summary>
    /// A text box that quietly looks the title up on the web as you type and offers matches.
    /// Picking one fires <see cref="Chosen"/> with everything the catalogue knows.
    /// </summary>
    internal class DsSuggestBox : DsTextBox
    {
        public event MediaChosenHandler Chosen;

        /// <summary>0 = search everything, otherwise MediaCategory + 1.</summary>
        public int Source = 0;
        public bool SuggestEnabled = true;
        public bool AutomaticMode = false;
        public int MinimumLength = 3;

        private readonly Timer debounce = new Timer();
        private readonly SuggestPopup popup = new SuggestPopup();
        private int requestId;
        private string lastSearched = "";
        private bool suppress;

        public DsSuggestBox()
        {
            debounce.Interval = 450;
            debounce.Tick += new EventHandler(OnDebounceTick);

            popup.Chosen += new MediaChosenHandler(OnPopupChosen);

            Inner.TextChanged += new EventHandler(OnTyped);
            Inner.KeyDown += new KeyEventHandler(OnKeyDown);
        }

        public int DelayMs
        {
            get { return debounce.Interval; }
            set { debounce.Interval = Math.Max(150, value); }
        }

        /// <summary>Sets the text without triggering a lookup.</summary>
        public void SetTextSilently(string value)
        {
            suppress = true;
            Inner.Text = value == null ? "" : value;
            suppress = false;
        }

        public void HideSuggestions()
        {
            debounce.Stop();
            popup.HideList();
        }

        /// <summary>Runs a lookup straight away, ignoring the typing delay.</summary>
        public void SearchNow()
        {
            if (!SuggestEnabled) return;
            debounce.Stop();
            Begin(Inner.Text.Trim());
        }

        private void OnTyped(object sender, EventArgs e)
        {
            if (suppress || !SuggestEnabled || !AutomaticMode)
                return;

            string query = Inner.Text.Trim();

            debounce.Stop();

            if (query.Length < MinimumLength)
            {
                popup.HideList();
                return;
            }

            debounce.Start();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            debounce.Stop();
            Begin(Inner.Text.Trim());
        }

        private void Begin(string query)
        {
            if (query.Length < MinimumLength)
                return;

            if (string.Equals(query, lastSearched, StringComparison.OrdinalIgnoreCase) && popup.HasItems)
                return;

            lastSearched = query;
            requestId++;

            popup.ShowLoading(this);

            Worker worker = new Worker();
            worker.Box = this;
            worker.Id = requestId;
            worker.Query = query;
            worker.Source = Source;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate { worker.Run(); });
        }

        private void Deliver(int id, List<MediaItem> results)
        {
            if (id != requestId || IsDisposed)
                return;

            // Do not use focus as a close signal. Top-level no-activate windows can briefly report
            // focus changes on Windows 11, especially with precision touchpads.
            popup.ShowItems(this, results);
        }

        private void OnPopupChosen(MediaItem item)
        {
            if (Chosen != null)
                Chosen(item);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (!popup.Visible)
            {
                // Enter is the safe default trigger. Automatic lookups are explicit opt-in.
                if (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.Space))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    SearchNow();
                }
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.Down:
                    popup.MoveHighlight(1);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    break;

                case Keys.Up:
                    popup.MoveHighlight(-1);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    break;

                case Keys.Enter:
                case Keys.Tab:
                    popup.ChooseHighlighted();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    break;

                case Keys.Escape:
                    popup.HideList();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    break;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                debounce.Dispose();
                popup.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>Background lookup, so typing never stutters.</summary>
        private class Worker
        {
            public DsSuggestBox Box;
            public int Id;
            public string Query = "";
            public int Source;

            public void Run()
            {
                List<MediaItem> results;

                try
                {
                    results = MediaSearch.Suggest(Source, Query, 6);
                }
                catch
                {
                    results = new List<MediaItem>();
                }

                try
                {
                    if (Box != null && Box.IsHandleCreated && !Box.IsDisposed)
                        Box.BeginInvoke(new Action<int, List<MediaItem>>(Box.Deliver), new object[] { Id, results });
                }
                catch
                {
                    // The window went away mid search; nothing to do.
                }
            }
        }
    }
}
