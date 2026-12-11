using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Phainon
{
    // Use the same compact icon-and-name dropdown on every page that switches games.
    // Keep the home dock separate because its sizing and animation are user-configurable.
    internal sealed class GamePicker : ComboBox
    {
        internal Game SelectedGame => (SelectedItem as ComboBoxItem)?.Tag as Game;

        internal GamePicker(Game[] games, Game selected, double minWidth = 180, double maxWidth = 250)
        {
            MinWidth = minWidth; MaxWidth = maxWidth; MaxDropDownHeight = 480;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, L10n.T("切换游戏"));
            foreach (var game in games ?? Array.Empty<Game>())
            {
                var tile = Ui.Horizontal(8); tile.VerticalAlignment = VerticalAlignment.Center;
                tile.Children.Add(Ui.GameImage(game, 22)); tile.Children.Add(Ui.Text(GameNavigation.Name(game), 14, true));
                var item = new ComboBoxItem { Content = tile, Tag = game, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                Items.Add(item);
                if (game == selected) SelectedItem = item;
            }
            if (SelectedItem == null && Items.Count > 0) SelectedIndex = 0;
        }
    }

    // Both the home page and configuration preview use the same unscaled layout.
    internal sealed class GameChooserView : Grid
    {
        internal readonly Border Indicator;
        internal GameChooserView(Game[] games, Game selected, double size, double gap, string accent, bool light,
            Action<Game> choose, Action<Game> activate, Action library)
        {
            HorizontalAlignment = HorizontalAlignment.Center; ColumnSpacing = games.Length > 0 ? 18 : 0;
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var chooser = new Grid { Width = games.Length * size + Math.Max(0, games.Length - 1) * gap, Height = size + 12 };
            var tiles = Ui.Horizontal(gap); tiles.VerticalAlignment = VerticalAlignment.Top;
            foreach (var game in games)
            {
                var button = new Button { Width = size, Height = size, MinWidth = 0, MinHeight = 0,
                    Padding = new Thickness(0), CornerRadius = new CornerRadius(8), Content = Ui.GameImage(game, size),
                    Background = Ui.Brush("00000000"), BorderThickness = new Thickness(0) };
                ToolTipService.SetToolTip(button, new ToolTip { Content = game.Name, Placement = PlacementMode.Top });
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, "切换至" + game.Name);
                button.Click += (s, e) => choose?.Invoke(game);
                button.DoubleTapped += (s, e) => activate?.Invoke(game); tiles.Children.Add(button);
            }
            chooser.Children.Add(tiles);
            Indicator = new Border { Width = 20, Height = 3, CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left,
                Background = Ui.Brush(accent), Tag = "PhainonAccentIndicator",
                Visibility = games.Length == 0 ? Visibility.Collapsed : Visibility.Visible };
            chooser.Children.Add(Indicator);
            Motion.Place(Motion.Visual(Indicator), new System.Numerics.Vector3(
                (float)(Math.Max(0, Array.IndexOf(games, selected)) * (size + gap) + (size - 20) / 2), 0, 0));
            Children.Add(chooser);
            var browse = new Button { Width = 42, Height = 42, MinWidth = 0, MinHeight = 0,
                Padding = new Thickness(0), CornerRadius = new CornerRadius(10), Content = LibraryIcon(light),
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, Math.Max(0, (size - 42) / 2), 0, 0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(browse, "全部游戏");
            ToolTipService.SetToolTip(browse, new ToolTip { Content = "全部游戏", Placement = PlacementMode.Top });
            browse.Click += (s, e) => library?.Invoke(); Grid.SetColumn(browse, 1); Children.Add(browse);
        }
        private static FrameworkElement LibraryIcon(bool light)
        {
            var icon = new Grid { Width = 23, Height = 23, ColumnSpacing = 3, RowSpacing = 3 };
            icon.ColumnDefinitions.Add(new ColumnDefinition()); icon.ColumnDefinitions.Add(new ColumnDefinition());
            icon.RowDefinitions.Add(new RowDefinition()); icon.RowDefinitions.Add(new RowDefinition());
            for (int i = 0; i < 3; i++)
            {
                var square = new Border { Background = Ui.Brush(light ? "6D727C" : "C5C9D1"), CornerRadius = new CornerRadius(2), Tag = "PhainonLibraryIcon" };
                Grid.SetRow(square, i == 0 ? 0 : 1); Grid.SetColumn(square, i == 2 ? 1 : 0); icon.Children.Add(square);
            }
            var star = Ui.Icon("\uE734", 12); Grid.SetColumn(star, 1); icon.Children.Add(star); return icon;
        }
    }
}
