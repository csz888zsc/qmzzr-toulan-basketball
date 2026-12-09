using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace KunBounce
{
    internal static class CourtTests
    {
        private static HoopTarget Target() { return new HoopTarget { Origin = new PointF(600, 180) }; }
        internal static void Run(Action<string, Action> check, string folder)
        {
            check("Downward clean entry scores exactly once", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); bool swish = false;
                shots.Scored = delegate(bool clean) { swish = clean; };
                shots.Begin(200, 36, hoop.RimY);
                shots.Observe(new PointF(750, 320), new PointF(750, 350), 36, hoop);
                shots.Observe(new PointF(750, 320), new PointF(750, 350), 36, hoop);
                Tests.Assert(shots.Makes == 1 && shots.Attempts == 1 && shots.Streak == 1 && swish, "Duplicate or missing basket");
            });
            check("Upward entry and side entry never award points", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); shots.Begin(400, 36, hoop.RimY);
                shots.Observe(new PointF(750, 360), new PointF(750, 320), 36, hoop);
                shots.Observe(new PointF(750, 320), new PointF(750, 360), 36, hoop);
                Tests.Assert(shots.Makes == 0, "Ball not fully above rim counted");
                shots.Begin(200, 36, hoop.RimY);
                shots.Observe(new PointF(650, 320), new PointF(650, 350), 36, hoop);
                Tests.Assert(shots.Makes == 0, "Rim-side clip counted");
            });
            check("Scoring interpolates a fast horizontal crossing", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); shots.Begin(200, 36, hoop.RimY);
                shots.Observe(new PointF(700, 334), new PointF(900, 380), 36, hoop);
                Tests.Assert(shots.Makes == 1, "Valid fast crossing missed");
            });
            check("Hardware contact differentiates ordinary baskets from swishes", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); bool swish = true;
                shots.Scored = delegate(bool clean) { swish = clean; };
                shots.Begin(200, 36, hoop.RimY); shots.TouchedHardware = true;
                shots.Observe(new PointF(750, 320), new PointF(750, 350), 36, hoop);
                Tests.Assert(shots.Makes == 1 && !swish, "Backboard shot reported as swish");
            });
            check("Miss resets streak, preserves best and resolves once", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); int misses = 0;
                shots.Missed = delegate { misses++; };
                for (int shot = 0; shot < 3; shot++)
                {
                    shots.Begin(200, 36, hoop.RimY);
                    shots.Observe(new PointF(750, 320), new PointF(750, 350), 36, hoop);
                }
                shots.Begin(200, 36, hoop.RimY); shots.Miss(); shots.Miss();
                Tests.Assert(shots.Attempts == 4 && shots.Makes == 3 && shots.Streak == 0 && shots.Best == 3 && misses == 1, "Streak accounting failed");
            });
            check("Cancel, disable and reset never create phantom points", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker(); shots.Begin(200, 36, hoop.RimY);
                shots.Cancel(); shots.Cancel();
                Tests.Assert(shots.Attempts == 0 && shots.ConsecutiveMisses == 0, "Canceled attempt retained");
                hoop.Enabled = false; shots.Begin(200, 36, hoop.RimY);
                shots.Observe(new PointF(750, 320), new PointF(750, 350), 36, hoop);
                Tests.Assert(shots.Makes == 0, "Hidden basket scored"); shots.Clear();
                Tests.Assert(!shots.Active && shots.Attempts == 0 && shots.Best == 0, "Reset failed");
            });
            check("Integrated substepped physics scores a falling basket", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker();
                BallPhysics ball = new BallPhysics { Bounds = new RectangleF(0, 0, 1920, 1080), Hoop = hoop, Shots = shots };
                ball.Reset(750, 220); ball.Launch(new PointF(0, 1000)); shots.Begin(ball.Y, ball.Radius, hoop.RimY);
                for (int frame = 0; frame < 25; frame++) ball.Step(1.0 / 120);
                Tests.Assert(shots.Makes == 1, "Integrated basket missed");
            });
            check("Fast ball cannot tunnel through backboard or rim", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker();
                BallPhysics ball = new BallPhysics { Bounds = new RectangleF(0, 0, 1920, 1080), Hoop = hoop, Shots = shots };
                ball.Reset(760, 250); ball.Launch(new PointF(2400, 0));
                for (int frame = 0; frame < 7; frame++) ball.Step(1.0 / 120);
                Tests.Assert(ball.VelocityX < 0 && ball.X < hoop.Board.Left, "Passed through board");
                ball.Reset(hoop.Left, 270); ball.Launch(new PointF(0, 2000)); shots.Begin(ball.Y, ball.Radius, hoop.RimY);
                for (int frame = 0; frame < 5; frame++) ball.Step(1.0 / 120);
                Tests.Assert(ball.VelocityY < 0 && shots.TouchedHardware && shots.Makes == 0, "Passed through rim or scored on edge");
            });
            check("Floor ends attempt before a rebound can score", delegate
            {
                HoopTarget hoop = Target(); ShotTracker shots = new ShotTracker();
                BallPhysics ball = new BallPhysics { Bounds = new RectangleF(0, 0, 1920, 1080), Hoop = hoop, Shots = shots };
                ball.Reset(400, 1000); ball.Launch(new PointF(0, 1200)); shots.Begin(ball.Y, ball.Radius, hoop.RimY);
                for (int frame = 0; frame < 10; frame++) ball.Step(1.0 / 120);
                shots.Observe(new PointF(750, 200), new PointF(750, 400), 36, hoop);
                Tests.Assert(!shots.Active && shots.Makes == 0 && shots.ConsecutiveMisses == 1, "Rebound scored after floor");
            });
            check("Negative-screen and high-DPI baskets score correctly", delegate
            {
                HoopTarget hoop = new HoopTarget { Origin = new PointF(-1800, -200), Scale = 2 };
                ShotTracker shots = new ShotTracker(); float center = (float)((hoop.Left + hoop.Right) / 2);
                shots.Begin(hoop.RimY - 200, 72, hoop.RimY);
                shots.Observe(new PointF(center, (float)hoop.RimY - 10), new PointF(center, (float)hoop.RimY + 10), 72, hoop);
                Tests.Assert(shots.Makes == 1, "Scaled negative court failed");
            });
            check("Voice selection honors disabling, favorites and no consecutive repeats", delegate
            {
                Preferences settings = new Preferences(); Random random = new Random(4); settings.FavoriteVoices.Add("hahaha");
                Tests.Assert(VoiceCatalog.Pick("score", settings, "", random).Id == "hahaha", "Favorite not preferred");
                Tests.Assert(VoiceCatalog.Pick("score", settings, "hahaha", random).Id != "hahaha", "Repeated previous voice");
                foreach (VoiceEntry entry in VoiceCatalog.All) settings.DisabledVoices.Add(entry.Id);
                Tests.Assert(VoiceCatalog.Pick("score", settings, "", random) == null, "Disabled voice selected");
            });
            check("Voice IDs are unique and intensity never overlaps playback", delegate
            {
                HashSet<string> identifiers = new HashSet<string>();
                foreach (VoiceEntry entry in VoiceCatalog.All) Tests.Assert(identifiers.Add(entry.Id), "Duplicate voice");
                VoiceGate gate = new VoiceGate { Cooldown = 8 }; gate.TryStart(0, 1, false);
                Tests.Assert(!gate.TryStart(7.9, 1, false) && gate.TryStart(8, 7, false), "Quiet cooldown failed");
                gate.Cooldown = 2.5;
                Tests.Assert(!gate.TryStart(11, 1, false), "Intensity interrupted active voice");
            });
            check("New preferences roundtrip and legacy XML inherits defaults", delegate
            {
                string path = Path.Combine(folder, "court-settings-test.xml");
                try
                {
                    Preferences settings = new Preferences { HoopX = .4f, HoopY = .3f, CompactScore = true, VoiceIntensity = 2 };
                    settings.DisabledVoices.Add("combo"); settings.FavoriteVoices.Add("talent"); settings.Save(path);
                    Preferences read = Preferences.Read(path);
                    Tests.Assert(read.HoopX == .4f && read.CompactScore && read.VoiceIntensity == 2 && read.DisabledVoices.Contains("combo") && read.FavoriteVoices.Contains("talent"), "Preferences lost");
                    File.WriteAllText(path, "<Preferences><Muted>true</Muted><Volume>30</Volume></Preferences>"); read = Preferences.Read(path);
                    Tests.Assert(read.HoopEnabled && read.Muted && read.VoiceIntensity == 1 && read.DisabledVoices.Count == 0, "Old preferences incompatible");
                }
                finally { if (File.Exists(path)) File.Delete(path); }
            });
            check("Court artwork and celebration preserve transparent margins", delegate
            {
                using (Bitmap hoop = CourtArt.Hoop(1, new ShotTracker(), false, .5, "空心！ +1"))
                using (Bitmap celebration = CourtArt.Celebrate(1, .2, false, true))
                {
                    Tests.Assert(hoop.GetPixel(0, 0).A == 0 && hoop.GetPixel(250, 50).A > 240, "Hoop alpha incorrect");
                    Tests.Assert(celebration.GetPixel(0, 229).A == 0, "Celebration margin opaque");
                }
            });
        }
    }
}
