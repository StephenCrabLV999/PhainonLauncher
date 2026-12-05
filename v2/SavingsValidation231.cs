using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Phainon
{
    internal static class SavingsValidation231
    {
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder);var report=new List<string>();
            void Assert(bool value,string reason){if(!value)throw new InvalidDataException(reason);}
            PullSavings231.Profile Only(Game g,string id){var p=PullSavings231.Normalize(new(),g);foreach(var r in p.Rules)r.Enabled=r.Id==id;return p;}
            bool Refused(Action action){try{action();return false;}catch(Exception e)when(e is InvalidDataException or System.Text.Json.JsonException or ArgumentException){return true;}}
            var now=VersionCalendar23.Time(new DateTime(2026,12,5),12);
            var gi=VersionCalendar23.Generate(Game.Genshin,now,Array.Empty<VersionCalendar23.Correction>());var rail=VersionCalendar23.Generate(Game.Rail,now,Array.Empty<VersionCalendar23.Correction>());
            try
            {
                var zzz=VersionCalendar23.Generate(Game.Zenless,now,Array.Empty<VersionCalendar23.Correction>());
                Assert(zzz.Single(p=>p.Version=="3.4").Lower==VersionCalendar23.Time(new DateTime(2027,1,1),12)&&zzz.Single(p=>p.Version=="3.5").Upper.Date==new DateTime(2027,1,13),"Zenless special half must not shift later versions");
                var p=Only(Game.Genshin,"anniversary");var incomes=PullSavings231.Generate(Game.Genshin,p,gi,now,VersionCalendar23.Time(new DateTime(2027,12,31)));
                Assert(incomes.Length==1&&incomes[0].Tickets==20&&incomes[0].Id.EndsWith("/8.0"),"20 tickets go to the version containing Sep 28");
                var shifted=VersionCalendar23.Generate(Game.Genshin,now,new[]{new VersionCalendar23.Correction{Game=Game.Genshin.Id,Version="8.1",Upper="2027-09-20T11:00"}});
                incomes=PullSavings231.Generate(Game.Genshin,p,shifted,now,VersionCalendar23.Time(new DateTime(2027,12,31)));
                Assert(incomes.Length==1&&incomes[0].Id.EndsWith("/8.1"),"anniversary ownership must follow corrected version dates");
                p=Only(Game.Genshin,"gift74");incomes=PullSavings231.Generate(Game.Genshin,p,gi,now,VersionCalendar23.Time(new DateTime(2028,1,1)));Assert(incomes.Length==1&&incomes[0].Tickets==20,"7.4 gift only once");
                p=Only(Game.Rail,"return");var v54=rail.Single(v=>v.Version=="5.4");incomes=PullSavings231.Generate(Game.Rail,p,rail,v54.Upper,v54.End.AddMinutes(-1));Assert(incomes.Length==1&&incomes[0].Currency==480,".4 return event must be eligible");
                p=Only(Game.Rail,"extra-signin");Assert(PullSavings231.Generate(Game.Rail,p,rail,v54.Upper,v54.End.AddMinutes(-1)).Length==0,".4 does not add the separate .0/.2/.7 gift");
                p=Only(Game.Genshin,"daily");p.DailyClaimedToday=false;var before=VersionCalendar23.Time(new DateTime(2026,12,5),3,59);var reset=VersionCalendar23.Time(new DateTime(2026,12,5),4);
                Assert(PullSavings231.Generate(Game.Genshin,p,gi,before,reset).Sum(x=>x.Currency)==120,"game-day reset at 04:00 and unclaimed prior day");p.DailyClaimedToday=true;Assert(PullSavings231.Generate(Game.Genshin,p,gi,before,reset).Sum(x=>x.Currency)==60,"already-claimed daily excluded");
                p=Only(Game.Genshin,"");p.RenewMoon=true;p.MoonDays=0;p.MoonClaimedToday=true;var monthStart=VersionCalendar23.Time(new DateTime(2026,12,5),4);var monthEnd=VersionCalendar23.Time(new DateTime(2027,1,3),23,59);
                incomes=PullSavings231.Generate(Game.Genshin,p,gi,monthStart,monthEnd);Assert(incomes.Sum(x=>x.Currency)==2700&&incomes.Sum(x=>x.Premium)==300,"new 30-day moon yields daily 2700 plus one purchase 300");
                p.RenewMoon=false;p.MoonDays=5;p.MoonClaimedToday=false;incomes=PullSavings231.Generate(Game.Genshin,p,gi,monthStart,monthEnd);Assert(incomes.Sum(x=>x.Currency)==450&&incomes.Sum(x=>x.Premium)==0,"owned moon expiry and no repeated purchase gift");
                Assert(PullSavings231.PackYield(new(){Base=60,Bonus=10,Count=3,Double=true})==260,"only first same-tier purchase doubles");Assert(PullSavings231.Discounted(90)==100&&PullSavings231.Discounted(8)==8&&PullSavings231.Discounted(18)==20,"nine-for-ten block math");
                p=Only(Game.Genshin,"");p.Stock.Currency=159;p.Stock.Tickets=1;var one=new PullSavings231.Income("test","test",PullSavings231.Categories[0],now,1,0,0,false);var estimate=one with{Id="estimate",Currency=160,Estimated=true};var excluded=one with{Id="claimed",Currency=1000,Excluded=true};
                var result=PullSavings231.Calculate(p,new[]{one,estimate,excluded},now,now);Assert(result.TotalPulls==3&&result.MinimumPulls==2&&result.Remainder==0&&result.Currency==161,"combined remainders, estimates and claimed exclusion");
                p.Stock.Premium=160;p.IncludePremium=false;Assert(PullSavings231.Calculate(p,new[]{one},now,now).TotalPulls==2,"premium off");p.IncludePremium=true;Assert(PullSavings231.Calculate(p,new[]{one},now,now).TotalPulls==3,"premium on");
                p=Only(Game.Genshin,"");p.Extras.Add(new(){At="2027-01-31T12:00",Currency=1,Repeat="Monthly"});incomes=PullSavings231.Generate(Game.Genshin,p,gi,now,VersionCalendar23.Time(new DateTime(2027,3,31),13));Assert(incomes.Any(x=>x.At.Date==new DateTime(2027,3,31)),"monthly day-of-month must not drift after February");
                p=Only(Game.Genshin,"abyss");p.Rules.Single(x=>x.Id=="abyss").PendingCurrent=true;incomes=PullSavings231.Generate(Game.Genshin,p,gi,VersionCalendar23.Time(new DateTime(2027,1,5),12),VersionCalendar23.Time(new DateTime(2027,1,6)));Assert(incomes.Length==1&&incomes[0].Currency==800,"active abyss period before current month must remain claimable");
                var loaded=PullSavings231.Import(Game.Genshin,"{\"game\":\"genshin\",\"stock\":{\"原石\":1600,\"纠缠之缘\":5}}");Assert(loaded["Currency"]==1600&&loaded["Tickets"]==5&&!loaded.ContainsKey("Premium"),"partial JSON import");
                loaded=PullSavings231.Import(Game.Rail,"星琼,320\n星轨专票,4");Assert(loaded["Currency"]==320&&loaded["Tickets"]==4,"CSV import");
                loaded=PullSavings231.Import(Game.Genshin,"\"原石\",\"1,600\"\n纠缠之缘：5");Assert(loaded["Currency"]==1600&&loaded["Tickets"]==5,"quoted CSV and plain-text resource import");
                Assert(Refused(()=>PullSavings231.Import(Game.Genshin,"{\"原石\":-1}"))&&Refused(()=>PullSavings231.Import(Game.Genshin,"{\"原石\":1.5}"))&&Refused(()=>PullSavings231.Import(Game.Genshin,"{\"game\":\"starrail\",\"stock\":{\"星琼\":100}}")),"negative, fractional and wrong-game imports rejected");
                var stock=new PullSavings231.Stock{Currency=1234,Tickets=8,Premium=99};loaded=PullSavings231.Import(Game.Genshin,PullSavings231.Template(Game.Genshin,stock));Assert(loaded.Count==3&&loaded["Premium"]==99,"export template roundtrip");
                var state=new LauncherState(Path.Combine(folder,"data"),AppContext.BaseDirectory);p=Only(Game.Genshin,"daily");p.Stock=stock;state.SaveSavingsProfile(Game.Genshin,p);var reload=new LauncherState(Path.Combine(folder,"data"),AppContext.BaseDirectory);Assert(reload.SavingsProfile(Game.Genshin).Stock.Currency==1234&&reload.SavingsProfile(Game.Rail).Stock.Currency==0,"game settings isolation and persistence");
                string backup=Path.Combine(folder,"savings-backup.phainonbackup"),restored=Path.Combine(folder,"restored");
                DataBackup.Export(Path.Combine(folder,"data"),backup);Directory.CreateDirectory(restored);DataBackup.Restore(restored,backup,false,false);
                Assert(new LauncherState(restored,AppContext.BaseDirectory).SavingsProfile(Game.Genshin).Stock.Currency==1234,"full data backup must preserve savings balances and rules");
                state.SaveSavingsProfile(Game.Genshin,PullSavings231.Normalize(new(),Game.Genshin));state.CompleteOnboarding();state.SetLanguage("zh-CN");state.SetReleaseNoticeEnabled(false);state.SetUpdatePreferences(false,false);state.SetCloseBehavior("Exit");
                report.Add("PASS: Zenless special date; anniversary version follows corrections; 7.4 and Rail .4 gifts; 04:00 reset; moon expiry/renewal; first-double once; stock remainders; estimate and claimed isolation; nine-discount; monthly recurrence; JSON/CSV and invalid import rejection; per-game persistence and complete backup restore.");
                File.WriteAllLines(Path.Combine(folder,"savings-validation.txt"),report);return 0;
            }
            catch(Exception error){report.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(folder,"savings-validation.txt"),report);return 1;}
        }
    }
}
