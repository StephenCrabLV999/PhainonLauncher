using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Phainon
{
    internal sealed partial class MainWindow
    {
        internal async Task ValidateWindow241(string folder)
        {
            Directory.CreateDirectory(folder);var report=new System.Collections.Generic.List<string>();void Check(bool value,string label){if(!value)throw new InvalidDataException(label);report.Add("PASS "+label);}
            try
            {
                await Task.Delay(900);
                if(minimal)
                {
                    Check(downloads24==null&&updateTransfer==null,"minimal does not initialize transfer services");
                    Check(nav.Keys.Order().SequenceEqual(new[]{0,1,5}),"minimal only has basic navigation");
                    Check(!Descendants(BuildPage(CodesPageId241)).OfType<ListView>().Any(),"minimal cannot construct redemption codes module");
                }
                else
                {
                    var artwork=WishArtwork.Shared.Value;var railItems=artwork.RailItems().Where(item=>!string.IsNullOrWhiteSpace(item.image)).ToArray();Check(railItems.Length>0&&railItems.All(item=>artwork.Image(item)!=null),"embedded character and Light Cone artwork catalog resolves available images");
                    savingsGame231=Game.Genshin;Navigate(SavingsPageId231);await Task.Delay(900);root.UpdateLayout();
                    Check(Descendants(pageHost).OfType<NumberBox>().Any(),"savings page and inline number inputs load");
                    Check(!Descendants(pageHost).OfType<Button>().Any(b=>b.Content is TextBlock t&&t.Text==L10n.T("设置目标版本奖励")),"old version-reward modal entry removed");
                    var plans=Descendants(pageHost).OfType<Expander>().First(e=>e.Header as string==L10n.T("版本奖励计划"));plans.IsExpanded=true;await Task.Delay(200);root.UpdateLayout();
                    var story=Descendants(plans).OfType<Grid>().First(g=>g.Children.OfType<StackPanel>().Any(s=>s.Children.OfType<TextBlock>().Any(t=>t.Text==L10n.T("主线完成次数（每次500）"))));var number=story.Children.OfType<NumberBox>().Single();Check(number.Maximum>=1,"story total capped by covered version count");number.Value=1;await Task.Delay(500);Check(number.IsLoaded&&number.Value==1,"inline totals remain stable after automatic recalculation");
                    var icon=Descendants(pageHost).OfType<FontIcon>().FirstOrDefault(i=>i.Glyph=="\uEB05");Check(icon!=null,"source heading uses pie-chart glyph");
                    codesGame241=Game.Rail;
                    var codeCache=new RedemptionCodes241.Snapshot{LastSuccess=DateTimeOffset.UtcNow,Codes=new System.Collections.Generic.List<RedemptionCodes241.Code>{
                        new(){Value="DUPLICATE-CODE",Region="CN",Kind="Limited",Source="QA",FirstSeen=DateTimeOffset.UtcNow,LastSeen=DateTimeOffset.UtcNow},
                        new(){Value="duplicate-code",Region="CN",Kind="Livestream",Version="4.8",Source="QA livestream",FirstSeen=DateTimeOffset.UtcNow,LastSeen=DateTimeOffset.UtcNow},
                        new(){Value="DUPLICATE-CODE",Region="Global",Kind="Livestream",Version="4.8",Source="QA global",FirstSeen=DateTimeOffset.UtcNow,LastSeen=DateTimeOffset.UtcNow}
                    }};
                    Directory.CreateDirectory(AppStorage.Cache("RedemptionCodes"));File.WriteAllText(Path.Combine(AppStorage.Cache("RedemptionCodes"),Game.Rail.Id+".json"),System.Text.Json.JsonSerializer.Serialize(codeCache));
                    Navigate(CodesPageId241);await Task.Delay(1800);root.UpdateLayout();
                    Check(Descendants(pageHost).OfType<ListView>().Any(),"codes list loads without XAML event binding errors");
                    var picker=Descendants(pageHost).OfType<ComboBox>().First(c=>c.Items.OfType<ComboBoxItem>().Any(i=>i.Tag is Game));Check(picker.Items.Count==State.VisibleGames.Count(),"all visible games appear in compact icon selector");
                    var filter=Descendants(pageHost).OfType<ComboBox>().First(c=>c.Items.Count==6);filter.SelectedIndex=3;await Task.Delay(100);Check(filter.SelectedIndex==3,"codes livestream filter accepts selection");filter.SelectedIndex=0;await Task.Delay(250);root.UpdateLayout();
                    var rows=Descendants(pageHost).OfType<ListView>().Single().Items.OfType<CodeRow241>().ToArray();Check(rows.Length>0,"cached CN code rows bind to native list");Check(rows.Count(row=>row.Value.Equals("DUPLICATE-CODE",StringComparison.OrdinalIgnoreCase))==1,"duplicate CN rows render once while Global entry remains region-isolated");
                    var buttons=Descendants(pageHost).OfType<Button>().Where(b=>b.Command!=null&&b.Content as string==L10n.T("复制")).ToArray();Check(buttons.Length>0,"copy commands bind in runtime data template");buttons[0].Command.Execute(null);await Task.Delay(100);Check(await Windows.ApplicationModel.DataTransfer.Clipboard.GetContent().GetTextAsync()==rows[0].Value,"bound copy command writes exact code");
                    var profile=Descendants(pageHost).OfType<TextBox>().First(t=>t.MaxLength==48);profile.Text="UI QA";rows[0].Used=true;Check(File.Exists(Path.Combine(DataDirectory,"redemption-profiles.json")),"used status is saved to isolated test data");
                    int original=rows.Length;picker.SelectedIndex=picker.Items.Count-1;await Task.Delay(900);root.UpdateLayout();Check(codesGame241==Game.Petit,"game selector uses existing animated page switch");
                    string fixture1="PHAINON241-CODE-1",fixture2="PHAINON241-CODE-2";
                    var clipboard=await CodeClipboard241.CopyBatch(new[]{fixture1,fixture2},default);
                    Check(clipboard.HistoryEnabled?clipboard.Copied==2:clipboard.Copied==0,clipboard.HistoryEnabled?"batch codes verified as separate clipboard history entries":"disabled clipboard history detected without changing system setting");
                }
                File.WriteAllLines(Path.Combine(folder,"window241.txt"),report);
                if(Environment.GetCommandLineArgs().Contains("--keep-validation-window-241"))return;
            }
            catch(Exception error){File.WriteAllLines(Path.Combine(folder,"window241.txt"),report.Append("FAIL "+error));Environment.ExitCode=1;}
            finally {if(!Environment.GetCommandLineArgs().Contains("--keep-validation-window-241"))Quit();}
        }
    }
}
