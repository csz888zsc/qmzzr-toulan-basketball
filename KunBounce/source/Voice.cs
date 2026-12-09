using System;
using System.IO;
using System.Text;

namespace KunBounce
{
    internal sealed class VoiceGate
    {
        internal double PlayingUntil, NextAllowed;
        internal double Cooldown = 3.5;
        internal bool Ready(double now) { return now >= PlayingUntil && now >= NextAllowed; }
        internal bool TryStart(double now, double duration, bool preview)
        {
            if (!preview && (now < PlayingUntil || now < NextAllowed)) return false;
            PlayingUntil = now + duration;
            NextAllowed = now + Math.Max(Cooldown, duration + .35);
            return true;
        }
        internal void Stop() { PlayingUntil = NextAllowed = 0; }
    }

    internal sealed class WavClip
    {
        internal readonly byte[] Bytes;
        internal readonly int DataOffset, DataLength;
        internal readonly double Duration;
        internal WavClip(byte[] bytes)
        {
            if (bytes.Length < 44 || bytes.Length > 5000000) throw new InvalidDataException("音频文件大小不正确。");
            Bytes = bytes;
            using (BinaryReader reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF") throw new InvalidDataException("需要 WAV 文件。");
                reader.ReadUInt32();
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE") throw new InvalidDataException("需要 WAV 文件。");
                int rate = 0, block = 0;
                bool format = false;
                while (reader.BaseStream.Position + 8 <= bytes.Length)
                {
                    string id = Encoding.ASCII.GetString(reader.ReadBytes(4));
                    uint length = reader.ReadUInt32(); long start = reader.BaseStream.Position;
                    if (start + length > bytes.Length) throw new InvalidDataException("音频文件不完整。");
                    if (id == "fmt ")
                    {
                        if (length < 16 || reader.ReadUInt16() != 1) throw new InvalidDataException("需要 PCM WAV。");
                        int channels = reader.ReadUInt16(); rate = reader.ReadInt32(); reader.ReadInt32();
                        block = reader.ReadUInt16(); int bits = reader.ReadUInt16();
                        if ((channels != 1 && channels != 2) || bits != 16 || rate < 8000 || rate > 48000 || block != channels * 2) throw new InvalidDataException("不支持的 WAV 格式。");
                        format = true;
                    }
                    if (id == "data") { DataOffset = (int)start; DataLength = (int)length; }
                    reader.BaseStream.Position = start + length + (length % 2);
                }
                if (!format || DataLength == 0 || DataLength % block != 0) throw new InvalidDataException("音频缺少有效采样。");
                Duration = DataLength / (double)(rate * block);
                if (Duration > 30) throw new InvalidDataException("语音请控制在 30 秒以内。");
            }
        }
        internal byte[] AtVolume(int volume)
        {
            byte[] result = (byte[])Bytes.Clone();
            double gain = Math.Max(0, Math.Min(100, volume)) / 100.0;
            for (int offset = DataOffset; offset + 1 < DataOffset + DataLength; offset += 2)
            {
                short sample = (short)(result[offset] | (result[offset + 1] << 8));
                short adjusted = (short)(sample * gain);
                result[offset] = (byte)adjusted; result[offset + 1] = (byte)(adjusted >> 8);
            }
            return result;
        }
    }
}
