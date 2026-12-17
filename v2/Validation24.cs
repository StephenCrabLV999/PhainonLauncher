using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace Phainon
{
    internal static class Validation24
    {
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder);var report=new List<string>();
            void Check(bool v,string message){if(!v)throw new InvalidDataException(message);report.Add("PASS "+message);}
            try
            {
                var date=VersionCalendar23.Time(new DateTime(2026,12,6),12);var periods=VersionCalendar23.Generate(Game.Genshin,date,Array.Empty<VersionCalendar23.Correction>());var period=periods.First(p=>p.Upper>date);
                var p=PullSavings231.Normalize(new(),Game.Genshin);foreach(var r in p.Rules)r.Enabled=r.Id is "trial-upper" or "trial-lower";
                var items=PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.End.AddMinutes(-1));
                Check(items.Sum(x=>x.Currency)==80 && items.Single(x=>x.Name.Contains("上半")).At==period.Upper && items.Single(x=>x.Name.Contains("下半")).At==period.Lower,"trial rewards 40 each half");
                Check(PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.Lower.AddMinutes(-1)).Sum(x=>x.Currency)==40,"future lower-half trial not counted early");
                foreach(var r in p.Rules)r.Enabled=r.Id is "new-up" or "story" or "limited-map" or "miliastra";
                p.VersionPlans24[period.Version]=new(){StoryCount241=0,MapCount241=0};
                Check(PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.End.AddMinutes(-1)).Length==0,"explicit zero UP and tasks give no income");
                p.VersionPlans24[period.Version]=new(){NewUpper=2,NewLower=1,MainStory=true,LimitedMap=true,Miliastra=true};
                items=PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.End.AddMinutes(-1));
                Check(items.Sum(x=>x.Currency)==1140 && items.Count(x=>x.Name.Contains("UP"))==2,"UP rewards multiplied and optional tasks once per version");
                var claimed=items.First();p.Edits[claimed.Id]=new(){Currency=claimed.Currency,Excluded=true,Estimated=true};
                var result=PullSavings231.Calculate(p,PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.End.AddMinutes(-1)),period.Upper,period.End);
                Check(result.Currency==1140-claimed.Currency,"claimed optional reward excluded");
                foreach(var r in p.Rules)r.Enabled=r.Id=="preview";var preview=PullSavings231.Generate(Game.Genshin,p,periods,period.Upper,period.End.AddMinutes(-1)).Single();
                var monday=period.Lower.Date.AddDays(-((int)period.Lower.DayOfWeek+6)%7);
                Check(preview.At.Date==monday.AddDays(11) && preview.Currency==300,"preview code next calendar week Friday");
                var old=new PullSavings231.Profile{Rules=new(){new(){Id="preview",Schedule="end",Currency=300,OffsetDays=2}}};PullSavings231.Normalize(old,Game.Genshin);PullSavings231.Normalize(old,Game.Genshin);
                Check(old.Rules.Single(x=>x.Id=="preview").Schedule=="preview-friday" && old.Rules.Single(x=>x.Id=="preview").OffsetDays==2 && old.Rules.Select(x=>x.Id).Distinct().Count()==old.Rules.Count,"old rule migration is idempotent and preserves edits");
                Check(GameDownloads24.NormalizeFolder("D:\\",Game.Genshin)=="D:\\GENSHIN IMPACT","drive root gets game subfolder");
                bool rejected=false;try{using var denied=new GameDownloads24(folder,true);}catch(InvalidOperationException){rejected=true;}Check(rejected,"minimal mode cannot initialize downloads");
                string storage=Path.Combine(folder,"download-state-fixture");AppStorage.Initialize(storage);
                using(var downloads=new GameDownloads24(storage,false))
                {
                    downloads.Jobs[Game.Genshin.Id]=new(){Request=new(){Game=Game.Genshin.Id,Operation="Predownload",InstallPath=Path.Combine(storage,"game")},Status=new(){State="Finish"},PreCompleted="7.3.0"};
                    downloads.Pause(Game.Genshin);Check(downloads.Get(Game.Genshin).Status.State=="Finish","exit pause does not change completed download state");
                    downloads.Jobs[Game.Rail.Id]=new(){Request=new(){Game=Game.Rail.Id,Operation="Install",InstallPath=Path.Combine(storage,"rail")},Status=new(){State="Paused"}};
                    downloads.Cancel(Game.Rail).GetAwaiter().GetResult();
                }
                using(var restored=new GameDownloads24(storage,false))Check(restored.Get(Game.Rail).Status.State=="Canceled" && restored.Get(Game.Genshin).PreCompleted=="7.3.0","canceled tasks and completed predownload version survive restart without a worker");
                File.WriteAllLines(Path.Combine(folder,"validation24.txt"),report);return 0;
            }
            catch(Exception e){File.WriteAllLines(Path.Combine(folder,"validation24.txt"),report.Append("FAIL "+e));return 1;}
        }
    }
}
