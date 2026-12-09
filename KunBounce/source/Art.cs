using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KunBounce
{
    internal static class Art
    {
        internal static readonly Color Ink = Color.FromArgb(37, 32, 54);
        internal static readonly Color Purple = Color.FromArgb(114, 80, 227);
        internal static readonly Color Paper = Color.FromArgb(250, 248, 244);
        internal static readonly Color Muted = Color.FromArgb(126, 119, 140);
        internal static Font Font(float size, FontStyle style) { return new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Pixel); }
        internal static void Prepare(Graphics graphics)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        }
        internal static GraphicsPath Round(RectangleF box, float radius)
        {
            GraphicsPath path = new GraphicsPath(); float diameter = radius * 2;
            path.AddArc(box.Left, box.Top, diameter, diameter, 180, 90);
            path.AddArc(box.Right - diameter, box.Top, diameter, diameter, 270, 90);
            path.AddArc(box.Right - diameter, box.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(box.Left, box.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure(); return path;
        }
        internal static void Box(Graphics graphics, Color color, float x, float y, float width, float height, float radius)
        {
            using (GraphicsPath path = Round(new RectangleF(x, y, width, height), radius))
            using (Brush brush = new SolidBrush(color)) graphics.FillPath(brush, path);
        }
        internal static void Text(Graphics graphics, string text, float x, float y, float size, Color color, bool bold)
        {
            using (Font font = Font(size, bold ? FontStyle.Bold : FontStyle.Regular))
            using (Brush brush = new SolidBrush(color)) graphics.DrawString(text, font, brush, x, y);
        }
        internal static Bitmap Ball(float scale, double charge, double angle, bool reduced, double stretch)
        {
            Bitmap bitmap = new Bitmap((int)Math.Ceiling(128 * scale), (int)Math.Ceiling(128 * scale), PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                Prepare(graphics); graphics.ScaleTransform(scale, scale); graphics.TranslateTransform(64, 64);
                float squash = reduced ? (float)(charge * .1) : (float)charge;
                graphics.ScaleTransform(1 + .28f * squash, (1 - .38f * squash) * (float)(reduced ? 1 : stretch));
                using (GraphicsPath circle = new GraphicsPath())
                {
                    circle.AddEllipse(-36, -36, 72, 72);
                    using (PathGradientBrush fill = new PathGradientBrush(circle))
                    {
                        fill.CenterPoint = new PointF(-12, -16); fill.CenterColor = Color.FromArgb(255, 173, 83);
                        fill.SurroundColors = new Color[] { Color.FromArgb(230, 117, 52) };
                        graphics.FillPath(fill, circle);
                    }
                    using (Pen outline = new Pen(Ink, 4.5f)) graphics.DrawPath(outline, circle);
                    GraphicsState state = graphics.Save(); graphics.SetClip(circle); graphics.RotateTransform((float)(angle % 360));
                    using (Pen seam = new Pen(Ink, 3.5f))
                    {
                        graphics.DrawLine(seam, -36, 0, 36, 0); graphics.DrawLine(seam, 0, -36, 0, 36);
                        graphics.DrawBezier(seam, -30, -32, -10, -15, -10, 15, -30, 32);
                        graphics.DrawBezier(seam, 30, -32, 10, -15, 10, 15, 30, 32);
                    }
                    graphics.Restore(state);
                }
                using (Pen highlight = new Pen(Color.FromArgb(160, 255, 239, 190), 3)) graphics.DrawArc(highlight, -29, -29, 58, 58, 205, 45);
            }
            return bitmap;
        }
        internal static Bitmap Character(float scale, int mood, double clock, bool reduced)
        {
            return SpriteAssets.Draw(scale, mood, clock, reduced);
        }
        internal static Bitmap Bubble(float scale, string text)
        {
            Bitmap bitmap = new Bitmap((int)(280 * scale), (int)(65 * scale), PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                Prepare(graphics); graphics.ScaleTransform(scale, scale);
                Box(graphics, Color.FromArgb(255, 248, 230), 3, 3, 274, 49, 17);
                using (GraphicsPath border = Round(new RectangleF(3, 3, 274, 49), 17))
                using (Pen pen = new Pen(Ink, 2)) graphics.DrawPath(pen, border);
                using (Brush brush = new SolidBrush(Color.FromArgb(255, 248, 230)))
                    graphics.FillPolygon(brush, new PointF[] { new PointF(138, 50), new PointF(149, 62), new PointF(157, 50) });
                using (Font font = Font(14, FontStyle.Bold))
                using (Brush brush = new SolidBrush(Ink))
                using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    graphics.DrawString(text, font, brush, new RectangleF(9, 3, 262, 47), format);
            }
            return bitmap;
        }
        internal static Icon MakeIcon()
        {
            using (Bitmap large = Ball(1, 0, 0, true, 1))
            using (Bitmap icon = new Bitmap(32, 32))
            {
                using (Graphics graphics = Graphics.FromImage(icon))
                { Prepare(graphics); graphics.DrawImage(large, new Rectangle(0, 0, 32, 32), new Rectangle(26, 26, 76, 76), GraphicsUnit.Pixel); }
                IntPtr handle = icon.GetHicon();
                try { using (Icon temporary = Icon.FromHandle(handle)) return (Icon)temporary.Clone(); }
                finally { Native.DestroyIcon(handle); }
            }
        }
        internal static void Hero(Graphics graphics, int throws, int hits)
        {
            Prepare(graphics);
            Box(graphics, Color.FromArgb(255, 239, 205), 24, 22, 592, 208, 23);
            Text(graphics, "KUN BOUNCE   /   COURTSIDE CLUB", 46, 42, 11, Purple, true);
            Text(graphics, "这球，有点东西。", 44, 68, 29, Ink, true);
            Text(graphics, "桌面就是球场，坤坤是你的气氛组。", 47, 114, 14, Muted, false);
            Box(graphics, Color.White, 47, 155, 96, 36, 18);
            Text(graphics, "●  离线可玩", 60, 163, 12, Purple, true);
            Text(graphics, "进球投丢  ·  一次一段原声", 155, 164, 12, Muted, false);
            using (Bitmap character = Character(.84f, 0, 2, true)) graphics.DrawImageUnscaled(character, 440, 33);
            using (Bitmap ball = Ball(.85f, .15, -25, false, 1)) graphics.DrawImageUnscaled(ball, 367, 119);
            Text(graphics, "随手玩一下", 28, 250, 19, Ink, true);
            Text(graphics, "甩球 " + throws + "  /  碰坤坤 " + hits, 431, 255, 12, Muted, false);
            string[] titles = { "捏一捏", "投个篮", "逗坤坤" };
            string[] details = { "点按轻弹，长按蓄力", "朝篮筐上方甩，落下入筐", "砸中破防，进球打 call" };
            for (int index = 0; index < 3; index++)
            {
                int left = 24 + index * 201;
                Box(graphics, Color.White, left, 288, 190, 87, 16);
                Box(graphics, Color.FromArgb(255, 237, 214), left + 13, 302, 26, 26, 9);
                Text(graphics, (index + 1).ToString("00"), left + 17, 307, 11, Color.FromArgb(173, 93, 29), true);
                Text(graphics, titles[index], left + 48, 306, 15, Ink, true);
                Text(graphics, details[index], left + 14, 344, 11, Muted, false);
            }
        }
    }
}
