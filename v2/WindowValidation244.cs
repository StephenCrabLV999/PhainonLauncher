using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media;
using Phainon.Downloads;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        internal async Task ValidateWindow244(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>();
            void Check(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); report.Add("PASS " + reason); }
            try
            {
                await Task.Delay(1100);
                if (minimal)
                {
                    Check(downloads24 == null && updateTransfer == null, "minimal mode starts neither version probes nor downloads");
                    Check(EffectiveTheme24 == "System" && Model.PlayTime != null, "minimal keeps system theme and background timing");
                }
                else
                {
                    wishGame = Game.Genshin; Navigate(2); await Task.Delay(900); root.UpdateLayout();
                    var split = Descendants(pageHost).OfType<SplitButton>().Single();
                    Check(((MenuFlyout)split.Flyout).Items.Count == 3, "Genshin split sync menu has link/import/export and no manual entry");
                    Check(split.Background is SolidColorBrush accent && accent.Color == ((SolidColorBrush)Ui.Brush(AccentColor)).Color, "sync split button follows current theme accent");
                    var syncContent = (StackPanel)split.Content; var syncIcon = (FontIcon)syncContent.Children[0]; var syncText = (TextBlock)syncContent.Children[1];
                    Check(syncText.TransformToVisual(syncContent).TransformPoint(new()).X >= syncIcon.TransformToVisual(syncContent).TransformPoint(new()).X + syncIcon.ActualWidth + 4, "sync icon and text occupy non-overlapping columns");
                    Check(!Descendants(pageHost).OfType<ComboBox>().Any(c => c.Items.Count == 6), "inline rarity filters are replaced by a modal entry");
                    Check(Descendants(pageHost).OfType<Button>().Any(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == L10n.T("筛选")), "wish filter button is available");
                    var filter = Descendants(pageHost).OfType<Button>().Single(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == L10n.T("筛选"));
                    var summary = Descendants(pageHost).OfType<TextBlock>().Single(t => t.Text.StartsWith(L10n.T("全部卡池（分池）") + " · "));
                    Check(summary.TransformToVisual(pageHost).TransformPoint(new()).X >= filter.TransformToVisual(pageHost).TransformPoint(new()).X + filter.ActualWidth, "gray filter summary is on the right of Filter");
                    Check(Math.Abs(summary.TransformToVisual(pageHost).TransformPoint(new()).Y + summary.ActualHeight / 2 - filter.TransformToVisual(pageHost).TransformPoint(new()).Y - filter.ActualHeight / 2) < 1.5, "filter summary shares the Filter button vertical center");
                    var fixtureGold = new WishResult(new() { Name = "QA", Type = "301", ItemId = "", ItemType = "角色", Rank = 5, Time = DateTime.Now }, null, false, 75, 0, true, true, 0);
                    var latestCard = (Border)LatestGold(fixtureGold); latestCard.Height = 110; pageHost.Content = latestCard; await Task.Delay(250); root.UpdateLayout();
                    var cardGrid = (Grid)latestCard.Child; var cardText = cardGrid.Children.OfType<StackPanel>().Single();
                    double textY = cardText.TransformToVisual(cardGrid).TransformPoint(new()).Y;
                    Check(Math.Abs(textY + cardText.ActualHeight / 2 - cardGrid.ActualHeight / 2) < 1.5, "latest five-star text is vertically centered in a tall card");
                    wishGame = Game.Rail; RefreshPage(); await Task.Delay(600);
                    split = Descendants(pageHost).OfType<SplitButton>().Single();
                    Check(((MenuFlyout)split.Flyout).Items.OfType<MenuFlyoutItem>().Any(i => i.Text == L10n.T("本地补录")), "Star Rail retains manual records in sync menu");
                    savingsGame231 = Game.Genshin; Navigate(SavingsPageId231); await Task.Delay(800); root.UpdateLayout();
                    var plans = Descendants(pageHost).OfType<Expander>().Single(e => e.Header as string == L10n.T("版本奖励计划"));
                    var channels = Descendants(pageHost).OfType<Expander>().Single(e => e.Header as string == L10n.T("收入渠道与完成条件"));
                    channels.IsExpanded = true; await Task.Delay(300); root.UpdateLayout();
                    foreach (var rule in State.SavingsProfile(Game.Genshin).Rules.Where(PullSavings231.VersionPlanRule))
                        Check(!Descendants((DependencyObject)channels.Content).OfType<TextBlock>().Any(t => t.Text == L10n.T(rule.Name)), "ordinary sources exclude duplicate " + rule.Id);
                    plans.IsExpanded = true; await Task.Delay(400); root.UpdateLayout();
                    Check(Descendants(pageHost).OfType<StackPanel>().Count(p => p.ChildrenTransitions?.OfType<RepositionThemeTransition>().Any() == true) > 3, "nested panels share smooth reposition transitions");
                    string gameFolder = Path.Combine(DataDirectory, "fake-game"); Directory.CreateDirectory(gameFolder);
                    string exe = Path.Combine(gameFolder, "YuanShen.exe"); File.WriteAllText(exe, "UI-only version fixture; not executable"); State.SetGamePath(Game.Genshin, exe); Model.Select(Game.Genshin);
                    downloads24.Remember(Game.Genshin, new() { Available = true, Latest = "7.3.0", LocalVersion = "7.2.0" }); Navigate(0); await Task.Delay(800); root.UpdateLayout();
                    Check(Descendants(pageHost).OfType<Button>().Any(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == L10n.T("更新游戏")), "newer game version replaces Start with Update");
                    var menu = Descendants(pageHost).OfType<Button>().Select(b => b.Flyout).OfType<MenuFlyout>().Single();
                    Check(!menu.Items.OfType<MenuFlyoutItem>().Any(i => i.Text is "下载管理" or "检查游戏资源"), "home menu omits redundant download entries");
                    ShowNotice("本地通知动画测试", false); ShowNotice("本地通知动画测试", false);
                    await Task.Delay(1200); root.UpdateLayout();
                    Check(notice.Visibility == Visibility.Visible && notice.Children.OfType<Border>().Single().ActualWidth > 80, "notification expands beyond icon-only width");
                    Check(Descendants(notice).OfType<TextBlock>().Any(t => t.Text == "本地通知动画测试" && t.ActualWidth > 50), "expanded notification lays out full message");
                    Check(!Descendants(notice).OfType<Button>().Any() && notice.Children.OfType<Border>().Single().CornerRadius.TopLeft == 12, "notification has no close button and shares card corner radius");
                    await Task.Delay(4400); Check(notice.Visibility == Visibility.Visible, "notification stays visible for five seconds after expansion");
                    await Task.Delay(1200); Check(notice.Visibility == Visibility.Collapsed, "notification fades out and duplicates do not queue twice");
                    ShowNotice("双击隐藏通知", false); await Task.Delay(1150); notice.Dismiss(); await Task.Delay(450);
                    Check(notice.Visibility == Visibility.Collapsed, "notification dismissal uses the fade-out path before the five-second timeout");
                }
                File.WriteAllLines(Path.Combine(folder, "window244.txt"), report);
            }
            catch (Exception error) { File.WriteAllLines(Path.Combine(folder, "window244.txt"), report.Append("FAIL " + error)); Environment.ExitCode = 1; }
            finally { Quit(); }
        }
    }
}
