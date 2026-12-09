using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;

namespace KunBounce
{
    internal sealed class Sound : IDisposable
    {
        private readonly AudioOutput output;
        private double lastPlay = -10;
        private readonly VoiceGate gate = new VoiceGate();
        private readonly Dictionary<string, WavClip> clips = new Dictionary<string, WavClip>();
        internal bool HasVoices { get { return clips.Count == VoiceCatalog.All.Length; } }
        internal double Cooldown { set { gate.Cooldown = value; } }
        internal bool Ready(double now) { return gate.Ready(now) && !output.VoiceBusy; }
        internal double Duration(string name) { WavClip clip; return clips.TryGetValue(name, out clip) ? clip.Duration : 0; }
        internal Sound() : this(new PlayerOutput()) { }
        internal Sound(IAudioOutput device)
        {
            foreach (VoiceEntry entry in VoiceCatalog.All)
            {
                string name = entry.Id;
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("audio." + name + ".wav"))
                {
                    if (resource == null) continue;
                    using (MemoryStream buffer = new MemoryStream())
                    { resource.CopyTo(buffer); clips[name] = new WavClip(buffer.ToArray()); }
                }
            }
            output = new AudioOutput(device);
        }
        internal bool Voice(string name, double now, int volume, bool preview)
        {
            WavClip clip;
            if (volume <= 0 || !clips.TryGetValue(name, out clip)) return false;
            if (!preview && output.VoiceBusy) return false;
            if (!gate.TryStart(now, clip.Duration, preview)) return false;
            if (output.Submit(delegate { return clip.AtVolume(volume); }, clip.Duration, true, preview)) return true;
            gate.Stop(); return false;
        }
        internal void Bounce(double now, double strength, int volume)
        {
            if (now < gate.PlayingUntil || output.VoiceBusy || now - lastPlay < .12 || volume == 0) return;
            lastPlay = now;
            output.Submit(delegate { return BounceWave(strength, volume); }, .1, false, false);
        }
        private static byte[] BounceWave(double strength, int volume)
        {
            const int sampleRate = 22050;
            const int count = 2205;
            using (MemoryStream data = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(data))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + count * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate); writer.Write(sampleRate * 2);
                writer.Write((short)2); writer.Write((short)16); writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(count * 2);
                double amplitude = Math.Min(1, .3 + strength / 1800) * volume / 100.0;
                for (int sample = 0; sample < count; sample++)
                {
                    double time = sample / (double)sampleRate;
                    double wave = Math.Sin(2 * Math.PI * (220 * time - 500 * time * time)) * Math.Exp(-time * 45);
                    writer.Write((short)(wave * 18000 * amplitude));
                }
                writer.Flush(); return data.ToArray();
            }
        }
        internal void Stop() { gate.Stop(); output.Stop(); }
        internal bool WaitForExit(int milliseconds) { return output.WaitForExit(milliseconds); }
        public void Dispose() { gate.Stop(); output.Dispose(); }
    }
}
