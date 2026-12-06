using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private const int CodesPageId241=9;
        private Game codesGame241;
        private FrameworkElement CodesPage241()
        {
            codesGame241=State.VisibleSupportedGame(codesGame241??Model.Game,g=>true);
            if(codesGame241==null)return PageLayout("兑换码","\uE8D4",HiddenGamesPlaceholder(),headerExtra:ToolboxBack231());
            var game=codesGame241;var prefs=RedemptionCodes241.Preferences.Load(DataDirectory);var snapshot=RedemptionCodes241.Load(game);
            var cancel=new CancellationTokenSource();var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};bool active=false,busy=false,batchBusy=false;
            var body=Ui.Stack(8);var status=Ui.Text("",12,false,true);var list=new ListView{MaxHeight=640,MinHeight=100,SelectionMode=ListViewSelectionMode.None,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            list.ItemTemplate=(DataTemplate)XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
             <Grid Padding="10,8" ColumnSpacing="12"><Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
              <StackPanel Spacing="4"><TextBlock Text="{Binding Value}" FontSize="17" FontWeight="SemiBold" TextWrapping="Wrap"/><TextBlock Text="{Binding Labels}" FontSize="11" Opacity=".75" TextWrapping="Wrap"/><TextBlock Text="{Binding Rewards}" FontSize="12" TextWrapping="Wrap"/><TextBlock Text="{Binding Detail}" FontSize="11" Opacity=".7" TextWrapping="Wrap"/><HyperlinkButton Content="{Binding Source}" NavigateUri="{Binding SourceUri}" Padding="0" FontSize="11" HorizontalAlignment="Left"/></StackPanel>
              <StackPanel Grid.Column="1" Spacing="5" VerticalAlignment="Center"><Button Content="{Binding CopyLabel}" Command="{Binding Copy}" HorizontalAlignment="Stretch" MinHeight="34"/><CheckBox Content="{Binding UsedLabel}" IsChecked="{Binding Used,Mode=TwoWay}" MinHeight="32"/></StackPanel>
             </Grid>
            </DataTemplate>
            """);
            var region=new ComboBox{ItemsSource=new[]{"中国大陆","国际服"},SelectedIndex=prefs.Regions.GetValueOrDefault(game.Id)=="Global"?1:0,Width=125};
            var profile=new TextBox{Text=prefs.Profiles.GetValueOrDefault(game.Id)??"默认账号",PlaceholderText=L10n.T("本地账号备注"),MaxLength=48,Width=145};
            var filter=new ComboBox{ItemsSource=new[]{"所有兑换码","未使用","本版本新增","前瞻兑换码","常驻兑换码","限时兑换码"},SelectedIndex=0,MinWidth=140};
            var sort=new ComboBox{ItemsSource=new[]{"版本从新到旧","版本从旧到新"},SelectedIndex=0,MinWidth=145};
            var expired=new CheckBox{Content=L10n.T("显示过期"),IsChecked=false};var search=new TextBox{PlaceholderText=L10n.T("搜索兑换码或奖励"),MinWidth=160};
            string Region()=>region.SelectedIndex==1?"Global":"CN";
            string Profile()=>string.IsNullOrWhiteSpace(profile.Text)?"默认账号":profile.Text.Trim();
            string Current()=>game==Game.Petit?null:VersionCalendar23.Generate(game,VersionCalendar23.Now,State.CalendarCorrections).FirstOrDefault(v=>v.Upper<=VersionCalendar23.Now&&v.End>VersionCalendar23.Now)?.Version;
            void SaveProfile(){prefs.Regions[game.Id]=Region();prefs.Profiles[game.Id]=Profile();prefs.Save(DataDirectory);}
            void Draw()
            {
                if(!active)return;var now=DateTimeOffset.UtcNow;string current=Current();string term=search.Text?.Trim()??"";
                var codes=snapshot.Codes.Where(c=>c.Region==Region()&&(expired.IsChecked==true||!c.IsExpired(now)));
                if(term.Length>0)codes=codes.Where(c=>c.Value.Contains(term,StringComparison.OrdinalIgnoreCase)||(c.Rewards??"").Contains(term,StringComparison.OrdinalIgnoreCase));
                codes=codes.Where(c=>filter.SelectedIndex switch{1=>!prefs.IsUsed(game,Region(),Profile(),c),2=>c.Version!=null&&c.Version==current,3=>c.Kind=="Livestream",4=>c.Kind=="Permanent",5=>c.Kind!="Permanent",_=>true});
                var ordered=RedemptionCodes241.Sort(codes,current,sort.SelectedIndex==1,now).ToArray();
                list.ItemsSource=ordered.Select(c=>new CodeRow241(c,prefs.IsUsed(game,Region(),Profile(),c),used=>{prefs.SetUsed(game,Region(),Profile(),c,used);prefs.Save(DataDirectory);},()=>CopyCode241(c.Value),current,now)).ToArray();
                status.Text=(busy?L10n.T("正在刷新…")+" · ":"")+L10n.T("最后成功更新")+"："+(snapshot.LastSuccess?.ToOffset(VersionCalendar23.Zone).ToString("MM-dd HH:mm:ss")??L10n.T("尚未成功同步"))+" · "+ordered.Length+" "+L10n.T("个兑换码");
                if(snapshot.Failures.Length>0)status.Text+="\n"+L10n.T("部分来源暂不可用，保留缓存记录。")+" "+string.Join(" / ",snapshot.Failures.Select(f=>f.Split('·')[0].Trim()));
                if(ordered.Length==0)status.Text+="\n"+L10n.T(snapshot.LastSuccess==null?"暂未取得可靠数据，请刷新或稍后重试。":"当前筛选没有兑换码，可切换区服或筛选条件。");
                timer.Interval=TimeSpan.FromMinutes(snapshot.Codes.Any(c=>c.Kind=="Livestream"&&!c.IsExpired(now)&&c.Expires<now.AddDays(3))?1:5);
            }
            async Task Refresh()
            {
                if(busy||!active||minimal)return;busy=true;Draw();
                try {snapshot=await RedemptionCodes241.Refresh(game,snapshot,minimal,cancel.Token);}
                catch(OperationCanceledException){}
                catch(Exception error){if(active)ShowNotice(error.Message,true);}
                finally {busy=false;Draw();}
            }
            var refresh=Ui.Button("刷新",()=>_ = Refresh(),"\uE72C");
            var batch=Ui.Button("批量复制前瞻码",()=>_ = SafeAsync(async()=>
            {
                if(batchBusy)return;var values=RedemptionCodes241.Sort(snapshot.Codes.Where(c=>c.Region==Region()&&c.Kind=="Livestream"&&!c.IsExpired(DateTimeOffset.UtcNow)&&!prefs.IsUsed(game,Region(),Profile(),c)),Current(),false,DateTimeOffset.UtcNow).Select(c=>c.Value).ToArray();
                if(values.Length==0){ShowNotice("当前没有未使用的前瞻兑换码。");return;}
                batchBusy=true;
                try
                {
                    var result=await CodeClipboard241.CopyBatch(values,cancel.Token);
                    if(!result.HistoryEnabled)await Dialog("需要启用剪贴板历史",Ui.Text("请在 Windows 设置 → 系统 → 剪贴板中打开剪贴板历史，再尝试批量复制。也可逐个复制兑换码。按 Win+V 可查看历史记录。"),"知道了");
                    else ShowNotice(string.Format(L10n.T("已逐条复制 {0}/{1} 个兑换码，按 Win+V 选择。"),result.Copied,result.Requested),result.Copied!=result.Requested);
                }
                catch(OperationCanceledException){}finally{batchBusy=false;}
            }),"\uE8C8");
            var controlsStack=new StackPanel{Spacing=5};var first=Ui.Horizontal(8);first.Children.Add(region);first.Children.Add(profile);first.Children.Add(refresh);first.Children.Add(batch);
            var second=new Grid{ColumnSpacing=8,RowSpacing=5};second.ColumnDefinitions.Add(new(){Width=GridLength.Auto});second.ColumnDefinitions.Add(new(){Width=GridLength.Auto});second.ColumnDefinitions.Add(new());second.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            foreach(var (control,column) in new[]{((FrameworkElement)filter,0),(sort,1),(search,2),(expired,3)}){Grid.SetColumn(control,column);second.Children.Add(control);}
            controlsStack.Children.Add(first);controlsStack.Children.Add(second);body.Children.Add(Ui.Card(controlsStack,12));body.Children.Add(status);
            body.Children.Add(Ui.Text("前瞻和有明确版本来源的新码优先；首次发现但版本未知的仅标记新发现。区服不通用；无官方截止日期不代表永久有效。账号备注与已使用标记仅保存在本地，复制不会自动标为已使用。",11,false,true));body.Children.Add(list);
            region.SelectionChanged+=(s,e)=>{SaveProfile();Draw();};profile.LostFocus+=(s,e)=>{SaveProfile();Draw();};filter.SelectionChanged+=(s,e)=>Draw();sort.SelectionChanged+=(s,e)=>Draw();expired.Checked+=(s,e)=>Draw();expired.Unchecked+=(s,e)=>Draw();search.TextChanged+=(s,e)=>Draw();
            timer.Tick+=(s,e)=>_ = Refresh();body.Loaded+=(s,e)=>{if(active)return;active=true;Draw();timer.Start();_ = Refresh();};body.Unloaded+=(s,e)=>{active=false;timer.Stop();cancel.Cancel();SaveProfile();};
            var gamePicker=new ComboBox{MinWidth=180,MaxWidth=250};
            foreach(var choice in State.VisibleGames){var tile=Ui.Horizontal(8);tile.Children.Add(Ui.GameImage(choice));tile.Children.Add(Ui.Text(choice.Name,14,true));var item=new ComboBoxItem{Content=tile,Tag=choice};gamePicker.Items.Add(item);if(choice==game)gamePicker.SelectedItem=item;}
            gamePicker.SelectionChanged+=(s,e)=>{if(gamePicker.SelectedItem is ComboBoxItem item&&item.Tag is Game choice&&choice!=game)_ = SwitchGame(()=>codesGame241=choice);};
            var header=Ui.Horizontal(6);header.Children.Add(gamePicker);header.Children.Add(ToolboxBack231());
            second.RowDefinitions.Add(new());second.RowDefinitions.Add(new(){Height=GridLength.Auto});second.SizeChanged+=(s,e)=>{bool narrow=e.NewSize.Width<720;Grid.SetRow(search,narrow?1:0);Grid.SetColumn(search,narrow?0:2);Grid.SetColumnSpan(search,narrow?3:1);};
            return PageLayout("兑换码","\uE8D4",Ui.Scroll(body),headerExtra:header);
        }
        private void CopyCode241(string code)
        {Safe(()=>ShowNotice(CodeClipboard241.Copy(code)?"兑换码已复制。":"剪贴板正忙，请重试。",false));}
    }
    internal sealed class ActionCommand241:System.Windows.Input.ICommand
    {
        private readonly Action action;internal ActionCommand241(Action a)=>action=a;
        public bool CanExecute(object parameter)=>true;public void Execute(object parameter)=>action();
        public event EventHandler CanExecuteChanged { add{} remove{} }
    }
    internal sealed class CodeRow241:System.ComponentModel.INotifyPropertyChanged
    {
        private readonly RedemptionCodes241.Code code;private bool used;private readonly Action<bool> save;private readonly string current;private readonly DateTimeOffset now;
        internal CodeRow241(RedemptionCodes241.Code c,bool value,Action<bool> set,Action copy,string version,DateTimeOffset at){code=c;used=value;save=set;Copy=new ActionCommand241(copy);current=version;now=at;}
        public System.Windows.Input.ICommand Copy{get;}
        public string Value=>code.Value;
        public string CopyLabel=>L10n.T("复制");public string UsedLabel=>L10n.T("已使用");
        public bool Used{get=>used;set{if(used==value)return;used=value;save(value);PropertyChanged?.Invoke(this,new(nameof(Used)));}}
        public string Rewards=>string.IsNullOrWhiteSpace(code.Rewards)?L10n.T("奖励详情未注明"):code.Rewards;
        public string Source=>L10n.T("来源")+" · "+code.Source;
        public Uri SourceUri=>Uri.TryCreate(code.SourceUrl,UriKind.Absolute,out var uri)&&uri.Scheme=="https"?uri:null;
        public string Labels=>L10n.T(code.Region=="CN"?"中国大陆":"国际服")+" · "+L10n.T(code.Kind=="Livestream"?"前瞻兑换码":code.Kind=="Permanent"?"常驻兑换码":"限时兑换码")+" · "+(code.Version==null?L10n.T("版本未注明"):"v"+code.Version)+(code.IsExpired(now)?" · "+L10n.T("已过期"):code.Version!=null&&code.Version==current?" · "+L10n.T("本版本新增"):now-code.FirstSeen<TimeSpan.FromDays(3)?" · "+L10n.T("新发现"):"")+(code.Unverified?" · "+L10n.T("待核实"):"");
        public string Detail=>(code.Expires.HasValue?L10n.T("截止")+" "+code.Expires.Value.ToOffset(VersionCalendar23.Zone).ToString("yyyy-MM-dd HH:mm")+" UTC+8":L10n.T("截止时间未注明"))+(string.IsNullOrEmpty(code.Note)?"":" · "+code.Note)+(now-code.LastSeen>TimeSpan.FromMinutes(15)?" · "+L10n.T("缓存记录"):"");
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }
}
