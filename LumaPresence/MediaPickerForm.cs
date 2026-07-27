using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>
    /// Search films, TV, anime, manga, visual novels and albums, then drop the result
    /// straight into the presence fields. No API keys, no sign-in.
    /// </summary>
    internal class MediaPickerForm : Form
    {
        private readonly DsCombo categoryBox = new DsCombo();
        private readonly DsTextBox queryBox = new DsTextBox();
        private readonly DsButton searchButton = new DsButton();
        private readonly ListBox resultsList = new ListBox();
        private readonly Label statusLabel = new Label();
        private readonly PictureBox poster = new PictureBox();
        private readonly Label detailLabel = new Label();
        private readonly DsButton useButton = new DsButton();
        private readonly DsButton cancelButton = new DsButton();

        private List<MediaItem> results = new List<MediaItem>();
        private bool searching;

        public MediaItem Selected { get; private set; }

        public MediaPickerForm()
        {
            Text = "Import from the web";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(860, 520);
            BackColor = Theme.Base;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            ShowInTaskbar = false;

            BuildUi();

            Load += delegate { Theme.ApplyDarkTitleBar(this); };
        }

        private void BuildUi()
        {
            Label title = new Label();
            title.Text = "Find your film, show, anime or visual novel";
            title.Font = Theme.FontTitle;
            title.ForeColor = Theme.TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(24, 20);
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Data comes from IMDb, TVmaze, MyAnimeList, VNDB and the Apple Music catalogue. All free, no API key required.";
            subtitle.Font = Theme.FontSmall;
            subtitle.ForeColor = Theme.TextMuted;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(24, 48);
            Controls.Add(subtitle);

            categoryBox.Items.AddRange(new object[]
            {
                "Films and TV (IMDb)",
                "TV shows (TVmaze)",
                "Anime (MyAnimeList)",
                "Manga (MyAnimeList)",
                "Visual novels (VNDB)",
                "Music albums (Apple)"
            });
            categoryBox.SelectedIndex = 0;
            categoryBox.Location = new Point(24, 82);
            categoryBox.Width = 210;
            Controls.Add(categoryBox);
            Tips.Set(categoryBox, "Pick the catalogue to search. Visual novels use VNDB, anime and manga use MyAnimeList.");

            queryBox.Location = new Point(244, 80);
            queryBox.Width = 430;
            queryBox.Placeholder = "Type a title and press Enter...";
            queryBox.MaxLength = 120;
            queryBox.Inner.KeyDown += OnQueryKeyDown;
            Controls.Add(queryBox);

            searchButton.Text = "Search";
            searchButton.Kind = DsButtonKind.Primary;
            searchButton.Location = new Point(686, 80);
            searchButton.Width = 150;
            searchButton.Click += delegate { StartSearch(); };
            Controls.Add(searchButton);

            resultsList.Location = new Point(24, 130);
            resultsList.Size = new Size(480, 330);
            resultsList.BackColor = Theme.Card;
            resultsList.ForeColor = Theme.TextPrimary;
            resultsList.BorderStyle = BorderStyle.None;
            resultsList.DrawMode = DrawMode.OwnerDrawFixed;
            resultsList.ItemHeight = 54;
            resultsList.IntegralHeight = false;
            resultsList.DrawItem += OnDrawResult;
            resultsList.SelectedIndexChanged += delegate { ShowDetail(); };
            resultsList.DoubleClick += delegate { Accept(); };
            Controls.Add(resultsList);

            poster.Location = new Point(524, 130);
            poster.Size = new Size(140, 200);
            poster.SizeMode = PictureBoxSizeMode.Zoom;
            poster.BackColor = Theme.Card;
            Controls.Add(poster);

            detailLabel.Location = new Point(676, 130);
            detailLabel.Size = new Size(160, 200);
            detailLabel.ForeColor = Theme.TextSecondary;
            detailLabel.Font = Theme.FontSmall;
            Controls.Add(detailLabel);

            statusLabel.Location = new Point(524, 340);
            statusLabel.Size = new Size(312, 60);
            statusLabel.ForeColor = Theme.TextMuted;
            statusLabel.Font = Theme.FontSmall;
            statusLabel.Text = "Tip: double-click a result to use it straight away.";
            Controls.Add(statusLabel);

            useButton.Text = "Use this result";
            useButton.Kind = DsButtonKind.Success;
            useButton.Location = new Point(524, 424);
            useButton.Width = 180;
            useButton.Click += delegate { Accept(); };
            Controls.Add(useButton);

            cancelButton.Text = "Cancel";
            cancelButton.Kind = DsButtonKind.Secondary;
            cancelButton.Location = new Point(714, 424);
            cancelButton.Width = 122;
            cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancelButton);
        }

        private void OnQueryKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter)
                return;

            e.SuppressKeyPress = true;
            StartSearch();
        }

        private void StartSearch()
        {
            if (searching)
                return;

            string query = queryBox.Text.Trim();

            if (query.Length == 0)
            {
                statusLabel.Text = "Type something to search for first.";
                return;
            }

            MediaCategory category = (MediaCategory)categoryBox.SelectedIndex;

            searching = true;
            searchButton.Enabled = false;
            statusLabel.Text = "Searching...";
            resultsList.Items.Clear();
            results = new List<MediaItem>();

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<MediaItem> found;
                string error = null;

                try
                {
                    found = MediaSearch.Search(category, query);
                }
                catch (Exception ex)
                {
                    found = new List<MediaItem>();
                    error = ex.Message;
                }

                try
                {
                    if (IsHandleCreated && !IsDisposed)
                        BeginInvoke(new MethodInvoker(delegate { FinishSearch(found, error); }));
                }
                catch
                {
                    // Dialog closed while searching.
                }
            });
        }

        private void FinishSearch(List<MediaItem> found, string error)
        {
            searching = false;
            searchButton.Enabled = true;
            results = found;

            resultsList.BeginUpdate();
            resultsList.Items.Clear();

            foreach (MediaItem item in results)
                resultsList.Items.Add(item.Title);

            resultsList.EndUpdate();

            if (error != null)
                statusLabel.Text = "Search failed: " + error;
            else if (results.Count == 0)
                statusLabel.Text = "Nothing found. Try a shorter or more exact title.";
            else
                statusLabel.Text = results.Count + " results. Pick one, then press Use this result.";

            if (results.Count > 0)
                resultsList.SelectedIndex = 0;
            else
                ShowDetail();
        }

        private void OnDrawResult(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= results.Count)
                return;

            MediaItem item = results[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (SolidBrush brush = new SolidBrush(selected ? Theme.Elevated : Theme.Card))
                e.Graphics.FillRectangle(brush, e.Bounds);

            Rectangle thumb = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 6, 30, 42);
            Image image = ImageCache.TryGet(item.ImageUrl);

            if (image != null)
            {
                e.Graphics.DrawImage(image, thumb);
            }
            else
            {
                using (SolidBrush brush = new SolidBrush(Theme.Darkest))
                    e.Graphics.FillRectangle(brush, thumb);

                ImageCache.Request(item.ImageUrl, resultsList, delegate { resultsList.Invalidate(); });
            }

            TextRenderer.DrawText(e.Graphics, item.Title, Theme.FontMedium,
                new Rectangle(thumb.Right + 10, e.Bounds.Y + 8, e.Bounds.Width - thumb.Width - 30, 18),
                Theme.TextPrimary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string second = string.Join("  \u00B7  ", TrimParts(item.Year, item.Kind, item.Rating, item.Subtitle));

            TextRenderer.DrawText(e.Graphics, second, Theme.FontSmall,
                new Rectangle(thumb.Right + 10, e.Bounds.Y + 28, e.Bounds.Width - thumb.Width - 30, 18),
                Theme.TextMuted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static string[] TrimParts(params string[] values)
        {
            List<string> kept = new List<string>();

            foreach (string value in values)
            {
                if (!string.IsNullOrEmpty(value))
                    kept.Add(value);
            }

            return kept.ToArray();
        }

        private void ShowDetail()
        {
            int index = resultsList.SelectedIndex;

            if (index < 0 || index >= results.Count)
            {
                poster.Image = null;
                detailLabel.Text = "";
                return;
            }

            MediaItem item = results[index];

            Image image = ImageCache.TryGet(item.ImageUrl);
            poster.Image = image;

            if (image == null)
                ImageCache.Request(item.ImageUrl, this, delegate { poster.Image = ImageCache.TryGet(item.ImageUrl); });

            string description = item.Description == null ? "" : item.Description;

            if (description.Length > 260)
                description = description.Substring(0, 260) + "...";

            detailLabel.Text = item.Title
                + (string.IsNullOrEmpty(item.Year) ? "" : "\r\n" + item.Year)
                + (string.IsNullOrEmpty(item.Rating) ? "" : "\r\n" + item.Rating)
                + (string.IsNullOrEmpty(item.Source) ? "" : "\r\nSource: " + item.Source)
                + (description.Length == 0 ? "" : "\r\n\r\n" + description);
        }

        private void Accept()
        {
            int index = resultsList.SelectedIndex;

            if (index < 0 || index >= results.Count)
            {
                statusLabel.Text = "Select a result first.";
                return;
            }

            Selected = results[index];
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
