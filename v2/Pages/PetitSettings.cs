using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task OpenPetitGameSettings()
        {
            var body = Ui.Stack(10); body.Width = Math.Min(550, Math.Max(350, root.ActualWidth - 160)); body.Opacity = 0;
            var path = new TextBox { Text = State.GamePath(Game.Petit), PlaceholderText = "PetitPlanet.exe", Height = 32, Tag = "PhainonCompactInput" };
            var paths = new Grid { ColumnSpacing = 8 }; paths.ColumnDefinitions.Add(new ColumnDefinition()); paths.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); paths.Children.Add(path);
            var browse = Ui.Button("浏览", () => _ = SafeAsync(async () => { string file = await PickFile(new[] { ".exe" }); if (file != null) path.Text = file; }), "\uE8B7");
            browse.Height = browse.MinHeight = 32; Grid.SetColumn(browse, 1); paths.Children.Add(browse);
            body.Children.Add(Ui.Label("游戏路径", 13, true)); body.Children.Add(paths);
            var enabled = new ToggleSwitch { IsOn = State.PetitFpsEnabled, OnContent = "", OffContent = "", Width = 44, MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled, "启用星布谷地解帧");
            body.Children.Add(Ui.Row("启用解帧", enabled, "从主页启动游戏后自动运行，首次会请求管理员授权。"));
            var number = new NumberBox { Minimum = 1, Maximum = 1000, Value = State.PetitFpsTarget, Width = 78, Height = 32, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, Tag = "PhainonCompactInput" };
            var slider = new Slider { Minimum = 1, Maximum = 1000, StepFrequency = 1, Value = State.PetitFpsTarget, Width = 190 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(number, "星布谷地目标帧率"); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(slider, "星布谷地目标帧率滑条");
            bool syncing = false;
            number.ValueChanged += (s, e) => { if (syncing || double.IsNaN(number.Value)) return; syncing = true; slider.Value = number.Value; syncing = false; };
            slider.ValueChanged += (s, e) => { if (syncing) return; syncing = true; number.Value = slider.Value; syncing = false; };
            var fps = Ui.Horizontal(10); fps.Children.Add(slider); fps.Children.Add(number); body.Children.Add(Ui.Row("目标帧率", fps));
            var presets = Ui.Horizontal(6);
            foreach (int target in new[] { 60, 120, 144, 165, 240, 1000 })
            {
                int value = target; var button = Ui.Button(target.ToString(), () => number.Value = value); button.Height = button.MinHeight = 30; button.Padding = new Thickness(10, 0, 10, 0); presets.Children.Add(button);
            }
            body.Children.Add(presets);
            var keep = new ToggleSwitch { IsOn = State.PetitFpsKeepAlive, OnContent = "", OffContent = "", Width = 44, MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(keep, "星布谷地常驻维持帧率");
            body.Children.Add(Ui.Row("常驻维持帧率", keep, "关闭时写入一次后退出；开启后由工具每秒维持，游戏结束后退出。"));
            body.Children.Add(Ui.Text("范围 1–1000。工具以 1000 表示近似不锁帧，实际帧率取决于硬件和游戏负载。保存后下次启动生效。", 12, false, true));
            void Availability() { number.IsEnabled = slider.IsEnabled = keep.IsEnabled = enabled.IsOn; foreach (var preset in presets.Children.OfType<Button>()) preset.IsEnabled = enabled.IsOn; }
            enabled.Toggled += (s, e) => Availability(); Availability();
            body.Loaded += async (s, e) => await Ui.Fade(body, 0, 1, Motion.Duration(Math.Min(320, State.TransitionMilliseconds)), 6);
            int selected = State.PetitFpsTarget;
            var result = await Dialog("星布谷地 · 游戏设置", body, validate: () =>
            {
                LauncherState.NormalizePath(path.Text, Game.Petit);
                if (double.IsNaN(number.Value) || number.Value < 1 || number.Value > 1000 || number.Value != Math.Truncate(number.Value)) throw new ArgumentException("请输入 1–1000 的整数帧率。");
                selected = (int)number.Value; return true;
            }, configure: dialog =>
            {
                var title = Ui.Horizontal(8); title.Children.Add(Ui.GameImage(Game.Petit, 24)); title.Children.Add(Ui.Label("星布谷地 · 游戏设置", 18, true)); dialog.Title = title;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(dialog, "星布谷地游戏设置");
                dialog.PrimaryButtonClick += (s, e) => { if (!e.Cancel) try { State.SavePetitSettings(path.Text, enabled.IsOn, selected, keep.IsOn); } catch (Exception error) { e.Cancel = true; ShowNotice(error.Message, true); } };
                dialog.Closing += async (s, e) => { var deferral = e.GetDeferral(); try { await Ui.Fade(body, body.Opacity, 0, Motion.Duration(Math.Min(160, State.TransitionMilliseconds))); } finally { deferral.Complete(); } };
            });
            if (result == ContentDialogResult.Primary) { RefreshPage(); ShowNotice("星布谷地游戏设置已保存，下次启动生效。"); }
        }
    }
}
