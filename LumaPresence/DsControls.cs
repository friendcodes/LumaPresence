using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LumaPresence
{
    internal enum DsButtonKind
    {
        Primary,
        Secondary,
        Success,
        Danger,
        Ghost,
        Nav
    }

    /// <summary>Flat, rounded, Discord-style button. Painted once per state change, so it is very cheap.</summary>
    internal class DsButton : Control
    {
        private bool hovered;
        private bool pressed;
        private DsButtonKind kind = DsButtonKind.Secondary;
        private bool active;

        public int Radius = 6;
        public ContentAlignment Align = ContentAlignment.MiddleCenter;
        public string Glyph = "";
        public Ico Icon = Ico.None;
        public float IconSize = 10f;

        public DsButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Font = Theme.FontMedium;
            ForeColor = Theme.TextPrimary;
            Size = new Size(130, 36);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (string.IsNullOrEmpty(AccessibleName))
                AccessibleName = Text;

            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter)
                return true;

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
                return;
            }

            base.OnKeyDown(e);
        }

        public DsButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }

        /// <summary>Used by the sidebar to highlight the current page.</summary>
        public bool Active
        {
            get { return active; }
            set { active = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        private Color FaceColor()
        {
            switch (kind)
            {
                case DsButtonKind.Primary:
                    return pressed ? Theme.BlurpleDark : (hovered ? Theme.BlurpleHover : Theme.Blurple);
                case DsButtonKind.Success:
                    return pressed ? Theme.GreenDark : (hovered ? Theme.GreenDark : Theme.Green);
                case DsButtonKind.Danger:
                    return pressed ? Theme.RedDark : (hovered ? Theme.RedDark : Theme.Red);
                case DsButtonKind.Ghost:
                    return hovered ? Theme.Elevated : Color.Transparent;
                case DsButtonKind.Nav:
                    if (active)
                        return Theme.Elevated;
                    return hovered ? Theme.CardHover : Color.Transparent;
                default:
                    return pressed ? Theme.Border : (hovered ? Theme.Elevated : Theme.CardHover);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Base);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle box = new Rectangle(0, 0, Width, Height);
            Color face = FaceColor();

            if (face != Color.Transparent)
                Theme.FillRounded(g, box, Radius, Enabled ? face : Theme.Mix(face, Theme.Card, 0.6));

            if (kind == DsButtonKind.Nav && active)
            {
                using (SolidBrush pill = new SolidBrush(Theme.TextPrimary))
                using (GraphicsPath pillPath = Theme.RoundedPath(new Rectangle(0, Height / 2 - 9, 3, 18), 2))
                    g.FillPath(pill, pillPath);
            }

            // Filled buttons always use light text so they stay readable in every theme.
            bool filled = kind == DsButtonKind.Primary || kind == DsButtonKind.Success || kind == DsButtonKind.Danger;
            Color textColor = !Enabled ? Theme.TextFaint : (filled ? Color.White : ForeColor);
            string label = string.IsNullOrEmpty(Glyph) ? Text : Glyph + "  " + Text;

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
            Rectangle textBox = box;

            // Icons are drawn in their own measured box rather than glued onto the label,
            // which is what keeps every row lined up whatever font Windows picks.
            int iconSlot = Icon == Ico.None ? 0 : 26;

            if (Align == ContentAlignment.MiddleLeft)
            {
                flags = flags | TextFormatFlags.Left;

                if (iconSlot > 0)
                    Icons.Draw(g, Icon, new Rectangle(13, 0, 22, Height), textColor, IconSize);

                textBox = new Rectangle(16 + iconSlot, 0, Math.Max(0, Width - 24 - iconSlot), Height);
            }
            else if (iconSlot > 0)
            {
                Size measured = TextRenderer.MeasureText(g, label, Font, new Size(Width, Height),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

                int start = (Width - (measured.Width + iconSlot)) / 2;

                if (start < 6)
                    start = 6;

                Icons.Draw(g, Icon, new Rectangle(start, 0, 22, Height), textColor, IconSize);

                flags = flags | TextFormatFlags.Left;
                textBox = new Rectangle(start + iconSlot, 0, Width - start - iconSlot - 4, Height);
            }
            else
            {
                flags = flags | TextFormatFlags.HorizontalCenter;
            }

            TextRenderer.DrawText(g, label, Font, textBox, textColor, flags);

            // Clear keyboard focus cue for people who navigate with Tab.
            if (Focused && ShowFocusCues)
            {
                Color ring = filled ? Color.FromArgb(200, Color.White) : (Enabled ? Theme.Blurple : Theme.TextMuted);
                Rectangle focusBox = new Rectangle(1, 1, Math.Max(0, Width - 3), Math.Max(0, Height - 3));
                Theme.DrawRounded(g, focusBox, Math.Max(0, Radius - 1), ring, 2f);
            }
        }
    }

    /// <summary>Rounded dark input with a proper placeholder and focus ring.</summary>
    internal class DsTextBox : Panel
    {
        public readonly TextBox Inner = new TextBox();
        private readonly Label placeholder = new Label();
        private bool focused;

        public DsTextBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Input;
            Height = 38;
            Padding = new Padding(11, 9, 11, 9);

            Inner.BorderStyle = BorderStyle.None;
            Inner.BackColor = Theme.Input;
            Inner.ForeColor = Theme.TextPrimary;
            Inner.Font = Theme.FontRegular;
            Inner.Dock = DockStyle.Fill;
            Inner.GotFocus += delegate { focused = true; Invalidate(); };
            Inner.LostFocus += delegate { focused = false; Invalidate(); };
            Inner.TextChanged += delegate { placeholder.Visible = Inner.Text.Length == 0; OnTextChanged(EventArgs.Empty); };

            placeholder.AutoSize = true;
            placeholder.BackColor = Theme.Input;
            placeholder.ForeColor = Theme.TextFaint;
            placeholder.Font = Theme.FontRegular;
            placeholder.Location = new Point(12, 9);
            placeholder.Click += delegate { Inner.Focus(); };

            Controls.Add(Inner);
            Controls.Add(placeholder);
            placeholder.BringToFront();
        }

        /// <summary>Gives the inner text box a name and help text for screen readers.</summary>
        public void SetAccessible(string name, string description)
        {
            AccessibleName = name;
            Inner.AccessibleName = name;
            Inner.AccessibleDescription = description == null ? "" : description;
            placeholder.AccessibleName = name;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (placeholder != null)
                placeholder.Location = new Point(12, Math.Max(2, (Height - placeholder.PreferredHeight) / 2));
        }

        public string Placeholder
        {
            get { return placeholder.Text; }
            set { placeholder.Text = value; }
        }

        public override string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value == null ? "" : value; }
        }

        public int MaxLength
        {
            get { return Inner.MaxLength; }
            set { Inner.MaxLength = value; }
        }

        public bool Multiline
        {
            get { return Inner.Multiline; }
            set { Inner.Multiline = value; }
        }

        public bool ReadOnlyBox
        {
            get { return Inner.ReadOnly; }
            set { Inner.ReadOnly = value; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);

            Rectangle box = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, box, 6, Theme.Input);
            Theme.DrawRounded(g, box, 6, focused ? Theme.Blurple : Theme.Border);
        }
    }

    /// <summary>An iOS/Discord style on-off switch.</summary>
    internal class DsToggle : Control
    {
        private bool isChecked;
        private bool hovered;

        public event EventHandler CheckedChanged;

        public DsToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(44, 24);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.CheckButton;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter)
                return true;

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
                return;
            }

            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value)
                    return;

                isChecked = value;
                Invalidate();

                if (CheckedChanged != null)
                    CheckedChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>Sets the value without firing CheckedChanged (used while loading settings).</summary>
        public void SetSilently(bool value)
        {
            isChecked = value;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled)
                Checked = !Checked;

            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color track = isChecked ? Theme.Green : Theme.Mix(Theme.Border, Theme.Darkest, 0.3);
            if (hovered)
                track = Theme.Mix(track, Color.White, 0.08);
            if (!Enabled)
                track = Theme.Mix(track, Theme.Card, 0.5);

            Rectangle box = new Rectangle(0, 2, Width - 1, Height - 5);
            Theme.FillRounded(g, box, box.Height / 2, track);

            int knob = box.Height - 6;
            int knobX = isChecked ? box.Right - knob - 3 : box.X + 3;

            using (SolidBrush brush = new SolidBrush(Color.White))
                g.FillEllipse(brush, knobX, box.Y + 3, knob, knob);

            if (Focused && ShowFocusCues)
                Theme.DrawRounded(g, new Rectangle(0, 1, Width - 1, Height - 2), (Height - 2) / 2, Theme.Blurple, 2f);
        }
    }

    /// <summary>Dark owner-drawn combo box.</summary>
    internal class DsCombo : ComboBox
    {
        public DsCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Input;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            ItemHeight = 22;
            Height = 30;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color background = selected ? Theme.Blurple : Theme.Input;

            using (SolidBrush brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);

            string text = GetItemText(Items[e.Index]);
            Color textColor = selected ? Color.White : Theme.TextPrimary;
            TextRenderer.DrawText(e.Graphics, text, Font,
                new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height),
                textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Dark number box.</summary>
    internal class DsNumber : NumericUpDown
    {
        public DsNumber()
        {
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Input;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            Height = 30;
            TextAlign = HorizontalAlignment.Center;
        }
    }

    /// <summary>Rounded card surface with an optional heading.</summary>
    internal class DsCard : Panel
    {
        public string Title = "";
        public string Subtitle = "";

        public DsCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Base);

            Rectangle box = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, box, 8, Theme.Card);
            Theme.DrawRounded(g, box, 8, Theme.Mix(Theme.Card, Theme.Border, 0.7));

            if (!string.IsNullOrEmpty(Title))
                TextRenderer.DrawText(g, Title, Theme.FontSubtitle, new Point(16, 14), Theme.TextPrimary, TextFormatFlags.NoPrefix);

            if (!string.IsNullOrEmpty(Subtitle))
                TextRenderer.DrawText(g, Subtitle, Theme.FontSmall, new Point(16, 36), Theme.TextMuted, TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Simple separator line.</summary>
    internal class DsSeparator : Control
    {
        public DsSeparator()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Card);
            using (SolidBrush brush = new SolidBrush(Theme.Border))
                e.Graphics.FillRectangle(brush, 0, 0, Width, 1);
        }
    }

    /// <summary>Dark tooltip shared by the whole app.</summary>
    internal static class Tips
    {
        private static readonly ToolTip tip = Create();

        private static ToolTip Create()
        {
            ToolTip t = new ToolTip();
            t.OwnerDraw = true;
            t.AutoPopDelay = 20000;
            t.InitialDelay = 260;
            t.ReshowDelay = 120;
            t.ShowAlways = true;
            t.UseAnimation = false;
            t.UseFading = false;
            t.Popup += OnPopup;
            t.Draw += OnDraw;
            return t;
        }

        public static void Set(Control control, string text)
        {
            if (control == null || string.IsNullOrEmpty(text))
                return;

            tip.SetToolTip(control, text);

            DsTextBox box = control as DsTextBox;
            if (box != null)
                tip.SetToolTip(box.Inner, text);
        }

        private static void OnPopup(object sender, PopupEventArgs e)
        {
            string text = tip.GetToolTip(e.AssociatedControl);
            if (string.IsNullOrEmpty(text))
                return;

            Size measured = TextRenderer.MeasureText(text, Theme.FontRegular, new Size(340, 0), TextFormatFlags.WordBreak);
            e.ToolTipSize = new Size(measured.Width + 22, measured.Height + 16);
        }

        private static void OnDraw(object sender, DrawToolTipEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Darkest);

            Rectangle box = new Rectangle(0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            Theme.FillRounded(g, box, 6, Theme.Darkest);
            Theme.DrawRounded(g, box, 6, Theme.Border);

            TextRenderer.DrawText(g, e.ToolTipText, Theme.FontRegular,
                new Rectangle(11, 8, e.Bounds.Width - 22, e.Bounds.Height - 16),
                Theme.TextPrimary, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// Downloads and caches preview artwork off the UI thread. The cache is small and bounded,
    /// so browsing many posters cannot grow memory without limit.
    /// </summary>
    internal static class ImageCache
    {
        private const int MaxImages = 48;
        private const int MaxBytes = 3 * 1024 * 1024;

        private static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> order = new List<string>();
        private static readonly HashSet<string> pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object gate = new object();

        public static Image TryGet(string url)
        {
            if (string.IsNullOrEmpty(url))
                return null;

            lock (gate)
            {
                Image image;
                if (cache.TryGetValue(url, out image))
                {
                    // Move to the most recently used end.
                    order.Remove(url);
                    order.Add(url);
                    return image;
                }
            }

            return null;
        }

        /// <summary>Starts a download if needed; calls back on the UI thread when the image is ready.</summary>
        public static void Request(string url, Control owner, Action onReady)
        {
            if (string.IsNullOrEmpty(url) || owner == null)
                return;

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return;

            lock (gate)
            {
                if (cache.ContainsKey(url) || pending.Contains(url))
                    return;

                pending.Add(url);
            }

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Image loaded = null;

                try
                {
                    byte[] data = Net.GetBytes(url, MaxBytes, 8000);

                    if (data != null && data.Length > 0)
                    {
                        using (System.IO.MemoryStream stream = new System.IO.MemoryStream(data))
                        using (Image decoded = Image.FromStream(stream))
                            loaded = new Bitmap(decoded);
                    }
                }
                catch
                {
                    loaded = null;
                }

                lock (gate)
                {
                    pending.Remove(url);

                    if (loaded != null)
                    {
                        cache[url] = loaded;
                        order.Add(url);

                        while (order.Count > MaxImages)
                        {
                            string oldest = order[0];
                            order.RemoveAt(0);

                            // Drop the reference only. The garbage collector frees the image when no
                            // control is painting or showing it, so eviction can never dispose live art.
                            cache.Remove(oldest);
                        }
                    }
                }

                if (loaded == null)
                    return;

                try
                {
                    if (owner.IsHandleCreated && !owner.IsDisposed)
                        owner.BeginInvoke(new MethodInvoker(delegate { if (onReady != null) onReady(); }));
                }
                catch
                {
                    // The form may have closed while we were downloading.
                }
            });
        }
    }

    /// <summary>Live preview that mimics how the activity looks inside Discord.</summary>
    internal class PresencePreview : Panel
    {
        public string HeaderText = "PLAYING A GAME";
        public string AppName = "";
        public string Details = "";
        public string State = "";
        public string ElapsedText = "";
        public string LargeImageUrl = "";
        public string SmallImageUrl = "";
        public string Button1 = "";
        public string Button2 = "";

        public PresencePreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Base;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Base);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            Rectangle card = new Rectangle(0, 0, Width, Height);
            Theme.FillRounded(g, card, 8, Theme.Card);
            Theme.DrawRounded(g, card, 8, Theme.Mix(Theme.Card, Theme.Border, 0.7));

            int left = 16;
            int top = 14;

            TextRenderer.DrawText(g, HeaderText, Theme.FontSmallBold, new Point(left, top), Theme.TextSecondary, TextFormatFlags.NoPrefix);
            top += 22;

            // Large artwork
            Rectangle art = new Rectangle(left, top, 64, 64);
            Image large = ImageCache.TryGet(LargeImageUrl);

            using (GraphicsPath clip = Theme.RoundedPath(art, 8))
            {
                if (large != null)
                {
                    Region old = g.Clip;
                    g.SetClip(clip);
                    g.DrawImage(large, art);
                    g.Clip = old;
                }
                else
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Darkest))
                        g.FillPath(brush, clip);

                    TextRenderer.DrawText(g, string.IsNullOrEmpty(LargeImageUrl) ? "no\nimage" : "loading", Theme.FontSmall, art, Theme.TextFaint,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            if (LargeImageUrl != null)
                ImageCache.Request(LargeImageUrl, this, delegate { Invalidate(); });

            // Small artwork badge
            if (!string.IsNullOrEmpty(SmallImageUrl))
            {
                Rectangle badge = new Rectangle(art.Right - 18, art.Bottom - 18, 22, 22);
                Image small = ImageCache.TryGet(SmallImageUrl);

                using (SolidBrush ring = new SolidBrush(Theme.Card))
                    g.FillEllipse(ring, badge);

                Rectangle inner = new Rectangle(badge.X + 2, badge.Y + 2, badge.Width - 4, badge.Height - 4);

                if (small != null)
                {
                    using (GraphicsPath circle = new GraphicsPath())
                    {
                        circle.AddEllipse(inner);
                        Region old = g.Clip;
                        g.SetClip(circle);
                        g.DrawImage(small, inner);
                        g.Clip = old;
                    }
                }
                else
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Darkest))
                        g.FillEllipse(brush, inner);

                    ImageCache.Request(SmallImageUrl, this, delegate { Invalidate(); });
                }
            }

            // Text column
            int textLeft = art.Right + 14;
            int textWidth = Math.Max(40, Width - textLeft - 16);
            int y = top;

            y = DrawLine(g, string.IsNullOrEmpty(AppName) ? "Your activity" : AppName, Theme.FontMedium, Theme.TextPrimary, textLeft, y, textWidth);

            if (!string.IsNullOrEmpty(Details))
                y = DrawLine(g, Details, Theme.FontSmall, Theme.TextSecondary, textLeft, y, textWidth);

            if (!string.IsNullOrEmpty(State))
                y = DrawLine(g, State, Theme.FontSmall, Theme.TextSecondary, textLeft, y, textWidth);

            if (!string.IsNullOrEmpty(ElapsedText))
                y = DrawLine(g, ElapsedText, Theme.FontSmall, Theme.TextMuted, textLeft, y, textWidth);

            // Buttons
            int buttonTop = Math.Max(art.Bottom + 14, y + 8);
            int buttonWidth = Width - 32;

            if (!string.IsNullOrEmpty(Button1))
            {
                Rectangle b = new Rectangle(16, buttonTop, buttonWidth, 30);
                Theme.FillRounded(g, b, 4, Theme.Blurple);
                TextRenderer.DrawText(g, Button1, Theme.FontSmallBold, b, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                buttonTop += 36;
            }

            if (!string.IsNullOrEmpty(Button2))
            {
                Rectangle b = new Rectangle(16, buttonTop, buttonWidth, 30);
                Theme.FillRounded(g, b, 4, Theme.Elevated);
                TextRenderer.DrawText(g, Button2, Theme.FontSmallBold, b, Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private static int DrawLine(Graphics g, string text, Font font, Color color, int x, int y, int width)
        {
            Size measured = TextRenderer.MeasureText(g, text, font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int height = Math.Min(measured.Height, font.Height * 2);

            TextRenderer.DrawText(g, text, font, new Rectangle(x, y, width, height), color,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            return y + height + 2;
        }
    }

    /// <summary>Stacks labelled fields down a page so pages stay easy to read and easy to extend.</summary>
    internal class FieldStack
    {
        private const int FieldGap = 14;
        private const int ToggleIndent = 56;

        private readonly Control host;
        private int y;
        private readonly int left;
        private readonly int width;
        private int tabIndex;

        public FieldStack(Control host, int top, int left, int width)
        {
            this.host = host;
            this.y = top;
            this.left = left;
            this.width = width;
        }

        public int Bottom { get { return y; } }

        public void Space(int pixels)
        {
            y += pixels;
        }

        public Label Heading(string text, string description)
        {
            Label title = new Label();
            title.Text = text;
            title.Font = Theme.FontSubtitle;
            title.ForeColor = Theme.TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(left, y);
            host.Controls.Add(title);
            y += 26;

            if (!string.IsNullOrEmpty(description))
            {
                Label sub = new Label();
                sub.Text = description;
                sub.Font = Theme.FontSmall;
                sub.ForeColor = Theme.TextMuted;
                sub.MaximumSize = new Size(width, 0);
                sub.AutoSize = true;
                sub.Location = new Point(left, y);
                host.Controls.Add(sub);
                y += sub.PreferredHeight + 8;
            }

            y += 4;
            return title;
        }

        public void Note(string text)
        {
            Label note = new Label();
            note.Text = text;
            note.Font = Theme.FontSmall;
            note.ForeColor = Theme.TextMuted;
            note.MaximumSize = new Size(width, 0);
            note.AutoSize = true;
            note.Location = new Point(left, y);
            host.Controls.Add(note);
            y += note.PreferredHeight + 12;
        }

        private void AddLabel(string text, string help)
        {
            Label label = new Label();
            label.Text = text.ToUpperInvariant();
            label.Font = Theme.FontLabel;
            label.ForeColor = Theme.TextSecondary;
            label.AutoSize = true;
            label.Location = new Point(left, y);
            host.Controls.Add(label);

            if (!string.IsNullOrEmpty(help))
            {
                Label mark = new Label();
                mark.Text = "?";
                mark.Font = Theme.FontSmallBold;
                mark.ForeColor = Theme.TextMuted;
                mark.AutoSize = true;
                mark.Cursor = Cursors.Help;
                mark.Location = new Point(left + label.PreferredWidth + 6, y);
                host.Controls.Add(mark);
                Tips.Set(mark, help);
            }

            y += 21;
        }

        private int NextTab()
        {
            tabIndex++;
            return tabIndex;
        }

        public DsTextBox TextBox(string label, string placeholder, string help, int maxLength = 128, bool wide = true)
        {
            AddLabel(label, help);

            DsTextBox box = new DsTextBox();
            box.Placeholder = placeholder;
            box.MaxLength = maxLength;
            box.Location = new Point(left, y);
            box.Width = wide ? width : width / 2;
            // Pages are built before their final docked width is known. Right anchoring here used
            // the temporary 200px panel width, then enlarged every field past the visible editor.
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            host.Controls.Add(box);
            box.SetAccessible(label, help);
            box.Inner.TabIndex = NextTab();
            Tips.Set(box, help);

            y += box.Height + FieldGap;
            return box;
        }

        /// <summary>A text box that searches the web as you type and offers matches.</summary>
        public DsSuggestBox SuggestBox(string label, string placeholder, string help, int maxLength = 128)
        {
            AddLabel(label, help);

            DsSuggestBox box = new DsSuggestBox();
            box.Placeholder = placeholder;
            box.MaxLength = maxLength;
            box.Location = new Point(left, y);
            box.Width = width;
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            host.Controls.Add(box);
            box.SetAccessible(label, help);
            box.Inner.TabIndex = NextTab();
            Tips.Set(box, help);

            y += box.Height + FieldGap;
            return box;
        }

        public DsCombo Combo(string label, string help, object[] items)
        {
            AddLabel(label, help);

            DsCombo combo = new DsCombo();
            combo.Items.AddRange(items);
            combo.Location = new Point(left, y);
            combo.Width = width;
            combo.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            combo.AccessibleName = label;
            combo.AccessibleDescription = help == null ? "" : help;
            combo.TabIndex = NextTab();
            host.Controls.Add(combo);
            Tips.Set(combo, help);

            y += combo.Height + FieldGap;
            return combo;
        }

        public DsToggle Toggle(string label, string help, string description)
        {
            DsToggle toggle = new DsToggle();
            toggle.Location = new Point(left, y);
            toggle.AccessibleName = label;
            toggle.AccessibleDescription = description == null ? (help == null ? "" : help) : description;
            toggle.TabIndex = NextTab();
            host.Controls.Add(toggle);

            Label caption = new Label();
            caption.Text = label;
            caption.Font = Theme.FontMedium;
            caption.ForeColor = Theme.TextPrimary;
            caption.AutoSize = true;
            caption.Location = new Point(left + ToggleIndent, y + 3);
            caption.Cursor = Cursors.Hand;
            caption.Click += delegate { toggle.Checked = !toggle.Checked; };
            host.Controls.Add(caption);

            int used = 30;

            if (!string.IsNullOrEmpty(description))
            {
                Label sub = new Label();
                sub.Text = description;
                sub.Font = Theme.FontSmall;
                sub.ForeColor = Theme.TextMuted;
                sub.MaximumSize = new Size(width - ToggleIndent - 4, 0);
                sub.AutoSize = true;
                sub.Location = new Point(left + ToggleIndent, y + 23);
                host.Controls.Add(sub);
                used = 27 + sub.PreferredHeight;
            }

            Tips.Set(toggle, help);
            Tips.Set(caption, help);

            y += used + 8;
            return toggle;
        }

        public DsNumber Number(string label, string help, int min, int max)
        {
            AddLabel(label, help);

            DsNumber number = new DsNumber();
            number.Minimum = min;
            number.Maximum = max;
            number.Location = new Point(left, y);
            number.Width = 110;
            number.AccessibleName = label;
            number.AccessibleDescription = help == null ? "" : help;
            number.TabIndex = NextTab();
            host.Controls.Add(number);
            Tips.Set(number, help);

            y += number.Height + FieldGap;
            return number;
        }

        public DsButton Button(string text, DsButtonKind kind, int buttonWidth, string help)
        {
            DsButton button = new DsButton();
            button.Text = text;
            button.Kind = kind;
            button.Width = buttonWidth;
            button.Location = new Point(left, y);
            button.AccessibleDescription = help == null ? "" : help;
            button.TabIndex = NextTab();
            host.Controls.Add(button);
            Tips.Set(button, help);

            y += button.Height + 12;
            return button;
        }

        /// <summary>Places controls side by side on the current row.</summary>
        public void Inline(params Control[] controls)
        {
            int x = left;
            int tallest = 0;

            foreach (Control control in controls)
            {
                control.Location = new Point(x, y);
                control.TabIndex = NextTab();
                host.Controls.Add(control);
                x += control.Width + 10;
                tallest = Math.Max(tallest, control.Height);
            }

            y += tallest + 12;
        }
    }
}
