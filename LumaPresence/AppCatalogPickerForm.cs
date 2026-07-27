using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    internal class AppCatalogPickerForm : Form
    {
        private readonly DsTextBox search = new DsTextBox();
        private readonly DsCombo category = new DsCombo();
        private readonly DsCombo platform = new DsCombo();
        private readonly ListBox results = new ListBox();
        private readonly DsTextBox website = new DsTextBox();
        private readonly DsButton useSelected = new DsButton();
        private readonly Label count = new Label();
        private readonly List<AppCatalogProfile> shown = new List<AppCatalogProfile>();
        public MediaItem Selected { get; private set; }

        public AppCatalogPickerForm()
        {
            Text = "Apps and websites"; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(780, 560); MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            BackColor = Theme.Base; ForeColor = Theme.TextPrimary; Font = Theme.FontRegular;
            BuildUi(); RefreshList(); Load += delegate { Theme.ApplyDarkTitleBar(this); };
        }

        private void BuildUi()
        {
            Label title = new Label(); title.Text = "Local app and website catalog"; title.Font = Theme.FontTitle; title.AutoSize = true; title.Location = new Point(22,18); Controls.Add(title);
            count.AutoSize = true; count.ForeColor = Theme.TextMuted; count.Location = new Point(24,48); Controls.Add(count);
            search.Location = new Point(22,76); search.Size = new Size(350,36); search.Placeholder = "Search Ableton, FL Studio, Netflix..."; search.TextChanged += delegate { RefreshList(); }; Controls.Add(search);
            category.Location = new Point(384,76); category.Size = new Size(180,36); category.Items.AddRange(new object[]{"All categories","Streaming","Music production","Video and graphics","Development","Productivity","Communication","System and utilities","Gaming","Websites"}); category.SelectedIndex=0; category.SelectedIndexChanged += delegate { RefreshList(); }; Controls.Add(category);
            platform.Location = new Point(576,76); platform.Size = new Size(180,36); platform.Items.AddRange(new object[]{"Any platform","Windows","macOS","Linux","Web","Any desktop OS"}); platform.SelectedIndex=0; platform.SelectedIndexChanged += delegate { RefreshList(); }; Controls.Add(platform);
            results.Location = new Point(22,126); results.Size = new Size(734,310); results.BackColor=Theme.Card; results.ForeColor=Theme.TextPrimary; results.BorderStyle=BorderStyle.None; results.IntegralHeight=false; results.DoubleClick += delegate { AcceptSelected(); }; Controls.Add(results);
            website.Location = new Point(22,458); website.Size = new Size(520,36); website.Placeholder="https://example.com"; Controls.Add(website);
            DsButton web = new DsButton(); web.Text="Use website"; web.Kind=DsButtonKind.Secondary; web.Location=new Point(554,458); web.Size=new Size(202,36); web.Click += delegate { AcceptWebsite(); }; Controls.Add(web);
            useSelected.Text="Use selected profile"; useSelected.Kind=DsButtonKind.Primary; useSelected.Location=new Point(554,510); useSelected.Size=new Size(202,36); useSelected.Click += delegate { AcceptSelected(); }; Controls.Add(useSelected);
            DsButton cancel=new DsButton(); cancel.Text="Cancel"; cancel.Location=new Point(402,510); cancel.Size=new Size(140,36); cancel.Click += delegate { DialogResult=DialogResult.Cancel; Close(); }; Controls.Add(cancel);
        }

        private void RefreshList()
        {
            string q=search.Text.Trim(); string cat=category.SelectedIndex<=0?"":category.SelectedItem.ToString(); string os=platform.SelectedIndex<=0?"":platform.SelectedItem.ToString();
            shown.Clear(); results.BeginUpdate(); results.Items.Clear();
            foreach(AppCatalogProfile p in AppCatalog.Load())
            {
                if(cat.Length>0 && !string.Equals(cat,p.Category,StringComparison.OrdinalIgnoreCase)) continue;
                if(os.Length>0 && !string.Equals(os,p.Platform,StringComparison.OrdinalIgnoreCase) && !string.Equals(p.Platform,"Any desktop OS",StringComparison.OrdinalIgnoreCase)) continue;
                string hay=p.Name+" "+p.Profile+" "+p.Category;
                if(q.Length>0 && hay.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0) continue;
                shown.Add(p); results.Items.Add(p.DisplayName+"  ["+p.Category+" | "+p.Platform+"]");
                if(shown.Count>=500) break;
            }
            results.EndUpdate(); count.Text=AppCatalog.Load().Count.ToString("N0")+" bundled profiles | "+shown.Count.ToString("N0")+" shown"; if(results.Items.Count>0) results.SelectedIndex=0;
        }

        private void AcceptSelected(){int i=results.SelectedIndex;if(i<0||i>=shown.Count)return;Selected=shown[i].ToMediaItem();DialogResult=DialogResult.OK;Close();}
        private void AcceptWebsite()
        {
            Uri uri; if(!Uri.TryCreate(website.Text.Trim(),UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https")){MessageBox.Show(this,"Enter a complete http or https website address.","Website",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            string host=uri.Host.StartsWith("www.",StringComparison.OrdinalIgnoreCase)?uri.Host.Substring(4):uri.Host;
            MediaItem item=new MediaItem(); item.Title=host; item.Subtitle="Browsing website"; item.Kind="Website"; item.Source="Website"; item.PageUrl=uri.AbsoluteUri; item.ImageUrl="https://www.google.com/s2/favicons?domain="+Uri.EscapeDataString(uri.Host)+"&sz=128"; item.Platform="Web"; item.SessionLabel="Browsing"; item.SuggestedActivityType=3; Selected=item; DialogResult=DialogResult.OK; Close();
        }
    }
}
