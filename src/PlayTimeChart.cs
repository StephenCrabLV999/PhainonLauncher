using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Phainon
{
    internal sealed class PlayTimeChart : FrameworkElement
    {
        internal sealed class Bucket
        {
            internal DateTime Date;
            internal string Label, Detail;
            internal long Ticks;
        }

        private readonly Bucket[] values;
        private readonly Brush ink, muted, accent;
        private readonly Pen grid;
        private readonly Typeface typeface;
        private readonly bool heatmap;
        private int hovered = -1;
        private const double Left = 43, Top = 8, Bottom = 22;

        internal PlayTimeChart(Bucket[] values, Brush ink, Brush muted, Brush line, Brush accent, FontFamily font, bool heatmap)
        {
            this.values = values;
            this.ink = ink;
            this.muted = muted;
            this.accent = accent;
            this.heatmap = heatmap;
            grid = new Pen(line, 1);
            typeface = new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            ClipToBounds = true;
            System.Windows.Automation.AutomationProperties.SetName(this, heatmap ? "每日游玩热力图" : "游玩时长趋势图");
        }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            drawing.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (ActualWidth <= Left + 10 || ActualHeight <= Top + Bottom + 10) return;
            if (heatmap) DrawHeatmap(drawing);
            else DrawTrend(drawing);
        }

        private void DrawTrend(DrawingContext drawing)
        {
            double height = ActualHeight - Top - Bottom;
            double width = (ActualWidth - Left - 4) / values.Length;
            double minutes = TimeSpan.FromTicks(values.Max(value => value.Ticks)).TotalMinutes;
            double step = minutes <= 60 ? Math.Max(5, Math.Ceiling(minutes / 15) * 5) :
                Math.Ceiling(minutes / 180) * 60;
            for (int i = 0; i <= 3; i++)
            {
                double y = Top + height * (1 - i / 3.0);
                drawing.DrawLine(grid, new Point(Left, y), new Point(ActualWidth - 4, y));
                string label = step >= 60 ? (step * i / 60).ToString("0", CultureInfo.InvariantCulture) + "h" : step * i + "m";
                drawing.DrawText(Text(label, muted), new Point(0, y - 6));
            }
            double barWidth = Math.Min(40, width * .62);
            int spacing = Math.Max(1, (int)Math.Ceiling(38 / width));
            for (int i = 0; i < values.Length; i++)
            {
                double x = Left + width * (i + .5);
                double barHeight = values[i].Ticks > 0 ?
                    Math.Max(2, height * TimeSpan.FromTicks(values[i].Ticks).TotalMinutes / (step * 3)) : 0;
                if (barHeight > 0)
                    drawing.DrawRoundedRectangle(hovered == i ? ink : accent, null,
                        new Rect(x - barWidth / 2, Top + height - barHeight, barWidth, barHeight), 3, 3);
                if (i != values.Length - 1 && (i % spacing != 0 || values.Length - 1 - i < spacing)) continue;
                var label = Text(values[i].Label, muted);
                drawing.DrawText(label, new Point(Math.Min(x - label.Width / 2, ActualWidth - label.Width), Top + height + 6));
            }
        }

        private void DrawHeatmap(DrawingContext drawing)
        {
            double width = (ActualWidth - Left) / Math.Ceiling(values.Length / 7.0);
            double height = (ActualHeight - Top - Bottom) / 7;
            var cold = new SolidColorBrush(Color.FromArgb(37, 128, 139, 166));
            var hue = accent is SolidColorBrush ? ((SolidColorBrush)accent).Color : Colors.SteelBlue;
            var colors = new[] { cold, new SolidColorBrush(Color.FromArgb(95, hue.R, hue.G, hue.B)),
                new SolidColorBrush(Color.FromArgb(146, hue.R, hue.G, hue.B)),
                new SolidColorBrush(Color.FromArgb(199, hue.R, hue.G, hue.B)), accent };
            drawing.DrawText(Text("周一", muted), new Point(0, Top - 2));
            drawing.DrawText(Text("周日", muted), new Point(0, Top + height * 6 - 2));
            double lastLabel = -100;
            for (int i = 0; i < values.Length; i++)
            {
                double x = Left + width * (i / 7);
                double y = Top + height * (i % 7);
                double hours = TimeSpan.FromTicks(values[i].Ticks).TotalHours;
                int level = hours == 0 ? 0 : hours < 1 ? 1 : hours < 2 ? 2 : hours < 4 ? 3 : 4;
                drawing.DrawRoundedRectangle(colors[level], hovered == i ? new Pen(ink, 1) : null,
                    new Rect(x, y, Math.Max(0, width - 2), Math.Max(0, height - 2)), 2, 2);
                if ((i == 0 || values[i].Date.Day == 1) && x - lastLabel >= 29)
                {
                    var label = Text(values[i].Date.Month + "月", muted);
                    drawing.DrawText(label, new Point(Math.Min(x, ActualWidth - label.Width), ActualHeight - Bottom + 4));
                    lastLabel = x;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs args)
        {
            base.OnMouseMove(args);
            Point point = args.GetPosition(this);
            int index = -1;
            if (point.X >= Left && point.X < ActualWidth && point.Y >= Top && point.Y < ActualHeight - Bottom)
            {
                if (heatmap)
                {
                    double width = (ActualWidth - Left) / Math.Ceiling(values.Length / 7.0);
                    double height = (ActualHeight - Top - Bottom) / 7;
                    index = (int)((point.X - Left) / width) * 7 + (int)((point.Y - Top) / height);
                }
                else index = (int)((point.X - Left) * values.Length / (ActualWidth - Left));
            }
            SetHovered(index >= 0 && index < values.Length ? index : -1);
        }

        protected override void OnMouseLeave(MouseEventArgs args)
        {
            base.OnMouseLeave(args);
            SetHovered(-1);
        }

        private void SetHovered(int index)
        {
            if (hovered == index) return;
            hovered = index;
            ToolTip = index < 0 ? null : values[index].Detail + " · " + MainWindow.PlayDuration(values[index].Ticks);
            InvalidateVisual();
        }

        private FormattedText Text(string text, Brush brush)
        {
            return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 11, brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
    }
}
