using System;
using System.Drawing;
using System.Windows.Forms;

namespace LumaPresence
{
    /// <summary>
    /// Small dialog for adding your own activity type, such as "Reading" or "Studying".
    /// Discord only understands four verbs, so each custom label is paired with the
    /// official verb it should be sent as, and the dialog says exactly how it will look.
    /// </summary>
    internal class CustomTypeDialog : Form
    {
        private readonly DsTextBox labelBox = new DsTextBox();
        private readonly DsCombo baseBox = new DsCombo();
        private readonly Label previewLabel = new Label();

        public string Label = "";
        public int BaseType;

        public CustomTypeDialog()
        {
            Text = "Add a custom activity type";
            ClientSize = new Size(460, 320);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Base;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontRegular;
            ShowInTaskbar = false;

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Base;
            Controls.Add(host);

            FieldStack stack = new FieldStack(host, 20, 24, 412);
            stack.Heading("Your own label", "Give it any name you like. The list will show your label, and Discord receives the official verb you choose underneath.");

            DsTextBox typed = stack.TextBox("Label", "e.g. Reading", "Shown in the activity type list inside this app.", 40);
            typed.TextChanged += new EventHandler(OnChanged);

            DsCombo chosen = stack.Combo("Send to Discord as",
                "Discord supports Playing, Listening to, Watching and Competing in. Pick whichever fits best.",
                new object[] { "Playing", "Listening to", "Watching", "Competing in" });
            chosen.SelectedIndex = 2;
            chosen.SelectedIndexChanged += new EventHandler(OnChanged);

            previewLabel.Text = "";
            previewLabel.Font = Theme.FontSmall;
            previewLabel.ForeColor = Theme.TextMuted;
            previewLabel.AutoSize = false;
            previewLabel.Size = new Size(412, 40);
            previewLabel.Location = new Point(24, stack.Bottom);
            host.Controls.Add(previewLabel);

            DsButton save = new DsButton();
            save.Text = "Add type";
            save.Kind = DsButtonKind.Primary;
            save.Icon = Ico.Check;
            save.Size = new Size(140, 36);
            save.Location = new Point(296, 258);
            save.Click += new EventHandler(OnSave);
            host.Controls.Add(save);

            DsButton cancel = new DsButton();
            cancel.Text = "Cancel";
            cancel.Kind = DsButtonKind.Secondary;
            cancel.Size = new Size(120, 36);
            cancel.Location = new Point(166, 258);
            cancel.Click += new EventHandler(OnCancel);
            host.Controls.Add(cancel);

            // Keep references for the handlers.
            labelBox.Tag = typed;
            baseBox.Tag = chosen;

            AcceptButton = null;
            Load += new EventHandler(OnLoaded);
            OnChanged(this, EventArgs.Empty);
        }

        private DsTextBox TypedBox
        {
            get { return labelBox.Tag as DsTextBox; }
        }

        private DsCombo ChosenBox
        {
            get { return baseBox.Tag as DsCombo; }
        }

        private void OnLoaded(object sender, EventArgs e)
        {
            Theme.ApplyDarkTitleBar(this);

            if (TypedBox != null)
                TypedBox.Inner.Focus();
        }

        private void OnChanged(object sender, EventArgs e)
        {
            string label = TypedBox == null ? "" : TypedBox.Text.Trim();
            int index = ChosenBox == null ? 2 : Math.Max(0, ChosenBox.SelectedIndex);

            string verb;

            switch (index)
            {
                case 1: verb = "Listening to"; break;
                case 2: verb = "Watching"; break;
                case 3: verb = "Competing in"; break;
                default: verb = "Playing"; break;
            }

            if (label.Length == 0)
            {
                previewLabel.Text = "Type a label to see how it will look.";
                return;
            }

            previewLabel.Text = "In this app the list will say \"" + label + "\".\r\n"
                + "On Discord your friends will see \"" + verb + " <your activity name>\".";
        }

        private void OnSave(object sender, EventArgs e)
        {
            string label = TypedBox == null ? "" : TypedBox.Text.Trim();

            if (label.Length == 0)
            {
                MessageBox.Show(this, "Give your activity type a label first.", "Nearly there",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int index = ChosenBox == null ? 2 : Math.Max(0, ChosenBox.SelectedIndex);

            switch (index)
            {
                case 1: BaseType = 2; break;
                case 2: BaseType = 3; break;
                case 3: BaseType = 5; break;
                default: BaseType = 0; break;
            }

            Label = label;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnCancel(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
