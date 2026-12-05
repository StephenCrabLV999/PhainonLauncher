using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Phainon
{
    internal sealed partial class LauncherState
    {
        public bool ClearTextEnabled { get { return !false.Equals(Get(settings, "ClearTextEnabled")); } }

        public void SetClearTextEnabled(bool enabled)
        {
            ChangeSettings(new Dictionary<string, object> { { "ClearTextEnabled", enabled } });
        }
    }

    internal sealed partial class MainWindow
    {
        private FontFamily originalTypeface;

        private FontFamily OriginalTypeface
        {
            get
            {
                return originalTypeface ?? (originalTypeface = new FontFamily(
                    new Uri(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + Path.DirectorySeparatorChar),
                    "./Assets/#SDK_SC_Web"));
            }
        }

        private void ApplyTextClarity()
        {
            bool clear = state.ClearTextEnabled;
            FontFamily = clear ? new FontFamily("Microsoft YaHei UI, Segoe UI") : OriginalTypeface;
            TextFormattingMode formatting = TextFormattingMode.Ideal;
            // Keep vertical as well as horizontal edge coverage on small glyphs.
            // Subpixel color filtering is unsuitable for the translucent page layers.
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            TextOptions.SetTextFormattingMode(this, formatting);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);
            Resources["AppTextFormatting"] = formatting;
            Resources["AppTextRendering"] = TextRenderingMode.Grayscale;
        }

        private FrameworkElement CreateTextClaritySettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("文字显示", "\uE8D2", 16));
            var choices = new ComboBox { Width = 192, ItemsSource = new[] {
                "清晰文字（推荐）", "原版字体"
            }, SelectedIndex = state.ClearTextEnabled ? 0 : 1 };
            content.Children.Add(HomeSettingsRow("界面字体", choices));
            AutomationProperties.SetName(choices, "文字显示模式");
            var hint = Label("清晰文字使用系统界面字体与平滑字形排版，改善正文、数字和按钮的辨识度。主页游戏标题保留原字体。", 13, Muted);
            hint.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(hint);
            var sample = new StackPanel { Margin = new Thickness(0, 13, 0, 0) };
            var main = Label("窗口与画面 · 1920 × 1080", 14, Ink);
            var small = Label("通过插件启动游戏后可即时应用。", 13, Muted);
            small.Margin = new Thickness(0, 5, 0, 0);
            sample.Children.Add(main); sample.Children.Add(small);
            sample.Margin = new Thickness(0);
            var samplePanel = PanelBox(sample, 12);
            samplePanel.Margin = new Thickness(0, 13, 0, 0);
            content.Children.Add(samplePanel);
            choices.SelectionChanged += (sender, args) => Run(() =>
            {
                state.SetClearTextEnabled(choices.SelectedIndex == 0);
                ApplyTextClarity();
                SetStatus("文字显示已更新，无需重启。");
            });
            return PanelBox(content, 20);
        }
    }
}
