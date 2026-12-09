using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KunBounce
{
    internal static class CourtArt
    {
        internal static Bitmap Handle(float scale)
        {
            Bitmap bitmap = new Bitmap((int)(276 * scale), (int)(28 * scale), PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                Art.Prepare(graphics); graphics.ScaleTransform(scale, scale);
                Art.Box(graphics, Art.Ink, 1, 1, 274, 26, 13);
                Art.Text(graphics, "⠿  拖动摆篮筐   ·   右键更多玩法", 13, 5, 11, Color.White, true);
            }
            return bitmap;
        }
        internal static Bitmap Hoop(float scale, ShotTracker shots, bool compact, double animation, string badge)
        {
            Bitmap bitmap = new Bitmap((int)(300 * scale), (int)(290 * scale), PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                Art.Prepare(graphics); graphics.ScaleTransform(scale, scale);
                Art.Box(graphics, Color.White, 244, 35, 12, 130, 5);
                using (Pen border = new Pen(Art.Ink, 3))
                using (GraphicsPath board = Art.Round(new RectangleF(244, 35, 12, 130), 5)) graphics.DrawPath(border, board);
                Art.Box(graphics, Art.Purple, 247, 63, 6, 53, 2);
                using (Pen support = new Pen(Art.Ink, 5)) graphics.DrawLine(support, 240, 155, 250, 155);
                float swing = (float)(Math.Sin(animation * 28) * animation * 8);
                using (Pen outline = new Pen(Color.FromArgb(170, 37, 32, 54), 3))
                using (Pen net = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f))
                {
                    for (int strand = 0; strand <= 6; strand++)
                    {
                        float top = 60 + strand * 30;
                        float bottom = 98 + strand * 17 + swing;
                        graphics.DrawLine(outline, top, 159, bottom, 216); graphics.DrawLine(net, top, 159, bottom, 216);
                    }
                    for (int row = 1; row <= 3; row++)
                    {
                        float inset = row * 12.6f;
                        graphics.DrawLine(outline, 60 + inset + swing * row / 3, 159 + row * 19, 240 - inset + swing * row / 3, 159 + row * 19);
                        graphics.DrawLine(net, 60 + inset + swing * row / 3, 159 + row * 19, 240 - inset + swing * row / 3, 159 + row * 19);
                    }
                }
                using (Pen rimBorder = new Pen(Art.Ink, 10)) graphics.DrawEllipse(rimBorder, 60, 151, 180, 8);
                using (Pen rim = new Pen(Color.FromArgb(255, 133, 60), 6)) graphics.DrawEllipse(rim, 60, 151, 180, 8);
                string score = compact ? "进球 " + shots.Makes : "投 " + shots.Attempts + "  /  进 " + shots.Makes + "   ·   连中 " + shots.Streak;
                Art.Box(graphics, Art.Ink, compact ? 96 : 23, 236, compact ? 108 : 254, 30, 15);
                using (Font font = Art.Font(12, FontStyle.Bold))
                using (Brush brush = new SolidBrush(Color.White))
                using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString(score, font, brush, new RectangleF(23, 236, 254, 30), format);
                if (!compact) Art.Text(graphics, "仅落地前入筐计分  ·  本次最高 " + shots.Best, 48, 272, 10, Art.Muted, false);
                if (!string.IsNullOrEmpty(badge))
                {
                    Art.Box(graphics, Color.FromArgb(255, 230, 127), 55, 78, 180, 44, 18);
                    using (Font font = Art.Font(18, FontStyle.Bold))
                    using (Brush brush = new SolidBrush(Art.Ink))
                    using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        graphics.DrawString(badge, font, brush, new RectangleF(55, 78, 180, 44), format);
                }
            }
            return bitmap;
        }
        internal static Bitmap Celebrate(float scale, double time, bool reduced, bool talent)
        {
            Bitmap bitmap = new Bitmap((int)(180 * scale), (int)(230 * scale), PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            using (Bitmap character = Art.Character(scale, 0, time, true))
            {
                Art.Prepare(graphics);
                graphics.TranslateTransform(90 * scale, 220 * scale);
                if (!reduced) graphics.RotateTransform((float)(Math.Sin(time * 12) * (talent ? 8 : 5)));
                graphics.DrawImage(character, -82 * scale, (-205 - (reduced ? 0 : (float)Math.Abs(Math.Sin(time * 10)) * 8)) * scale, 164 * scale, 209 * scale);
                graphics.ResetTransform(); graphics.ScaleTransform(scale, scale);
                Decoration(graphics, 17, 32, 12, talent, Art.Purple);
                Decoration(graphics, 160, 65, 10, talent, Color.FromArgb(244, 162, 37));
            }
            return bitmap;
        }
        private static void Decoration(Graphics graphics, float centerX, float centerY, float radius, bool note, Color color)
        {
            using (Brush brush = new SolidBrush(color))
            using (Pen pen = new Pen(color, 3))
            {
                if (note)
                {
                    graphics.FillEllipse(brush, centerX - radius, centerY + radius / 3, radius, radius * .65f);
                    graphics.DrawLine(pen, centerX, centerY + radius / 2, centerX, centerY - radius);
                    graphics.DrawLine(pen, centerX, centerY - radius, centerX + radius * .7f, centerY - radius * .5f);
                }
                else
                {
                    PointF[] points = new PointF[10];
                    for (int index = 0; index < points.Length; index++)
                    {
                        double angle = -Math.PI / 2 + index * Math.PI / 5;
                        double length = index % 2 == 0 ? radius : radius * .42;
                        points[index] = new PointF(centerX + (float)(Math.Cos(angle) * length), centerY + (float)(Math.Sin(angle) * length));
                    }
                    graphics.FillPolygon(brush, points);
                }
            }
        }
    }
}
