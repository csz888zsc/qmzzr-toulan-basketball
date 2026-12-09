using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace KunBounce
{
    internal sealed class ChoiceButton : Button
    {
        internal readonly List<object> Items = new List<object>();
        internal event EventHandler SelectedIndexChanged;
        private readonly ContextMenuStrip choices = new ContextMenuStrip();
        private int selectedIndex = -1;
        internal int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                if (selectedIndex == value) return;
                selectedIndex = value;
                Text = value >= 0 && value < Items.Count ? Items[value].ToString() + "    ▾" : "";
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }
        internal ChoiceButton()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            BackColor = Color.White; TextAlign = ContentAlignment.MiddleLeft;
            Cursor = Cursors.Hand; Padding = new Padding(5, 0, 0, 0);
        }
        protected override void OnClick(EventArgs args)
        {
            base.OnClick(args);
            while (choices.Items.Count > 0) { ToolStripItem old = choices.Items[0]; choices.Items.RemoveAt(0); old.Dispose(); }
            choices.Font = Font;
            for (int index = 0; index < Items.Count; index++)
            {
                int choice = index;
                ToolStripMenuItem item = new ToolStripMenuItem(Items[index].ToString()) { Checked = index == selectedIndex };
                item.Click += delegate { SelectedIndex = choice; };
                choices.Items.Add(item);
            }
            choices.Show(this, new Point(0, Height));
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) choices.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class SettingsPanel : Form
    {
        private readonly ToyApplication app;
        private readonly float unit;
        private VoicePanel voices;
        private readonly Timer refresh = new Timer { Interval = 100 };
        private readonly BitmapWorker painter = new BitmapWorker();
        private Bitmap background;
        internal bool BackgroundReady { get { return background != null; } }
        private int displayedMakes = -1, displayedAttempts = -1, displayedBest = -1, displayedThrows = -1, displayedHits = -1;
        internal VoicePanel Voices { get { return voices; } }
        internal SettingsPanel(ToyApplication application)
        {
            app = application;
            Text = "坤式弹弹球  ·  桌面快乐补给站";
            Icon = app.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            TopMost = true;
            BackColor = Art.Paper;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Rectangle work = app.ActiveScreen.WorkingArea;
            unit = Math.Min(Native.ScreenScale(app.ActiveScreen), Math.Min((work.Width - 40) / 640f, (work.Height - 70) / 748f));
            unit = Math.Max(.65f, unit);
            ClientSize = new Size((int)(640 * unit), (int)(748 * unit));
            Location = new Point(work.Left + 16, work.Top + Math.Max(0, (work.Height - Height) / 2));
            DoubleBuffered = true;

            CheckBox sound = Check("开启声音", 35, 405, 150, !app.Settings.Muted);
            sound.CheckedChanged += delegate { app.Settings.Muted = !sound.Checked; app.StopSound(); app.SaveSettings(); };
            CheckBox voice = Check("互动梗语音", 218, 405, 175, app.Settings.VoiceEnabled);
            voice.CheckedChanged += delegate { app.Settings.VoiceEnabled = voice.Checked; app.StopSound(); app.SaveSettings(); };
            CheckBox reduced = Check("减少动态效果", 420, 405, 190, app.Settings.ReducedMotion);
            reduced.CheckedChanged += delegate { app.Settings.ReducedMotion = reduced.Checked; app.RefreshArt(); app.SaveSettings(); };
            LabelAt("音量", 35, 449, 45, 26);
            TrackBar volume = new TrackBar { Minimum = 0, Maximum = 100, Value = app.Settings.Volume, TickStyle = TickStyle.None, SmallChange = 5, LargeChange = 10, BackColor = Art.Paper };
            Place(volume, 82, 444, 205, 35);
            volume.ValueChanged += delegate { app.Settings.Volume = volume.Value; app.SaveSettings(); };
            LabelAt("玩具大小", 330, 449, 85, 26);
            ChoiceButton sizes = Combo(420, 444, 178);
            sizes.Items.AddRange(new object[] { "小巧", "标准", "大号" });
            sizes.SelectedIndex = app.Settings.Size < .95 ? 0 : app.Settings.Size > 1.1 ? 2 : 1;
            sizes.SelectedIndexChanged += delegate { app.Settings.Size = new float[] { .8f, 1f, 1.25f }[sizes.SelectedIndex]; app.ConfigureScreen(false); app.SaveSettings(); };
            LabelAt("所在屏幕", 35, 499, 85, 26);
            ChoiceButton screens = Combo(126, 494, 472);
            Screen[] available = Screen.AllScreens;
            int selected = 0;
            for (int index = 0; index < available.Length; index++)
            {
                Screen screen = available[index];
                screens.Items.Add("屏幕 " + (index + 1) + "  ·  " + screen.Bounds.Width + " × " + screen.Bounds.Height + (screen.Primary ? "  ·  主屏" : ""));
                if (screen.DeviceName == app.ActiveScreen.DeviceName) selected = index;
            }
            screens.SelectedIndex = selected;
            screens.SelectedIndexChanged += delegate { app.Settings.ScreenName = available[screens.SelectedIndex].DeviceName; app.ConfigureScreen(false); app.SaveSettings(); };
            Label voiceStatus = LabelAt("本次投篮 " + app.Shots.Makes + " / " + app.Shots.Attempts + "  ·  最高连中 " + app.Shots.Best + "  ·  拖动篮筐顶端可摆放", 30, 537, 575, 24);
            voiceStatus.ForeColor = Art.Muted;
            Button voiceBox = ButtonAt("语音盒 · " + VoiceCatalog.All.Length + " 段  →", 24, 568, 190, false);
            voiceBox.Height = (int)(37 * unit);
            voiceBox.Click += delegate { OpenVoices(); };
            CheckBox hoop = Check("显示投篮篮筐", 237, 572, 178, app.Settings.HoopEnabled);
            hoop.CheckedChanged += delegate { app.SetHoopEnabled(hoop.Checked); };
            Button talent = ButtonAt("坤坤，加演一段", 426, 568, 190, false);
            talent.Height = (int)(37 * unit);
            talent.Click += delegate { app.Paused = false; app.PerformTalent(); };
            Button recover = ButtonAt("找回篮球", 24, 625, 172, false);
            recover.Click += delegate { app.FindBall(); };
            Button hide = ButtonAt("先收起来", 208, 625, 172, false);
            hide.Click += delegate { app.SetHidden(true); };
            Button start = ButtonAt("继续玩耍  →", 392, 625, 224, true);
            start.Click += delegate { app.Paused = false; };
            AcceptButton = start;
            refresh.Tick += delegate
            {
                if (!Visible) return;
                Bitmap ready;
                if (painter.Take(out ready))
                {
                    if (background != null) background.Dispose();
                    background = ready; Invalidate();
                }
                if (displayedMakes == app.Shots.Makes && displayedAttempts == app.Shots.Attempts && displayedBest == app.Shots.Best && displayedThrows == app.Throws && displayedHits == app.Hits) return;
                displayedMakes = app.Shots.Makes; displayedAttempts = app.Shots.Attempts; displayedBest = app.Shots.Best;
                displayedThrows = app.Throws; displayedHits = app.Hits;
                voiceStatus.Text = "本次投篮 " + displayedMakes + " / " + displayedAttempts + "  ·  最高连中 " + displayedBest + "  ·  拖动篮筐顶端可摆放";
                int throws = displayedThrows, hits = displayedHits;
                bool hotkey = app.HotkeyReady;
                painter.Request(delegate { return DrawBackground(throws, hits, hotkey); });
            };
            refresh.Start();
            FormClosed += delegate
            {
                refresh.Stop(); refresh.Dispose(); painter.Dispose();
                if (background != null) { background.Dispose(); background = null; }
                if (voices != null) voices.Close(); app.PanelClosed(this);
            };
        }
        internal void OpenVoices()
        {
            if (voices != null && !voices.IsDisposed) { voices.Activate(); return; }
            app.StopSound(); voices = new VoicePanel(app); voices.Show(this);
        }
        private void Place(Control control, float x, float y, float width, float height)
        {
            control.Bounds = new Rectangle((int)(x * unit), (int)(y * unit), (int)(width * unit), (int)(height * unit));
            control.Font = Art.Font(13 * unit, FontStyle.Regular);
            control.ForeColor = Art.Ink;
            Controls.Add(control);
        }
        private Label LabelAt(string text, int x, int y, int width, int height)
        {
            Label label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft };
            Place(label, x, y, width, height); return label;
        }
        private CheckBox Check(string text, int x, int y, int width, bool state)
        {
            CheckBox box = new CheckBox { Text = text, Checked = state, Cursor = Cursors.Hand };
            Place(box, x, y, width, 29); return box;
        }
        private ChoiceButton Combo(int x, int y, int width)
        {
            ChoiceButton box = new ChoiceButton();
            Place(box, x, y, width, 30);
            return box;
        }
        private Button ButtonAt(string text, int x, int y, int width, bool primary)
        {
            Button button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, BackColor = primary ? Art.Purple : Color.White, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0;
            Place(button, x, y, width, 49);
            button.ForeColor = primary ? Color.White : Art.Ink;
            button.Font = Art.Font(14 * unit, FontStyle.Bold);
            return button;
        }
        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            if (background != null) args.Graphics.DrawImageUnscaled(background, 0, 0);
        }
        private Bitmap DrawBackground(int throws, int hits, bool hotkey)
        {
            Bitmap bitmap = new Bitmap((int)(640 * unit), (int)(748 * unit));
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Art.Paper); graphics.ScaleTransform(unit, unit);
                Art.Hero(graphics, throws, hits);
                using (Pen line = new Pen(Color.FromArgb(229, 224, 234))) graphics.DrawLine(line, 26, 390, 614, 390);
                Art.Text(graphics, hotkey ? "Ctrl + Alt + B  随时隐藏 / 显示" : "快捷键被占用 · 请使用托盘隐藏 / 显示", 28, 690, 12, Art.Muted, false);
                Art.Text(graphics, "面板默认常驻置顶，不暂停玩具  ·  点 × 只收起面板", 28, 712, 11, Art.Muted, false);
                Art.Text(graphics, "v0.7.0", 560, 709, 11, Art.Muted, true);
            }
            return bitmap;
        }
    }
}
