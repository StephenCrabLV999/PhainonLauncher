using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Phainon
{
    internal sealed class WishTrendPlot : FrameworkElement
    {
        private const double Top = 32, Bottom = 31, MinimumGutter = 32, TickGap = 8;
        private const int TickCount = 4;
        private readonly string[] months;
        private readonly long[][] values;
        private readonly long drawStep, rarityStep;
        private readonly Typeface typeface;
        private readonly Brush labels, grid;
        private readonly Brush[] series;
        private readonly bool[] visibleSeries;
        private int selected;

        internal WishTrendPlot(DateTime[] dates, long[][] values, FontFamily font, Brush labels, Brush grid,
            Brush[] series, bool[] visibleSeries)
        {
            months = dates.Select(date => date.ToString("yyyy-MM", CultureInfo.InvariantCulture)).ToArray();
            this.values = values;
            this.labels = labels;
            this.grid = grid;
            this.series = series;
            this.visibleSeries = visibleSeries;
            typeface = new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            drawStep = Math.Max(1, (values.Max(month => month[0]) + TickCount - 1) / TickCount);
            rarityStep = Math.Max(1, (values.Max(month => Math.Max(month[1], month[2])) + TickCount - 1) / TickCount);
            selected = dates.Length - 1;
            ClipToBounds = true;
        }

        internal void SetSeriesVisible(int index, bool visible)
        {
            visibleSeries[index] = visible;
            InvalidateVisual();
        }

        internal void SelectMonth(int index)
        {
            if (selected == index) return;
            selected = index;
            InvalidateVisual();
        }

        internal int MonthAt(Point point)
        {
            Rect area = PlotArea();
            if (area.IsEmpty || point.X < area.Left - 5 || point.X > area.Right + 5 ||
                point.Y < area.Top || point.Y > area.Bottom + Bottom) return -1;
            return Math.Max(0, Math.Min(months.Length - 1,
                (int)Math.Round((point.X - area.Left) * (months.Length - 1) / area.Width)));
        }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            drawing.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            Rect area = PlotArea();
            if (area.IsEmpty) return;
            var gridPen = new Pen(grid, 1);
            drawing.DrawText(MakeText("抽数"), new Point(0, 0));
            var rarityTitle = MakeText("4/5 星获取量");
            drawing.DrawText(rarityTitle, new Point(ActualWidth - rarityTitle.Width, 0));
            for (int tick = 0; tick <= TickCount; tick++)
            {
                double y = area.Bottom - area.Height * tick / TickCount;
                drawing.DrawLine(gridPen, new Point(area.Left, y), new Point(area.Right, y));
                var drawLabel = TickText(tick * drawStep);
                var rarityLabel = TickText(tick * rarityStep);
                drawing.DrawText(drawLabel, new Point(area.Left - drawLabel.Width - TickGap, y - drawLabel.Height / 2));
                drawing.DrawText(rarityLabel, new Point(area.Right + TickGap, y - rarityLabel.Height / 2));
            }
            drawing.DrawLine(gridPen, area.TopLeft, area.BottomLeft);
            drawing.DrawLine(gridPen, area.TopRight, area.BottomRight);

            double labelWidth = MakeText(months[0]).Width + 12;
            int spacing = months.Length == 1 ? 1 :
                Math.Max(1, (int)Math.Ceiling(labelWidth * (months.Length - 1) / area.Width));
            for (int month = 0; month < months.Length; month++)
            {
                if (month != months.Length - 1 && (month % spacing != 0 ||
                    XAt(months.Length - 1, area) - XAt(month, area) < labelWidth)) continue;
                var label = MakeText(months[month]);
                drawing.DrawText(label, new Point(XAt(month, area) - label.Width / 2, area.Bottom + 8));
            }

            double guide = XAt(selected, area);
            drawing.DrawLine(new Pen(labels, 1) { DashStyle = DashStyles.Dash },
                new Point(guide, area.Top), new Point(guide, area.Bottom));
            double radius = Math.Max(1.4, Math.Min(3.3, area.Width / Math.Max(1, months.Length - 1) / 3));
            for (int index = 0; index < series.Length; index++)
            {
                if (!visibleSeries[index]) continue;
                double maximum = TickCount * (double)(index == 0 ? drawStep : rarityStep);
                var points = values.Select((month, i) => new Point(XAt(i, area),
                    area.Bottom - area.Height * month[index] / maximum)).ToArray();
                var path = new StreamGeometry();
                using (var geometry = path.Open())
                {
                    geometry.BeginFigure(points[0], false, false);
                    if (points.Length > 1) geometry.PolyLineTo(points.Skip(1).ToArray(), true, true);
                }
                drawing.DrawGeometry(null, new Pen(series[index], 2.1) { LineJoin = PenLineJoin.Round }, path);
                foreach (var point in points) drawing.DrawEllipse(series[index], null, point, radius, radius);
                drawing.DrawEllipse(series[index], null, points[selected], radius + 1.1, radius + 1.1);
            }
        }

        private Rect PlotArea()
        {
            double left = Math.Max(MinimumGutter, TickText(TickCount * drawStep).Width + TickGap + 1);
            double right = Math.Max(MinimumGutter, TickText(TickCount * rarityStep).Width + TickGap + 1);
            if (ActualWidth <= left + right || ActualHeight <= Top + Bottom) return Rect.Empty;
            return new Rect(left, Top, ActualWidth - left - right, ActualHeight - Top - Bottom);
        }

        private FormattedText TickText(long value)
        {
            return MakeText(value.ToString("N0", CultureInfo.InvariantCulture));
        }

        private double XAt(int month, Rect area)
        {
            return area.Left + area.Width * (months.Length == 1 ? .5 : month / (double)(months.Length - 1));
        }

        private FormattedText MakeText(string text)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11, labels,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
    }
}
