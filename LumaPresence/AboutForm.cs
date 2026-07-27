using System;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>Version, licence and optional publisher information. This window is never disabled.</summary>
    internal class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "About " + Program.DisplayName;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(540, 430);
            BackColor = Theme.Base; ForeColor = Theme.TextPrimary; Font = Theme.FontRegular;
            BuildUi();
            Load += delegate { Theme.ApplyDarkTitleBar(this); };
        }

        private void BuildUi()
        {
            DsCard card = new DsCard(); card.Location = new Point(20, 20); card.Size = new Size(500, 320); Controls.Add(card);
            Label title = new Label(); title.Text = Program.DisplayName; title.Font = new Font("Segoe UI Semibold", 20f); title.ForeColor = Theme.TextPrimary; title.AutoSize = true; title.Location = new Point(24, 22); card.Controls.Add(title);
            Label version = new Label(); version.Text = "Version " + Program.VersionText + "  \u00B7  Discord Rich Presence for Windows"; version.Font = Theme.FontSmall; version.ForeColor = Theme.TextMuted; version.AutoSize = true; version.Location = new Point(26, 62); card.Controls.Add(version);

            int bodyTop = 96;
            string publisher = AppState.Options.PublisherName == null ? "" : AppState.Options.PublisherName.Trim();
            if (AppState.Options.ShowPublisherCredit && publisher.Length > 0)
            {
                Label developer = new Label(); developer.Text = "Published by " + publisher; developer.Font = Theme.FontSubtitle; developer.ForeColor = Theme.Blurple; developer.AutoSize = true; developer.Location = new Point(26, 96); card.Controls.Add(developer);
                bodyTop = 130;
            }

            Label body = new Label();
            body.Text = "A lightweight, customisable Discord Rich Presence client with presets, metadata import, direct IPC and accessibility themes.\r\n\r\n"
                + "Inspired by Discord CustomRP by maximmax42: https://github.com/maximmax42/Discord-CustomRP\r\n\r\n"
                + "Built with DiscordRPC-CSharp. Discord is a trademark of Discord Inc.; this application is not affiliated with or endorsed by Discord.\r\n\r\n"
                + "Settings and presets:\r\n" + AppState.FolderPath;
            body.Font = Theme.FontRegular; body.ForeColor = Theme.TextSecondary; body.Location = new Point(26, bodyTop); body.Size = new Size(450, 290 - bodyTop); card.Controls.Add(body);

            DsButton folder = new DsButton(); folder.Text = "Open settings folder"; folder.Kind = DsButtonKind.Secondary; folder.Location = new Point(20, 360); folder.Width = 200;
            folder.Click += delegate { try { System.IO.Directory.CreateDirectory(AppState.FolderPath); System.Diagnostics.Process.Start("explorer.exe", "\"" + AppState.FolderPath + "\""); } catch { } }; Controls.Add(folder);
            DsButton close = new DsButton(); close.Text = "Close"; close.Kind = DsButtonKind.Primary; close.Location = new Point(390, 360); close.Width = 130; close.Click += delegate { Close(); }; Controls.Add(close);
        }
    }
}
