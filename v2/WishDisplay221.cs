using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Phainon
{
    internal static class WishDisplay221
    {
        internal static void FitCommands(Grid grid)
        {
            double lastWidth = -1; bool sizing = false;
            void Fit(bool force)
            {
                double width = grid.ActualWidth; if (sizing || width <= 0 || !force && Math.Abs(width - lastWidth) < 1) return;
                sizing = true;
                try
                {
                    lastWidth = width; LocalizedUi.Apply(grid);
                    var children = grid.Children.OfType<FrameworkElement>().ToArray();
                    var widths = children.Select(child => {
                        if (child is Button button && button.Content is FrameworkElement content)
                        { content.Measure(new Size(double.PositiveInfinity, 80)); return Math.Max(76, Math.Ceiling(content.DesiredSize.Width + button.Padding.Left + button.Padding.Right + 6)); }
                        return 112d;
                    }).ToArray();
                    bool wrap = widths.Sum() + Math.Max(0, widths.Length - 1) * grid.ColumnSpacing > width;
                    int columns = wrap ? Math.Max(1, Math.Min(widths.Length, (int)(width / widths.Max()))) : children.Length;
                    grid.ColumnDefinitions.Clear(); grid.RowDefinitions.Clear(); grid.RowSpacing = 6;
                    for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wrap ? 1 : widths[i], GridUnitType.Star) });
                    for (int i = 0; i < (children.Length + columns - 1) / columns; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    for (int i = 0; i < children.Length; i++) { Grid.SetColumn(children[i], i % columns); Grid.SetRow(children[i], i / columns); }
                }
                finally { sizing = false; }
            }
            grid.Loaded += (s, e) => Fit(true); grid.SizeChanged += (s, e) => Fit(false);
        }
        internal static WishResult[] GoldRows(WishResult[] filtered, WishResult[] progress) => filtered.Where(row => row.Rank == 5)
            .Concat(progress.GroupBy(row => row.Pull.Pool).Select(group => group.Last()).Where(row => row.Rank != 5 && row.SinceGold > 0))
            .Distinct().OrderByDescending(row => row.Time).ToArray();
        internal static bool PoolMatchesKind(string pool, int kind) => kind == 1 || kind == 0 && pool is not ("302" or "12" or "22") || kind == 2 && pool is not ("301" or "11" or "21" or "100" or "2");
        internal static string PoolName(Game game, string pool) => WishArchive.Names(game)[Array.IndexOf(WishArchive.Types(game), pool)];
    }
    internal sealed partial class LauncherState
    {
        internal int WishItemFilter(Game game) => ReadLayoutNumber(game.PathKey + "WishItemFilter", 1, 0, 2);
        internal void SetWishItemFilter(Game game, int value) => ChangeSettings(new Dictionary<string, object> { { game.PathKey + "WishItemFilter", Math.Clamp(value, 0, 2) } });
    }
    internal sealed class CompactWrap221 : Panel
    {
        internal double Spacing = 6;
        protected override Size MeasureOverride(Size availableSize)
        {
            double width = double.IsInfinity(availableSize.Width) ? 10000 : Math.Max(1, availableSize.Width), x = 0, y = 0, line = 0;
            foreach (var child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity)); var size = child.DesiredSize;
                if (x > 0 && x + size.Width > width) { y += line + Spacing; x = 0; line = 0; }
                x += size.Width + Spacing; line = Math.Max(line, size.Height);
            }
            return new Size(double.IsInfinity(availableSize.Width) ? Math.Max(0, x - Spacing) : width, y + line);
        }
        protected override Size ArrangeOverride(Size finalSize)
        {
            double x = 0, y = 0, line = 0;
            foreach (var child in Children)
            {
                var size = child.DesiredSize;
                if (x > 0 && x + size.Width > finalSize.Width) { y += line + Spacing; x = 0; line = 0; }
                child.Arrange(new Rect(x, y, Math.Min(finalSize.Width, size.Width), size.Height)); x += size.Width + Spacing; line = Math.Max(line, size.Height);
            }
            return finalSize;
        }
    }
}
