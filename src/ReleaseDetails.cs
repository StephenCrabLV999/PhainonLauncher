using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class ReleaseNote
        {
            public string Version;
            public string Date;
            public readonly List<string> Bullets = new List<string>();
        }

        private sealed class GuideSection
        {
            public string Title;
            public readonly List<string> Paragraphs = new List<string>();
        }

        private static IEnumerable<string> ReadLines(string resource)
        {
            using (var reader = new StreamReader(Resource(resource)))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                    if (!string.IsNullOrWhiteSpace(line)) yield return line.Trim();
            }
        }

        private static List<ReleaseNote> ReadReleaseNotes()
        {
            var notes = new List<ReleaseNote>();
            foreach (string line in ReadLines("Phainon.History"))
            {
                var fields = line.Split('|');
                if (fields.Length == 2) notes.Add(new ReleaseNote { Version = fields[0], Date = fields[1] });
                else notes[notes.Count - 1].Bullets.Add(line);
            }
            return notes;
        }

        private void QueueStartupNotices()
        {
            if (!IsVisible || closingAnimation) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (!IsVisible || closingAnimation) return;
                var note = ReadReleaseNotes().FirstOrDefault();
                if (note != null && state.ShouldShowReleaseNotice(note.Version))
                    Run(() => OpenReleaseAnnouncement(note));
            }));
        }

        private void OpenReleaseAnnouncement(ReleaseNote note)
        {
            var dialog = new Window { Owner = this, Title = "PhainonLauncher " + note.Version + " 更新公告",
                Width = 620, Height = 480, MinWidth = 500, MinHeight = 360, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Canvas,
                Foreground = Ink, FontFamily = FontFamily, Resources = Resources };
            var content = new DockPanel { Margin = new Thickness(22) };
            var heading = Label("PhainonLauncher " + note.Version + " 更新公告", 22, Ink, FontWeights.SemiBold);
            heading.Margin = new Thickness(0, 0, 0, 12);
            DockPanel.SetDock(heading, Dock.Top);
            content.Children.Add(heading);
            var preferences = new DockPanel { Margin = new Thickness(0, 13, 0, 0) };
            var close = Action("知道了", null, (s, e) => dialog.Close());
            close.IsDefault = true;
            Emphasize(close);
            DockPanel.SetDock(close, Dock.Right);
            preferences.Children.Add(close);
            var suppress = new CheckBox { Content = "不再提示后续版本", Foreground = Ink, VerticalAlignment = VerticalAlignment.Center };
            preferences.Children.Add(suppress);
            DockPanel.SetDock(preferences, Dock.Bottom);
            content.Children.Add(preferences);
            var entries = new StackPanel();
            foreach (string line in note.Bullets)
            {
                var item = Label("•  " + line, 14, Ink);
                item.TextWrapping = TextWrapping.Wrap;
                item.Margin = new Thickness(0, 4, 10, 6);
                entries.Children.Add(item);
            }
            content.Children.Add(WishScroll(entries));
            dialog.Content = content;
            ShowLauncherDialog(dialog);
            state.RecordReleaseNotice(note.Version, suppress.IsChecked == true);
        }

        private FrameworkElement CreateReleaseSettings()
        {
            var notes = ReadReleaseNotes();
            string version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
            var content = new StackPanel();
            var head = new DockPanel();
            var openGuide = Action("使用文档", "\uE82D", (sender, args) => Run(OpenUsageGuide));
            openGuide.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(openGuide, Dock.Right);
            head.Children.Add(openGuide);
            var versionText = new StackPanel();
            versionText.Children.Add(SectionTitle("版本详情", "\uE946", 16));
            versionText.Children.Add(Label("PhainonLauncher " + version, 13, Muted));
            head.Children.Add(versionText);
            content.Children.Add(head);
            var announcements = Switch(state.ReleaseNoticeEnabled, "新版本首次打开时显示公告", palette.Accent);
            announcements.Click += (s, e) =>
            {
                Run(() => state.SetReleaseNoticeEnabled(announcements.IsChecked == true));
                announcements.IsChecked = state.ReleaseNoticeEnabled;
            };
            content.Children.Add(HomeSettingsRow("新版本首次打开时显示公告", announcements));

            var heading = SectionTitle("更新公告", "\uE7F4", 15);
            heading.Margin = new Thickness(0, 15, 0, 7);
            content.Children.Add(heading);
            foreach (var note in notes)
            {
                var entries = new StackPanel { Margin = new Thickness(13, 4, 13, 7) };
                foreach (string item in note.Bullets)
                {
                    var text = Label("•  " + item, 13, Muted);
                    text.TextWrapping = TextWrapping.Wrap;
                    text.Margin = new Thickness(0, 3, 0, 3);
                    entries.Children.Add(text);
                }
                var details = new Expander { Header = note.Version + "  ·  " + note.Date,
                    Content = entries, Foreground = Ink, IsExpanded = note == notes[0] };
                var frame = PanelBox(details, 8);
                frame.Margin = new Thickness(0, 4, 0, 0);
                content.Children.Add(frame);
            }
            var card = PanelBox(content, 17);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private void OpenUsageGuide()
        {
            var sections = new List<GuideSection>();
            foreach (string line in ReadLines("Phainon.Guide"))
            {
                if (line.StartsWith("# ", StringComparison.Ordinal))
                    sections.Add(new GuideSection { Title = line.Substring(2) });
                else sections[sections.Count - 1].Paragraphs.Add(line);
            }
            var guide = new Window { Owner = this, Title = "PhainonLauncher 使用文档", Width = 760, Height = 540,
                MinWidth = 630, MinHeight = 410, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, Background = Canvas, Foreground = Ink, FontFamily = FontFamily, Resources = Resources };
            var layout = new DockPanel { Margin = new Thickness(23) };
            var titleBar = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var search = new TextBox { Width = 220, MinHeight = 34 };
            AutomationProperties.SetName(search, "搜索使用文档");
            search.ToolTip = "输入设置名称或使用方法";
            DockPanel.SetDock(search, Dock.Right);
            titleBar.Children.Add(search);
            titleBar.Children.Add(Label("使用文档", 26, Ink, FontWeights.Bold));
            DockPanel.SetDock(titleBar, Dock.Top);
            layout.Children.Add(titleBar);

            var contents = new StackPanel { Width = 160, Margin = new Thickness(0, 0, 13, 0) };
            DockPanel.SetDock(contents, Dock.Left);
            layout.Children.Add(contents);
            var body = new StackPanel { Margin = new Thickness(0, 0, 9, 0) };
            var scroll = WishScroll(body);
            layout.Children.Add(scroll);
            Action populate = () =>
            {
                contents.Children.Clear();
                contents.Children.Add(Label("目录", 14, Ink, FontWeights.SemiBold));
                body.Children.Clear();
                string query = search.Text.Trim();
                foreach (var section in sections.Where(item => query.Length == 0 || MatchesGuide(item, query)))
                {
                    var sectionBody = new StackPanel();
                    var heading = Label(section.Title, 17, Ink, FontWeights.SemiBold);
                    heading.Margin = new Thickness(0, 0, 0, 5);
                    sectionBody.Children.Add(heading);
                    foreach (string paragraph in section.Paragraphs)
                    {
                        var text = Label(paragraph, 14, Ink);
                        text.TextWrapping = TextWrapping.Wrap;
                        text.LineHeight = 22;
                        text.Margin = new Thickness(0, 6, 0, 0);
                        sectionBody.Children.Add(text);
                    }
                    var card = PanelBox(sectionBody, 14);
                    card.Margin = new Thickness(0, 0, 0, 8);
                    body.Children.Add(card);
                    var link = Action(section.Title, null, (sender, args) =>
                    {
                        Point top = card.TranslatePoint(new Point(0, 0), body);
                        scroll.ScrollToVerticalOffset(top.Y);
                    });
                    link.HorizontalContentAlignment = HorizontalAlignment.Left;
                    link.Padding = new Thickness(8, 5, 8, 5);
                    link.Margin = new Thickness(0, 5, 0, 0);
                    contents.Children.Add(link);
                }
                if (body.Children.Count == 0)
                    body.Children.Add(Label("没有找到匹配的章节。", 14, Muted));
                scroll.ScrollToTop();
            };
            search.TextChanged += (sender, args) => populate();
            populate();
            guide.Content = layout;
            ShowLauncherDialog(guide);
        }

        private static bool MatchesGuide(GuideSection section, string query)
        {
            return section.Title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                section.Paragraphs.Any(text => text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }
    }
}
