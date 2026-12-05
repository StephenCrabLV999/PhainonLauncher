using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task ManagePresets()
        {
            var draft = State.TouchPresets().Select(p => p.Copy()).ToList();
            var rows = Ui.Stack(10);
            void Fill()
            {
                rows.Children.Clear();
                foreach (var preset in draft.ToArray())
                {
                    var row = Ui.Horizontal();
                    var name = new TextBox { Text = preset.Name, Width = 180, PlaceholderText = "预设名称" };
                    var width = new NumberBox { Value = preset.Width, Minimum = 1, Maximum = 7680, Width = 100 };
                    var height = new NumberBox { Value = preset.Height, Minimum = 1, Maximum = 4320, Width = 100 };
                    name.TextChanged += (s, e) => preset.Name = name.Text;
                    width.ValueChanged += (s, e) => preset.Width = double.IsFinite(width.Value) ? (int)width.Value : 0;
                    height.ValueChanged += (s, e) => preset.Height = double.IsFinite(height.Value) ? (int)height.Value : 0;
                    row.Children.Add(name); row.Children.Add(width); row.Children.Add(Ui.Text("×")); row.Children.Add(height);
                    row.Children.Add(Ui.Button("删除", () => { draft.Remove(preset); Fill(); }, "\uE74D")); Ui.CenterInputs(row); rows.Children.Add(row);
                }
            }
            Fill(); var body = Ui.Stack(); body.Children.Add(Ui.Text("名称 · 宽度 × 高度（像素）。选中预设后，仅应用到下次触屏会话。", 12, false, true));
            var scroll = Ui.Scroll(rows); scroll.MaxHeight = 330; body.Children.Add(scroll);
            body.Children.Add(Ui.Button("新建预设", () => { draft.Add(new TouchResolutionPreset { Id = Guid.NewGuid().ToString("N"), Name = "自定义", Width = 1920, Height = 1080 }); Fill(); }, "\uE710"));
            var result = await Dialog("分辨率预设", body, validate: () =>
            {
                if (draft.Any(p => string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 32 || !LauncherState.ValidResolution(p.Width, p.Height)))
                    throw new ArgumentException("名称限 1–32 字，宽度为 1–7680，高度为 1–4320。");
                return true;
            });
            if (result == ContentDialogResult.Primary) { State.SaveTouchPresets(draft); RefreshPage(); ShowNotice("预设已保存。"); }
        }

        private async Task EditPluginOrder()
        {
            string tab = pluginTab;
            var draft = new Dictionary<string, string[]>();
            var groups = PluginGroups(tab).ToList();
            var list = new ListView { CanReorderItems = true, AllowDrop = true, CanDragItems = true, Height = 250, SelectionMode = ListViewSelectionMode.Single };
            var select = new ComboBox { Width = 300 };
            var scopes = new List<string> { "@groups" }; scopes.AddRange(groups.Where(g => g != "@touch"));
            foreach (var scope in scopes) draft[scope] = scope == "@groups" ? groups.ToArray() : Options.Where(o => o.Tab == tab && o.Group == scope)
                .OrderBy(o => { int n = Array.IndexOf(State.PluginOrder(tab, scope), o.Key); return n < 0 ? int.MaxValue : n; }).Select(o => o.Key).ToArray();
            string current = "@groups";
            string Label(string key) => key == "@touch" ? "移动端界面与预设" : Options.FirstOrDefault(o => o.Key == key)?.Title ?? key;
            void SaveOrder() { draft[current] = list.Items.OfType<ListViewItem>().Select(i => (string)i.Tag).ToArray(); }
            void Fill() { list.Items.Clear(); foreach (string key in draft[current]) list.Items.Add(new ListViewItem { Content = Label(key), Tag = key, Padding = new Thickness(12) }); }
            select.ItemsSource = scopes.Select(s => s == "@groups" ? "分组顺序" : s).ToArray(); select.SelectedIndex = 0; Fill();
            select.SelectionChanged += (s, e) => { SaveOrder(); current = scopes[select.SelectedIndex]; Fill(); };
            var buttons = Ui.Horizontal();
            void Move(int step) { int i = list.SelectedIndex, next = i + step; if (i < 0 || next < 0 || next >= list.Items.Count) return; var item = list.Items[i]; list.Items.RemoveAt(i); list.Items.Insert(next, item); list.SelectedIndex = next; }
            buttons.Children.Add(Ui.Button("上移", () => Move(-1), "\uE70E")); buttons.Children.Add(Ui.Button("下移", () => Move(1), "\uE70D"));
            var body = Ui.Stack(); body.Children.Add(select); body.Children.Add(Ui.Text("拖动项目或使用上下移动，保存后生效。", 12, false, true)); body.Children.Add(list); body.Children.Add(buttons);
            var result = await Dialog("自定义插件排序", body, "保存排序", "恢复默认");
            if (result == ContentDialogResult.None) return;
            SaveOrder(); if (result == ContentDialogResult.Secondary) foreach (string scope in scopes) draft[scope] = Array.Empty<string>();
            State.SavePluginOrder(tab, draft); RefreshPage(); ShowNotice("排序已保存。");
        }

        private async Task ImportIcon()
        {
            string file = await PickFile(new[] { ".png", ".jpg", ".jpeg", ".bmp" }); if (file == null) return;
            using var original = System.Drawing.Image.FromFile(file);
            using var prepared = IconAssets.Prepare(original, true);
            var bounds = IconAssets.Bounds(prepared);
            var zoom = new Slider { Minimum = 1, Maximum = 4, Value = 1, Width = 300 };
            var x = new Slider { Minimum = -50, Maximum = 50, Value = 0, Width = 300 };
            var y = new Slider { Minimum = -50, Maximum = 50, Value = 0, Width = 300 };
            var preview = new Image { Width = 192, Height = 192, Stretch = Stretch.Uniform };
            int generation = 0;
            async void Update(object sender, object args)
            {
                int current = ++generation;
                using var crop = IconAssets.Crop(prepared, bounds, zoom.Value, x.Value, y.Value);
                byte[] bytes = IconAssets.Png(crop);
                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0))) { writer.WriteBytes(bytes); await writer.StoreAsync(); }
                var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(); await image.SetSourceAsync(stream); if (current == generation) preview.Source = image;
            }
            zoom.ValueChanged += (s, e) => Update(s, e); x.ValueChanged += (s, e) => Update(s, e); y.ValueChanged += (s, e) => Update(s, e); Update(null, null);
            var body = Ui.Stack(); body.Children.Add(preview); body.Children.Add(Ui.Row("缩放", zoom)); body.Children.Add(Ui.Row("水平位置", x)); body.Children.Add(Ui.Row("垂直位置", y));
            body.Children.Add(Ui.Text("已去除连通的白色外背景，请调整裁切位置。", 12, false, true));
            if (await Dialog("裁切启动器图标", body) == ContentDialogResult.Primary)
            { using var crop = IconAssets.Crop(prepared, bounds, zoom.Value, x.Value, y.Value); State.SetIcon(IconAssets.Png(crop), 0); ApplyLauncherIcon(); ShowNotice("自定义图标已保存。"); }
        }
        private void ApplyLauncherIcon()
        {
            string path = Path.Combine(DataDirectory, "launcher-custom.ico");
            if (State.CustomIcon.Length > 0) { byte[] png = Convert.FromBase64String(State.CustomIcon); using var bytes = new MemoryStream(png); using var bitmap = new System.Drawing.Bitmap(bytes); IconAssets.WriteIco(bitmap, path); string image = Path.Combine(DataDirectory, "launcher-custom.png"); File.WriteAllBytes(image, png); brandIcon.Source = Ui.Image(image); }
            if (State.CustomIcon.Length > 0 && File.Exists(path)) AppWindow.SetIcon(path);
            else AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "launcher.ico"));
        }
    }
}
