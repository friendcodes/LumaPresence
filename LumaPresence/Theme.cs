using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>
    /// Discord-inspired dark palette, fonts and small painting helpers.
    /// All colours are taken from Discord's own dark theme tokens.
    /// </summary>
    internal static class Theme
    {
        // Surfaces
        public static Color Darkest = Color.FromArgb(0x1E, 0x1F, 0x22); // sidebar / inputs
        public static Color Base = Color.FromArgb(0x31, 0x33, 0x38);    // main window
        public static Color Card = Color.FromArgb(0x2B, 0x2D, 0x31);    // cards
        public static Color CardHover = Color.FromArgb(0x35, 0x37, 0x3C);
        public static Color Input = Color.FromArgb(0x1E, 0x1F, 0x22);
        public static Color Border = Color.FromArgb(0x3F, 0x41, 0x47);
        public static Color Elevated = Color.FromArgb(0x38, 0x3A, 0x40);

        // Text
        public static Color TextPrimary = Color.FromArgb(0xF2, 0xF3, 0xF5);
        public static Color TextSecondary = Color.FromArgb(0xB5, 0xBA, 0xC1);
        public static Color TextMuted = Color.FromArgb(0x94, 0x9B, 0xA4);
        public static Color TextFaint = Color.FromArgb(0x6D, 0x70, 0x77);
        public static Color Link = Color.FromArgb(0x00, 0xA8, 0xFC);

        // Accents
        public static Color Blurple = Color.FromArgb(0x58, 0x65, 0xF2);
        public static Color BlurpleHover = Color.FromArgb(0x47, 0x52, 0xC4);
        public static Color BlurpleDark = Color.FromArgb(0x45, 0x4F, 0xBF);
        public static Color Green = Color.FromArgb(0x23, 0xA5, 0x5A);
        public static Color GreenDark = Color.FromArgb(0x1E, 0x8A, 0x4B);
        public static Color Red = Color.FromArgb(0xDA, 0x37, 0x3C);
        public static Color RedDark = Color.FromArgb(0xB4, 0x2C, 0x30);
        public static Color Yellow = Color.FromArgb(0xF0, 0xB2, 0x32);

        // Fonts
        public static Font FontRegular = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static Font FontMedium = new Font("Segoe UI Semibold", 9.5f, FontStyle.Regular);
        public static Font FontSmall = new Font("Segoe UI", 8.25f, FontStyle.Regular);
        public static Font FontSmallBold = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular);
        public static Font FontTitle = new Font("Segoe UI Semibold", 14f, FontStyle.Regular);
        public static Font FontSubtitle = new Font("Segoe UI Semibold", 11f, FontStyle.Regular);
        public static Font FontLabel = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular);

        public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();

            if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();

            return path;
        }

        public static void FillRounded(Graphics g, Rectangle bounds, int radius, Color color)
        {
            using (GraphicsPath path = RoundedPath(bounds, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(brush, path);
            }
        }

        public static void DrawRounded(Graphics g, Rectangle bounds, int radius, Color color, float width = 1f)
        {
            Rectangle inner = new Rectangle(bounds.X, bounds.Y, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));

            using (GraphicsPath path = RoundedPath(inner, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, path);
            }
        }

        public static Color Mix(Color a, Color b, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * amount),
                (int)(a.G + (b.G - a.G) * amount),
                (int)(a.B + (b.B - a.B) * amount));
        }

        public static bool IsDark { get; private set; }
        public static float UiScale { get; private set; }

        static Theme()
        {
            IsDark = true;
            UiScale = 1f;
        }

        /// <summary>Applies one of the built-in palettes before any controls are created.</summary>
        public static void Apply(string name, string accentHex, int scalePercent)
        {
            string theme = string.IsNullOrEmpty(name) ? "Midnight" : name.Trim();
            IsDark = !string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase);

            if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.FromArgb(0xF0, 0xEF, 0xED); Base = Color.White; Card = Color.FromArgb(0xF9, 0xF8, 0xF7);
                CardHover = Color.FromArgb(0xEA, 0xE9, 0xE7); Input = Color.White; Border = Color.FromArgb(0xD6, 0xD4, 0xD1); Elevated = Color.FromArgb(0xF0, 0xEF, 0xED);
                TextPrimary = Color.FromArgb(0x2C, 0x2C, 0x2B); TextSecondary = Color.FromArgb(0x58, 0x56, 0x52); TextMuted = Color.FromArgb(0x72, 0x70, 0x6B); TextFaint = Color.FromArgb(0x8A, 0x87, 0x81);
            }
            else if (string.Equals(theme, "High contrast", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.Black; Base = Color.Black; Card = Color.FromArgb(18,18,18); CardHover = Color.FromArgb(42,42,42);
                Input = Color.Black; Border = Color.FromArgb(180,180,180); Elevated = Color.FromArgb(35,35,35);
                TextPrimary = Color.White; TextSecondary = Color.White; TextMuted = Color.FromArgb(220,220,220); TextFaint = Color.FromArgb(190,190,190);
            }
            else if (string.Equals(theme, "Graphite", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.FromArgb(0x19,0x19,0x19); Base = Color.FromArgb(0x20,0x20,0x20); Card = Color.FromArgb(0x28,0x28,0x28);
                CardHover = Color.FromArgb(0x34,0x34,0x34); Input = Color.FromArgb(0x19,0x19,0x19); Border = Color.FromArgb(0x48,0x48,0x48); Elevated = Color.FromArgb(0x38,0x38,0x38);
                TextPrimary = Color.White; TextSecondary = Color.FromArgb(210,210,210); TextMuted = Color.FromArgb(165,165,165); TextFaint = Color.FromArgb(125,125,125);
            }

            Color custom;
            if (TryParseHex(accentHex, out custom))
            {
                Blurple = custom; BlurpleHover = Mix(custom, IsDark ? Color.White : Color.Black, .14); BlurpleDark = Mix(custom, Color.Black, .20); Link = custom;
            }

            UiScale = Math.Max(.85f, Math.Min(1.5f, scalePercent / 100f));
            FontRegular = NewFont("Segoe UI", 9.5f, FontStyle.Regular); FontMedium = NewFont("Segoe UI Semibold", 9.5f, FontStyle.Regular);
            FontSmall = NewFont("Segoe UI", 8.25f, FontStyle.Regular); FontSmallBold = NewFont("Segoe UI Semibold", 8.25f, FontStyle.Regular);
            FontTitle = NewFont("Segoe UI Semibold", 14f, FontStyle.Regular); FontSubtitle = NewFont("Segoe UI Semibold", 11f, FontStyle.Regular); FontLabel = NewFont("Segoe UI Semibold", 8.25f, FontStyle.Regular);
        }

        private static Font NewFont(string family, float size, FontStyle style) { return new Font(family, size * UiScale, style); }
        private static bool TryParseHex(string value, out Color color)
        {
            color = Blurple;
            if (string.IsNullOrEmpty(value)) return false;
            string text = value.Trim().TrimStart('#'); int rgb;
            if (text.Length != 6 || !int.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out rgb)) return false;
            color = Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); return true;
        }

        // ---------- native title bar ----------

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>Asks Windows for a dark title bar so the app matches Discord end to end.</summary>
        public static void ApplyDarkTitleBar(Form form)
        {
            if (form == null || !form.IsHandleCreated)
                return;

            try
            {
                int enabled = IsDark ? 1 : 0;
                // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE on Windows 10 2004+, 19 on earlier builds.
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            }
            catch
            {
                // Purely cosmetic - ignore on older Windows versions.
            }
        }
    }
}
