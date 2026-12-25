using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    internal class DiscordPromptForm : Form
    {
        private readonly Label status = new Label();
        private readonly Timer timer = new Timer();
        public DiscordPromptForm()
        {
            Text="Discord is not open"; StartPosition=FormStartPosition.CenterParent; FormBorderStyle=FormBorderStyle.FixedDialog; ClientSize=new Size(460,210); MaximizeBox=false; MinimizeBox=false; ShowInTaskbar=false; BackColor=Theme.Base; ForeColor=Theme.TextPrimary; Font=Theme.FontRegular;
            Label title=new Label();title.Text="Open Discord to connect";title.Font=Theme.FontTitle;title.AutoSize=true;title.Location=new Point(24,22);Controls.Add(title);
            status.Text="LumaPresence could not find Discord or a compatible client. Open it, then this window will connect automatically.";status.ForeColor=Theme.TextSecondary;status.Location=new Point(24,58);status.Size=new Size(412,58);Controls.Add(status);
            DsButton open=new DsButton();open.Text="Open Discord";open.Kind=DsButtonKind.Primary;open.Location=new Point(24,145);open.Size=new Size(180,38);open.Click+=delegate{TryOpen();};Controls.Add(open);
            DsButton cancel=new DsButton();cancel.Text="Not now";cancel.Location=new Point(256,145);cancel.Size=new Size(180,38);cancel.Click+=delegate{DialogResult=DialogResult.Cancel;Close();};Controls.Add(cancel);
            timer.Interval=1500;timer.Tick+=delegate{if(LocalDiscord.AnyClientRunning()){timer.Stop();DialogResult=DialogResult.OK;Close();}};Load+=delegate{Theme.ApplyDarkTitleBar(this);timer.Start();};FormClosed+=delegate{timer.Dispose();};
        }
        private void TryOpen(){try{Process.Start("discord://");status.Text="Waiting for Discord to finish opening...";}catch{status.Text="Open Discord from the Start menu. LumaPresence will detect it here.";}}
    }
}
