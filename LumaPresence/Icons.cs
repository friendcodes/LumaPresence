using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace LumaPresence
{
    internal enum Ico
    {
        None,
        Presence,
        Image,
        Link,
        Clock,
        Download,
        Star,
        Gear,
        Question,
        Info,
        Play,
        Stop,
        Save,
        Trash,
        Import,
        Export,
        Search,
        Check,
        Warning,
        Refresh,
        External,
        Copy,
        Paste,
        Plus,
        Chevron,
        Film,
        Book,
        Music,
        Tv,
        Bolt,
        User,
        Wand
    }

    /// <summary>
    /// Icon font handling.
    ///
    /// Font Awesome 6 Free (Solid) is used when "Fonts\fa-solid-900.ttf" sits next to the exe.
    /// Otherwise the app falls back to Segoe Fluent Icons / Segoe MDL2 Assets, which ship with
    /// Windows 10 and 11, so icons always render and always line up.
    /// </summary>
    internal static class Icons
    {
        private static PrivateFontCollection collection;
        private static FontFamily family;
        private static readonly Dictionary<float, Font> fonts = new Dictionary<float, Font>();
        private static bool initialised;

        public static bool UsingFontAwesome;
        public static string SourceName = "none";

        private static void Init()
        {
            if (initialised)
                return;

            initialised = true;

            // 1. Font Awesome, if the user dropped the file in.
            try
            {
                string[] candidates =
                {
                    Path.Combine(Application.StartupPath, "Fonts\\fa-solid-900.ttf"),
                    Path.Combine(Application.StartupPath, "fa-solid-900.ttf"),
                    Path.Combine(AppState.FolderPath, "fa-solid-900.ttf")
                };

                foreach (string path in candidates)
                {
                    if (!File.Exists(path))
                        continue;

                    collection = new PrivateFontCollection();
                    collection.AddFontFile(path);

                    if (collection.Families.Length > 0)
                    {
                        family = collection.Families[0];
                        UsingFontAwesome = true;
                        SourceName = "Font Awesome 6 Free";
                        return;
                    }
                }
            }
            catch
            {
                UsingFontAwesome = false;
            }

            // 2. The icon fonts built into Windows.
            string[] builtIn = { "Segoe Fluent Icons", "Segoe MDL2 Assets" };

            foreach (string name in builtIn)
            {
                if (!IsInstalled(name))
                    continue;

                try
                {
                    family = new FontFamily(name);
                    SourceName = name;
                    return;
                }
                catch
                {
                    family = null;
                }
            }

            SourceName = "none";
        }

        private static bool IsInstalled(string name)
        {
            try
            {
                using (InstalledFontCollection installed = new InstalledFontCollection())
                {
                    foreach (FontFamily candidate in installed.Families)
                    {
                        if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        public static bool Available
        {
            get
            {
                Init();
                return family != null;
            }
        }

        public static Font GetFont(float size)
        {
            Init();

            if (family == null)
                return Theme.FontRegular;

            Font cached;
            if (fonts.TryGetValue(size, out cached))
                return cached;

            Font created;

            try
            {
                created = new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch
            {
                created = Theme.FontRegular;
            }

            fonts[size] = created;
            return created;
        }

        /// <summary>The character to draw for an icon, matching whichever font was found.</summary>
        public static string Glyph(Ico icon)
        {
            Init();

            if (icon == Ico.None)
                return "";

            if (family == null)
                return TextFallback(icon);

            return UsingFontAwesome ? FontAwesome(icon) : Segoe(icon);
        }

        private static string FontAwesome(Ico icon)
        {
            switch (icon)
            {
                case Ico.Presence: return "\uf3fd"; // signal
                case Ico.Image: return "\uf03e";
                case Ico.Link: return "\uf0c1";
                case Ico.Clock: return "\uf017";
                case Ico.Download: return "\uf019";
                case Ico.Star: return "\uf005";
                case Ico.Gear: return "\uf013";
                case Ico.Question: return "\uf059";
                case Ico.Info: return "\uf05a";
                case Ico.Play: return "\uf04b";
                case Ico.Stop: return "\uf04d";
                case Ico.Save: return "\uf0c7";
                case Ico.Trash: return "\uf1f8";
                case Ico.Import: return "\uf56f";
                case Ico.Export: return "\uf56e";
                case Ico.Search: return "\uf002";
                case Ico.Check: return "\uf00c";
                case Ico.Warning: return "\uf071";
                case Ico.Refresh: return "\uf2f1";
                case Ico.External: return "\uf08e";
                case Ico.Copy: return "\uf0c5";
                case Ico.Paste: return "\uf0ea";
                case Ico.Plus: return "\uf067";
                case Ico.Chevron: return "\uf054";
                case Ico.Film: return "\uf008";
                case Ico.Book: return "\uf02d";
                case Ico.Music: return "\uf001";
                case Ico.Tv: return "\uf26c";
                case Ico.Bolt: return "\uf0e7";
                case Ico.User: return "\uf007";
                case Ico.Wand: return "\uf0d0";
                default: return "";
            }
        }

        private static string Segoe(Ico icon)
        {
            switch (icon)
            {
                case Ico.Presence: return "\uE774"; // globe
                case Ico.Image: return "\uEB9F";
                case Ico.Link: return "\uE71B";
                case Ico.Clock: return "\uE823";
                case Ico.Download: return "\uE896";
                case Ico.Star: return "\uE734";
                case Ico.Gear: return "\uE713";
                case Ico.Question: return "\uE897";
                case Ico.Info: return "\uE946";
                case Ico.Play: return "\uE768";
                case Ico.Stop: return "\uE71A";
                case Ico.Save: return "\uE74E";
                case Ico.Trash: return "\uE74D";
                case Ico.Import: return "\uE8E5";
                case Ico.Export: return "\uE792";
                case Ico.Search: return "\uE721";
                case Ico.Check: return "\uE73E";
                case Ico.Warning: return "\uE7BA";
                case Ico.Refresh: return "\uE72C";
                case Ico.External: return "\uE8A7";
                case Ico.Copy: return "\uE8C8";
                case Ico.Paste: return "\uE77F";
                case Ico.Plus: return "\uE710";
                case Ico.Chevron: return "\uE76C";
                case Ico.Film: return "\uE714";
                case Ico.Book: return "\uE82D";
                case Ico.Music: return "\uE8D6";
                case Ico.Tv: return "\uE7F4";
                case Ico.Bolt: return "\uE945";
                case Ico.User: return "\uE77B";
                case Ico.Wand: return "\uE945";
                default: return "";
            }
        }

        /// <summary>Last resort when no icon font exists at all.</summary>
        private static string TextFallback(Ico icon)
        {
            switch (icon)
            {
                case Ico.Presence: return "\u25B6";
                case Ico.Image: return "\u25A3";
                case Ico.Link: return "\u26AD";
                case Ico.Clock: return "\u25F4";
                case Ico.Download: return "\u2193";
                case Ico.Star: return "\u2605";
                case Ico.Gear: return "\u2699";
                case Ico.Question: return "?";
                case Ico.Info: return "i";
                case Ico.Play: return "\u25B6";
                case Ico.Stop: return "\u25A0";
                case Ico.Check: return "\u2713";
                case Ico.Warning: return "!";
                case Ico.Plus: return "+";
                case Ico.Chevron: return "\u203A";
                default: return "\u2022";
            }
        }

        /// <summary>
        /// Draws an icon perfectly centred inside a box. Icon fonts have wildly different
        /// metrics, so centring by measured glyph size is what keeps rows aligned.
        /// </summary>
        public static void Draw(Graphics g, Ico icon, Rectangle box, Color color, float size)
        {
            string glyph = Glyph(icon);

            if (glyph.Length == 0)
                return;

            Font font = GetFont(size);

            TextRenderer.DrawText(g, glyph, font, box, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }
}
