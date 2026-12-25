using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>
    /// Modern neutral palette, fonts and small painting helpers.
    /// Colours are chosen for clear contrast in every theme, including light and high contrast.
    /// </summary>
    internal static class Theme
    {
        // Surfaces
        public static Color Darkest = Color.FromArgb(0x16, 0x17, 0x1B); // sidebar
        public static Color Base = Color.FromArgb(0x1D, 0x1F, 0x24);    // main window
        public static Color Card = Color.FromArgb(0x24, 0x26, 0x2C);    // cards
        public static Color CardHover = Color.FromArgb(0x2D, 0x30, 0x38);
        public static Color Input = Color.FromArgb(0x17, 0x18, 0x1C);
        public static Color Border = Color.FromArgb(0x38, 0x3C, 0x45);
        public static Color Elevated = Color.FromArgb(0x30, 0x34, 0x3C);

        // Text
        public static Color TextPrimary = Color.FromArgb(0xF3, 0xF4, 0xF6);
        public static Color TextSecondary = Color.FromArgb(0xC3, 0xC8, 0xD1);
        public static Color TextMuted = Color.FromArgb(0xA0, 0xA7, 0xB3);
        public static Color TextFaint = Color.FromArgb(0x7F, 0x87, 0x94);
        public static Color Link = Color.FromArgb(0x4E, 0x9B, 0xFF);

        // Accents
        public static Color Blurple = Color.FromArgb(0x58, 0x65, 0xF2);
        public static Color BlurpleHover = Color.FromArgb(0x6B, 0x77, 0xF5);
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
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            using (GraphicsPath path = RoundedPath(bounds, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                SmoothingMode previous = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(brush, path);
                g.SmoothingMode = previous;
            }
        }

        public static void DrawRounded(Graphics g, Rectangle bounds, int radius, Color color, float width = 1f)
        {
            Rectangle inner = new Rectangle(bounds.X, bounds.Y, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));

            using (GraphicsPath path = RoundedPath(inner, radius))
            using (Pen pen = new Pen(color, width))
            {
                SmoothingMode previous = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, path);
                g.SmoothingMode = previous;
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

            // Reset accents first so switching themes never carries values over.
            Blurple = Color.FromArgb(0x58, 0x65, 0xF2);
            BlurpleHover = Color.FromArgb(0x6B, 0x77, 0xF5);
            BlurpleDark = Color.FromArgb(0x45, 0x4F, 0xBF);
            Link = Color.FromArgb(0x4E, 0x9B, 0xFF);
            Green = Color.FromArgb(0x23, 0xA5, 0x5A);
            GreenDark = Color.FromArgb(0x1E, 0x8A, 0x4B);
            Red = Color.FromArgb(0xDA, 0x37, 0x3C);
            RedDark = Color.FromArgb(0xB4, 0x2C, 0x30);
            Yellow = Color.FromArgb(0xF0, 0xB2, 0x32);

            if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.FromArgb(0xF1, 0xF2, 0xF5); Base = Color.White; Card = Color.FromArgb(0xF7, 0xF8, 0xFA); CardHover = Color.FromArgb(0xEC, 0xEE, 0xF2);
                Input = Color.White; Border = Color.FromArgb(0xD3, 0xD7, 0xDE); Elevated = Color.FromArgb(0xEC, 0xEE, 0xF2);
                TextPrimary = Color.FromArgb(0x1B, 0x1D, 0x21); TextSecondary = Color.FromArgb(0x43, 0x48, 0x51); TextMuted = Color.FromArgb(0x5B, 0x61, 0x6B); TextFaint = Color.FromArgb(0x73, 0x7A, 0x85);
                Link = Color.FromArgb(0x1A, 0x65, 0xD1);
                Green = Color.FromArgb(0x1C, 0x8A, 0x4C); GreenDark = Color.FromArgb(0x16, 0x70, 0x3D);
                Red = Color.FromArgb(0xC9, 0x30, 0x2C); RedDark = Color.FromArgb(0xA5, 0x25, 0x22);
                Yellow = Color.FromArgb(0xB7, 0x79, 0x1F);
            }
            else if (string.Equals(theme, "High contrast", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.Black; Base = Color.Black; Card = Color.FromArgb(0x12, 0x12, 0x12); CardHover = Color.FromArgb(0x2A, 0x2A, 0x2A);
                Input = Color.Black; Border = Color.FromArgb(0xB4, 0xB4, 0xB4); Elevated = Color.FromArgb(0x23, 0x23, 0x23);
                TextPrimary = Color.White; TextSecondary = Color.White; TextMuted = Color.FromArgb(0xDC, 0xDC, 0xDC); TextFaint = Color.FromArgb(0xBE, 0xBE, 0xBE);
                Yellow = Color.FromArgb(0xFF, 0xD2, 0x3E);
            }
            else if (string.Equals(theme, "Graphite", StringComparison.OrdinalIgnoreCase))
            {
                Darkest = Color.FromArgb(0x15, 0x16, 0x18); Base = Color.FromArgb(0x1B, 0x1C, 0x1F); Card = Color.FromArgb(0x23, 0x24, 0x28);
                CardHover = Color.FromArgb(0x2E, 0x30, 0x35); Input = Color.FromArgb(0x15, 0x16, 0x18); Border = Color.FromArgb(0x3C, 0x3E, 0x44); Elevated = Color.FromArgb(0x30, 0x32, 0x37);
                TextPrimary = Color.FromArgb(0xF5, 0xF5, 0xF5); TextSecondary = Color.FromArgb(0xCE, 0xCE, 0xCE); TextMuted = Color.FromArgb(0xA6, 0xA6, 0xA6); TextFaint = Color.FromArgb(0x85, 0x85, 0x85);
            }

            Color custom;
            if (TryParseHex(accentHex, out custom))
            {
                Blurple = custom;
                BlurpleHover = Mix(custom, IsDark ? Color.White : Color.Black, .18);
                BlurpleDark = Mix(custom, Color.Black, .22);

                // Keep link text readable on light backgrounds.
                Link = IsDark ? custom : Mix(custom, Color.Black, .25);
            }

            UiScale = Math.Max(.85f, Math.Min(1.5f, scalePercent / 100f));
            ReplaceFont(ref FontRegular, "Segoe UI", 9.5f, FontStyle.Regular);
            ReplaceFont(ref FontMedium, "Segoe UI Semibold", 9.5f, FontStyle.Regular);
            ReplaceFont(ref FontSmall, "Segoe UI", 8.25f, FontStyle.Regular);
            ReplaceFont(ref FontSmallBold, "Segoe UI Semibold", 8.25f, FontStyle.Regular);
            ReplaceFont(ref FontTitle, "Segoe UI Semibold", 14f, FontStyle.Regular);
            ReplaceFont(ref FontSubtitle, "Segoe UI Semibold", 11f, FontStyle.Regular);
            ReplaceFont(ref FontLabel, "Segoe UI Semibold", 8.25f, FontStyle.Regular);
        }

        private static void ReplaceFont(ref Font field, string family, float size, FontStyle style)
        {
            Font old = field;
            field = new Font(family, size * UiScale, style);

            try
            {
                if (old != null)
                    old.Dispose();
            }
            catch
            {
                // Shared fonts can still be in use during shutdown.
            }
        }

        public static bool TryParseHex(string value, out Color color)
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
