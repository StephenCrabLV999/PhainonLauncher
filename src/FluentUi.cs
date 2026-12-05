using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private FrameworkElement SettingsRow(FrameworkElement label, FrameworkElement input, double height)
        {
            var grid = new Grid { MinHeight = height, Margin = new Thickness(0, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new Thickness(0, 8, 18, 8);
            input.VerticalAlignment = VerticalAlignment.Center;
            input.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(input, 1);
            grid.Children.Add(label);
            grid.Children.Add(input);
            bool? wasNarrow = null;
            grid.SizeChanged += (sender, args) =>
            {
                double needed = input.DesiredSize.Width + 145;
                bool narrow = args.NewSize.Width < needed;
                if (wasNarrow == narrow) return;
                wasNarrow = narrow;
                Grid.SetColumn(input, narrow ? 0 : 1);
                Grid.SetRow(input, narrow ? 1 : 0);
                Grid.SetColumnSpan(input, narrow ? 2 : 1);
                Grid.SetColumnSpan(label, narrow ? 2 : 1);
                input.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                input.Margin = narrow ? new Thickness(0, 0, 0, 10) : new Thickness(0);
            };
            return grid;
        }

        private FrameworkElement SearchField(TextBox input, string placeholder)
        {
            var grid = new Grid { Height = 34, VerticalAlignment = VerticalAlignment.Center };
            input.Height = 34;
            input.Padding = new Thickness(12, 4, 34, 4);
            input.Width = double.NaN;
            grid.Children.Add(input);
            var hint = Label(placeholder, 13, Muted);
            hint.Margin = new Thickness(12, 0, 34, 0);
            hint.IsHitTestVisible = false;
            grid.Children.Add(hint);
            var icon = Glyph("\uE721", 14, Muted);
            icon.Margin = new Thickness(0, 0, 12, 0);
            icon.HorizontalAlignment = HorizontalAlignment.Right;
            icon.IsHitTestVisible = false;
            grid.Children.Add(icon);
            Action refresh = () => hint.Visibility = input.Text.Length == 0 && !input.IsKeyboardFocusWithin
                ? Visibility.Visible : Visibility.Collapsed;
            input.TextChanged += (sender, args) => refresh();
            input.IsKeyboardFocusWithinChanged += (sender, args) => refresh();
            refresh();
            return grid;
        }
    }
}
