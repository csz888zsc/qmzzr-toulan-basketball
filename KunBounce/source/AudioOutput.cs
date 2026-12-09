using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Threading;

namespace KunBounce
{
    internal interface IAudioOutput : IDisposable
    {
        void Prepare(byte[] wave);
        void Play();
        void Stop();
    }

    internal sealed class PlayerOutput : IAudioOutput
    {
        private SoundPlayer player;
        private MemoryStream data;
        public void Prepare(byte[] wave)
        {
            Stop();
            data = new MemoryStream(wave);
            player = new SoundPlayer(data);
            player.Load();
        }
        public void Play() { if (player != null) player.Play(); }
        public void Stop()
        {
            try { if (player != null) { player.Stop(); player.Dispose(); } }
            finally
            {
                player = null;
                if (data != null) { data.Dispose(); data = null; }
            }
        }
        public void Dispose() { Stop(); }
    }

    internal sealed class AudioOutput : IDisposable
    {
        private sealed class Request
        {
            internal Func<byte[]> Samples;
            internal double Duration;
            internal int Version;
        }
        private readonly object sync = new object();
        private readonly AutoResetEvent changed = new AutoResetEvent(false);
        private readonly IAudioOutput output;
        private readonly Thread worker;
        private Request pending;
        private int version;
        private bool disposed, voiceBusy;
        private string lastError = "";
        internal bool VoiceBusy { get { lock (sync) return voiceBusy; } }
        internal string LastError { get { lock (sync) return lastError; } }
        internal AudioOutput(IAudioOutput device)
        {
            output = device;
            worker = new Thread(Run) { IsBackground = true, Name = "KunBounce audio" };
            worker.Start();
        }
        internal bool Submit(Func<byte[]> samples, double duration, bool voice, bool replace)
        {
            lock (sync)
            {
                if (disposed || (voiceBusy && !replace)) return false;
                pending = new Request { Samples = samples, Duration = duration, Version = ++version };
                voiceBusy = voice;
                changed.Set();
                return true;
            }
        }
        internal void Stop()
        {
            lock (sync)
            {
                if (disposed) return;
                pending = null; version++; voiceBusy = false;
                changed.Set();
            }
        }
        private bool Current(Request request)
        {
            lock (sync) return !disposed && version == request.Version;
        }
        private void StopDevice()
        {
            try { output.Stop(); }
            catch (Exception error) { lock (sync) lastError = error.Message; }
        }
        private void Run()
        {
            try
            {
                while (true)
                {
                    lock (sync) if (disposed) return;
                    changed.WaitOne();
                    Request request;
                    lock (sync)
                    {
                        if (disposed) return;
                        request = pending; pending = null;
                        changed.Reset();
                    }
                    if (request == null) { StopDevice(); continue; }
                    try
                    {
                        byte[] samples = request.Samples();
                        if (!Current(request)) continue;
                        output.Prepare(samples);
                        if (!Current(request)) { StopDevice(); continue; }
                        output.Play();
                        Stopwatch playing = Stopwatch.StartNew();
                        while (Current(request) && playing.Elapsed.TotalSeconds < request.Duration)
                        {
                            int remaining = Math.Max(1, (int)Math.Ceiling((request.Duration - playing.Elapsed.TotalSeconds) * 1000));
                            if (changed.WaitOne(remaining) && !Current(request))
                            {
                                lock (sync) if (!disposed) changed.Set();
                                break;
                            }
                        }
                        if (!Current(request)) StopDevice();
                    }
                    catch (Exception error)
                    {
                        lock (sync) lastError = error.Message;
                        StopDevice();
                    }
                    finally
                    {
                        lock (sync) if (version == request.Version) voiceBusy = false;
                    }
                }
            }
            finally
            {
                try { output.Dispose(); }
                catch (Exception error) { lock (sync) lastError = error.Message; }
                changed.Dispose();
            }
        }
        internal bool WaitForExit(int milliseconds) { return worker.Join(milliseconds); }
        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true; pending = null; voiceBusy = false; version++;
                changed.Set();
            }
        }
    }
}
