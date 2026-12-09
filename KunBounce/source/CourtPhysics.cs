using System;
using System.Drawing;

namespace KunBounce
{
    internal sealed class ShotTracker
    {
        internal int Attempts, Makes, Streak, Best, ConsecutiveMisses;
        internal bool Active, TouchedHardware;
        private bool above;
        internal Action<bool> Scored;
        internal Action Missed;
        internal void Begin(double centerY, double radius, double rimY)
        {
            Miss(); Attempts++; Active = true; TouchedHardware = false;
            above = centerY + radius < rimY;
        }
        internal void Observe(PointF previous, PointF current, double radius, HoopTarget hoop)
        {
            if (!Active || !hoop.Enabled) return;
            if (current.Y + radius < hoop.RimY) above = true;
            if (!above || previous.Y >= hoop.RimY || current.Y < hoop.RimY || current.Y <= previous.Y) return;
            double fraction = (hoop.RimY - previous.Y) / (current.Y - previous.Y);
            double crossing = previous.X + (current.X - previous.X) * fraction;
            double clearance = radius + hoop.RimRadius;
            if (crossing < hoop.Left + clearance || crossing > hoop.Right - clearance) return;
            Active = false; Makes++; Streak++; Best = Math.Max(Best, Streak); ConsecutiveMisses = 0;
            if (Scored != null) Scored(!TouchedHardware);
        }
        internal void Miss()
        {
            if (!Active) return;
            Active = false; Streak = 0; ConsecutiveMisses++;
            if (Missed != null) Missed();
        }
        internal void Cancel()
        {
            if (Active) { Active = false; Attempts--; }
        }
        internal void Clear()
        {
            Active = false; Attempts = Makes = Streak = Best = ConsecutiveMisses = 0;
        }
    }

    internal sealed class HoopTarget
    {
        internal bool Enabled = true;
        internal PointF Origin;
        internal double Scale = 1;
        internal double Left { get { return Origin.X + 60 * Scale; } }
        internal double Right { get { return Origin.X + 240 * Scale; } }
        internal double RimY { get { return Origin.Y + 155 * Scale; } }
        internal double RimRadius { get { return 5 * Scale; } }
        internal RectangleF Board { get { return new RectangleF((float)(Origin.X + 244 * Scale), (float)(Origin.Y + 35 * Scale), (float)(12 * Scale), (float)(130 * Scale)); } }
        internal Action<double> Impact;
        internal double RestingDirection(BallPhysics ball)
        {
            if (ball.NearRectangle(Board)) return ball.X < Board.Left + Board.Width / 2 ? -1 : 1;
            double clearance = ball.Radius + RimRadius + 2 * Scale;
            if (Math.Pow(ball.X - Left, 2) + Math.Pow(ball.Y - RimY, 2) <= clearance * clearance)
                return ball.X <= Left ? -1 : 1;
            if (Math.Pow(ball.X - Right, 2) + Math.Pow(ball.Y - RimY, 2) <= clearance * clearance)
                return -1;
            return 0;
        }
        internal bool Resolve(BallPhysics ball)
        {
            if (!Enabled) return false;
            RectangleF board = Board;
            double nearestX = Math.Max(board.Left, Math.Min(board.Right, ball.X));
            double nearestY = Math.Max(board.Top, Math.Min(board.Bottom, ball.Y));
            bool touched;
            if (board.Contains(ball.Center))
            {
                double strength = Math.Abs(ball.VelocityX) / Scale;
                ball.X = ball.VelocityX >= 0 ? board.Left - ball.Radius - .05 : board.Right + ball.Radius + .05;
                ball.VelocityX *= -.72;
                if (strength >= 80 && Impact != null) Impact(strength);
                touched = true;
            }
            else touched = ResolveCircle(ball, nearestX, nearestY, 0);
            touched = ResolveCircle(ball, Left, RimY, RimRadius) || touched;
            touched = ResolveCircle(ball, Right, RimY, RimRadius) || touched;
            ball.Clamp();
            return touched;
        }
        private bool ResolveCircle(BallPhysics ball, double centerX, double centerY, double radius)
        {
            double horizontal = ball.X - centerX, vertical = ball.Y - centerY;
            double distance = Math.Sqrt(horizontal * horizontal + vertical * vertical);
            double minimum = ball.Radius + radius;
            if (distance >= minimum) return false;
            if (distance < .0001) { horizontal = ball.VelocityX > 0 ? -1 : 1; vertical = 0; distance = 1; }
            double normalX = horizontal / distance, normalY = vertical / distance;
            double penetration = minimum - distance + .05;
            ball.X += normalX * penetration; ball.Y += normalY * penetration;
            double inward = ball.VelocityX * normalX + ball.VelocityY * normalY;
            if (inward < 0)
            {
                ball.VelocityX -= 1.72 * inward * normalX;
                ball.VelocityY -= 1.72 * inward * normalY;
                if (-inward >= 80 * Scale && Impact != null) Impact(-inward / Scale);
            }
            return true;
        }
    }
}
