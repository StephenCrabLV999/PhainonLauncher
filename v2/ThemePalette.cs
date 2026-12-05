using System;
using System.Collections.Generic;
using System.IO;
using Windows.UI;

namespace Phainon
{
    internal static class ThemePalette
    {
        private static readonly Dictionary<string, (DateTime Stamp, Color Color)> cache = new(StringComparer.OrdinalIgnoreCase);
        internal static Color Extract(string path)
        {
            try
            {
                var stamp = File.GetLastWriteTimeUtc(path); if (cache.TryGetValue(path, out var saved) && saved.Stamp == stamp) return saved.Color;
                using var source = System.Drawing.Image.FromFile(path); using var bitmap = new System.Drawing.Bitmap(source, 48, 48);
                var weight = new double[24]; var red = new double[24]; var green = new double[24]; var blue = new double[24];
                for (int x = 0; x < 48; x++) for (int y = 0; y < 48; y++)
                {
                    var pixel = bitmap.GetPixel(x, y); double saturation = pixel.GetSaturation(), brightness = pixel.GetBrightness();
                    if (pixel.A < 180 || brightness < .10 || brightness > .92 || saturation < .13) continue;
                    int bin = (int)(pixel.GetHue() / 15) % 24; double importance = .3 + saturation;
                    weight[bin] += importance; red[bin] += pixel.R * importance; green[bin] += pixel.G * importance; blue[bin] += pixel.B * importance;
                }
                int best = 0; for (int i = 1; i < 24; i++) if (weight[i] + weight[(i + 1) % 24] > weight[best] + weight[(best + 1) % 24]) best = i;
                int next = (best + 1) % 24; double total = weight[best] + weight[next];
                var result = total == 0 ? Color.FromArgb(255, 125, 169, 230) : Color.FromArgb(255, (byte)((red[best] + red[next]) / total), (byte)((green[best] + green[next]) / total), (byte)((blue[best] + blue[next]) / total));
                cache[path] = (stamp, result); return result;
            }
            catch { return Color.FromArgb(255, 125, 169, 230); }
        }
        internal static string ButtonColor(Color color, bool light)
        {
            // Adjust lightness without mixing in an unrelated accent hue.
            double luminance = .2126 * color.R + .7152 * color.G + .0722 * color.B;
            double target = light ? Math.Clamp(luminance, 65, 145) : Math.Clamp(luminance, 130, 205);
            double amount = luminance < target ? (target - luminance) / Math.Max(1, 255 - luminance) : 0;
            double scale = luminance > target ? target / luminance : 1;
            int Channel(byte value) => (int)Math.Clamp((value + (255 - value) * amount) * scale, 0, 255);
            return Channel(color.R).ToString("X2") + Channel(color.G).ToString("X2") + Channel(color.B).ToString("X2");
        }
        internal static bool DarkText(Color color)
        {
            double Linear(byte channel) { double value = channel / 255d; return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4); }
            return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B) > .179;
        }
    }
}
