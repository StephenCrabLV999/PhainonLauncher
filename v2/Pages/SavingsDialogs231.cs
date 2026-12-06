using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private async Task EditVersionPlan24(PullSavings231.Profile p,string version)
        {
            var plan=p.VersionPlans24.GetValueOrDefault(version)??new PullSavings231.VersionPlan24();
            var upper=Amount231(plan.NewUpper,0,20);var lower=Amount231(plan.NewLower,0,20);
            var story=Switch231("计划完成主线任务",plan.MainStory);var map=Switch231("计划完成限时地图探索",plan.LimitedMap);var miliastra=Switch231("计划完成奇域任务",plan.Miliastra);
            var form=Ui.Stack(10);form.Children.Add(Ui.Row("上半新UP角色数量",upper));form.Children.Add(Ui.Row("下半新UP角色数量",lower));form.Children.Add(Ui.Row("计划完成主线任务（500）",story));form.Children.Add(Ui.Row("计划完成限时地图探索（400）",map));form.Children.Add(Ui.Row("计划完成奇域任务（60）",miliastra));
            if(await Dialog(version+" · "+L10n.T("版本奖励计划"),form,"保存",validate:()=>!double.IsNaN(upper.Value)&&!double.IsNaN(lower.Value))!=ContentDialogResult.Primary)return;
            p.VersionPlans24[version]=new PullSavings231.VersionPlan24{NewUpper=(int)upper.Value,NewLower=(int)lower.Value,MainStory=story.IsOn,LimitedMap=map.IsOn,Miliastra=miliastra.IsOn};State.SaveSavingsProfile(Game.Genshin,p);
        }
        private async Task EditSavingsRule231(Game game,PullSavings231.Profile p,PullSavings231.Rule r)
        {
            var form=Ui.Stack(10);var currency=Amount231(r.Currency);var tickets=Amount231(r.Tickets);var offset=Amount231(r.OffsetDays,-42,42);
            var estimate=Switch231("计入预估",r.Estimated);var pending=Switch231("本期尚未领取",r.PendingCurrent);
            if(r.Id=="endgame")
            {var mode=new ComboBox{ItemsSource=new[]{"普通模式（800）","星启模式（900）","自定义"},SelectedIndex=r.Currency==800?0:r.Currency==900?1:2,Width=230};mode.SelectionChanged+=(s,e)=>{if(mode.SelectedIndex<2)currency.Value=mode.SelectedIndex==0?800:900;};form.Children.Add(Ui.Row("高难奖励模式",mode));}
            form.Children.Add(Ui.Row(PullSavings231.Currency(game),currency));form.Children.Add(Ui.Row(PullSavings231.Ticket(game),tickets));form.Children.Add(Ui.Row("计入预估",estimate,"未知实际领取日的奖励放入预估合计，条件保底单独显示。"));form.Children.Add(Ui.Row("当前周期尚未领取",pending,"将当前仍有效、尚未领取的周期奖励计入起始时点。"));form.Children.Add(Ui.Row("预计领取日偏移（天）",offset,"在该渠道的默认领取时间上调整，单笔奖励也可在明细中校正。"));
            if(r.Id=="endgame")form.Children.Add(Ui.Text("重置日未指定，默认以版更后首个周一04:00、再间隔14天推算三期，可逐期校正。",12,false,true));
            if(r.Id=="signin")form.Children.Add(Ui.Text("默认第7日计入整期10票；若已领取部分，可在明细中修改剩余数量和日期。",12,false,true));
            if(await Dialog(r.Name,form,"保存",validate:()=>!double.IsNaN(currency.Value)&&!double.IsNaN(tickets.Value)&&!double.IsNaN(offset.Value))!=ContentDialogResult.Primary)return;
            r.Currency=(long)currency.Value;r.Tickets=(long)tickets.Value;r.OffsetDays=(int)offset.Value;r.Estimated=estimate.IsOn;r.PendingCurrent=pending.IsOn;State.SaveSavingsProfile(game,p);ShowNotice("收入渠道已保存。");
        }
        private async Task EditTopUp231(Game game,PullSavings231.Profile p,PullSavings231.TopUp pack)
        {
            var form=Ui.Stack(10);var price=Amount231(pack.Price,0,100000);var amount=Amount231(pack.Base);var bonus=Amount231(pack.Bonus);
            form.Children.Add(Ui.Row("档位金额（元）",price));form.Children.Add(Ui.Row("基础付费货币",amount));form.Children.Add(Ui.Row("普通额外赠送",bonus));form.Children.Add(Ui.Text("首充双倍按基础数量乘2，其他次数使用基础数量加普通赠送。",12,false,true));
            if(await Dialog("校正充值档位",form,"保存",validate:()=>!double.IsNaN(price.Value)&&!double.IsNaN(amount.Value)&&!double.IsNaN(bonus.Value))!=ContentDialogResult.Primary)return;
            pack.Price=(int)price.Value;pack.Base=(long)amount.Value;pack.Bonus=(long)bonus.Value;State.SaveSavingsProfile(game,p);ShowNotice("充值档位已保存。");
        }
        private async Task EditSavingsExtra231(Game game,PullSavings231.Profile p,PullSavings231.Extra existing)
        {
            var item=existing??new PullSavings231.Extra{At=VersionCalendar23.Stored(VersionCalendar23.Now)};var at=PullSavings231.Parse(item.At);
            var name=new TextBox{Text=item.Name,MaxLength=80,Width=260};var currency=Amount231(item.Currency);var tickets=Amount231(item.Tickets);var date=new CalendarDatePicker{Date=at,Width=180};var time=new TimePicker{ClockIdentifier="24HourClock",Time=at.TimeOfDay};var estimate=Switch231("计入预估",item.Estimated);
            string[] keys={"Once","Daily","Weekly","Monthly","Version"};var repeat=new ComboBox{ItemsSource=new[]{"一次性","每日","每周","每月","每版本（42天）"},SelectedIndex=Math.Max(0,Array.IndexOf(keys,item.Repeat)),Width=210};
            var form=Ui.Stack(9);form.Children.Add(Ui.Row("名称",name));form.Children.Add(Ui.Row(PullSavings231.Currency(game),currency));form.Children.Add(Ui.Row(PullSavings231.Ticket(game),tickets));form.Children.Add(Ui.Row("首次领取日期",date));form.Children.Add(Ui.Row("领取时间（UTC+8）",time));form.Children.Add(Ui.Row("重复周期",repeat));form.Children.Add(Ui.Row("计入预估",estimate));
            if(await Dialog("其他收入",form,"保存",validate:()=>!string.IsNullOrWhiteSpace(name.Text)&&date.Date!=null&&!double.IsNaN(currency.Value)&&!double.IsNaN(tickets.Value))!=ContentDialogResult.Primary)return;
            item.Name=name.Text.Trim();item.Currency=(long)currency.Value;item.Tickets=(long)tickets.Value;item.At=VersionCalendar23.Stored(VersionCalendar23.Time(date.Date.Value.Date,time.Time.Hours,time.Time.Minutes));item.Repeat=keys[repeat.SelectedIndex];item.Estimated=estimate.IsOn;if(existing==null)p.Extras.Add(item);State.SaveSavingsProfile(game,p);
        }
        private async Task EditSavingsIncome231(Game game,PullSavings231.Profile p,PullSavings231.Income income)
        {
            var form=Ui.Stack(9);var currency=Amount231(income.Currency);var tickets=Amount231(income.Tickets);var premium=Amount231(income.Premium);var date=new CalendarDatePicker{Date=income.At,Width=180};var time=new TimePicker{ClockIdentifier="24HourClock",Time=income.At.TimeOfDay};var excluded=Switch231("已领取／排除",income.Excluded);var estimated=Switch231("计入预估",income.Estimated);
            form.Children.Add(Ui.Text(income.Name,16,true));form.Children.Add(Ui.Row(PullSavings231.Currency(game),currency));form.Children.Add(Ui.Row(PullSavings231.Ticket(game),tickets));form.Children.Add(Ui.Row(PullSavings231.Premium(game),premium));form.Children.Add(Ui.Row("预计领取日",date));form.Children.Add(Ui.Row("领取时间（UTC+8）",time));form.Children.Add(Ui.Row("已领取／排除",excluded));form.Children.Add(Ui.Row("计入预估",estimated));
            var result=await Dialog("调整奖励明细",form,"保存","恢复此项默认",validate:()=>date.Date!=null&&!double.IsNaN(currency.Value)&&!double.IsNaN(tickets.Value)&&!double.IsNaN(premium.Value));
            if(result==ContentDialogResult.Primary)
            {
                var stored=VersionCalendar23.Stored(VersionCalendar23.Time(date.Date.Value.Date,time.Time.Hours,time.Time.Minutes));
                var previous=p.Edits.TryGetValue(income.Id,out var edit)?edit.At:null;
                p.Edits[income.Id]=new PullSavings231.EventEdit{At=stored==VersionCalendar23.Stored(income.At)?previous:stored,Currency=(long)currency.Value,Tickets=(long)tickets.Value,Premium=(long)premium.Value,Excluded=excluded.IsOn,Estimated=estimated.IsOn};
            }
            else if(result==ContentDialogResult.Secondary)p.Edits.Remove(income.Id);else return;State.SaveSavingsProfile(game,p);ShowNotice("奖励明细已更新。");
        }
    }
}
