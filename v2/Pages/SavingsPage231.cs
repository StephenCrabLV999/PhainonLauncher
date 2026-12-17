using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private Game savingsGame231;
        private int savingsLedgerEndpoint231=1;
        private FrameworkElement SavingsPage231()
        {
            savingsGame231=State.VisibleSupportedGame(savingsGame231??Model.Game,g=>g.SupportsWishes);
            if(savingsGame231==null)return PageLayout("攒抽计算器","\uE8EF",HiddenGamesPlaceholder(),headerExtra:ToolboxBack231());
            Game game=savingsGame231;var p=State.SavingsProfile(game);var now=VersionCalendar23.Now;
            var periods=VersionCalendar23.Generate(game,now,State.CalendarCorrections);
            var body=Ui.Stack(6);body.Children.Add(Ui.Text("按当前规则及所选完成条件估算。未来活动日期可在明细中校正，已领取奖励请排除。",12,false,true));
            var forecast=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var graph=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var ownedInfo=Ui.Text("",12,true);var topUpInfo=Ui.Text("",13,true);
            var startDate=new CalendarDatePicker{Width=155,Date=p.UseNow||string.IsNullOrEmpty(p.Start)?now:PullSavings231.Parse(p.Start)};
            var startTime=new TimePicker{ClockIdentifier="24HourClock",Time=(p.UseNow||string.IsNullOrEmpty(p.Start)?now:PullSavings231.Parse(p.Start)).TimeOfDay};
            var current=Switch231("从当前时间开始",p.UseNow);startDate.IsEnabled=startTime.IsEnabled=!p.UseNow;
            var versions=new ComboBox{ItemsSource=periods.Select(v=>v.Version).ToArray(),Width=120};int index=Array.FindIndex(periods,v=>v.Version==p.Version);versions.SelectedIndex=index>=0?index:Math.Max(0,Array.FindIndex(periods,v=>v.Lower>now));
            var phase=new ComboBox{ItemsSource=new[]{"上半卡池","下半卡池"},SelectedIndex=p.Phase,Width=150};
            var dates=Ui.Stack(6);var target=Ui.Horizontal(10);target.Children.Add(Ui.Text("目标版本",12));target.Children.Add(versions);target.Children.Add(phase);dates.Children.Add(target);
            var customStart=new Grid{ColumnSpacing=10,RowSpacing=6};customStart.ColumnDefinitions.Add(new());customStart.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var dateInputs=Ui.Horizontal(8);dateInputs.Children.Add(startDate);dateInputs.Children.Add(startTime);customStart.Children.Add(dateInputs);
            var nowOption=Ui.Horizontal(6);nowOption.Children.Add(Ui.Text("从当前时间开始",12));nowOption.Children.Add(current);Grid.SetColumn(nowOption,1);customStart.Children.Add(nowOption);
            customStart.SizeChanged+=(s,e)=>{bool narrow=e.NewSize.Width<620;if(customStart.RowDefinitions.Count==0){customStart.RowDefinitions.Add(new());customStart.RowDefinitions.Add(new(){Height=GridLength.Auto});}Grid.SetColumn(nowOption,narrow?0:1);Grid.SetRow(nowOption,narrow?1:0);};dates.Children.Add(customStart);
            var endInfo=Ui.Text("",12,false,true);dates.Children.Add(endInfo);
            var versionPlans241=Ui.Stack(5);Action redrawPlans241=()=>{};
            bool ready=false;var saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
            PullSavings231.Income[] generated=Array.Empty<PullSavings231.Income>();DateTimeOffset from=now,begin=now,until=now;
            var list=new ListView{MaxHeight=390,MinHeight=90,IsItemClickEnabled=true,SelectionMode=ListViewSelectionMode.None,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            list.ItemTemplate=(DataTemplate)XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
             <Grid Padding="8,7" ColumnSpacing="12"><Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
              <StackPanel Spacing="3"><TextBlock Text="{Binding Name}" FontWeight="SemiBold" TextWrapping="Wrap"/><TextBlock Text="{Binding Date}" FontSize="11" Opacity=".7"/></StackPanel>
              <TextBlock Grid.Column="1" Text="{Binding Amount}" FontSize="12" VerticalAlignment="Center"/>
             </Grid>
            </DataTemplate>
            """);
            void SaveSoon(){if(!ready)return;saveTimer.Stop();saveTimer.Start();}
            void DrawLedger()
            {
                var limit=savingsLedgerEndpoint231==0?begin:until;
                list.ItemsSource=generated.Where(x=>x.At>=from&&x.At<=limit).OrderBy(x=>x.At).Select(x=>new SavingsLedgerRow231(x)).ToArray();
            }
            FrameworkElement Summary(string label,PullSavings231.Result r,bool past)
            {
                var card=Ui.Stack(5);card.Children.Add(Ui.Text(label,15,true));
                var line=Ui.Horizontal(7);line.Children.Add(SavingsVisuals231.Resource(game,"tickets",25));line.Children.Add(Ui.Text(r.TotalPulls.ToString("N0")+" "+L10n.T("抽"),27,true));foreach(var tag in PullSavings231.Badges241(p))line.Children.Add(new Border{Child=Ui.Text(tag,11,true),Background=Ui.PanelBrush(),CornerRadius=new CornerRadius(5),Padding=new Thickness(6,2,6,2),VerticalAlignment=VerticalAlignment.Center});card.Children.Add(line);
                card.Children.Add(Ui.Text(string.Format(L10n.T("条件保底总计 {0} 抽"),r.MinimumPulls.ToString("N0")),12,true));
                card.Children.Add(Ui.Text(string.Format(L10n.T("新增保底：{0} {1} · {2} {3} · 共{4}抽"),r.MinimumCurrency.ToString("N0"),L10n.T(PullSavings231.Currency(game)),r.MinimumTickets.ToString("N0"),L10n.T(PullSavings231.Ticket(game)),r.MinimumNewPulls.ToString("N0")),12));
                card.Children.Add(Ui.Text(string.Format(L10n.T("含预估新增：{0} {1} · {2} {3}"),r.Currency.ToString("N0"),L10n.T(PullSavings231.Currency(game)),r.Tickets.ToString("N0"),L10n.T(PullSavings231.Ticket(game))),12,false,true));
                card.Children.Add(Ui.Text(string.Format(L10n.T("合并余额后余 {0} {1}"),r.Remainder,L10n.T(PullSavings231.Currency(game))),12,false,true));
                if(p.Discount)card.Children.Add(Ui.Text(string.Format(L10n.T("九折模型等效 {0} 抽"),r.Equivalent.ToString("N0")),15,true));
                if(r.Premium>0)card.Children.Add(Ui.Text(string.Format(L10n.T("新增付费货币 {0} · {1}"),r.Premium.ToString("N0"),L10n.T(p.IncludePremium?"已计入":"未计入")),11,false,true));
                if(past)card.Children.Add(Ui.Text("该时点已过，以当前余额展示，不回推历史。",11,false,true));
                return Ui.Card(card);
            }
            void Recalculate()
            {
                if(versions.SelectedIndex<0)return;var v=periods[versions.SelectedIndex];p.Version=v.Version;p.Phase=phase.SelectedIndex;
                var tickNow=VersionCalendar23.Now;from=p.UseNow?VersionCalendar23.Time(tickNow.Date,tickNow.Hour,tickNow.Minute):VersionCalendar23.Time(startDate.Date?.Date??now.Date,startTime.Time.Hours,startTime.Time.Minutes);p.Start=VersionCalendar23.Stored(from);
                begin=v.At(p.Phase);until=string.IsNullOrEmpty(p.EndOverride)?(p.Phase==0?v.Lower:v.End).AddMinutes(-1):PullSavings231.Parse(p.EndOverride);
                endInfo.Text=L10n.T("北京时间 UTC+8")+" · "+begin.ToString("yyyy-MM-dd HH:mm")+" → "+until.ToString("yyyy-MM-dd HH:mm")+" · "+L10n.T("结束时间可校正");
                generated=PullSavings231.Generate(game,p,periods,from,until);redrawPlans241();
                var a=PullSavings231.Calculate(p,generated,from,begin);var b=PullSavings231.Calculate(p,generated,from,until);
                var cards=new Grid{ColumnSpacing=10,RowSpacing=10};cards.ColumnDefinitions.Add(new ColumnDefinition());cards.ColumnDefinitions.Add(new ColumnDefinition());var ca=Summary("卡池开始时（含预估）",a,begin<from);var cb=Summary("卡池结束时（含预估）",b,until<from);cards.RowDefinitions.Add(new());cards.RowDefinitions.Add(new(){Height=GridLength.Auto});cards.Children.Add(ca);Grid.SetColumn(cb,1);cards.Children.Add(cb);cards.SizeChanged+=(s,e)=>{bool narrow=e.NewSize.Width<650;Grid.SetColumn(cb,narrow?0:1);Grid.SetRow(cb,narrow?1:0);Grid.SetColumnSpan(ca,narrow?2:1);Grid.SetColumnSpan(cb,narrow?2:1);};forecast.Content=cards;
                long held=p.Stock.Currency+(p.IncludePremium?p.Stock.Premium:0);ownedInfo.Text=string.Format(L10n.T("现有资源折合 {0} 抽，余 {1} {2}"),p.Stock.Tickets+held/160,held%160,L10n.T(PullSavings231.Currency(game)));
                topUpInfo.Text=string.Format(L10n.T("计划充值 ¥{0} · 可得 {1} {2}"),p.TopUps.Sum(x=>(long)x.Price*x.Count).ToString("N0"),p.TopUps.Sum(PullSavings231.PackYield).ToString("N0"),L10n.T(PullSavings231.Premium(game)));
                var result=savingsLedgerEndpoint231==0?a:b;var pieBody=Ui.Stack(6);pieBody.Children.Add(Ui.Heading("新增资源来源", "\uEB05",17));
                pieBody.Children.Add(SavingsVisuals231.Pie(game,p,result,i=>_ = Dialog(PullSavings231.Categories[i],Ui.Text(string.Join("\n",result.Items.Where(x=>x.Category==PullSavings231.Categories[i]).GroupBy(x=>x.Name).Select(g=>L10n.T(g.Key)+" · "+g.Sum(x=>x.Currency).ToString("N0")+" / "+g.Sum(x=>x.Tickets).ToString("N0")+" / "+g.Sum(x=>x.Premium).ToString("N0")))),"关闭")));
                pieBody.Children.Add(Ui.Text("图表仅统计期间新增资源；分类保留小数，总抽数合并余额后统一取整。",11,false,true));graph.Content=Ui.Card(pieBody);DrawLedger();
            }
            saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Safe(()=>{Recalculate();State.SaveSavingsProfile(game,p);});};body.Unloaded+=(s,e)=>{saveTimer.Stop();if(ready)Safe(()=>State.SaveSavingsProfile(game,p));};
            current.Toggled+=(s,e)=>{p.UseNow=current.IsOn;startDate.IsEnabled=startTime.IsEnabled=!p.UseNow;SaveSoon();};startDate.DateChanged+=(s,e)=>SaveSoon();startTime.TimeChanged+=(s,e)=>SaveSoon();
            versions.SelectionChanged+=(s,e)=>{p.EndOverride=null;SaveSoon();};phase.SelectionChanged+=(s,e)=>{p.EndOverride=null;SaveSoon();};
            dates.Children.Add(Ui.Button("校正卡池结束时间",()=>_ = SafeAsync(async()=>{
                var date=new CalendarDatePicker{Date=until,Width=170};var time=new TimePicker{ClockIdentifier="24HourClock",Time=until.TimeOfDay};var form=Ui.Stack(9);form.Children.Add(Ui.Text("仅调整本次攒抽目标的结束时间，不改变后续版本。",12,false,true));form.Children.Add(date);form.Children.Add(time);
                if(await Dialog("校正卡池结束时间",form,"保存",validate:()=>date.Date!=null&&VersionCalendar23.Time(date.Date.Value.Date,time.Time.Hours,time.Time.Minutes)>begin)!=ContentDialogResult.Primary)return;
                p.EndOverride=VersionCalendar23.Stored(VersionCalendar23.Time(date.Date.Value.Date,time.Time.Hours,time.Time.Minutes));State.SaveSavingsProfile(game,p);Recalculate();
            }),"\uE70F"));body.Children.Add(Ui.Card(dates));body.Children.Add(forecast);
            var holdings=Ui.Stack(6);holdings.Children.Add(Ui.Heading("已有资源", "\uE8EF",17));var inputs=new Grid{ColumnSpacing=12};for(int i=0;i<3;i++)inputs.ColumnDefinitions.Add(new ColumnDefinition());
            NumberBox Input(string title,string icon,long value,int column,Action<long> set)
            {
                var stack=Ui.Stack(6);var heading=Ui.Horizontal(6);heading.Children.Add(SavingsVisuals231.Resource(game,icon,25));heading.Children.Add(Ui.Text(title,13,true));stack.Children.Add(heading);
                var number=Amount231(value);number.HorizontalAlignment=HorizontalAlignment.Stretch;number.Width=double.NaN;stack.Children.Add(number);number.ValueChanged+=(s,e)=>{if(double.IsNaN(number.Value))return;set((long)number.Value);SaveSoon();};Grid.SetColumn(stack,column);inputs.Children.Add(stack);return number;
            }
            Input(PullSavings231.Currency(game),"currency",p.Stock.Currency,0,v=>p.Stock.Currency=v);Input(PullSavings231.Ticket(game),"tickets",p.Stock.Tickets,1,v=>p.Stock.Tickets=v);Input(PullSavings231.Premium(game),"premium",p.Stock.Premium,2,v=>p.Stock.Premium=v);holdings.Children.Add(inputs);
            var premium=Switch231("计入付费货币",p.IncludePremium);premium.Toggled+=(s,e)=>{p.IncludePremium=premium.IsOn;SaveSoon();};holdings.Children.Add(Ui.Row("将付费货币计入抽数",premium,"创世结晶／古老梦华按1:1转换，再以160:1折算抽数。"));
            var discount=Switch231("九折抽卡估算",p.Discount);discount.Toggled+=(s,e)=>{p.Discount=discount.IsOn;SaveSoon();};holdings.Children.Add(Ui.Row("九折抽卡估算（四星均满命）",discount,"基础可用抽数与九折返还模型分开展示，例如90抽估算为100抽。"));
            holdings.Children.Add(ownedInfo);
            var imports=Ui.Horizontal(8);imports.Children.Add(Ui.Button("导入现有资源",()=>_ = SafeAsync(()=>ImportSavings231(game,p)),"\uE8B5"));imports.Children.Add(Ui.Button("导出资源模板",()=>_ = SafeAsync(async()=>{string file=await SaveFile("Phainon-Resources-"+game.Id);if(file==null)return;if(new[]{"launcher.json","fps_config.json","play-time.json","genshin-wishes.json","star-rail-wishes.json"}.Any(n=>string.Equals(Path.GetFullPath(file),Path.Combine(DataDirectory,n),StringComparison.OrdinalIgnoreCase)))throw new IOException("请选择其他位置，避免覆盖本地存档或设置。");File.WriteAllText(file,PullSavings231.Template(game,p.Stock));ShowNotice("资源模板已导出。");}),"\uE898"));holdings.Children.Add(imports);body.Children.Add(Ui.Card(holdings));
            var daily=Switch231("今日已领取日常",p.DailyClaimedToday);daily.Toggled+=(s,e)=>{p.DailyClaimedToday=daily.IsOn;SaveSoon();};
            var moon=Amount231(p.MoonDays,0,180);moon.ValueChanged+=(s,e)=>{if(double.IsNaN(moon.Value))return;p.MoonDays=(int)moon.Value;SaveSoon();};
            var claimed=Switch231("今日已领月卡",p.MoonClaimedToday);claimed.Toggled+=(s,e)=>{p.MoonClaimedToday=claimed.IsOn;SaveSoon();};
            var renew=Switch231("计划续购月卡",p.RenewMoon);renew.Toggled+=(s,e)=>{p.RenewMoon=renew.IsOn;SaveSoon();};
            if(game==Game.Genshin)
            {
                string planKey="";
                redrawPlans241=()=>
                {
                    var active=PullSavings231.ActiveVersions241(periods,from,until);
                    string key=string.Join(",",active.Select(v=>v.Version));if(key==planKey)return;planKey=key;versionPlans241.Children.Clear();
                    versionPlans241.Children.Add(Ui.Text("新UP默认每版本1位，主线每版本最多1次，地图默认0次，奇域每版本刷新60。奖励默认版末计入，可在明细改领取日期。",12,false,true));
                    foreach(var rule in p.Rules.Where(PullSavings231.VersionPlanRule))
                    {
                        var enabled=Switch231(rule.Name,rule.Enabled); enabled.Toggled+=(s,e)=>{rule.Enabled=enabled.IsOn;SaveSoon();};
                        var actions=Ui.Horizontal(7);actions.Children.Add(enabled);actions.Children.Add(Ui.Button("奖励设置",()=>_ = SafeAsync(async()=>{await EditSavingsRule231(game,p,rule);RefreshPage();})));
                        versionPlans241.Children.Add(Ui.Row(rule.Name,actions,rule.Currency+" "+L10n.T(PullSavings231.Currency(game))));
                    }
                    if(active.Length==0)return;
                    var totals=Ui.Stack(4);bool editing=false;var fields=new System.Collections.Generic.List<(NumberBox Input,Func<int> Get)>();
                    NumberBox Total(string title,int value,int max,Action<int> set)
                    {
                        var n=Amount231(value,0,max);n.Width=100;n.ValueChanged+=(s,e)=>{if(editing||double.IsNaN(n.Value))return;set((int)n.Value);editing=true;foreach(var field in fields)field.Input.Value=field.Get();editing=false;SaveSoon();};totals.Children.Add(Ui.Row(title,n));return n;
                    }
                    var up=Total("新UP角色完成次数",active.Sum(v=>p.VersionPlans24[v.Version].NewUpper+p.VersionPlans24[v.Version].NewLower),active.Length*40,count=>{foreach(var v in active){var z=p.VersionPlans24[v.Version];z.NewUpper=Math.Min(20,count);count-=z.NewUpper;z.NewLower=Math.Min(20,count);count-=z.NewLower;}});
                    var story=Total("主线完成次数（每次500）",active.Sum(v=>p.VersionPlans24[v.Version].StoryCount241??0),active.Length,count=>{foreach(var v in active)p.VersionPlans24[v.Version].StoryCount241=count-->0?1:0;});
                    var map=Total("地图探索完成次数（每次400）",active.Sum(v=>p.VersionPlans24[v.Version].MapCount241??0),active.Length*100,count=>{foreach(var v in active){int amount=Math.Min(100,count);p.VersionPlans24[v.Version].MapCount241=amount;count-=amount;}});
                    versionPlans241.Children.Add(totals);
                    var perVersion=Ui.Stack(5);
                    foreach(var v in active)
                    {
                        var plan=p.VersionPlans24[v.Version];var rows=Ui.Stack(4);
                        void Count(string label,Func<int> get,int max,Action<int> set){var n=Amount231(get(),0,max);fields.Add((n,get));n.Width=95;n.ValueChanged+=(s,e)=>{if(editing||double.IsNaN(n.Value))return;set((int)n.Value);editing=true;up.Value=active.Sum(x=>p.VersionPlans24[x.Version].NewUpper+p.VersionPlans24[x.Version].NewLower);story.Value=active.Sum(x=>p.VersionPlans24[x.Version].StoryCount241??0);map.Value=active.Sum(x=>p.VersionPlans24[x.Version].MapCount241??0);editing=false;SaveSoon();};rows.Children.Add(Ui.Row(label,n));}
                        Count("上半新UP角色数量",()=>plan.NewUpper,20,x=>plan.NewUpper=x);Count("下半新UP角色数量",()=>plan.NewLower,20,x=>plan.NewLower=x);
                        Count("主线完成次数（每次500）",()=>plan.StoryCount241??0,1,x=>plan.StoryCount241=x);Count("地图探索完成次数（每次400）",()=>plan.MapCount241??0,100,x=>plan.MapCount241=x);
                        var miliastra=Switch231("奇域任务",plan.Miliastra);miliastra.Toggled+=(s,e)=>{plan.Miliastra=miliastra.IsOn;SaveSoon();};rows.Children.Add(Ui.Row("奇域任务（每版本60）",miliastra));
                        perVersion.Children.Add(new Expander{Header="v"+v.Version,Content=rows,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
                    }
                    versionPlans241.Children.Add(new Expander{Header=L10n.T("按版本调整完成计划"),Content=perVersion,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
                };
                body.Children.Add(new Expander{Header=L10n.T("版本奖励计划"),Content=versionPlans241,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            }
            var options=Ui.Stack(5);options.Children.Add(Ui.Row("今日已领取日常",daily));options.Children.Add(Ui.Row("小月卡剩余天数（含今日）",moon));options.Children.Add(Ui.Row("今日已领取小月卡奖励",claimed));options.Children.Add(Ui.Row("到期后按计划续购小月卡",renew,"仅试算购买所得，每次计划购买计300付费货币；是否折算由上方开关决定。"));
            body.Children.Add(new Expander{Header=L10n.T("日常与月卡"),Content=options,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            var sources=Ui.Stack(5);foreach(var r in p.Rules.Where(rule=>game!=Game.Genshin||!PullSavings231.VersionPlanRule(rule)))
            {
                var enabled=Switch231(r.Name,r.Enabled);enabled.Toggled+=(s,e)=>{r.Enabled=enabled.IsOn;SaveSoon();};var actions=Ui.Horizontal(7);actions.Children.Add(enabled);actions.Children.Add(Ui.Button("设置",()=>_ = SafeAsync(async()=>{await EditSavingsRule231(game,p,r);RefreshPage();})));sources.Children.Add(Ui.Row(r.Name,actions,r.Currency.ToString("N0")+" "+L10n.T(PullSavings231.Currency(game))+" · "+r.Tickets+" "+L10n.T(PullSavings231.Ticket(game))));
            }
            body.Children.Add(new Expander{Header=L10n.T("收入渠道与完成条件"),Content=sources,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            var topups=Ui.Stack(6);topups.Children.Add(topUpInfo);topups.Children.Add(Ui.Text("国服档位预设，可校正。首充资格按游戏和档位独立设置，同档仅第一笔使用双倍。",12,false,true));
            foreach(var pack in p.TopUps)
            {
                var count=Amount231(pack.Count,0,1000);count.Width=74;count.ValueChanged+=(s,e)=>{if(double.IsNaN(count.Value))return;pack.Count=(int)count.Value;SaveSoon();};var twice=Switch231("首充双倍",pack.Double);twice.Toggled+=(s,e)=>{pack.Double=twice.IsOn;SaveSoon();};var actions=Ui.Horizontal(8);actions.Children.Add(Ui.Text("次数",12));actions.Children.Add(count);actions.Children.Add(Ui.Text("首充双倍",12));actions.Children.Add(twice);actions.Children.Add(Ui.Button("校正",()=>_ = SafeAsync(async()=>{await EditTopUp231(game,p,pack);RefreshPage();})));topups.Children.Add(Ui.Row("¥"+pack.Price,actions,pack.Base+" + "+pack.Bonus+" · "+L10n.T("普通赠送")));
            }
            body.Children.Add(new Expander{Header=L10n.T("充值试算"),Content=topups,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            var extras=Ui.Stack(6);extras.Children.Add(Ui.Text("地图探索、激励计划等可填入预计领取日及重复周期。",12,false,true));
            foreach(var extra in p.Extras){var actions=Ui.Horizontal(6);actions.Children.Add(Ui.Button("编辑",()=>_ = SafeAsync(async()=>{await EditSavingsExtra231(game,p,extra);RefreshPage();})));actions.Children.Add(Ui.Button("删除",()=>{p.Extras.Remove(extra);State.SaveSavingsProfile(game,p);RefreshPage();}));extras.Children.Add(Ui.Row(extra.Name,actions,extra.At+" · "+extra.Currency+" / "+extra.Tickets));}
            extras.Children.Add(Ui.Button("添加其他收入",()=>_ = SafeAsync(async()=>{await EditSavingsExtra231(game,p,null);RefreshPage();}),"\uE710"));body.Children.Add(new Expander{Header=L10n.T("其他收入"),Content=extras,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            var endpoint=new ComboBox{ItemsSource=new[]{"卡池开始时明细","卡池结束时明细"},SelectedIndex=savingsLedgerEndpoint231,Width=210};endpoint.SelectionChanged+=(s,e)=>{savingsLedgerEndpoint231=endpoint.SelectedIndex;Recalculate();};body.Children.Add(endpoint);body.Children.Add(graph);
            var ledger=Ui.Stack(6);ledger.Children.Add(Ui.Heading("奖励明细", "\uE8FD",17));ledger.Children.Add(Ui.Text("点击条目可改领取日、数量，或标记已领取／排除。右侧数量依次为原石／星琼、限定票、付费货币。",11,false,true));ledger.Children.Add(Ui.Button("恢复全部明细校正",()=>_ = SafeAsync(async()=>{if(await Dialog("恢复明细校正",Ui.Text("清除当前游戏的单笔校正和已领取标记，保留余额与渠道配置。"),"恢复默认")!=ContentDialogResult.Primary)return;p.Edits.Clear();State.SaveSavingsProfile(game,p);Recalculate();})));ledger.Children.Add(list);body.Children.Add(Ui.Card(ledger));
            list.ItemClick+=(s,e)=>_ = SafeAsync(async()=>{if(e.ClickedItem is SavingsLedgerRow231 row){await EditSavingsIncome231(game,p,row.Income);Recalculate();}});
            var clock=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};clock.Tick+=(s,e)=>Safe(Recalculate);body.Loaded+=(s,e)=>clock.Start();body.Unloaded+=(s,e)=>clock.Stop();
            ready=true;Recalculate();return PageLayout("攒抽计算器","\uE8EF",Ui.Scroll(body),game,g=>_ = SwitchGame(()=>savingsGame231=g),headerExtra:ToolboxBack231(),gameFilter:g=>g.SupportsWishes);
        }
        private static NumberBox Amount231(long value,double minimum=0,double maximum=PullSavings231.Limit)
        {var input=new NumberBox{Value=value,Minimum=minimum,Maximum=maximum,SmallChange=1,LargeChange=10,Width=130,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Compact};input.ValueChanged+=(s,e)=>{if(!double.IsNaN(input.Value)&&input.Value!=Math.Truncate(input.Value))input.Value=Math.Round(input.Value,MidpointRounding.AwayFromZero);};return input;}
        private static ToggleSwitch Switch231(string name,bool value)
        {var toggle=new ToggleSwitch{IsOn=value,OnContent="",OffContent="",MinWidth=0,Width=44};Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle,L10n.T(name));return toggle;}
        private async Task ImportSavings231(Game game,PullSavings231.Profile p)
        {
            string file=await PickFile(new[]{".json",".csv",".txt"});if(file==null)return;if(new FileInfo(file).Length>1048576)throw new InvalidDataException("资源文件不能超过1MB。");
            var imported=PullSavings231.Import(game,File.ReadAllText(file));var form=Ui.Stack(9);form.Children.Add(Ui.Text("将替换文件中提供的余额，未提供的资源保持原值。",12,false,true));
            foreach(var item in imported){long old=item.Key=="Currency"?p.Stock.Currency:item.Key=="Tickets"?p.Stock.Tickets:p.Stock.Premium;string name=item.Key=="Currency"?PullSavings231.Currency(game):item.Key=="Tickets"?PullSavings231.Ticket(game):PullSavings231.Premium(game);form.Children.Add(Ui.Text(L10n.T(name)+" · "+old.ToString("N0")+" → "+item.Value.ToString("N0"),15,true));}
            if(await Dialog("导入现有资源",form,"应用")!=ContentDialogResult.Primary)return;
            foreach(var item in imported){if(item.Key=="Currency")p.Stock.Currency=item.Value;else if(item.Key=="Tickets")p.Stock.Tickets=item.Value;else p.Stock.Premium=item.Value;}State.SaveSavingsProfile(game,p);RefreshPage();ShowNotice("现有资源已导入。");
        }
    }
}
