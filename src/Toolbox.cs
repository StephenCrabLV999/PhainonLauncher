using System;
using System.Windows;
using System.Windows.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private void RenderToolbox()
        {
            var content = new StackPanel { Margin = InteriorPageMargin };
            var heading = SectionTitle("工具箱", "\uEC7A", 29, FontWeights.Bold);
            heading.Margin = new Thickness(0, 0, 0, 18);
            content.Children.Add(heading);
            content.Children.Add(ToolboxCard("战斗统计（星铁）", "配置 Veritas 的伤害统计、游戏内显示与战斗记录导出。", "\uE9D2", RenderVeritas));
            pageSlot.Content = content;
        }

        private Button ToolboxCard(string title, string description, string glyph, Action render)
        {
            var open = Action(title, null, (s, e) => TransitionPage(() =>
            {
                if (page != ToolboxPage || toolboxDetailOpen) return;
                render();
                toolboxDetailOpen = true;
            }));
            open.Background = glassPanel;
            open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            open.Height = 82;
            open.Margin = new Thickness(0, 0, 0, 12);
            open.Padding = new Thickness(16, 12, 16, 12);

            var card = new DockPanel();
            card.Children.Add(new Border {
                Width = 42, Height = 42, CornerRadius = new CornerRadius(8), Background = palette.Selection,
                Margin = new Thickness(0, 0, 13, 0), Child = Glyph(glyph, 19, palette.Accent)
            });
            var arrow = Glyph("\uE76C", 13, Muted);
            DockPanel.SetDock(arrow, Dock.Right);
            card.Children.Add(arrow);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Label(title, 16, Ink, FontWeights.SemiBold));
            var detail = Label(description, 12, Muted);
            detail.Margin = new Thickness(0, 4, 0, 0);
            text.Children.Add(detail);
            card.Children.Add(text);
            open.Content = card;
            return open;
        }
    }
}
