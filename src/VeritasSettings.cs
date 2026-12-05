using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private static readonly string[][] VeritasFields = {
            new[] { "config", "外观", "locale", "界面语言", "choice", "zh=简体中文", "en=英语", "ja=日语", "de=德语", "fr=法语", "es=西班牙语", "it=意大利语", "nl=荷兰语", "pl=波兰语", "pt=葡萄牙语", "ru=俄语", "vi=越南语", "ar=阿拉伯语" },
            new[] { "config", "外观", "theme_mode", "主题模式", "choice", "Dark=深色", "Light=浅色" },
            new[] { "config", "外观", "widget_opacity", "窗口不透明度（0–1）", "opacity" },
            new[] { "config", "外观", "pie_chart_opacity", "饼图不透明度（0–1）", "opacity" },
            new[] { "config", "外观", "legend_text_style", "图例文字样式", "choice", "Small=小字", "Body=正文", "Monospace=等宽", "Button=按钮", "Heading=标题" },
            new[] { "config", "外观", "theme", "主题配色", "palette" },
            new[] { "config", "外观", "font_sizes", "字号和字体", "json" },
            new[] { "config", "外观", "streamer_mode", "直播模式", "bool" },
            new[] { "config", "外观", "streamer_msg", "直播模式显示文字", "text" },
            new[] { "config", "外观", "auto_showhide_ui", "战斗开始和结束时自动显示或隐藏", "bool" },
            new[] { "persistence", "外观", "zoom_factor", "界面缩放倍率", "scale" },
            new[] { "state", "战斗统计", "show_character_damage", "角色伤害", "bool" },
            new[] { "state", "战斗统计", "show_real_time_damage", "实时伤害", "bool" },
            new[] { "state", "战斗统计", "show_damage_bars", "伤害条", "bool" },
            new[] { "state", "战斗统计", "show_damage_distribution", "伤害分布", "bool" },
            new[] { "state", "战斗统计", "show_damage_type_breakdown", "伤害类型明细", "bool" },
            new[] { "state", "战斗统计", "show_enemy_stats", "敌方统计", "bool" },
            new[] { "state", "战斗统计", "show_battle_metrics", "战斗指标", "bool" },
            new[] { "state", "战斗统计", "show_character_legend", "角色图例", "bool" },
            new[] { "state", "战斗统计", "graph_x_unit", "图表横轴单位", "choice", "Turn=回合", "ActionValue=行动值" },
            new[] { "state", "战斗统计", "damage_bar_value", "伤害条指标", "choice", "Damage=总伤害", "Dpav=每行动值伤害" },
            new[] { "state", "战斗统计", "damage_breakdown_scope", "伤害明细范围", "choice", "Team=全队", "Character=单个角色" },
            new[] { "state", "战斗统计", "damage_breakdown_chart", "伤害明细图形", "choice", "Pie=饼图", "Bar=条形图" },
            new[] { "state", "战斗统计", "damage_breakdown_character_index", "角色序号（从 0 开始）", "integer" },
            new[] { "state", "战斗统计", "show_damage_breakdown_table", "明细表格", "bool" },
            new[] { "state", "战斗统计", "show_damage_breakdown_legend", "明细图例", "bool" },
            new[] { "state", "界面窗口", "show_menu", "打开菜单", "bool" },
            new[] { "state", "界面窗口", "show_settings", "打开设置", "bool" },
            new[] { "state", "界面窗口", "show_console", "显示插件日志", "bool" },
            new[] { "state", "界面窗口", "show_changelog", "显示更新记录", "bool" },
            new[] { "state", "界面窗口", "show_help", "打开帮助", "bool" },
            new[] { "state", "界面窗口", "show_updater_window", "显示更新窗口", "bool" },
            new[] { "state", "战斗记录", "show_export_window", "显示导出窗口", "bool" },
            new[] { "state", "战斗记录", "auto_save_battle_data", "自动导出战斗记录", "bool" },
            new[] { "state", "战斗记录", "auto_create_date_folders", "按日期建立导出文件夹", "bool" },
            new[] { "state", "战斗记录", "custom_export_path", "自定义导出路径", "optional" }
        };

        private void RenderVeritas()
        {
            RenderVeritas(VeritasDirectory);
        }

        private static string VeritasDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "veritas"); }
        }

        private void RenderVeritas(string directory)
        {
            string configFile = Path.Combine(directory, @"config\config.json");
            string stateFile = Path.Combine(directory, @"data\state");
            string persistenceFile = Path.Combine(directory, @"data\persistence");
            var json = new JavaScriptSerializer();
            var layout = new DockPanel { Margin = InteriorPageMargin };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var back = Action("返回工具箱", "\uE72B", (s, e) => ShowPage(ToolboxPage));
            back.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(back, Dock.Right);
            header.Children.Add(back);
            var title = new StackPanel();
            title.Children.Add(Label("星穹铁道战斗统计", 29, Ink, FontWeights.Bold));
            title.Children.Add(Label("Veritas", 13, Muted));
            header.Children.Add(title);
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);
            var activation = new DockPanel();
            var enabled = Switch(state.VeritasOverlayEnabled, "启动时显示战斗统计", palette.Accent);
            enabled.Click += (s, e) =>
            {
                Run(() =>
                {
                    state.SetVeritasOverlayEnabled(enabled.IsChecked == true);
                    SetStatus("已保存战斗统计显示偏好。");
                });
                enabled.IsChecked = state.VeritasOverlayEnabled;
            };
            DockPanel.SetDock(enabled, Dock.Right);
            activation.Children.Add(enabled);
            var activationText = new StackPanel();
            activationText.Children.Add(Label("启动时显示战斗统计", 15, Ink, FontWeights.SemiBold));
            activationText.Children.Add(Label("应用于已安装的 Veritas，控制星穹铁道启动时统计界面的显示状态。", 12, Muted));
            activation.Children.Add(activationText);
            var activationCard = PanelBox(activation, 13);
            activationCard.Margin = new Thickness(0, 0, 0, 12);
            DockPanel.SetDock(activationCard, Dock.Top);
            layout.Children.Add(activationCard);
            if (!File.Exists(configFile) || !File.Exists(stateFile))
            {
                layout.Children.Add(Label("找不到 Veritas 的本地配置。启动一次已安装的插件后即可在这里编辑。", 14, Ink));
                pageSlot.Content = layout;
                return;
            }
            string originalConfig = File.ReadAllText(configFile);
            string originalState = File.ReadAllText(stateFile);
            string originalPersistence = File.Exists(persistenceFile) ? File.ReadAllText(persistenceFile) : "";
            var config = json.Deserialize<Dictionary<string, object>>(originalConfig);
            var changes = new Dictionary<string, Func<string>>();
            var rows = new StackPanel { Margin = new Thickness(0, 0, 7, 0) };
            foreach (string[] field in VeritasFields)
            {
                string section = field[0], group = field[1], key = field[2], name = field[3], type = field[4];
                object raw;
                string value;
                if (section == "config")
                {
                    if (!config.TryGetValue(key, out raw)) continue;
                    value = type == "json" || type == "palette" ? json.Serialize(raw) : Convert.ToString(raw, CultureInfo.InvariantCulture);
                }
                else
                {
                    var match = SettingToken(key).Match(section == "state" ? originalState : originalPersistence);
                    if (!match.Success) continue;
                    value = match.Groups["value"].Value;
                    if (type == "optional")
                        value = value.StartsWith("Some(", StringComparison.Ordinal)
                            ? json.Deserialize<string>(value.Substring(5, value.Length - 6)) : "";
                }
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4), MinHeight = 34 };
                var input = VeritasInput(field, value, changes, json);
                AutomationProperties.SetName(input, name);
                input.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(input, Dock.Right);
                row.Children.Add(input);
                row.Children.Add(Label(group + " · " + name, 13, Ink));
                rows.Children.Add(row);
            }
            var save = Action("保存战斗统计设置", "\uE74E", (s, e) => Run(() =>
            {
                if (changes.Count == 0) return;
                if (File.ReadAllText(configFile) != originalConfig || File.ReadAllText(stateFile) != originalState)
                    throw new IOException("Veritas 配置已被其他程序更新，请重新打开此页后再修改。");
                if (originalPersistence.Length > 0 && (!File.Exists(persistenceFile) || File.ReadAllText(persistenceFile) != originalPersistence))
                    throw new IOException("Veritas 的显示设置已更新，请重新打开此页后再修改。");
                var updated = json.Deserialize<Dictionary<string, object>>(originalConfig);
                string updatedState = originalState;
                string updatedPersistence = originalPersistence;
                bool configChanged = false;
                foreach (var change in changes)
                {
                    string key = change.Key.Substring(change.Key.IndexOf('/') + 1);
                    string value = change.Value();
                    if (change.Key.StartsWith("config/", StringComparison.Ordinal))
                    {
                        updated[key] = json.DeserializeObject(value);
                        configChanged = true;
                    }
                    else if (change.Key.StartsWith("state/", StringComparison.Ordinal))
                        updatedState = ReplaceSetting(updatedState, key, value);
                    else
                        updatedPersistence = ReplaceSetting(updatedPersistence, key, value);
                }
                if (configChanged) WriteSettingsFile(configFile, json.Serialize(updated));
                if (updatedState != originalState) WriteSettingsFile(stateFile, updatedState);
                if (updatedPersistence != originalPersistence) WriteSettingsFile(persistenceFile, updatedPersistence);
                SetStatus("战斗统计设置已保存，下次打开 Veritas 时生效。");
                RenderVeritas(directory);
            }));
            Emphasize(save);
            save.HorizontalAlignment = HorizontalAlignment.Right;
            save.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(save, Dock.Bottom);
            layout.Children.Add(save);
            var scroll = WishScroll(PanelBox(rows, 15));
            scroll.Resources.Add(typeof(ScrollBar), Application.Current.FindResource("VerticalOptionsScrollBar"));
            layout.Children.Add(scroll);
            pageSlot.Content = layout;
        }

        private string ApplyVeritasOverlayPreference(string directory)
        {
            string stateFile = Path.Combine(directory, @"data\state");
            if (!File.Exists(stateFile))
                return state.VeritasOverlayEnabled ? "找不到 Veritas 的本地配置，战斗统计未启用。" : null;
            string document = File.ReadAllText(stateFile);
            if (!SettingToken("hide_ui").IsMatch(document))
                return "Veritas 配置缺少界面显示字段。";
            string updated = ReplaceSetting(document, "hide_ui", state.VeritasOverlayEnabled ? "false" : "true");
            if (updated != document) WriteSettingsFile(stateFile, updated);
            return null;
        }

        private FrameworkElement VeritasInput(string[] field, string value, Dictionary<string, Func<string>> changes,
            JavaScriptSerializer json)
        {
            bool configuration = field[0] == "config";
            string key = field[0] + "/" + field[2];
            string type = field[4];
            if (type == "palette") return CreateVeritasPalette(value, colors => changes[key] = () => colors, json);
            if (type == "bool")
            {
                var toggle = Switch(string.Equals(value, "true", StringComparison.OrdinalIgnoreCase), field[3], palette.Accent);
                toggle.Click += (s, e) => changes[key] = () => toggle.IsChecked == true ? "true" : "false";
                return toggle;
            }
            if (type == "choice")
            {
                var combo = new ComboBox { Width = 140, Height = 30, MinHeight = 0 };
                for (int i = 5; i < field.Length; i++)
                {
                    int equals = field[i].IndexOf('=');
                    string option = field[i].Substring(0, equals);
                    combo.Items.Add(new ComboBoxItem { Content = field[i].Substring(equals + 1), Tag = option });
                    if (value == option) combo.SelectedIndex = i - 5;
                }
                combo.SelectionChanged += (s, e) => changes[key] = () =>
                {
                    string selected = (string)((ComboBoxItem)combo.SelectedItem).Tag;
                    return configuration ? json.Serialize(selected) : selected;
                };
                return combo;
            }
            var box = new TextBox { Text = value, Width = type == "integer" || type == "opacity" || type == "scale" ? 78 : 230,
                MinHeight = 31, Padding = new Thickness(8, 3, 8, 3) };
            box.TextChanged += (s, e) => changes[key] = () =>
            {
                if (type == "optional")
                    return string.IsNullOrWhiteSpace(box.Text) ? "None" : "Some(" + json.Serialize(box.Text) + ")";
                if (type == "json")
                {
                    object parsed = json.DeserializeObject(box.Text);
                    if (!(parsed is Dictionary<string, object>))
                        throw new ArgumentException("请检查「" + field[3] + "」的配置格式。");
                    return json.Serialize(parsed);
                }
                if (type == "integer")
                {
                    int number;
                    if (int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out number))
                        return number.ToString(CultureInfo.InvariantCulture);
                    throw new ArgumentException("「" + field[3] + "」需要非负整数。");
                }
                if (type == "opacity")
                {
                    double number;
                    if (double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && number >= 0 && number <= 1)
                        return number.ToString(CultureInfo.InvariantCulture);
                    throw new ArgumentException("「" + field[3] + "」需要 0 到 1 之间的数字。");
                }
                if (type == "scale")
                {
                    double number;
                    if (double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                        && number > 0 && !double.IsInfinity(number))
                        return number.ToString("0.0######", CultureInfo.InvariantCulture);
                    throw new ArgumentException("「" + field[3] + "」需要大于 0 的数字。");
                }
                return json.Serialize(box.Text);
            };
            return box;
        }

        private Button CreateVeritasPalette(string encoded, Action<string> saveDraft, JavaScriptSerializer json)
        {
            string[] labels = { "应用背景", "次级背景", "控件背景", "控件悬浮", "控件选中", "细边框",
                "控件边框", "悬浮边框", "强调背景", "强调背景悬浮", "次要文字", "主要文字" };
            object[] defaults = { "Gray", "Gray", "Gray", "Gray", "Gray", "Gray", "Gray", "Gray",
                "EguiBlue", "EguiBlue", VeritasCustom(Color.FromRgb(180, 180, 180)), "Gray" };
            object[] current = json.DeserializeObject(encoded) as object[];
            if (current == null || current.Length != defaults.Length) current = defaults;
            Button open = null;
            open = ColorButton("打开战斗统计调色盘", VeritasColor(current[8]), () =>
            {
                var draft = (object[])current.Clone();
                var dialog = new Window {
                    Title = "战斗统计调色盘", Width = 480, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                    Owner = this, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = Canvas, Foreground = Ink, FontFamily = FontFamily, Resources = Resources
                };
                var body = new StackPanel { Margin = new Thickness(18) };
                var slots = new UniformGrid { Columns = 2 };
                var buttons = new List<Button>();
                for (int index = 0; index < draft.Length; index++)
                {
                    int slot = index;
                    Button swatch = null;
                    swatch = ColorButton(labels[slot], VeritasColor(draft[slot]), () =>
                    {
                        Color baseColor = VeritasColor(defaults[slot]);
                        Color previous = VeritasColor(draft[slot]);
                        Color? selected = PickColor(labels[slot], previous, baseColor, false, dialog);
                        if (!selected.HasValue || selected.Value == previous) return;
                        draft[slot] = selected.Value == baseColor ? defaults[slot] : VeritasCustom(selected.Value);
                        UpdateColorButton(swatch, selected.Value);
                    });
                    swatch.HorizontalContentAlignment = HorizontalAlignment.Left;
                    swatch.Margin = new Thickness(0, 0, 6, 6);
                    buttons.Add(swatch);
                    slots.Children.Add(swatch);
                }
                body.Children.Add(slots);
                var actions = new DockPanel { Margin = new Thickness(0, 10, 6, 0) };
                var reset = Action("恢复默认配色", null, (s, e) =>
                {
                    Array.Copy(defaults, draft, defaults.Length);
                    for (int i = 0; i < draft.Length; i++) UpdateColorButton(buttons[i], VeritasColor(draft[i]));
                });
                actions.Children.Add(reset);
                var apply = Action("应用", null, (s, e) => dialog.DialogResult = true);
                apply.IsDefault = true;
                apply.Margin = new Thickness(6, 0, 0, 0);
                Emphasize(apply);
                DockPanel.SetDock(apply, Dock.Right);
                actions.Children.Add(apply);
                var cancel = Action("取消", null, (s, e) => dialog.DialogResult = false);
                cancel.IsCancel = true;
                cancel.HorizontalAlignment = HorizontalAlignment.Right;
                actions.Children.Add(cancel);
                body.Children.Add(actions);
                dialog.Content = body;
                if (ShowLauncherDialog(dialog) != true) return;
                current = draft;
                saveDraft(json.Serialize(draft));
                UpdateColorButton(open, VeritasColor(current[8]));
            });
            return open;
        }

        private static Dictionary<string, object> VeritasCustom(Color color)
        {
            return new Dictionary<string, object> { { "Custom", new[] { (int)color.R, color.G, color.B } } };
        }

        private static Color VeritasColor(object token)
        {
            var map = token as Dictionary<string, object>;
            object rgb;
            if (map != null && map.TryGetValue("Custom", out rgb))
            {
                var custom = rgb as IReadOnlyList<object>;
                if (custom != null && custom.Count == 3 &&
                    custom[0] is int && custom[1] is int && custom[2] is int)
                    return Color.FromRgb(ToChannel((int)custom[0] / 255d), ToChannel((int)custom[1] / 255d), ToChannel((int)custom[2] / 255d));
                var preset = rgb as int[];
                if (preset != null && preset.Length == 3)
                    return Color.FromRgb((byte)preset[0], (byte)preset[1], (byte)preset[2]);
            }
            string swatch;
            return ParseColor(VeritasSwatches.TryGetValue(token as string ?? "", out swatch) ? swatch : "#8D8D8D");
        }

        private static readonly Dictionary<string, string> VeritasSwatches = new Dictionary<string, string> {
            { "Gray", "#8D8D8D" }, { "EguiBlue", "#3D95EB" }, { "Gold", "#978365" }, { "Cyan", "#00A2C7" },
            { "Indigo", "#3E63DD" }, { "Jade", "#29A383" }, { "Grass", "#46A758" }, { "Bronze", "#A18072" },
            { "Green", "#30A46C" }, { "Orange", "#F76B15" }, { "Red", "#E5484D" }, { "Teal", "#12A594" },
            { "Iris", "#5B5BD6" }, { "Blue", "#0090FF" }, { "Pink", "#D6409F" }, { "Purple", "#8E4EC6" },
            { "Tomato", "#E54D2E" }, { "Ruby", "#E54666" }, { "Crimson", "#E93D82" }, { "Plum", "#AB4ABA" },
            { "Violet", "#6E56CF" }, { "Sky", "#7CE2FE" }, { "Mint", "#86EAD4" }, { "Lime", "#BDEE63" },
            { "Yellow", "#FFE629" }, { "Amber", "#FFC53D" }, { "Brown", "#AD7F58" }, { "Sand", "#8D8D86" },
            { "Slate", "#8B8D98" }, { "Mauve", "#8E8C99" }, { "Sage", "#868E8B" }, { "Olive", "#898E87" }
        };

        private static Regex SettingToken(string key)
        {
            return new Regex(@"(?<prefix>(?:^|[(,])\s*" + Regex.Escape(key) +
                @"\s*:\s*)(?<value>Some\(""(?:\\.|[^""\\])*""\)|[A-Za-z0-9_]+(?:\.[0-9]+)?)(?=\s*[,)]|$)",
                RegexOptions.CultureInvariant);
        }

        private static string ReplaceSetting(string document, string key, string value)
        {
            return SettingToken(key).Replace(document, match => match.Groups["prefix"].Value + value, 1);
        }

        private static void WriteSettingsFile(string path, string content)
        {
            string temporary = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, content, new UTF8Encoding(false));
                File.Replace(temporary, path, null);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
