using System;
using System.Drawing;
using System.Windows.Forms;

namespace KunBounce
{
    internal sealed partial class ToyApplication
    {
        private readonly HoopTarget hoopTarget = new HoopTarget();
        internal readonly ShotTracker Shots = new ShotTracker();
        private readonly SpriteWindow hoopWindow = new SpriteWindow(true);
        private readonly SpriteWindow hoopHandle = new SpriteWindow(false);
        private readonly BitmapWorker courtPainter = new BitmapWorker();
        private bool movingHoop, courtDirty = true;
        private Point hoopOffset;
        private double courtDraw = -10, netUntil, celebrationUntil, talentUntil, talentStarted;
        private string scoreBadge = "";
        private readonly ReactionQueue reactions = new ReactionQueue();
        private readonly VoiceRotation rotation = new VoiceRotation();
        private readonly VoiceGate testVoiceGate = new VoiceGate();
        private bool startupPending = true;
        private string talentTitle = "坤坤才艺";
        internal int PendingReactions { get { return reactions.Count; } }
        internal SpriteWindow HoopWindow { get { return hoopWindow; } }
        internal SpriteWindow HoopHandle { get { return hoopHandle; } }
        internal HoopTarget Target { get { return hoopTarget; } }
        private void InitializeCourt()
        {
            physics.Hoop = hoopTarget; physics.Shots = Shots;
            hoopTarget.Impact = PlaySound;
            Shots.Scored = OnBasket;
            Shots.Missed = delegate
            {
                courtDirty = true;
                if (Settings.ResultTalent)
                {
                    QueuePerformance("miss", 1);
                    Say("球没进，坤坤的节目不能停！", 2.5);
                }
                else { ReactVoice("miss"); Say("差一点！试试拉高一点弧线。", 2); }
            };
            hoopHandle.MouseDown += delegate(object sender, MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
                if (args.Button != MouseButtons.Left || !Running) return;
                Shots.Cancel(); CancelGesture(); StopSound(); movingHoop = true;
                Point pointer = hoopHandle.PointToScreen(args.Location);
                hoopOffset = new Point((int)hoopTarget.Origin.X - pointer.X, (int)hoopTarget.Origin.Y - pointer.Y);
                hoopHandle.Capture = true;
            };
            hoopHandle.MouseMove += delegate(object sender, MouseEventArgs args)
            {
                if (!movingHoop) return;
                Point pointer = hoopHandle.PointToScreen(args.Location);
                Rectangle area = ActiveScreen.WorkingArea;
                hoopTarget.Origin = new PointF(Math.Max(area.Left, Math.Min(area.Right - 300 * scale, pointer.X + hoopOffset.X)), Math.Max(area.Top, Math.Min(area.Bottom - 290 * scale, pointer.Y + hoopOffset.Y)));
                courtDirty = true; RenderCourt(true);
            };
            hoopHandle.MouseUp += delegate(object sender, MouseEventArgs args) { if (args.Button == MouseButtons.Left) FinishHoop(); };
            hoopHandle.CaptureLost = FinishHoop;
        }
        private void ConfigureCourt()
        {
            FinishHoop(); Shots.Cancel(); courtDirty = true;
            Rectangle area = ActiveScreen.WorkingArea;
            hoopTarget.Scale = scale; hoopTarget.Enabled = Settings.HoopEnabled;
            hoopTarget.Origin = new PointF(area.Left + Math.Max(0, area.Width - 300 * scale) * Settings.HoopX, area.Top + Math.Max(0, area.Height - 290 * scale) * Settings.HoopY);
            using (Bitmap handle = CourtArt.Handle(scale)) hoopHandle.Present(handle, (int)hoopTarget.Origin.X + (int)(12 * scale), (int)hoopTarget.Origin.Y);
            RenderCourt(true);
        }
        private void FinishHoop()
        {
            if (!movingHoop) return;
            movingHoop = false; hoopHandle.Capture = false;
            Rectangle area = ActiveScreen.WorkingArea;
            Settings.HoopX = (hoopTarget.Origin.X - area.Left) / Math.Max(1, area.Width - 300 * scale);
            Settings.HoopY = (hoopTarget.Origin.Y - area.Top) / Math.Max(1, area.Height - 290 * scale);
            physics.Sleeping = false; SaveSettings(); accumulator = 0; lastTick = Now;
        }
        internal void SetHoopEnabled(bool enabled)
        {
            Settings.HoopEnabled = enabled; Shots.Cancel(); ConfigureCourt(); SaveSettings();
        }
        private void RenderCourt(bool force)
        {
            if (hidden || systemPaused || !Settings.HoopEnabled || closing)
            { if (hoopWindow.Visible) courtPainter.Cancel(); hoopWindow.Hide(); hoopHandle.Hide(); return; }
            Bitmap completed;
            if (courtPainter.Take(out completed))
            {
                using (completed) hoopWindow.Present(completed, (int)hoopTarget.Origin.X, (int)hoopTarget.Origin.Y);
            }
            bool animating = Now < netUntil;
            if (force || courtDirty || (animating && Now - courtDraw >= .04) || (!animating && scoreBadge.Length > 0))
            {
                if (!animating) scoreBadge = "";
                float drawingScale = scale;
                bool compact = Settings.CompactScore;
                double animation = Settings.ReducedMotion ? 0 : Math.Max(0, netUntil - Now);
                string badge = scoreBadge;
                ShotTracker snapshot = new ShotTracker { Attempts = Shots.Attempts, Makes = Shots.Makes, Streak = Shots.Streak, Best = Shots.Best };
                courtPainter.Request(delegate { return CourtArt.Hoop(drawingScale, snapshot, compact, animation, badge); });
                hoopHandle.Location = new Point((int)hoopTarget.Origin.X + (int)(12 * scale), (int)hoopTarget.Origin.Y);
                courtDraw = Now; courtDirty = false;
            }
            hoopWindow.Location = new Point((int)hoopTarget.Origin.X, (int)hoopTarget.Origin.Y);
            if (!hoopWindow.Visible) hoopWindow.Show();
            if (!hoopHandle.Visible) hoopHandle.Show();
        }
        private void OnBasket(bool swish)
        {
            courtDirty = true; netUntil = Now + 1.2; celebrationUntil = Now + 1.8; mood = 0; reactionUntil = 0;
            bool streak = Shots.Streak >= 3 && Shots.Streak % 3 == 0;
            scoreBadge = streak ? Shots.Streak + " 连中！ +1" : swish ? "空心！ +1" : "好球！ +1";
            string scene = streak ? "streak" : swish ? "swish" : "score";
            if (Settings.ResultTalent) QueuePerformance(scene, 2); else ReactVoice(scene);
            Say(streak ? "连中 " + Shots.Streak + " 球！坤坤加演！" : swish ? "空心入网！坤坤安排一段才艺。" : "这球进了！坤坤为你打 call。", 2.5);
        }
        private bool ReactVoice(string scene)
        {
            if (Settings.Muted || !Settings.VoiceEnabled || Settings.Volume == 0 || !Running) return false;
            reactions.Add(scene, false, 0, Now); return true;
        }
        internal void PerformTalent()
        {
            if (!Running) return;
            QueuePerformance("talent", 2); TickPrograms();
        }
        private void BeginTalent(string title, double duration)
        {
            talentTitle = title; talentStarted = Now; talentUntil = Now + duration;
            mood = 0; reactionUntil = 0;
            Say(title, duration);
        }
        private void QueuePerformance(string scene, int priority)
        {
            if (!Settings.Muted && Settings.VoiceEnabled && Settings.Volume > 0)
            {
                reactions.Add(scene, true, priority, Now);
                return;
            }
            if (Now < talentUntil) return;
            VoiceEntry entry = rotation.Pick(scene, Settings, random);
            if (entry != null)
            {
                rotation.Mark(entry.Id);
                BeginTalent(entry.Title, sound.Duration(entry.Id));
            }
        }
        private void TickPrograms()
        {
            if (!Running) return;
            if (startupPending)
            {
                startupPending = false;
                if (Settings.StartupTalent) QueuePerformance("startup", 3);
            }
            if (Settings.Muted || !Settings.VoiceEnabled || Settings.Volume == 0) { reactions.Clear(); return; }
            if (!(TestMode ? testVoiceGate.Ready(Now) : sound.Ready(Now))) return;
            ReactionRequest request = reactions.Take(Now);
            if (request == null) return;
            VoiceEntry entry = rotation.Pick(request.Scene, Settings, random);
            if (entry == null) return;
            if (TryVoice(entry.Id))
            {
                rotation.Mark(entry.Id);
                if (request.Performance) BeginTalent(entry.Title, sound.Duration(entry.Id));
                else Say(entry.Title, Math.Max(1.5, sound.Duration(entry.Id)));
            }
        }
        private void CancelCourtActivity()
        {
            FinishHoop(); Shots.Cancel(); courtDirty = true;
            celebrationUntil = talentUntil = netUntil = 0; scoreBadge = "";
        }
        internal void ResetScore() { Shots.Clear(); courtDirty = true; RenderCourt(true); }
    }
}
