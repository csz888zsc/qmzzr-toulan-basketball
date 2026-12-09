using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Xml.Serialization;

namespace KunBounce
{
    public sealed class Preferences
    {
        public bool Muted = true;
        public bool VoiceEnabled = true;
        public bool ReducedMotion;
        public int Volume = 30;
        public float Size = 1f;
        public string ScreenName = "";
        public float CharacterX = .85f;
        public float CharacterY = 1f;
        public bool SeenWelcome;
        public bool HoopEnabled = true;
        public bool CompactScore;
        public float HoopX = .68f;
        public float HoopY = .22f;
        public int VoiceIntensity = 1;
        public bool StartupTalent = true;
        public bool ResultTalent = true;
        public List<string> DisabledVoices = new List<string>();
        public List<string> FavoriteVoices = new List<string>();

        public static Preferences Read(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    Preferences settings = (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(stream);
                    settings.Volume = Math.Max(0, Math.Min(100, settings.Volume));
                    if (float.IsNaN(settings.Size) || settings.Size < .75f || settings.Size > 1.4f) settings.Size = 1f;
                    if (float.IsNaN(settings.CharacterX) || float.IsInfinity(settings.CharacterX)) settings.CharacterX = .85f;
                    if (float.IsNaN(settings.CharacterY) || float.IsInfinity(settings.CharacterY)) settings.CharacterY = 1f;
                    settings.CharacterX = Math.Max(0, Math.Min(1, settings.CharacterX));
                    settings.CharacterY = Math.Max(0, Math.Min(1, settings.CharacterY));
                    if (float.IsNaN(settings.HoopX) || float.IsInfinity(settings.HoopX)) settings.HoopX = .68f;
                    if (float.IsNaN(settings.HoopY) || float.IsInfinity(settings.HoopY)) settings.HoopY = .22f;
                    settings.HoopX = Math.Max(0, Math.Min(1, settings.HoopX));
                    settings.HoopY = Math.Max(0, Math.Min(1, settings.HoopY));
                    settings.VoiceIntensity = Math.Max(0, Math.Min(2, settings.VoiceIntensity));
                    if (settings.DisabledVoices == null) settings.DisabledVoices = new List<string>();
                    if (settings.FavoriteVoices == null) settings.FavoriteVoices = new List<string>();
                    return settings;
                }
            }
            catch (IOException) { return new Preferences(); }
            catch (UnauthorizedAccessException) { return new Preferences(); }
            catch (InvalidOperationException) { return new Preferences(); }
        }
        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                using (FileStream stream = File.Create(temporary)) new XmlSerializer(typeof(Preferences)).Serialize(stream, this);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    internal sealed class Gesture
    {
        private struct Sample { internal PointF Position; internal double Time; }
        private readonly List<Sample> samples = new List<Sample>();
        internal bool Active, Dragging;
        internal PointF Origin, Offset;
        internal double Started;
        internal void Begin(PointF point, PointF center, double time)
        {
            Active = true; Dragging = false; Origin = point;
            Offset = new PointF(center.X - point.X, center.Y - point.Y);
            Started = time; samples.Clear(); Move(point, time, 1);
        }
        internal void Move(PointF point, double time, double scale)
        {
            if (!Active) return;
            double horizontal = point.X - Origin.X, vertical = point.Y - Origin.Y;
            if (horizontal * horizontal + vertical * vertical >= 36 * scale * scale) Dragging = true;
            samples.Add(new Sample { Position = point, Time = time });
            while (samples.Count > 1 && samples[0].Time < time - .1) samples.RemoveAt(0);
        }
        internal double Charge(double time) { return Math.Max(0, Math.Min(1, (time - Started - .18) / .72)); }
        internal PointF Release(PointF point, double time, double scale)
        {
            Move(point, time, scale);
            PointF velocity = PointF.Empty;
            if (Dragging)
            {
                if (samples.Count >= 2)
                {
                    Sample first = samples[0];
                    double elapsed = time - first.Time;
                    if (elapsed >= .008)
                    {
                        velocity = new PointF((float)((point.X - first.Position.X) / elapsed), (float)((point.Y - first.Position.Y) / elapsed));
                        double speed = Math.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y);
                        if (speed < 120 * scale) velocity = PointF.Empty;
                        else if (speed > 2400 * scale) velocity = new PointF((float)(velocity.X * 2400 * scale / speed), (float)(velocity.Y * 2400 * scale / speed));
                    }
                }
            }
            else velocity.Y = (float)(-(time - Started < .18 ? 420 : 500 + 600 * Charge(time)) * scale);
            Cancel();
            return velocity;
        }
        internal void Cancel() { Active = false; Dragging = false; samples.Clear(); }
    }

    internal sealed class BallPhysics
    {
        internal double X, Y, VelocityX, VelocityY, Radius = 36, Scale = 1, Angle;
        internal bool Sleeping;
        internal RectangleF Bounds, Obstacle;
        internal Action<double> CharacterImpact;
        internal Action<double> WallImpact;
        internal HoopTarget Hoop;
        internal ShotTracker Shots;
        private double quietTime, lastCharacterHit = -10, time;
        private bool touchingCharacter;
        private double stalledFor, stalledX, stalledY;
        internal PointF Center { get { return new PointF((float)X, (float)Y); } }
        internal void Reset(double x, double y)
        {
            X = x; Y = y; VelocityX = VelocityY = 0; Sleeping = false; quietTime = stalledFor = 0; touchingCharacter = false; lastCharacterHit = -10;
            Clamp(); SeparateCharacter(false);
        }
        internal void Launch(PointF velocity)
        {
            VelocityX = velocity.X; VelocityY = velocity.Y; Sleeping = false; quietTime = stalledFor = 0;
            SeparateCharacter(false); LimitSpeed();
        }
        internal void Clamp()
        {
            X = Math.Max(Bounds.Left + Radius, Math.Min(Bounds.Right - Radius, X));
            Y = Math.Max(Bounds.Top + Radius, Math.Min(Bounds.Bottom - Radius, Y));
        }
        private void LimitSpeed()
        {
            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            if (speed > 2400 * Scale) { VelocityX *= 2400 * Scale / speed; VelocityY *= 2400 * Scale / speed; }
        }
        internal void Step(double duration)
        {
            time += duration;
            if (double.IsNaN(X) || double.IsInfinity(X) || double.IsNaN(Y) || double.IsInfinity(Y) || double.IsNaN(VelocityX) || double.IsInfinity(VelocityX) || double.IsNaN(VelocityY) || double.IsInfinity(VelocityY))
            { Reset(Bounds.Left + Bounds.Width * .4, Bounds.Top + Bounds.Height * .5); return; }
            if (Sleeping) return;
            LimitSpeed();
            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            int steps = Math.Max(1, (int)Math.Ceiling(speed * duration / (Radius * .4)));
            steps = Math.Min(32, steps);
            double delta = duration / steps;
            for (int step = 0; step < steps; step++)
            {
                PointF previous = Center;
                VelocityY += 1600 * Scale * delta;
                LimitSpeed(); X += VelocityX * delta; Y += VelocityY * delta;
                double impact = 0;
                if (X < Bounds.Left + Radius) { X = Bounds.Left + Radius; impact = Math.Abs(VelocityX); VelocityX = Math.Abs(VelocityX) * .72; }
                if (X > Bounds.Right - Radius) { X = Bounds.Right - Radius; impact = Math.Abs(VelocityX); VelocityX = -Math.Abs(VelocityX) * .72; }
                if (Y < Bounds.Top + Radius) { Y = Bounds.Top + Radius; impact = Math.Max(impact, Math.Abs(VelocityY)); VelocityY = Math.Abs(VelocityY) * .72; }
                if (Y >= Bounds.Bottom - Radius)
                {
                    if (Shots != null) Shots.Miss();
                    Y = Bounds.Bottom - Radius;
                    impact = Math.Max(impact, Math.Abs(VelocityY));
                    VelocityY = Math.Abs(VelocityY) < 65 * Scale ? 0 : -Math.Abs(VelocityY) * .72;
                    VelocityX *= Math.Exp(-6 * delta);
                }
                if (impact >= 100 * Scale && WallImpact != null) WallImpact(impact / Scale);
                SeparateCharacter(true);
                if (Hoop != null && Hoop.Enabled)
                {
                    if (Hoop.Resolve(this) && Shots != null && Shots.Active) Shots.TouchedHardware = true;
                    if (Shots != null) Shots.Observe(previous, Center, Radius, Hoop);
                }
                VelocityX *= Math.Exp(-.16 * delta);
                Angle += VelocityX * delta / Radius * 35;
            }
            ReleaseRestingContact(duration);
            if (Y >= Bounds.Bottom - Radius - 1 && Math.Abs(VelocityX) < 20 * Scale && Math.Abs(VelocityY) < 20 * Scale)
            {
                quietTime += duration;
                if (quietTime >= .5) { Sleeping = true; VelocityX = VelocityY = 0; }
            }
            else quietTime = 0;
        }
        internal bool NearRectangle(RectangleF rectangle)
        {
            if (rectangle.IsEmpty) return false;
            double horizontal = X - Math.Max(rectangle.Left, Math.Min(rectangle.Right, X));
            double vertical = Y - Math.Max(rectangle.Top, Math.Min(rectangle.Bottom, Y));
            return horizontal * horizontal + vertical * vertical <= Math.Pow(Radius + 2 * Scale, 2);
        }
        private void ReleaseRestingContact(double duration)
        {
            double direction = 0;
            if (NearRectangle(Obstacle)) direction = X < Obstacle.Left + Obstacle.Width / 2 ? -1 : 1;
            else if (Hoop != null && Hoop.Enabled) direction = Hoop.RestingDirection(this);
            if (direction == 0 || Y >= Bounds.Bottom - Radius - 2 * Scale || Math.Abs(VelocityX) > 35 * Scale || Math.Abs(VelocityY) > 35 * Scale)
            { stalledFor = 0; return; }
            if (stalledFor == 0) { stalledX = X; stalledY = Y; }
            if (Math.Abs(X - stalledX) > 2 * Scale || Math.Abs(Y - stalledY) > 2 * Scale)
            { stalledFor = 0; return; }
            stalledFor += duration;
            if (stalledFor < .4) return;
            if (X < Bounds.Left + Radius * 2) direction = 1;
            else if (X > Bounds.Right - Radius * 2) direction = -1;
            VelocityX = direction * 160 * Scale;
            VelocityY = -100 * Scale;
            Sleeping = false; stalledFor = quietTime = 0;
        }
        internal void SeparateCharacter(bool notify)
        {
            if (Obstacle.IsEmpty) return;
            double closestX = Math.Max(Obstacle.Left, Math.Min(Obstacle.Right, X));
            double closestY = Math.Max(Obstacle.Top, Math.Min(Obstacle.Bottom, Y));
            double normalX = X - closestX, normalY = Y - closestY;
            double distance = Math.Sqrt(normalX * normalX + normalY * normalY);
            if (distance >= Radius) { touchingCharacter = false; return; }
            double penetration;
            if (distance < .001)
            {
                double left = X - Obstacle.Left, right = Obstacle.Right - X, top = Y - Obstacle.Top, bottom = Obstacle.Bottom - Y;
                double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
                normalX = nearest == left ? -1 : nearest == right ? 1 : 0;
                normalY = nearest == top && normalX == 0 ? -1 : normalX == 0 ? 1 : 0;
                penetration = Radius + nearest;
            }
            else { normalX /= distance; normalY /= distance; penetration = Radius - distance; }
            double separatedX = X + normalX * (penetration + .1), separatedY = Y + normalY * (penetration + .1);
            if (separatedX < Bounds.Left + Radius || separatedX > Bounds.Right - Radius || separatedY < Bounds.Top + Radius || separatedY > Bounds.Bottom - Radius)
            {
                PointF[] positions = new PointF[] {
                    new PointF((float)(Obstacle.Left - Radius - .1), (float)Y),
                    new PointF((float)(Obstacle.Right + Radius + .1), (float)Y),
                    new PointF((float)X, (float)(Obstacle.Top - Radius - .1)),
                    new PointF((float)X, (float)(Obstacle.Bottom + Radius + .1))
                };
                PointF[] normals = new PointF[] { new PointF(-1, 0), new PointF(1, 0), new PointF(0, -1), new PointF(0, 1) };
                double best = double.MaxValue;
                for (int index = 0; index < positions.Length; index++)
                {
                    PointF candidate = positions[index];
                    if (candidate.X < Bounds.Left + Radius || candidate.X > Bounds.Right - Radius || candidate.Y < Bounds.Top + Radius || candidate.Y > Bounds.Bottom - Radius) continue;
                    double squared = (candidate.X - X) * (candidate.X - X) + (candidate.Y - Y) * (candidate.Y - Y);
                    if (squared < best)
                    {
                        best = squared; separatedX = candidate.X; separatedY = candidate.Y;
                        normalX = normals[index].X; normalY = normals[index].Y;
                    }
                }
            }
            X = separatedX; Y = separatedY;
            double inward = VelocityX * normalX + VelocityY * normalY;
            if (notify && inward < 0)
            {
                VelocityX -= 1.6 * inward * normalX; VelocityY -= 1.6 * inward * normalY;
                if (!touchingCharacter && -inward >= 100 * Scale && time - lastCharacterHit >= .3)
                {
                    lastCharacterHit = time;
                    if (CharacterImpact != null) CharacterImpact(-inward / Scale);
                }
            }
            touchingCharacter = true;
            Clamp();
        }
    }
}
