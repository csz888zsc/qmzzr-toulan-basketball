using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace KunBounce
{
    internal static class ResponsivenessTests
    {
        private sealed class SlowOutput : IAudioOutput
        {
            internal readonly ManualResetEvent Entered = new ManualResetEvent(false);
            internal readonly ManualResetEvent Release = new ManualResetEvent(false);
            internal readonly ManualResetEvent Played = new ManualResetEvent(false);
            internal readonly List<int> Markers = new List<int>();
            internal int OwnerThread, PrepareThread, PlayThread, StopThread;
            internal bool Fail;
            private byte[] samples;
            public void Prepare(byte[] wave)
            {
                PrepareThread = Thread.CurrentThread.ManagedThreadId;
                Entered.Set();
                if (!Release.WaitOne(3000)) throw new TimeoutException("Simulated slow audio device");
                if (Fail) { Fail = false; throw new InvalidOperationException("Simulated device failure"); }
                samples = wave;
            }
            public void Play()
            {
                PlayThread = Thread.CurrentThread.ManagedThreadId;
                lock (Markers) Markers.Add(samples[0]);
                Played.Set();
            }
            public void Stop() { StopThread = Thread.CurrentThread.ManagedThreadId; }
            public void Dispose() { Stop(); }
            internal int Count { get { lock (Markers) return Markers.Count; } }
            internal void CloseHandles() { Entered.Dispose(); Release.Dispose(); Played.Dispose(); }
        }
        private static void Finish(AudioOutput output, SlowOutput device)
        {
            output.Dispose(); device.Release.Set();
            Tests.Assert(output.WaitForExit(2000), "Audio worker did not exit");
            device.CloseHandles();
        }
        private static BallPhysics World(double scale)
        {
            return new BallPhysics { Bounds = new RectangleF(0, 0, (float)(1920 * scale), (float)(1080 * scale)), Scale = scale, Radius = 36 * scale };
        }
        internal static void Run(Action<string, Action> check)
        {
            check("Character-top resting contacts roll free at all tested scales", delegate
            {
                foreach (double scale in new double[] { .75, 1, 2 })
                {
                    BallPhysics ball = World(scale);
                    ball.Obstacle = new RectangleF((float)(900 * scale), (float)(600 * scale), (float)(140 * scale), (float)(202 * scale));
                    ball.Reset(970 * scale, 564 * scale); ball.Launch(PointF.Empty);
                    for (int frame = 0; frame < 240; frame++) ball.Step(1.0 / 120);
                    Tests.Assert(ball.Y > 620 * scale && Math.Abs(ball.X - 970 * scale) > 60 * scale, "Ball remains balanced on character");
                }
            });
            check("Exact rim and backboard-top balance no longer traps basketball", delegate
            {
                foreach (double scale in new double[] { .75, 1, 2 })
                {
                    HoopTarget hoop = new HoopTarget { Origin = new PointF((float)(600 * scale), (float)(180 * scale)), Scale = scale };
                    foreach (double startX in new double[] { hoop.Left, hoop.Right, hoop.Board.Left + hoop.Board.Width / 2 })
                    {
                        BallPhysics ball = World(scale); ball.Hoop = hoop;
                        double top = startX > hoop.Right ? hoop.Board.Top - ball.Radius : hoop.RimY - ball.Radius - hoop.RimRadius;
                        ball.Reset(startX, top); ball.Launch(PointF.Empty);
                        for (int frame = 0; frame < 360; frame++) ball.Step(1.0 / 120);
                        Tests.Assert(ball.Y > top + 80 * scale, "Ball remains balanced on hoop hardware");
                    }
                }
            });
            check("Contact release leaves floor sleep and free-flight apex unchanged", delegate
            {
                BallPhysics floor = World(1); floor.Reset(500, 1044); floor.Launch(PointF.Empty);
                for (int frame = 0; frame < 120; frame++) floor.Step(1.0 / 120);
                Tests.Assert(floor.Sleeping && floor.X == 500, "Floor ball nudged");
                BallPhysics air = World(1); air.Reset(500, 200); air.Launch(new PointF(0, -100));
                for (int frame = 0; frame < 120; frame++) air.Step(1.0 / 120);
                Tests.Assert(air.X == 500 && air.VelocityX == 0, "Free flight received contact assist");
            });
            check("Normal fast contacts do not receive artificial release impulses", delegate
            {
                BallPhysics ball = World(1); ball.Obstacle = new RectangleF(900, 400, 140, 202);
                ball.Reset(800, 450); ball.Launch(new PointF(1600, 0));
                for (int frame = 0; frame < 24; frame++) ball.Step(1.0 / 120);
                Tests.Assert(ball.VelocityX < -800 && ball.VelocityY > 200, "Normal bounce changed into rescue impulse");
            });
            check("Slow sound loading cannot block collision physics, stop or voice requests", delegate
            {
                SlowOutput device = new SlowOutput { OwnerThread = Thread.CurrentThread.ManagedThreadId };
                Sound sound = new Sound(device);
                try
                {
                    Stopwatch clock = Stopwatch.StartNew();
                    sound.Bounce(1, 500, 30);
                    Tests.Assert(clock.ElapsedMilliseconds < 200, "Bounce waited for audio load");
                    Tests.Assert(device.Entered.WaitOne(1000), "Worker did not start");
                    BallPhysics ball = World(1); ball.WallImpact = delegate(double strength) { sound.Bounce(2, strength, 30); };
                    ball.Reset(500, 1000); ball.Launch(new PointF(1500, 1000));
                    clock.Restart();
                    for (int frame = 0; frame < 240; frame++) ball.Step(1.0 / 120);
                    Tests.Assert(clock.ElapsedMilliseconds < 200 && ball.X != 500, "Physics waited for slow audio");
                    Tests.Assert(sound.Voice("practice", 10, 30, false), "Voice could not replace pending bounce");
                    Tests.Assert(!sound.Ready(10000), "Slow-loading voice became prematurely available");
                    clock.Restart(); sound.Stop();
                    Tests.Assert(clock.ElapsedMilliseconds < 200 && sound.Ready(10000), "Stop blocked or retained voice gate");
                    sound.Dispose(); device.Release.Set();
                    Tests.Assert(sound.WaitForExit(2000) && device.Count == 0, "Canceled load played stale speech");
                    Tests.Assert(device.PrepareThread != device.OwnerThread && device.StopThread != device.OwnerThread, "Audio device touched UI thread");
                }
                finally { sound.Dispose(); device.Release.Set(); sound.WaitForExit(2000); device.CloseHandles(); }
            });
            check("One voice completes naturally, rejects bounces and never auto-repeats", delegate
            {
                SlowOutput device = new SlowOutput { OwnerThread = Thread.CurrentThread.ManagedThreadId };
                AudioOutput output = new AudioOutput(device); device.Release.Set();
                try
                {
                    Tests.Assert(output.Submit(delegate { return new byte[] { 1 }; }, .3, true, false), "Voice rejected");
                    Tests.Assert(device.Played.WaitOne(1000), "Voice not started");
                    Tests.Assert(output.VoiceBusy && !output.Submit(delegate { return new byte[] { 2 }; }, .1, false, false), "Bounce interrupted voice");
                    Thread.Sleep(350);
                    Tests.Assert(!output.VoiceBusy && device.Count == 1, "Voice repeated or never completed");
                    Tests.Assert(device.PlayThread != device.OwnerThread, "Playback runs on UI thread");
                }
                finally { Finish(output, device); }
            });
            check("Rapid previews keep only newest pending clip and cancel stale loads", delegate
            {
                SlowOutput device = new SlowOutput(); AudioOutput output = new AudioOutput(device);
                try
                {
                    output.Submit(delegate { return new byte[] { 0 }; }, .1, true, true);
                    Tests.Assert(device.Entered.WaitOne(1000), "Load did not start");
                    for (int index = 1; index <= 100; index++)
                    {
                        byte marker = (byte)index;
                        output.Submit(delegate { return new byte[] { marker }; }, .1, true, true);
                    }
                    device.Release.Set();
                    Tests.Assert(device.Played.WaitOne(1000), "Latest preview missing");
                    Thread.Sleep(150);
                    lock (device.Markers) Tests.Assert(device.Markers.Count == 1 && device.Markers[0] == 100, "Old previews accumulated or played");
                }
                finally { Finish(output, device); }
            });
            check("Stop cancels an in-flight load and later playback still works", delegate
            {
                SlowOutput device = new SlowOutput(); AudioOutput output = new AudioOutput(device);
                try
                {
                    output.Submit(delegate { return new byte[] { 1 }; }, .1, true, false);
                    Tests.Assert(device.Entered.WaitOne(1000), "Load did not start");
                    Stopwatch clock = Stopwatch.StartNew(); output.Stop();
                    Tests.Assert(clock.ElapsedMilliseconds < 200 && !output.VoiceBusy, "Stop waited for driver");
                    output.Submit(delegate { return new byte[] { 2 }; }, .1, true, false);
                    device.Release.Set();
                    Tests.Assert(device.Played.WaitOne(1000), "Restart failed");
                    lock (device.Markers) Tests.Assert(device.Markers.Count == 1 && device.Markers[0] == 2, "Stopped clip resumed");
                }
                finally { Finish(output, device); }
            });
            check("Audio device failure releases busy state and next request recovers", delegate
            {
                SlowOutput device = new SlowOutput { Fail = true }; AudioOutput output = new AudioOutput(device); device.Release.Set();
                try
                {
                    output.Submit(delegate { return new byte[] { 1 }; }, .1, true, false);
                    Stopwatch clock = Stopwatch.StartNew();
                    while (output.VoiceBusy && clock.ElapsedMilliseconds < 1000) Thread.Sleep(5);
                    Tests.Assert(!output.VoiceBusy && output.LastError.Contains("Simulated"), "Device failure held voice gate");
                    output.Submit(delegate { return new byte[] { 2 }; }, .1, true, false);
                    Tests.Assert(device.Played.WaitOne(1000) && device.Count == 1, "Audio did not recover");
                }
                finally { Finish(output, device); }
            });
            check("Exit does not wait for a blocked audio device", delegate
            {
                SlowOutput device = new SlowOutput(); AudioOutput output = new AudioOutput(device);
                try
                {
                    output.Submit(delegate { return new byte[] { 1 }; }, .1, true, false);
                    Tests.Assert(device.Entered.WaitOne(1000), "Load did not start");
                    Stopwatch clock = Stopwatch.StartNew(); output.Dispose();
                    Tests.Assert(clock.ElapsedMilliseconds < 200, "Exit waited for driver");
                    device.Release.Set();
                    Tests.Assert(output.WaitForExit(2000) && device.Count == 0, "Disposed worker played or leaked");
                }
                finally { Finish(output, device); }
            });
        }
    }
}
