using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace PurpleMemoryCleaner
{
    public static class IconGenerator
    {
        public static void GenerateIcon(string outputPath)
        {
            int[] sizes = new[] { 16, 32, 48, 64, 128, 256 };
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);

            bw.Write((ushort)0); // Reserved
            bw.Write((ushort)1); // ICO type
            bw.Write((ushort)sizes.Length);

            var pngStreams = new MemoryStream[sizes.Length];
            for (int i = 0; i < sizes.Length; i++)
            {
                using var bmp = RenderIconBitmap(sizes[i]);
                pngStreams[i] = new MemoryStream();
                bmp.Save(pngStreams[i], ImageFormat.Png);
            }

            int offset = 6 + (sizes.Length * 16);
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s)); // Width
                bw.Write((byte)(s >= 256 ? 0 : s)); // Height
                bw.Write((byte)0); // Color count
                bw.Write((byte)0); // Reserved
                bw.Write((ushort)1); // Color planes
                bw.Write((ushort)32); // Bits per pixel
                bw.Write((uint)pngStreams[i].Length); // Resource size
                bw.Write((uint)offset); // Offset
                offset += (int)pngStreams[i].Length;
            }

            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write(pngStreams[i].ToArray());
                pngStreams[i].Dispose();
            }

            File.WriteAllBytes(outputPath, ms.ToArray());
        }

        public static Bitmap RenderIconBitmap(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float center = size / 2f;
            float radius = size * 0.40f;

            // Outer ethereal glow
            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(center - radius * 1.18f, center - radius * 1.18f, radius * 2.36f, radius * 2.36f);
                using var glowBrush = new PathGradientBrush(glowPath);
                glowBrush.CenterColor = Color.FromArgb(200, 157, 78, 221);
                glowBrush.SurroundColors = new[] { Color.FromArgb(0, 10, 2, 24) };
                g.FillPath(glowBrush, glowPath);
            }

            // Core sphere
            using (var corePath = new GraphicsPath())
            {
                corePath.AddEllipse(center - radius, center - radius, radius * 2f, radius * 2f);
                using var coreBrush = new LinearGradientBrush(
                    new PointF(center - radius, center - radius),
                    new PointF(center + radius, center + radius),
                    Color.FromArgb(255, 230, 190, 255),
                    Color.FromArgb(255, 45, 5, 80));
                g.FillPath(coreBrush, corePath);
            }

            // Glowing orbital ring
            using (var ringPen = new Pen(Color.FromArgb(240, 216, 180, 254), Math.Max(1f, size * 0.06f)))
            {
                g.DrawEllipse(ringPen, center - radius * 0.78f, center - radius * 0.78f, radius * 1.56f, radius * 1.56f);
            }

            // Inner quantum crystal
            float dSize = radius * 0.52f;
            PointF[] diamond = new[]
            {
                new PointF(center, center - dSize),
                new PointF(center + dSize, center),
                new PointF(center, center + dSize),
                new PointF(center - dSize, center)
            };
            using (var diamondBrush = new LinearGradientBrush(
                new PointF(center, center - dSize),
                new PointF(center, center + dSize),
                Color.FromArgb(255, 255, 255, 255),
                Color.FromArgb(255, 168, 85, 247)))
            {
                g.FillPolygon(diamondBrush, diamond);
            }

            // Center sparkle
            float sp = Math.Max(1.5f, size * 0.1f);
            using (var sparkleBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(sparkleBrush, center - sp, center - sp, sp * 2, sp * 2);
            }

            return bmp;
        }
    }
}
