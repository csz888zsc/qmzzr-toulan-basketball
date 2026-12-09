using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace KunBounce
{
    internal static class SpriteAssets
    {
        private static readonly Bitmap sheet;
        private static readonly Rectangle crop;
        private static readonly int cellWidth, cellHeight;
        internal static bool Loaded { get { return sheet != null; } }
        static SpriteAssets()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("art.chicken.png"))
            {
                if (stream == null) throw new InvalidDataException("程序缺少角色素材，请重新构建完整版本。");
                using (Bitmap source = new Bitmap(stream))
                {
                    sheet = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
                    using (Graphics graphics = Graphics.FromImage(sheet)) graphics.DrawImageUnscaled(source, 0, 0);
                }
            }
            cellWidth = sheet.Width / 2; cellHeight = sheet.Height / 2;
            int left = cellWidth, top = cellHeight, right = 0, bottom = 0;
            BitmapData pixels = sheet.LockBits(new Rectangle(0, 0, sheet.Width, sheet.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[sheet.Width * 4];
                for (int vertical = 0; vertical < cellHeight * 2; vertical++)
                {
                    Marshal.Copy(IntPtr.Add(pixels.Scan0, vertical * pixels.Stride), row, 0, row.Length);
                    for (int horizontal = 0; horizontal < cellWidth * 2; horizontal++)
                    {
                        if (row[horizontal * 4 + 3] < 24) continue;
                        int localX = horizontal % cellWidth, localY = vertical % cellHeight;
                        left = Math.Min(left, localX); top = Math.Min(top, localY);
                        right = Math.Max(right, localX); bottom = Math.Max(bottom, localY);
                    }
                }
            }
            finally { sheet.UnlockBits(pixels); }
            if (right <= left || bottom <= top) throw new InvalidDataException("角色图片没有可见内容。");
            crop = Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }
        internal static Bitmap Draw(float scale, int mood, double clock, bool reduced)
        {
            Bitmap result = new Bitmap((int)Math.Ceiling(180 * scale), (int)Math.Ceiling(230 * scale), PixelFormat.Format32bppPArgb);
            int frame = Math.Max(0, Math.Min(3, mood));
            Rectangle source = new Rectangle(crop.X + (frame % 2) * cellWidth, crop.Y + (frame / 2) * cellHeight, crop.Width, crop.Height);
            float ratio = Math.Min(164f / crop.Width, 211f / crop.Height);
            float width = crop.Width * ratio, height = crop.Height * ratio;
            using (Graphics graphics = Graphics.FromImage(result))
            using (ImageAttributes attributes = new ImageAttributes())
            {
                Art.Prepare(graphics); graphics.ScaleTransform(scale, scale);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                float shake = frame >= 2 && !reduced ? (float)(Math.Sin(clock * 32) * 2.5) : 0;
                Rectangle target = new Rectangle((int)((180 - width) / 2 + shake), (int)(219 - height), (int)width, (int)height);
                lock (sheet) graphics.DrawImage(sheet, target, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }
    }
}
