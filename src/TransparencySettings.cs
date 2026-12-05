using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private FrameworkElement CreateTransparencySettings()
        {
            var content = new StackPanel();
            content.Children.Add(SectionTitle("透明度", "\uE790", 16));
            var background = CreateGameIconSlider(0, 100, state.BackgroundTransparency);
            var global = CreateGameIconSlider(0, 100, 0);
            var local = CreateGameIconSlider(0, 100, 0);
            int savedGlobal = state.DefaultModuleTransparency;
            var inherited = Switch(savedGlobal < 0, "使用主题预设", palette.Accent);
            var useGlobal = Switch(true, "使用全局设置", palette.Accent);
            var modules = new ComboBox { Width = 156, ItemsSource = new[] {
                "首页", "插件", "抽卡分析", "游玩时长", "工具箱", "设置"
            }, SelectedIndex = SettingsPage };
            var sample = new Border { CornerRadius = new CornerRadius(8), BorderBrush = Line, BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 7, 11, 7), Child = Label("模块底色预览", 12, Ink), Margin = new Thickness(0, 9, 0, 0) };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            bool painting = false, pending = false;
            int active = modules.SelectedIndex;
            int moduleValue = state.ModuleTransparency(active);
            Action save = () =>
            {
                timer.Stop();
                if (!pending) return;
                pending = false;
                Run(() => state.SetTransparency((int)background.Value, inherited.IsChecked == true ? -1 : (int)global.Value,
                    active, useGlobal.IsChecked == true ? -1 : (int)local.Value));
            };
            Action paint = () =>
            {
                int baseline = inherited.IsChecked == true ? -1 : (int)global.Value;
                global.IsEnabled = inherited.IsChecked != true;
                local.IsEnabled = useGlobal.IsChecked != true;
                if (!local.IsEnabled)
                {
                    bool wasPainting = painting;
                    painting = true;
                    local.Value = baseline < 0 ? LauncherState.ThemeModuleTransparency : baseline;
                    painting = wasPainting;
                }
                int selected = local.IsEnabled ? (int)local.Value : baseline;
                sample.Background = new SolidColorBrush(ModuleColor(selected));
                ApplyTransparency((int)background.Value, active == SettingsPage ? selected : ModuleTransparency(SettingsPage, baseline));
            };
            Action sync = () =>
            {
                painting = true;
                int preset = LauncherState.ThemeModuleTransparency;
                inherited.IsChecked = state.DefaultModuleTransparency < 0;
                global.Value = inherited.IsChecked == true ? preset : state.DefaultModuleTransparency;
                useGlobal.IsChecked = moduleValue < 0;
                local.Value = moduleValue < 0 ? global.Value : moduleValue;
                background.Value = state.BackgroundTransparency;
                painting = false;
                paint();
            };
            Action change = () =>
            {
                if (painting) return;
                paint();
                pending = true;
                timer.Stop();
                timer.Start();
            };
            timer.Tick += (s, e) => save();
            foreach (Slider slider in new[] { background, global, local })
            {
                slider.ValueChanged += (s, e) => change();
                slider.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,
                    new System.Windows.Controls.Primitives.DragCompletedEventHandler((s, e) => save()));
            }
            inherited.Click += (s, e) => change();
            useGlobal.Click += (s, e) =>
            {
                if (useGlobal.IsChecked == false && state.ModuleTransparency(active) < 0) local.Value = global.Value;
                change();
            };
            modules.SelectionChanged += (s, e) =>
            {
                save();
                active = modules.SelectedIndex;
                moduleValue = state.ModuleTransparency(active);
                sync();
            };
            content.Unloaded += (s, e) => save();
            content.Children.Add(TransparencySliderRow("背景透明度（跟随主题）", background));
            content.Children.Add(HomeSettingsRow("全局使用主题预设", inherited));
            content.Children.Add(TransparencySliderRow("模块全局透明度", global));
            content.Children.Add(HomeSettingsRow("单独调整模块", modules));
            content.Children.Add(HomeSettingsRow("使用全局设置", useGlobal));
            content.Children.Add(TransparencySliderRow("所选模块透明度", local));
            content.Children.Add(sample);
            var reset = Action("恢复默认透明度", null, (s, e) => Run(() =>
            {
                timer.Stop();
                pending = false;
                state.ResetTransparency();
                moduleValue = -1;
                sync();
                SetStatus("已恢复默认透明度。");
            }));
            reset.Margin = new Thickness(0, 9, 0, 0);
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(reset);
            sync();
            return PanelBox(content, 17);
        }

        private FrameworkElement TransparencySliderRow(string title, Slider slider)
        {
            var input = new DockPanel { Width = 195 };
            var value = Label((int)slider.Value + "%", 13, Ink);
            value.Width = 38;
            value.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(value, Dock.Right);
            input.Children.Add(value);
            input.Children.Add(slider);
            AutomationProperties.SetName(slider, title);
            slider.ValueChanged += (s, e) => value.Text = (int)slider.Value + "%";
            return HomeSettingsRow(title, input);
        }
    }
}
