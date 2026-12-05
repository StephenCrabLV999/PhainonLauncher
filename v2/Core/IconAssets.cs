using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Phainon
{
    internal static class IconAssets
    {
        public static Bitmap Prepare(Image original, bool removeWhite)
        {
            double scale = Math.Min(1, 1024d / Math.Max(original.Width, original.Height));
            var bitmap = new Bitmap(Math.Max(1, (int)(original.Width * scale)),
                Math.Max(1, (int)(original.Height * scale)), PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(original, 0, 0, bitmap.Width, bitmap.Height);
            }
            if (removeWhite) RemoveWhiteBackground(bitmap);
            return bitmap;
        }

        private static void RemoveWhiteBackground(Bitmap bitmap)
        {
            int width = bitmap.Width, height = bitmap.Height;
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height),
                ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                var pixels = new byte[width * height * 4];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                var edge = new Queue<int>();
                var seen = new bool[width * height];
                for (int x = 0; x < width; x++)
                {
                    AddWhite(x, pixels, seen, edge);
                    AddWhite((height - 1) * width + x, pixels, seen, edge);
                }
                for (int y = 0; y < height; y++)
                {
                    AddWhite(y * width, pixels, seen, edge);
                    AddWhite(y * width + width - 1, pixels, seen, edge);
                }
                while (edge.Count > 0)
                {
                    int index = edge.Dequeue();
                    pixels[4 * index + 3] = 0;
                    if (index % width > 0) AddWhite(index - 1, pixels, seen, edge);
                    if (index % width < width - 1) AddWhite(index + 1, pixels, seen, edge);
                    if (index >= width) AddWhite(index - width, pixels, seen, edge);
                    if (index < width * (height - 1)) AddWhite(index + width, pixels, seen, edge);
                }
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            }
            finally { bitmap.UnlockBits(data); }
        }

        private static void AddWhite(int index, byte[] pixels, bool[] seen, Queue<int> edge)
        {
            if (seen[index]) return;
            seen[index] = true;
            int offset = 4 * index;
            int minimum = Math.Min(pixels[offset], Math.Min(pixels[offset + 1], pixels[offset + 2]));
            int maximum = Math.Max(pixels[offset], Math.Max(pixels[offset + 1], pixels[offset + 2]));
            if (pixels[offset + 3] < 8 || (minimum >= 226 && maximum - minimum <= 12))
                edge.Enqueue(index);
        }

        public static Rectangle Bounds(Bitmap image)
        {
            int left = image.Width, top = image.Height, right = -1, bottom = -1;
            var pixels = image.LockBits(new Rectangle(0, 0, image.Width, image.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[pixels.Stride * image.Height];
                Marshal.Copy(pixels.Scan0, bytes, 0, bytes.Length);
                for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                {
                    if (bytes[y * pixels.Stride + x * 4 + 3] < 40) continue;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }
            finally { image.UnlockBits(pixels); }
            return right < 0 ? new Rectangle(0, 0, image.Width, image.Height)
                : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        public static Bitmap Crop(Bitmap image, Rectangle content, double zoom, double x, double y)
        {
            float size = (float)(Math.Max(content.Width, content.Height) * 1.08 / zoom);
            float left = (float)(content.Left + content.Width / 2d - size / 2d + x * size / 100);
            float top = (float)(content.Top + content.Height / 2d - size / 2d + y * size / 100);
            var result = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(result))
            using (var attributes = new ImageAttributes())
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                attributes.SetWrapMode(WrapMode.Clamp, Color.Transparent);
                graphics.DrawImage(image, new Rectangle(0, 0, 256, 256), left, top, size, size,
                    GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        public static byte[] Png(Bitmap image)
        {
            using (var stream = new MemoryStream())
            {
                image.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        public static byte[] Wallpaper(Image original)
        {
            double scale = Math.Min(1, 2560d / Math.Max(original.Width, original.Height));
            using (var bitmap = new Bitmap(Math.Max(1, (int)(original.Width * scale)),
                Math.Max(1, (int)(original.Height * scale)), PixelFormat.Format24bppRgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            using (var quality = new EncoderParameters(1))
            {
                graphics.Clear(Color.FromArgb(14, 20, 34));
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(original, 0, 0, bitmap.Width, bitmap.Height);
                quality.Param[0] = new EncoderParameter(Encoder.Quality, 91L);
                bitmap.Save(stream, ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Jpeg.Guid), quality);
                return stream.ToArray();
            }
        }

        public static void WriteIco(Bitmap bitmap, string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            var pngs = new List<byte[]>();
            foreach (int size in sizes)
                using (var frame = new Bitmap(bitmap, size, size)) pngs.Add(Png(frame));
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                int offset = 6 + sizes.Length * 16;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] % 256));
                    writer.Write((byte)(sizes[i] % 256));
                    writer.Write((ushort)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(pngs[i].Length);
                    writer.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] frame in pngs) writer.Write(frame);
            }
        }
    }
}
