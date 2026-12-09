using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KunBounce
{
    internal static class Tests
    {
        private static readonly List<string> results = new List<string>();
        private static int failures;
        private static void Check(string name, Action test)
        {
            try { test(); results.Add("PASS  " + name); }
            catch (Exception error) { failures++; results.Add("FAIL  " + name + " : " + error.Message); }
        }
        internal static void Assert(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
        }
        private static BallPhysics World()
        {
            BallPhysics physics = new BallPhysics { Bounds = new RectangleF(0, 0, 1920, 1080) };
            physics.Reset(500, 500); return physics;
        }
        internal static int Run(string path)
        {
            results.Clear(); failures = 0;
            Check("Tap produces a small upward impulse", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(new PointF(10, 10), new PointF(10, 10), 0);
                PointF velocity = gesture.Release(new PointF(10, 10), .1, 1);
                Assert(velocity.Y == -420 && !gesture.Active, "Incorrect tap result");
            });
            Check("Charge increases then saturates", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0);
                Assert(gesture.Charge(.5) > .4 && gesture.Charge(.9) == 1 && gesture.Charge(8) == 1, "Charge boundary");
                Assert(gesture.Release(PointF.Empty, 2, 1).Y == -1100, "Incorrect full charge");
            });
            Check("Drag overrides charge and retains directional velocity", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0);
                gesture.Move(new PointF(30, -20), .8, 1); gesture.Move(new PointF(60, -40), .84, 1);
                PointF velocity = gesture.Release(new PointF(90, -60), .88, 1);
                Assert(velocity.X > 700 && velocity.Y < -450, "Wrong throw direction");
            });
            Check("Returning pointer to origin does not re-enter charge", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0);
                gesture.Move(new PointF(40, 0), .1, 1); gesture.Move(PointF.Empty, .2, 1);
                Assert(gesture.Dragging, "Drag state was lost");
            });
            Check("Stopped drag releases with zero velocity", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0);
                gesture.Move(new PointF(200, 30), .1, 1);
                PointF velocity = gesture.Release(new PointF(200, 30), .35, 1);
                Assert(velocity == PointF.Empty, "Stale motion was retained");
            });
            Check("Throw velocity is capped", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0);
                PointF velocity = gesture.Release(new PointF(1000, 1000), .02, 1);
                Assert(Math.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y) <= 2400.1, "Exceeded speed limit");
            });
            Check("Cancel clears interaction state", delegate
            {
                Gesture gesture = new Gesture(); gesture.Begin(PointF.Empty, PointF.Empty, 0); gesture.Cancel();
                Assert(!gesture.Active && !gesture.Dragging, "Capture state remains");
            });
            Check("High-speed motion stays inside every world boundary", delegate
            {
                BallPhysics physics = World(); physics.Launch(new PointF(2400, -2300));
                for (int frame = 0; frame < 4000; frame++)
                {
                    physics.Step(1.0 / 120);
                    Assert(physics.X >= 36 && physics.X <= 1884 && physics.Y >= 36 && physics.Y <= 1044, "Boundary escape");
                }
            });
            Check("Ball eventually sleeps without repeated floor impacts", delegate
            {
                BallPhysics physics = World(); physics.Launch(new PointF(400, -800));
                for (int frame = 0; frame < 120 * 45; frame++) physics.Step(1.0 / 120);
                Assert(physics.Sleeping && physics.VelocityX == 0 && physics.VelocityY == 0, "Never settled");
            });
            Check("Fast character hit reflects and is not duplicated", delegate
            {
                BallPhysics physics = World(); physics.Obstacle = new RectangleF(900, 400, 100, 230);
                int hits = 0; physics.CharacterImpact += delegate { hits++; };
                physics.Reset(800, 450); physics.Launch(new PointF(2400, 0));
                for (int frame = 0; frame < 15; frame++) physics.Step(1.0 / 120);
                Assert(hits == 1 && physics.VelocityX < 0 && physics.X < 900, "Missed or duplicate collision");
            });
            Check("Release from character overlap separates without feedback", delegate
            {
                BallPhysics physics = World(); physics.Obstacle = new RectangleF(900, 400, 100, 230);
                int hits = 0; physics.CharacterImpact += delegate { hits++; };
                physics.Reset(950, 500); physics.Launch(PointF.Empty);
                Assert(!physics.Obstacle.Contains(physics.Center) && hits == 0, "Overlap remained or emitted hit");
            });
            Check("NaN and infinite values recover", delegate
            {
                BallPhysics physics = World(); physics.X = double.NaN; physics.VelocityY = double.PositiveInfinity; physics.Step(.01);
                Assert(!double.IsNaN(physics.X) && !double.IsInfinity(physics.VelocityY), "Recovery failed");
            });
            Check("Character near screen edge cannot trap a recovered ball", delegate
            {
                BallPhysics physics = World(); physics.Obstacle = new RectangleF(38, 850, 105, 193);
                physics.Reset(36, 950);
                double nearestX = Math.Max(physics.Obstacle.Left, Math.Min(physics.Obstacle.Right, physics.X));
                double nearestY = Math.Max(physics.Obstacle.Top, Math.Min(physics.Obstacle.Bottom, physics.Y));
                double distance = Math.Sqrt(Math.Pow(physics.X - nearestX, 2) + Math.Pow(physics.Y - nearestY, 2));
                Assert(distance >= physics.Radius && physics.X >= physics.Radius, "Ball stuck between character and edge");
            });
            Check("Negative desktop coordinates are valid", delegate
            {
                BallPhysics physics = World(); physics.Bounds = new RectangleF(-1920, -200, 1920, 1080);
                physics.Reset(-500, 400); physics.Launch(new PointF(-2000, -1000));
                for (int frame = 0; frame < 500; frame++) physics.Step(1.0 / 120);
                Assert(physics.X >= -1884 && physics.X <= -36 && physics.Y >= -164, "Negative screen boundary failure");
            });
            Check("Physics scales with display size", delegate
            {
                BallPhysics normal = World(), large = World();
                normal.Reset(300, 200);
                large.Bounds = new RectangleF(0, 0, 3840, 2160); large.Scale = 2; large.Radius = 72; large.Reset(600, 400);
                normal.Launch(new PointF(300, -400)); large.Launch(new PointF(600, -800));
                for (int frame = 0; frame < 30; frame++) { normal.Step(1.0 / 120); large.Step(1.0 / 120); }
                Assert(Math.Abs(large.X - normal.X * 2) < .01 && Math.Abs(large.Y - normal.Y * 2) < .01, "DPI changed physics behavior");
            });
            Check("Preferences save atomically and recover from invalid XML", delegate
            {
                string temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "settings-test.xml");
                try
                {
                    Preferences preferences = new Preferences { Muted = false, VoiceEnabled = false, Volume = 42, ScreenName = "test-screen" };
                    Assert(preferences.Save(temporary), "First save failed"); preferences.Volume = 64;
                    Assert(preferences.Save(temporary), "Replacement save failed");
                    Preferences read = Preferences.Read(temporary);
                    Assert(read.Volume == 64 && !read.Muted && !read.VoiceEnabled && read.ScreenName == "test-screen", "Roundtrip failed");
                    File.WriteAllText(temporary, "<invalid"); Assert(Preferences.Read(temporary).Muted, "Fallback failed");
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            });
            Check("Artwork has alpha-transparent corners and opaque centers", delegate
            {
                using (Bitmap ball = Art.Ball(1, .7, 30, false, 1))
                using (Bitmap character = Art.Character(1, 3, .4, false))
                {
                    Assert(ball.GetPixel(0, 0).A == 0 && ball.GetPixel(64, 64).A == 255, "Ball alpha incorrect");
                    Assert(character.GetPixel(0, 0).A == 0 && character.GetPixel(90, 90).A >= 250, "Character alpha incorrect");
                }
            });
            Check("Voice cooldown prevents overlaps and rapid replay", delegate
            {
                VoiceGate gate = new VoiceGate();
                Assert(gate.TryStart(10, 2, false), "First voice rejected");
                Assert(!gate.TryStart(11, 2, false), "Overlapping voice allowed");
                Assert(!gate.TryStart(12.5, 1, false), "Cooldown ignored");
                Assert(gate.TryStart(13.5, 1, false), "Voice did not recover after cooldown");
            });
            Check("Explicit preview can restart while hide clears all playback state", delegate
            {
                VoiceGate gate = new VoiceGate(); gate.TryStart(10, 2, false);
                Assert(gate.TryStart(10.2, 1, true), "Preview could not replace current clip");
                gate.Stop();
                Assert(gate.PlayingUntil == 0 && gate.NextAllowed == 0, "Stop retained pending audio");
            });
            Check("Every catalog voice is embedded valid short PCM WAV", delegate
            {
                foreach (VoiceEntry entry in VoiceCatalog.All)
                {
                    string name = entry.Id;
                    using (Stream resource = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("audio." + name + ".wav"))
                    using (MemoryStream buffer = new MemoryStream())
                    {
                        Assert(resource != null, "Missing voice " + name);
                        resource.CopyTo(buffer); WavClip clip = new WavClip(buffer.ToArray());
                        Assert(clip.Duration > .2 && clip.Duration <= 30, "Invalid clip duration");
                        byte[] quiet = clip.AtVolume(0), half = clip.AtVolume(50);
                        for (int offset = clip.DataOffset; offset < clip.DataOffset + clip.DataLength; offset += 2)
                        {
                            short original = BitConverter.ToInt16(clip.Bytes, offset);
                            Assert(BitConverter.ToInt16(quiet, offset) == 0, "Zero volume leaked sound");
                            Assert(Math.Abs(BitConverter.ToInt16(half, offset)) <= Math.Abs((int)original), "Volume amplified signal");
                        }
                    }
                }
                using (Sound sound = new Sound()) Assert(sound.HasVoices, "Sound library did not load");
            });
            Check("Malformed voice data is rejected", delegate
            {
                bool rejected = false;
                try { new WavClip(new byte[100]); } catch (InvalidDataException) { rejected = true; }
                Assert(rejected, "Invalid WAV accepted");
            });
            Check("Reference-style chicken has four distinct embedded expressions", delegate
            {
                Assert(SpriteAssets.Loaded, "Chicken sheet missing");
                using (Bitmap neutral = Art.Character(1, 0, 2, true))
                {
                    for (int mood = 1; mood <= 3; mood++)
                    using (Bitmap reaction = Art.Character(1, mood, 2, true))
                    {
                        int differences = 0;
                        for (int vertical = 0; vertical < neutral.Height; vertical += 2)
                        for (int horizontal = 0; horizontal < neutral.Width; horizontal += 2)
                            if (neutral.GetPixel(horizontal, vertical) != reaction.GetPixel(horizontal, vertical)) differences++;
                        Assert(differences > 100, "Expression is identical to neutral");
                    }
                }
            });
            Check("Basketball no longer contains cartoon white eyes", delegate
            {
                using (Bitmap ball = Art.Ball(1, 0, 0, true, 1))
                {
                    int whites = 0;
                    for (int vertical = 40; vertical < 88; vertical++)
                    for (int horizontal = 40; horizontal < 88; horizontal++)
                    {
                        Color color = ball.GetPixel(horizontal, vertical);
                        if (color.A > 200 && color.R > 235 && color.G > 235 && color.B > 200) whites++;
                    }
                    Assert(whites == 0, "Old ball face remains");
                }
            });
            CourtTests.Run(Check, Path.GetDirectoryName(Path.GetFullPath(path)));
            PerformanceTests.Run(Check);
            ResponsivenessTests.Run(Check);
            DisplayTests.Run(Check);
            int passed = results.Count - failures;
            results.Add(""); results.Add(passed + " checks passed; " + failures + " failed.");
            File.WriteAllLines(path, results.ToArray(), new UTF8Encoding(true));
            return failures == 0 ? 0 : 1;
        }
    }

    internal static class SmokeTests
    {
        internal static bool Failed;
        internal static void Attach(ToyApplication app, string folder)
        {
            Directory.CreateDirectory(folder);
            List<string> results = new List<string>();
            Timer timer = new Timer { Interval = 250 };
            int stage = 0;
            int backgroundWaits = 0;
            PointF pausedPosition = PointF.Empty;
            timer.Tick += delegate
            {
                try
                {
                    if (stage == 0)
                    {
                        Tests.Assert(app.Panel != null && app.Panel.Visible && app.Panel.TopMost, "Default pinned panel missing");
                        results.Add("PASS  Settings panel opens by default and stays on top");
                        app.OpenPanel();
                        Tests.Assert(app.Panel.Visible && app.BallWindow.Visible && app.CharacterWindow.Visible && app.HoopWindow.Visible && app.HoopHandle.Visible, "Windows did not appear");
                        results.Add("PASS  Desktop sprites and settings window created");
                        Tests.Assert(app.HasVoices, "Built-in voice pack missing");
                        results.Add("PASS  Embedded voice pack loaded without network access");
                    }
                    else if (stage == 1)
                    {
                        if (!app.Panel.BackgroundReady && backgroundWaits++ < 40) return;
                        Tests.Assert(app.Panel.BackgroundReady, "Panel background did not finish");
                        using (Bitmap screenshot = new Bitmap(app.Panel.Width, app.Panel.Height))
                        {
                            app.Panel.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                            screenshot.Save(Path.Combine(folder, "preview.png"), ImageFormat.Png);
                        }
                        using (Icon icon = Art.MakeIcon())
                        using (FileStream stream = File.Create(Path.Combine(folder, "app.ico"))) icon.Save(stream);
                        using (Bitmap character = Art.Character(2, 0, 2, true)) character.Save(Path.Combine(folder, "character.png"), ImageFormat.Png);
                        using (Bitmap character = Art.Character(2, 3, 2, true)) character.Save(Path.Combine(folder, "character-combo.png"), ImageFormat.Png);
                        using (Bitmap basketball = Art.Ball(2, 0, 0, true, 1)) basketball.Save(Path.Combine(folder, "basketball.png"), ImageFormat.Png);
                        using (Bitmap hoop = CourtArt.Hoop(2, app.Shots, false, .4, "空心！ +1")) hoop.Save(Path.Combine(folder, "hoop.png"), ImageFormat.Png);
                        using (Bitmap celebration = CourtArt.Celebrate(2, .2, false, true)) celebration.Save(Path.Combine(folder, "celebration.png"), ImageFormat.Png);
                        app.Physics.Reset(app.Panel.Left + 160, app.Panel.Top + 130);
                        app.BallWindow.Hide();
                        app.RefreshArt();
                        Native.Point corner = new Native.Point(app.BallWindow.Left + 2, app.BallWindow.Top + 2);
                        IntPtr underneath = Native.WindowFromPoint(corner);
                        IntPtr foreground = Native.GetForegroundWindow();
                        app.BallWindow.Show(); app.RefreshArt();
                        Tests.Assert(Native.GetForegroundWindow() == foreground, "Sprite stole keyboard focus");
                        Tests.Assert(Native.WindowFromPoint(corner) == underneath, "Transparent corner intercepted input");
                        Tests.Assert(Native.WindowFromPoint(new Native.Point((int)app.Physics.X, (int)app.Physics.Y)) == app.BallWindow.Handle, "Ball center is not interactive");
                        results.Add("PASS  Native alpha hit-testing: center interactive, blank corner passes through");
                        results.Add("PASS  Showing a sprite preserves the foreground window");
                        app.Panel.Close();
                        app.Physics.Reset(app.ActiveScreen.WorkingArea.Left + 200, app.ActiveScreen.WorkingArea.Top + 200);
                        app.Physics.Launch(new PointF(500, 0));
                        pausedPosition = app.Physics.Center;
                    }
                    else if (stage == 2)
                    {
                        Tests.Assert(app.Physics.X > pausedPosition.X + 20, "Live timer did not advance physics");
                        results.Add("PASS  Live message loop advances ball physics");
                        app.Paused = true; pausedPosition = app.Physics.Center;
                    }
                    else if (stage == 3)
                    {
                        Tests.Assert(app.Physics.Center == pausedPosition, "Manual pause failed");
                        app.OpenPanel(); app.Panel.Close();
                        Tests.Assert(app.Paused, "Closing settings erased manual pause");
                        results.Add("PASS  Pause is preserved across settings open/close");
                        app.SetHidden(true);
                        Tests.Assert(!app.BallWindow.Visible && !app.CharacterWindow.Visible && !app.HoopWindow.Visible && !app.HoopHandle.Visible && app.Hidden, "Hide failed");
                        results.Add("PASS  Hide removes ball, character, court and drag handle");
                    }
                    else if (stage == 4)
                    {
                        app.SetHidden(false);
                        Tests.Assert(app.BallWindow.Visible && app.CharacterWindow.Visible && app.Physics.VelocityX == 0 && app.Physics.VelocityY == 0, "Restore failed");
                        app.Physics.X = -99999; app.FindBall();
                        Tests.Assert(app.Physics.X >= app.Physics.Bounds.Left + app.Physics.Radius, "Recovery failed");
                        results.Add("PASS  Restore clears velocity and find-ball recovers off-screen coordinates");
                        System.Reflection.MethodInfo react = typeof(ToyApplication).GetMethod("OnCharacterHit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        System.Reflection.FieldInfo mood = typeof(ToyApplication).GetField("mood", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        react.Invoke(app, new object[] { 300.0 });
                        Tests.Assert((int)mood.GetValue(app) == 1, "Light impact expression missing");
                        react.Invoke(app, new object[] { 700.0 });
                        Tests.Assert((int)mood.GetValue(app) == 2, "Heavy impact did not replace light expression");
                        react.Invoke(app, new object[] { 700.0 });
                        Tests.Assert((int)mood.GetValue(app) == 3, "Three-hit breakdown expression missing");
                        results.Add("PASS  Light, heavy and three-hit reactions choose the correct sprite states");
                        Tests.Assert(app.HoopWindow.Visible && app.HoopHandle.Visible, "Court not restored");
                        Native.Point board = new Native.Point((int)(app.Target.Board.Left + 5), (int)(app.Target.Board.Top + 15));
                        app.HoopWindow.Hide(); IntPtr behindHoop = Native.WindowFromPoint(board); app.RefreshArt();
                        Tests.Assert(Native.WindowFromPoint(board) == behindHoop, "Court decoration blocks desktop clicks");
                        Tests.Assert(Native.WindowFromPoint(new Native.Point(app.HoopHandle.Left + 50, app.HoopHandle.Top + 12)) == app.HoopHandle.Handle, "Hoop handle not interactive");
                        results.Add("PASS  Court decoration passes clicks through while its drag handle remains interactive");
                        app.Paused = false; app.ResetScore();
                        app.Physics.Reset((app.Target.Left + app.Target.Right) / 2, app.Target.RimY - 120 * app.Target.Scale);
                        app.Physics.Launch(new PointF(0, (float)(600 * app.Target.Scale)));
                        app.Shots.Begin(app.Physics.Y, app.Physics.Radius, app.Target.RimY);
                    }
                    else if (stage == 5)
                    {
                        Tests.Assert(app.Shots.Makes == 1 && app.Shots.Streak == 1 && !app.Shots.Active, "Live shot did not score");
                        results.Add("PASS  Live hoop entry updates score and streak without duplicate points");
                        app.SetHoopEnabled(false);
                        Tests.Assert(!app.HoopWindow.Visible && !app.HoopHandle.Visible && !app.Target.Enabled, "Hoop toggle failed");
                        app.SetHoopEnabled(true);
                        Tests.Assert(app.HoopWindow.Visible && app.Target.Enabled, "Hoop restore failed");
                        results.Add("PASS  Hoop toggle removes both graphics and collision target");
                        PointF originalHoop = app.Target.Origin;
                        {
                            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                            typeof(Control).GetMethod("OnMouseDown", flags).Invoke(app.HoopHandle, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 80, 12, 0) });
                            typeof(Control).GetMethod("OnMouseMove", flags).Invoke(app.HoopHandle, new object[] { new MouseEventArgs(MouseButtons.Left, 0, 120, 42, 0) });
                            typeof(Control).GetMethod("OnMouseUp", flags).Invoke(app.HoopHandle, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 120, 42, 0) });
                            Tests.Assert(app.Target.Origin.X >= originalHoop.X + 39 && app.Target.Origin.Y >= originalHoop.Y + 29 && !app.HoopHandle.Capture, "Hoop drag failed");
                            Tests.Assert(app.Settings.HoopX > 0 && !app.Shots.Active, "Hoop drag did not save position or cancel shot");
                        }
                        results.Add("PASS  Hoop drag moves collider and handle together and releases capture");
                        app.PerformTalent();
                        System.Reflection.FieldInfo talent = typeof(ToyApplication).GetField("talentUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        Tests.Assert((double)talent.GetValue(app) > 0, "Talent not started");
                        results.Add("PASS  Character talent starts in free play");
                        app.OpenPanel(); app.Panel.OpenVoices();
                    }
                    else if (stage == 6)
                    {
                        VoicePanel voices = app.Panel.Voices;
                        Tests.Assert(voices.Visible, "Voice box missing");
                        ListView list = null;
                        foreach (Control control in voices.Controls) if (control is ListView) list = (ListView)control;
                        Tests.Assert(list != null && list.Items.Count == VoiceCatalog.All.Length, "Voice list incomplete");
                        ListViewItem light = null;
                        foreach (ListViewItem item in list.Items) if (((VoiceEntry)item.Tag).Id == "light") light = item;
                        light.Checked = false;
                        Tests.Assert(app.Settings.DisabledVoices.Contains("light"), "Voice disable not saved");
                        light.Checked = true;
                        Tests.Assert(!app.Settings.DisabledVoices.Contains("light"), "Voice re-enable failed");
                        list.SelectedItems.Clear(); light.Selected = true;
                        foreach (Control control in voices.Controls)
                            if (control is Button && control.Text.Contains("收藏选中")) ((Button)control).PerformClick();
                        Tests.Assert(app.Settings.FavoriteVoices.Contains("light"), "Favorite action failed");
                        ChoiceButton categories = null;
                        foreach (Control control in voices.Controls)
                            if (control is ChoiceButton && ((ChoiceButton)control).Items[0].ToString() == "全部语音") categories = (ChoiceButton)control;
                        categories.SelectedIndex = 1;
                        Tests.Assert(list.Items.Count == 1, "Favorites filter failed"); categories.SelectedIndex = 0;
                        using (Bitmap screenshot = new Bitmap(voices.Width, voices.Height))
                        {
                            voices.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                            screenshot.Save(Path.Combine(folder, "voices-preview.png"), ImageFormat.Png);
                        }
                        results.Add("PASS  Voice box displays all catalog entries, durations and per-clip controls");
                        results.Add("PASS  Favorite button and favorites-only category update the voice list");
                        app.SetHidden(true);
                        Tests.Assert(voices.IsDisposed && app.Panel == null && !app.HoopWindow.Visible, "Hide left a voice or settings window visible");
                        results.Add("PASS  Instant hide closes voice box, settings and all court windows");
                        PerformanceTests.Desktop(app, results);
                        app.SetHidden(false); app.OpenPanel(); app.Paused = false;
                        app.Physics.Reset(app.ActiveScreen.WorkingArea.Left + 800, app.ActiveScreen.WorkingArea.Top + 250);
                        app.Physics.Launch(new PointF(500, -100)); pausedPosition = app.Physics.Center;
                    }
                    else if (stage == 7)
                    {
                        Tests.Assert(app.Panel != null && app.Panel.Visible && app.Physics.X > pausedPosition.X + 20, "Pinned settings paused physics");
                        results.Add("PASS  Physics continues while the default settings panel remains open");
                        SettingsPanel same = app.Panel;
                        foreach (Control control in same.Controls)
                            if (control is Button && (control.Text == "找回篮球" || control.Text == "坤坤，加演一段" || control.Text.Contains("继续玩耍"))) ((Button)control).PerformClick();
                        Tests.Assert(app.Panel == same && same.Visible, "Panel action closed persistent settings");
                        results.Add("PASS  Recover, talent and continue buttons keep the panel open");
                        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                        ContextMenuStrip menu = (ContextMenuStrip)typeof(ToyApplication).GetField("menu", flags).GetValue(app);
                        Tests.Assert(menu.Font.SizeInPoints >= 14, "Context menu font not enlarged");
                        menu.Show(new Point(app.ActiveScreen.WorkingArea.Left + 650, app.ActiveScreen.WorkingArea.Top + 50));
                        using (Bitmap screenshot = new Bitmap(menu.Width, menu.Height))
                        {
                            menu.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                            screenshot.Save(Path.Combine(folder, "menu-preview.png"), ImageFormat.Png);
                        }
                        menu.Close();
                        results.Add("PASS  Enlarged context menu renders with comfortable item padding");
                        app.StopSound(); app.Settings.Muted = false; app.Settings.VoiceEnabled = true;
                        app.Settings.DisabledVoices.Clear();
                        foreach (VoiceEntry entry in VoiceCatalog.All) if (entry.Id != "practice") app.Settings.DisabledVoices.Add(entry.Id);
                        app.Physics.Reset(app.ActiveScreen.WorkingArea.Left + 800, app.ActiveScreen.WorkingArea.Top + 250);
                        app.Physics.Launch(new PointF(500, -100)); pausedPosition = app.Physics.Center;
                        app.PerformTalent();
                    }
                    else if (stage == 8)
                    {
                        Tests.Assert(app.Physics.X > pausedPosition.X + 20 && app.Panel.Visible, "Voice or persistent panel stopped motion");
                        results.Add("PASS  Ball keeps moving during a simulated full voice performance with panel open");
                        app.Settings.DisabledVoices.Clear(); app.StopSound();
                        app.SetHidden(true); app.SetHidden(false);
                        Tests.Assert(app.Panel != null && app.Panel.Visible && app.Panel.TopMost, "Hidden pinned panel did not restore");
                        results.Add("PASS  Hide and restore also restore the persistent settings panel");
                        app.SetHidden(true); timer.Stop(); timer.Dispose();
                        File.WriteAllLines(Path.Combine(folder, "smoke-results.txt"), results.ToArray(), new UTF8Encoding(true));
                        app.ExitThread();
                    }
                    stage++;
                }
                catch (Exception error)
                {
                    Failed = true; timer.Stop(); timer.Dispose();
                    results.Add("FAIL  " + error.ToString());
                    File.WriteAllLines(Path.Combine(folder, "smoke-results.txt"), results.ToArray(), new UTF8Encoding(true));
                    app.ExitThread();
                }
            };
            timer.Start();
        }
    }
}
