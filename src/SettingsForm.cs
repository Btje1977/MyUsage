using System;
using System.Drawing;
using System.Windows.Forms;

namespace MyUsage
{
    // Every change shows at once; closing the window saves it.
    class SettingsForm : Form
    {
        readonly View view;
        readonly EventHandler changed;
        readonly FlowLayoutPanel list = new FlowLayoutPanel();

        public SettingsForm(View v, EventHandler onChange)
        {
            view = v;
            changed = onChange;
            SuspendLayout();
            Text = "MyUsage settings";
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.FromArgb(29, 34, 36);
            ForeColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            list.FlowDirection = FlowDirection.TopDown;
            list.WrapContents = false;
            list.AutoSize = true;
            list.Padding = new Padding(16, 8, 16, 12);

            Heading("Transparency");
            Slider("Cards and tiles", view.Transparency, delegate(int n) { view.Transparency = n; });
            Slider("Edge strip", view.StripTransparency, delegate(int n) { view.StripTransparency = n; });

            Heading("Extra info on the Today card");
            Option("Replies and active time today", view.ShowActivity, delegate(bool b) { view.ShowActivity = b; });
            Option("Token types: input, output, cache", view.ShowTokenTypes, delegate(bool b) { view.ShowTokenTypes = b; });
            Heading("Extra info on the 30 days card");
            Option("Models used", view.ShowModels, delegate(bool b) { view.ShowModels = b; });
            Option("Top projects", view.ShowProjects, delegate(bool b) { view.ShowProjects = b; });
            Heading("Extra info on the Streak card");
            Option("Average and busiest day", view.ShowAverages, delegate(bool b) { view.ShowAverages = b; });

            Button close = new Button();
            close.Text = "Close";
            close.FlatStyle = FlatStyle.Flat;
            close.Size = new Size(90, 30);
            close.Margin = new Padding(3, 16, 3, 3);
            close.Click += delegate { Close(); };
            Button donate = new Button();
            donate.Text = "Donate";
            donate.FlatStyle = FlatStyle.Flat;
            donate.ForeColor = Color.FromArgb(24, 188, 242);
            donate.Size = new Size(90, 30);
            donate.Margin = new Padding(3, 16, 3, 3);
            donate.Click += delegate { Donate.Open(); };
            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.WrapContents = false;
            buttons.Margin = new Padding(0);
            buttons.Controls.Add(close);
            buttons.Controls.Add(donate);
            list.Controls.Add(buttons);
            CancelButton = close;

            Controls.Add(list);
            ResumeLayout(true);
        }

        void Heading(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font(Font, FontStyle.Bold);
            l.ForeColor = Color.FromArgb(24, 188, 242);
            l.Margin = new Padding(3, 12, 3, 4);
            list.Controls.Add(l);
        }

        void Slider(string name, int value, Action<int> set)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Text = name + ": " + value + "%";
            TrackBar bar = new TrackBar();
            bar.Width = 280;
            bar.Maximum = 16; // steps of 5% up to 80%
            bar.TickStyle = TickStyle.None;
            bar.Value = value / 5;
            bar.ValueChanged += delegate
            {
                l.Text = name + ": " + bar.Value * 5 + "%";
                set(bar.Value * 5);
                changed(this, EventArgs.Empty);
            };
            list.Controls.Add(l);
            list.Controls.Add(bar);
        }

        void Option(string text, bool on, Action<bool> set)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.AutoSize = true;
            box.Checked = on;
            box.CheckedChanged += delegate { set(box.Checked); changed(this, EventArgs.Empty); };
            list.Controls.Add(box);
        }
    }
}
