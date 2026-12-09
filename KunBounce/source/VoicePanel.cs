using System;
using System.Drawing;
using System.Windows.Forms;

namespace KunBounce
{
    internal sealed class VoicePanel : Form
    {
        private readonly ToyApplication app;
        private readonly ListView list = new ListView();
        private readonly ChoiceButton category = new ChoiceButton();
        private readonly Label status = new Label();
        private readonly Button favorite = new Button();
        private bool filling;
        internal VoicePanel(ToyApplication application)
        {
            app = application;
            Text = "坤坤语音盒 · 一次一段原声";
            Icon = app.AppIcon; BackColor = Art.Paper; StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi; Font = Art.Font(13, FontStyle.Regular);
            ClientSize = new Size(610, 560); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            Label title = new Label { Text = "每次进球，都有点节目效果。", Font = Art.Font(22, FontStyle.Bold), ForeColor = Art.Ink, Bounds = new Rectangle(22, 18, 550, 36) };
            Label hint = new Label { Text = VoiceCatalog.All.Length + " 段独立录音 · 不拼接、不补时长 · 试听不改变静音", ForeColor = Art.Muted, Bounds = new Rectangle(23, 61, 570, 25) };
            category.Bounds = new Rectangle(22, 97, 210, 33);
            category.Items.AddRange(new object[] { "全部语音", "我的收藏", "互动吐槽", "进球庆祝", "才艺表演", "自我介绍" });
            category.SelectedIndex = 0;
            category.SelectedIndexChanged += delegate { Fill(); };
            ChoiceButton intensity = new ChoiceButton { Bounds = new Rectangle(250, 97, 335, 33) };
            intensity.Items.AddRange(new object[] { "安静 · 最小起播间隔 4 秒", "标准 · 最小起播间隔 1 秒", "热闹 · 播完接着来" });
            intensity.SelectedIndex = app.Settings.VoiceIntensity;
            intensity.SelectedIndexChanged += delegate { app.Settings.VoiceIntensity = intensity.SelectedIndex; app.SaveSettings(); };
            CheckBox startup = new CheckBox { Text = "打开软件先来一段开场", Checked = app.Settings.StartupTalent, Bounds = new Rectangle(22, 136, 265, 30) };
            startup.CheckedChanged += delegate { app.Settings.StartupTalent = startup.Checked; app.SaveSettings(); };
            CheckBox results = new CheckBox { Text = "进球 / 投丢都展示才艺", Checked = app.Settings.ResultTalent, Bounds = new Rectangle(307, 136, 278, 30) };
            results.CheckedChanged += delegate { app.Settings.ResultTalent = results.Checked; app.StopSound(); app.SaveSettings(); };
            list.Bounds = new Rectangle(22, 174, 563, 268);
            list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            list.View = View.Details; list.FullRowSelect = true; list.MultiSelect = false; list.CheckBoxes = true; list.HideSelection = false;
            list.Columns.Add("启用 / 节目", 265); list.Columns.Add("分类", 95); list.Columns.Add("时长", 70); list.Columns.Add("收藏", 55);
            list.ItemChecked += delegate(object sender, ItemCheckedEventArgs args)
            {
                if (filling) return;
                VoiceEntry entry = (VoiceEntry)args.Item.Tag;
                app.Settings.DisabledVoices.RemoveAll(delegate(string id) { return id == entry.Id; });
                if (!args.Item.Checked) app.Settings.DisabledVoices.Add(entry.Id);
                app.StopSound(); app.SaveSettings();
            };
            list.SelectedIndexChanged += delegate { UpdateFavorite(); };
            list.DoubleClick += delegate { Preview(); };
            Button preview = ActionButton("▶  试听选中", 22, 455, 174);
            preview.Click += delegate { Preview(); };
            favorite.Text = "☆  收藏选中"; favorite.Bounds = new Rectangle(207, 455, 174, 40);
            StyleButton(favorite);
            favorite.Click += delegate
            {
                VoiceEntry entry = Selected(); if (entry == null) return;
                if (app.Settings.FavoriteVoices.Contains(entry.Id)) app.Settings.FavoriteVoices.Remove(entry.Id);
                else app.Settings.FavoriteVoices.Add(entry.Id);
                app.SaveSettings(); Fill();
            };
            Button stop = ActionButton("停止播放", 392, 455, 193);
            stop.Click += delegate { app.StopSound(); status.Text = "已停止播放。"; };
            status.Bounds = new Rectangle(22, 510, 563, 35); status.ForeColor = Art.Muted;
            status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            status.Text = "每次互动只播一段；完整播完再响应下一次互动，不自动串烧。";
            Controls.AddRange(new Control[] { title, hint, category, intensity, startup, results, list, preview, favorite, stop, status });
            FormClosed += delegate { app.StopSound(); };
            Fill();
        }
        private void StyleButton(Button button)
        {
            button.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.White; button.Cursor = Cursors.Hand;
        }
        private Button ActionButton(string text, int left, int top, int width)
        {
            Button button = new Button { Text = text, Bounds = new Rectangle(left, top, width, 40) };
            StyleButton(button); return button;
        }
        private VoiceEntry Selected() { return list.SelectedItems.Count == 0 ? null : (VoiceEntry)list.SelectedItems[0].Tag; }
        private void UpdateFavorite()
        {
            VoiceEntry entry = Selected();
            favorite.Enabled = entry != null;
            favorite.Text = entry != null && app.Settings.FavoriteVoices.Contains(entry.Id) ? "★  取消收藏" : "☆  收藏选中";
        }
        private void Preview()
        {
            VoiceEntry entry = Selected(); if (entry == null) { status.Text = "先在列表中选一句。"; return; }
            status.Text = app.Settings.Volume == 0 ? "音量为 0，请回设置调高音量。" : app.PreviewVoice(entry.Id) ? "正在试听：" + entry.Title : "暂时无法播放，请检查音频设备。";
        }
        private void Fill()
        {
            VoiceEntry selected = Selected();
            filling = true; list.BeginUpdate(); list.Items.Clear();
            foreach (VoiceEntry entry in VoiceCatalog.All)
            {
                bool liked = app.Settings.FavoriteVoices.Contains(entry.Id);
                if (category.SelectedIndex == 1 && !liked) continue;
                if (category.SelectedIndex >= 2 && entry.Category != category.Items[category.SelectedIndex].ToString()) continue;
                ListViewItem item = new ListViewItem(entry.Title) { Tag = entry, Checked = !app.Settings.DisabledVoices.Contains(entry.Id) };
                item.SubItems.Add(entry.Category); item.SubItems.Add(app.VoiceDuration(entry.Id).ToString("0.0") + " 秒"); item.SubItems.Add(liked ? "★" : "");
                list.Items.Add(item);
                if (selected != null && selected.Id == entry.Id) item.Selected = true;
            }
            if (list.SelectedItems.Count == 0 && list.Items.Count > 0) list.Items[0].Selected = true;
            list.EndUpdate(); filling = false; UpdateFavorite();
        }
    }
}
