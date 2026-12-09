using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KunBounce
{
    internal sealed partial class ToyApplication : ApplicationContext
    {
        internal readonly Preferences Settings;
        internal readonly Icon AppIcon;
        internal Screen ActiveScreen;
        internal bool Paused;
        internal int Throws, Hits;
        internal bool HotkeyReady { get { return messages.HotkeyReady; } }
        internal bool HasVoices { get { return sound.HasVoices; } }
        private readonly string settingsPath;
        private readonly SpriteWindow ball = new SpriteWindow(false);
        private readonly SpriteWindow character = new SpriteWindow(false);
        private readonly SpriteWindow bubble = new SpriteWindow(true);
        private readonly MessageWindow messages = new MessageWindow();
        private readonly BallPhysics physics = new BallPhysics();
        private readonly Gesture gesture = new Gesture();
        private readonly Sound sound = new Sound();
        private readonly BitmapWorker bubblePainter = new BitmapWorker();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer timer = new Timer();
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Queue<double> hitTimes = new Queue<double>();
        private SettingsPanel panel;
        private bool hidden, menuPaused, systemPaused, movingCharacter, closing, sessionLocked, systemSuspended;
        private Point characterOffset, characterOrigin, characterDown;
        private float scale = 1, screenScale = 1;
        private double lastTick, accumulator, lastBallDraw = -10, lastCharacterDraw = -10;
        private double reactionUntil, comboCooldown, bubbleUntil;
        private int mood, characterFrame = -1;
        private string bubbleText = "", renderedBubble = "";
        private double lastAngle = double.NaN, lastCharge = -1, lastStretch = -1;
        private bool saveErrorReported;
        private bool restorePanel, restorePanelAfterSuspend;
        private readonly Random random = new Random();
        private int lastPhrase = -1;
        internal bool TestMode;
        internal SpriteWindow BallWindow { get { return ball; } }
        internal SpriteWindow CharacterWindow { get { return character; } }
        internal BallPhysics Physics { get { return physics; } }
        internal SettingsPanel Panel { get { return panel; } }
        internal bool Hidden { get { return hidden; } }

        internal ToyApplication(bool testMode)
        {
            TestMode = testMode;
            settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "settings.xml");
            Settings = testMode ? new Preferences() : Preferences.Read(settingsPath);
            AppIcon = Art.MakeIcon();
            tray = new NotifyIcon { Icon = AppIcon, Text = "坤式弹弹球 · 右键打开菜单", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { if (hidden) SetHidden(false); else OpenPanel(); };
            BuildMenu();
            ball.MouseDown += BallDown; ball.MouseUp += BallUp;
            ball.MouseMove += delegate { if (gesture.Active) MoveBall(); };
            ball.CaptureLost = delegate { if (gesture.Active) CancelGesture(); };
            character.MouseDown += CharacterDown; character.MouseUp += CharacterUp;
            character.MouseMove += delegate { MoveCharacter(); };
            character.CaptureLost = delegate { if (movingCharacter) FinishCharacter(); };
            messages.ToggleRequested = delegate { SetHidden(!hidden); };
            messages.DisplayRequested = delegate { SetHidden(false); };
            messages.DesktopChanged = delegate { if (!closing) ConfigureScreen(false); };
            physics.CharacterImpact = OnCharacterHit;
            physics.WallImpact = delegate(double strength) { PlaySound(strength); };
            InitializeCourt();
            ConfigureScreen(false);
            ball.Show(); character.Show(); RefreshArt();
            timer.Tick += Tick; timer.Interval = 16; timer.Start();
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            OpenPanel();
            Say("篮筐已就位！朝筐上方甩球试试。", 4);
        }
        private double Now { get { return clock.Elapsed.TotalSeconds; } }
        private bool Running { get { return !hidden && !Paused && !menuPaused && !systemPaused && !movingCharacter && !movingHoop; } }
        private void BuildMenu()
        {
            menu.Font = new Font("Microsoft YaHei UI", 14, FontStyle.Regular, GraphicsUnit.Point);
            menu.Items.Add("显示 / 隐藏     Ctrl+Alt+B", null, delegate { SetHidden(!hidden); });
            ToolStripMenuItem pause = new ToolStripMenuItem("暂停玩具");
            pause.Click += delegate { Paused = !Paused; CancelGesture(); StopSound(); };
            menu.Items.Add(pause);
            menu.Items.Add("找回篮球", null, delegate { FindBall(); });
            ToolStripMenuItem court = new ToolStripMenuItem("显示篮筐");
            court.Click += delegate { SetHoopEnabled(!Settings.HoopEnabled); };
            menu.Items.Add(court);
            menu.Items.Add("精简 / 展开计分牌", null, delegate { Settings.CompactScore = !Settings.CompactScore; courtDirty = true; SaveSettings(); });
            menu.Items.Add("清空本次投篮成绩", null, delegate { ResetScore(); });
            menu.Items.Add("坤坤才艺 · 随机一段原声", null, delegate { messages.BeginInvoke((Action)PerformTalent); });
            ToolStripMenuItem mute = new ToolStripMenuItem("静音");
            mute.Click += delegate { Settings.Muted = !Settings.Muted; StopSound(); SaveSettings(); };
            menu.Items.Add(mute);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("设置与玩法…", null, delegate { OpenPanel(); });
            menu.Items.Add("退出弹弹球", null, delegate { ExitThread(); });
            foreach (ToolStripItem item in menu.Items) if (!(item is ToolStripSeparator)) item.Padding = new Padding(6, 5, 12, 5);
            menu.Opening += delegate
            {
                menuPaused = true; CancelGesture(); StopSound();
                pause.Text = Paused ? "继续玩具" : "暂停玩具";
                mute.Checked = Settings.Muted;
                court.Checked = Settings.HoopEnabled;
            };
            menu.Closed += delegate { menuPaused = false; accumulator = 0; lastTick = Now; };
        }
        internal void ConfigureScreen(bool preserveLocation)
        {
            if (closing) return;
            CancelGesture(); FinishCharacter(); CancelCourtActivity();
            ActiveScreen = Screen.PrimaryScreen;
            foreach (Screen available in Screen.AllScreens) if (available.DeviceName == Settings.ScreenName) ActiveScreen = available;
            screenScale = Native.ScreenScale(ActiveScreen);
            scale = screenScale * Settings.Size;
            Rectangle area = ActiveScreen.WorkingArea;
            physics.Bounds = area; physics.Scale = scale; physics.Radius = 36 * scale;
            int width = (int)(180 * scale), height = (int)(230 * scale);
            int margin = (int)(12 * scale);
            characterOrigin = new Point(area.Left + margin + (int)(Math.Max(0, area.Width - width - margin * 2) * Settings.CharacterX), area.Top + margin + (int)(Math.Max(0, area.Height - height - margin * 2) * Settings.CharacterY));
            UpdateObstacle();
            ConfigureCourt();
            physics.Reset(characterOrigin.X - 65 * scale, area.Bottom - physics.Radius - 8 * scale);
            lastAngle = double.NaN; characterFrame = -1; renderedBubble = "";
            RefreshArt();
        }
        private void UpdateObstacle()
        {
            physics.Obstacle = new RectangleF(characterOrigin.X + 20 * scale, characterOrigin.Y + 16 * scale, 140 * scale, 202 * scale);
        }
        private void BallDown(object sender, MouseEventArgs args)
        {
            if (args.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if (args.Button != MouseButtons.Left || !Running) return;
            Shots.Miss(); courtDirty = true;
            physics.VelocityX = physics.VelocityY = 0; physics.Sleeping = false;
            gesture.Begin(Cursor.Position, physics.Center, Now);
            ball.Capture = true; lastCharge = -1;
            RenderBall(true);
        }
        private void MoveBall()
        {
            Point cursor = Cursor.Position;
            gesture.Move(cursor, Now, screenScale);
            if (gesture.Dragging)
            {
                physics.X = cursor.X + gesture.Offset.X; physics.Y = cursor.Y + gesture.Offset.Y;
                physics.Clamp(); RenderBall(false);
            }
        }
        private void BallUp(object sender, MouseEventArgs args)
        {
            if (args.Button != MouseButtons.Left || !gesture.Active) return;
            PointF velocity = gesture.Release(Cursor.Position, Now, scale);
            ball.Capture = false;
            physics.Launch(velocity); Throws++;
            if (Settings.HoopEnabled) Shots.Begin(physics.Y, physics.Radius, hoopTarget.RimY);
            courtDirty = true;
            PlaySound(300); lastCharge = -1;
        }
        private void CancelGesture()
        {
            bool active = gesture.Active;
            gesture.Cancel();
            if (ball.Capture) ball.Capture = false;
            if (active) physics.Launch(PointF.Empty);
            lastCharge = -1;
        }
        private void CharacterDown(object sender, MouseEventArgs args)
        {
            if (args.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if (args.Button != MouseButtons.Left || !Running) return;
            movingCharacter = true; character.Capture = true;
            Shots.Cancel(); courtDirty = true;
            characterDown = Cursor.Position;
            characterOffset = new Point(characterOrigin.X - characterDown.X, characterOrigin.Y - characterDown.Y);
        }
        private void MoveCharacter()
        {
            if (!movingCharacter) return;
            Point point = Cursor.Position;
            if (Math.Abs(point.X - characterDown.X) + Math.Abs(point.Y - characterDown.Y) < 6 * screenScale) return;
            StopSound();
            Rectangle work = ActiveScreen.WorkingArea;
            characterOrigin.X = Math.Max(work.Left, Math.Min(work.Right - (int)(180 * scale), point.X + characterOffset.X));
            characterOrigin.Y = Math.Max(work.Top, Math.Min(work.Bottom - (int)(230 * scale), point.Y + characterOffset.Y));
            UpdateObstacle(); character.Location = characterOrigin; RenderBubble();
        }
        private void CharacterUp(object sender, MouseEventArgs args)
        {
            if (args.Button != MouseButtons.Left || !movingCharacter) return;
            bool tapped = Math.Abs(Cursor.Position.X - characterDown.X) + Math.Abs(Cursor.Position.Y - characterDown.Y) < 6 * screenScale;
            FinishCharacter();
            if (tapped)
            {
                if (Math.Abs(physics.X - characterOrigin.X) > 350 * scale || physics.Y < characterOrigin.Y - 150 * scale)
                {
                    FindBall(); ReactVoice("tap"); Say("球给你捡回来了，继续投！", 2); return;
                }
                mood = 1; reactionUntil = Now + .9;
                ReactVoice("tap");
                Say("点我捡远球；右键还能看才艺。", 2);
            }
        }
        private void FinishCharacter()
        {
            if (!movingCharacter) return;
            movingCharacter = false; character.Capture = false;
            Rectangle work = ActiveScreen.WorkingArea;
            float margin = 12 * scale;
            Settings.CharacterX = Math.Max(0, Math.Min(1, (characterOrigin.X - work.Left - margin) / Math.Max(1, work.Width - 180 * scale - margin * 2)));
            Settings.CharacterY = Math.Max(0, Math.Min(1, (characterOrigin.Y - work.Top - margin) / Math.Max(1, work.Height - 230 * scale - margin * 2)));
            physics.SeparateCharacter(false); physics.Sleeping = false;
            SaveSettings(); lastTick = Now; accumulator = 0;
        }
        private void OnCharacterHit(double strength)
        {
            Hits++;
            double now = Now;
            while (hitTimes.Count > 0 && hitTimes.Peek() < now - 3) hitTimes.Dequeue();
            hitTimes.Enqueue(now);
            int desired = strength >= 500 ? 2 : 1;
            if (hitTimes.Count >= 3 && now > comboCooldown) { desired = 3; hitTimes.Clear(); comboCooldown = now + 5; }
            if (mood == 0 || now >= reactionUntil || desired > mood)
            {
                mood = desired; reactionUntil = now + (desired == 3 ? 1.2 : desired == 2 ? .7 : .45);
                bool voiced = ReactVoice(desired == 3 ? "combo" : desired == 2 ? "heavy" : "hit");
                if (voiced || now >= bubbleUntil - .1 || desired == 3)
                {
                    string[][] phrases = new string[][] {
                        new string[] { "球可以碰，发型不可以。", "你干嘛～球技这么突然。", "你是不是在瞄我？" },
                        new string[] { "哎哟！中分差点变偏分！", "这球有点不讲鸡德。", "我没躲，是球太热情。" },
                        new string[] { "三连击！坤坤已破防！", "你好烦～我申请换边！", "别打了，背带快掉了！" }
                    };
                    int choice = random.Next(3); if (choice == lastPhrase) choice = (choice + 1) % 3; lastPhrase = choice;
                    string caption = phrases[desired - 1][choice];
                    Say(caption, voiced ? 2.6 : 1.8);
                }
            }
            PlaySound(strength);
        }
        private void PlaySound(double strength) { if (!TestMode && !Settings.Muted && Running) sound.Bounce(Now, strength, Settings.Volume); }
        private bool TryVoice(string name)
        {
            if (Settings.Muted || !Settings.VoiceEnabled || !Running || Settings.DisabledVoices.Contains(name)) return false;
            double cooldown = new double[] { 4, 1, .35 }[Settings.VoiceIntensity];
            sound.Cooldown = cooldown; testVoiceGate.Cooldown = cooldown;
            bool played = TestMode ? testVoiceGate.TryStart(Now, sound.Duration(name), false) : sound.Voice(name, Now, Settings.Volume, false);
            return played;
        }
        internal bool PreviewVoice(string name)
        {
            if (TestMode || hidden || systemPaused) return false;
            return sound.Voice(name, Now, Settings.Volume, true);
        }
        internal double VoiceDuration(string name) { return sound.Duration(name); }
        internal void StopSound() { sound.Stop(); testVoiceGate.Stop(); reactions.Clear(); talentUntil = celebrationUntil = 0; }
        private void Say(string text, double duration)
        {
            bubbleText = text; bubbleUntil = Now + duration; renderedBubble = "";
            RenderBubble();
        }
        private void Tick(object sender, EventArgs args)
        {
            if (closing) return;
            double now = Now, delta = Math.Min(.05, now - lastTick); lastTick = now;
            if (Running)
            {
                TickPrograms();
                if (gesture.Active) MoveBall();
                else
                {
                    accumulator += delta;
                    int iterations = 0;
                    while (accumulator >= 1.0 / 120 && iterations++ < 8) { physics.Step(1.0 / 120); accumulator -= 1.0 / 120; }
                }
            }
            else accumulator = 0;
            if (!hidden && !systemPaused)
            {
                if (now >= reactionUntil) mood = 0;
                RenderBall(false); RenderCharacter(false); RenderBubble(); RenderCourt(false);
            }
            timer.Interval = hidden || systemPaused ? 250 : (physics.Sleeping || !Running) && !gesture.Active && mood == 0 && Now >= celebrationUntil && Now >= talentUntil && Now >= netUntil ? 100 : 16;
        }
        private void RenderBall(bool force)
        {
            if (hidden || systemPaused || closing) return;
            double charge = gesture.Active && !gesture.Dragging ? .12 + .88 * gesture.Charge(Now) : 0;
            double stretch = !gesture.Active && Math.Abs(physics.VelocityY) > 400 * scale ? 1.1 : 1;
            double angle = Math.Round(physics.Angle / 3) * 3;
            int left = (int)Math.Round(physics.X - 64 * scale), top = (int)Math.Round(physics.Y - 64 * scale);
            if (force || double.IsNaN(lastAngle) || Math.Abs(angle - lastAngle) > .1 || Math.Abs(charge - lastCharge) > .01 || stretch != lastStretch)
            {
                using (Bitmap bitmap = Art.Ball(scale, charge, angle, Settings.ReducedMotion, stretch)) ball.Present(bitmap, left, top);
                lastAngle = angle; lastCharge = charge; lastStretch = stretch; lastBallDraw = Now;
            }
            else if (ball.Left != left || ball.Top != top) ball.Location = new Point(left, top);
        }
        private void RenderCharacter(bool force)
        {
            if (hidden || systemPaused || closing) return;
            bool celebrating = Running && mood == 0 && (Now < celebrationUntil || Now < talentUntil);
            int frame = celebrating ? 500 : mood * 100 + (Now % 6.3 < .16 ? 1 : 0);
            bool animated = (mood >= 2 || celebrating) && !Settings.ReducedMotion;
            if (force || frame != characterFrame || (animated && Now - lastCharacterDraw > .04))
            {
                using (Bitmap bitmap = celebrating ? CourtArt.Celebrate(scale, Now, Settings.ReducedMotion, Now < talentUntil) : Art.Character(scale, mood, Now, Settings.ReducedMotion)) character.Present(bitmap, characterOrigin.X, characterOrigin.Y);
                characterFrame = frame; lastCharacterDraw = Now;
            }
        }
        private void RenderBubble()
        {
            if (hidden || systemPaused || Now > bubbleUntil || string.IsNullOrEmpty(bubbleText))
            {
                if (bubble.Visible) bubble.Hide();
                if (renderedBubble.Length > 0) { bubblePainter.Cancel(); renderedBubble = ""; }
                return;
            }
            Rectangle work = ActiveScreen.WorkingArea;
            int left = Math.Max(work.Left, Math.Min(work.Right - (int)(280 * screenScale), characterOrigin.X - (int)(50 * screenScale)));
            int top = characterOrigin.Y - (int)(66 * screenScale);
            if (top < work.Top) top = characterOrigin.Y + (int)(220 * scale);
            top = Math.Max(work.Top, Math.Min(work.Bottom - (int)(65 * screenScale), top));
            if (renderedBubble != bubbleText)
            {
                string caption = bubbleText;
                float captionScale = screenScale;
                bubblePainter.Request(delegate { return Art.Bubble(captionScale, caption); });
                renderedBubble = bubbleText;
                bubble.Hide();
            }
            Bitmap completed;
            if (bubblePainter.Take(out completed))
            {
                using (completed) bubble.Present(completed, left, top);
                if (!bubble.Visible) bubble.Show();
            }
            else if (bubble.Visible && (bubble.Left != left || bubble.Top != top)) bubble.Location = new Point(left, top);
        }
        internal void RefreshArt()
        {
            lastAngle = double.NaN; characterFrame = -1; renderedBubble = "";
            RenderBall(true); RenderCharacter(true); RenderBubble(); RenderCourt(true);
        }
        internal void SetHidden(bool value)
        {
            if (closing) return;
            CancelGesture(); FinishCharacter(); CancelCourtActivity(); StopSound();
            hidden = value;
            physics.VelocityX = physics.VelocityY = 0; physics.Sleeping = false;
            bubbleUntil = 0; mood = 0; hitTimes.Clear(); accumulator = 0;
            menu.Close();
            if (hidden)
            {
                restorePanel = panel != null;
                if (panel != null) panel.Close();
                ball.Hide(); character.Hide(); bubble.Hide(); hoopWindow.Hide(); hoopHandle.Hide();
            }
            else if (!systemPaused)
            {
                physics.Clamp(); physics.SeparateCharacter(false);
                ball.Show(); character.Show(); RefreshArt();
                if (restorePanel) { restorePanel = false; OpenPanel(); }
            }
            lastTick = Now;
        }
        internal void FindBall()
        {
            CancelGesture(); Shots.Cancel(); courtDirty = true;
            if (hidden) SetHidden(false);
            physics.Reset(characterOrigin.X - 65 * scale, ActiveScreen.WorkingArea.Bottom - physics.Radius - 8 * scale);
            RenderBall(true); Say("球已就位，再来一次？", 1.8);
        }
        internal void OpenPanel()
        {
            if (panel != null) { panel.Activate(); return; }
            if (hidden) SetHidden(false);
            panel = new SettingsPanel(this); panel.Show();
        }
        internal void PanelClosed(SettingsPanel closed)
        {
            if (panel == closed) panel = null;
            Settings.SeenWelcome = true; SaveSettings();
        }
        internal void SaveSettings()
        {
            if (TestMode || closing) return;
            if (!Settings.Save(settingsPath) && !saveErrorReported)
            {
                saveErrorReported = true;
                tray.ShowBalloonTip(3000, "设置未能保存", "当前玩法不受影响。请将程序放在可写入的文件夹中。", ToolTipIcon.Info);
            }
        }
        private void SessionChanged(object sender, SessionSwitchEventArgs args)
        {
            if (args.Reason == SessionSwitchReason.SessionLock) PostSuspend(true, true);
            if (args.Reason == SessionSwitchReason.SessionUnlock) PostSuspend(false, true);
        }
        private void PowerChanged(object sender, PowerModeChangedEventArgs args)
        {
            if (args.Mode == PowerModes.Suspend) PostSuspend(true, false);
            if (args.Mode == PowerModes.Resume) PostSuspend(false, false);
        }
        private void PostSuspend(bool paused, bool session)
        {
            if (closing || messages.IsDisposed) return;
            try
            {
                messages.BeginInvoke((Action)delegate
                {
                    if (closing) return;
                    if (session) sessionLocked = paused; else systemSuspended = paused;
                    systemPaused = sessionLocked || systemSuspended; CancelGesture(); FinishCharacter(); CancelCourtActivity(); StopSound();
                    physics.VelocityX = physics.VelocityY = 0; accumulator = 0; lastTick = Now;
                    if (systemPaused) { ball.Hide(); character.Hide(); bubble.Hide(); hoopWindow.Hide(); hoopHandle.Hide(); restorePanelAfterSuspend = panel != null || restorePanelAfterSuspend; if (panel != null) panel.Close(); }
                    else { ConfigureScreen(false); if (!hidden) { ball.Show(); character.Show(); RefreshArt(); if (restorePanelAfterSuspend) { restorePanelAfterSuspend = false; OpenPanel(); } } }
                });
            }
            catch (InvalidOperationException) { }
        }
        protected override void ExitThreadCore()
        {
            if (closing) return;
            SaveSettings(); closing = true;
            timer.Stop(); timer.Dispose();
            SystemEvents.SessionSwitch -= SessionChanged; SystemEvents.PowerModeChanged -= PowerChanged;
            sound.Dispose();
            bubblePainter.Dispose();
            courtPainter.Dispose();
            if (panel != null) panel.Close();
            ball.Dispose(); character.Dispose(); bubble.Dispose(); hoopWindow.Dispose(); hoopHandle.Dispose(); messages.Dispose();
            tray.Visible = false; tray.Dispose(); menu.Dispose(); AppIcon.Dispose();
            base.ExitThreadCore();
        }
    }
}
