using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace Phainon
{
    internal static class Validation241
    {
        internal static int Live(string folder)
        {
            Directory.CreateDirectory(folder);AppStorage.Initialize(folder);var report=new List<string>();
            try
            {
                foreach(var game in Game.All)
                {
                    var result=RedemptionCodes241.Refresh(game,RedemptionCodes241.Load(game),false,default).GetAwaiter().GetResult();
                    if(result.LastSuccess==null||!result.Codes.Any(c=>c.Region=="CN")||!result.Codes.Any(c=>c.Region=="Global"))throw new InvalidDataException(game.Id+" missing region; "+string.Join(";",result.Failures));
                    report.Add("PASS "+game.Id+" live refresh CN="+result.Codes.Count(c=>c.Region=="CN")+" Global="+result.Codes.Count(c=>c.Region=="Global")+" failed_sources="+result.Failures.Length);
                }
                File.WriteAllLines(Path.Combine(folder,"codes-live241.txt"),report);return 0;
            }
            catch(Exception e){File.WriteAllLines(Path.Combine(folder,"codes-live241.txt"),report.Append("FAIL "+e));return 1;}
        }
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder);var report=new List<string>();void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);report.Add("PASS "+label);}
            try
            {
                var now=VersionCalendar23.Time(new DateTime(2026,12,6),12);var periods=VersionCalendar23.Generate(Game.Genshin,now,Array.Empty<VersionCalendar23.Correction>());var v=periods.First(x=>x.Upper>now);var next=periods[Array.IndexOf(periods,v)+1];
                var p=PullSavings231.Normalize(new(),Game.Genshin);foreach(var rule in p.Rules)rule.Enabled=rule.Id is "new-up" or "story" or "limited-map" or "miliastra";
                var income=PullSavings231.Generate(Game.Genshin,p,periods,v.Upper,next.End.AddMinutes(-1));
                Check(income.Sum(x=>x.Currency)==240,"two versions seed one new UP and one Miliastra per version");
                Check(p.VersionPlans24[v.Version].StoryCount241==0&&p.VersionPlans24[v.Version].MapCount241==0,"story and map start at zero");
                var plan=p.VersionPlans24[v.Version];plan.StoryCount241=1;plan.MapCount241=3;plan.NewUpper=2;plan.NewLower=1;
                income=PullSavings231.Generate(Game.Genshin,p,periods,v.Upper,v.End.AddMinutes(-1));Check(income.Sum(x=>x.Currency)==1940,"counts multiply story 500, map 400, UP 60 and Miliastra 60");
                Check(PullSavings231.Generate(Game.Genshin,p,periods,v.Upper,v.Lower.AddMinutes(-1)).Sum(x=>x.Currency)==120,"future task and lower-half rewards excluded before claim time");
                var map=income.Single(x=>x.Id.Contains("limited-map"));p.Edits[map.Id]=new(){Currency=777,At=VersionCalendar23.Stored(v.Upper.AddDays(2)),Estimated=true,Excluded=true};
                var result=PullSavings231.Calculate(p,PullSavings231.Generate(Game.Genshin,p,periods,v.Upper,v.End.AddMinutes(-1)),v.Upper,v.End);Check(result.Currency==740,"existing excluded reward edits preserved with count change");
                bool rejected=false;plan.StoryCount241=2;try{PullSavings231.Normalize(p,Game.Genshin);}catch(InvalidDataException){rejected=true;}Check(rejected,"story count cannot exceed one per version");plan.StoryCount241=1;
                var old=JsonSerializer.Deserialize<PullSavings231.Profile>("{\"VersionPlans24\":{\"7.3\":{\"NewUpper\":2,\"MainStory\":true,\"LimitedMap\":true,\"Miliastra\":false}}}");PullSavings231.Normalize(old,Game.Genshin);PullSavings231.Normalize(old,Game.Genshin);Check(old.VersionPlans24["7.3"].StoryCount241==1&&old.VersionPlans24["7.3"].MapCount241==1&&!old.VersionPlans24["7.3"].Miliastra,"legacy migration idempotent and keeps explicit choices");
                var tags=PullSavings231.Normalize(new(),Game.Rail);tags.Stock.Premium=500;Check(PullSavings231.Badges241(tags).SequenceEqual(new[]{"0氪"}),"existing premium and free battle pass do not imply paid plan");tags.MoonDays=1;tags.Rules.Single(x=>x.Id=="bp-paid").Enabled=true;tags.TopUps[0].Count=1;Check(PullSavings231.Badges241(tags).SequenceEqual(new[]{"小月卡","大月卡","充值"}),"payment badges combine and remove F2P");
                var items=new[]{new PullSavings231.Income("a","a",PullSavings231.Categories[0],now,1600,4,320,false),new PullSavings231.Income("b","b",PullSavings231.Categories[2],now,40,0,0,false)};tags.IncludePremium=false;result=PullSavings231.Calculate(tags,items,now,now);Check(result.Slices.Sum()==14.25m,"pie keeps fractional pulls and excludes premium when off");tags.IncludePremium=true;result=PullSavings231.Calculate(tags,items,now,now);Check(result.Slices.Sum()==16.25m,"pie includes premium only when enabled");
                var prefs=new RedemptionCodes241.Preferences();var code=new RedemptionCodes241.Code{Value="AbC"};prefs.SetUsed(Game.Genshin,"CN","one",code,true);Check(prefs.IsUsed(Game.Genshin,"CN","one",new(){Value="abc"})&&!prefs.IsUsed(Game.Genshin,"Global","one",code)&&!prefs.IsUsed(Game.Rail,"CN","one",code)&&!prefs.IsUsed(Game.Genshin,"CN","two",code),"used flags isolate game region account and deduplicate case");
                string backupData=Path.Combine(folder,"backup-data"),backupRestore=Path.Combine(folder,"backup-restored"),backup=Path.Combine(folder,"codes.phainonbackup");Directory.CreateDirectory(backupData);Directory.CreateDirectory(backupRestore);AppStorage.Initialize(backupData);prefs.Save(backupData);DataBackup.Export(backupData,backup);DataBackup.Restore(backupRestore,backup,false,false);Check(RedemptionCodes241.Preferences.Load(backupRestore).IsUsed(Game.Genshin,"CN","one",code),"used code records survive full backup restore");
                var combined=new RedemptionCodes241.Preferences();combined.SetUsed(Game.Rail,"CN","two",code,true);combined.Save(backupRestore);DataBackup.Restore(backupRestore,backup,true,false);combined=RedemptionCodes241.Preferences.Load(backupRestore);Check(combined.IsUsed(Game.Rail,"CN","two",code)&&combined.IsUsed(Game.Genshin,"CN","one",code),"merge backup retains both local and incoming code marks");
                string fixtures=Path.Combine(folder,"fixtures");
                bool hasFixtures=Directory.Exists(fixtures)&&Game.All.All(game=>SourcesExist(game,fixtures));
                if(hasFixtures)foreach(var game in Game.All)
                {
                    var sources=RedemptionCodes241.Sources(game);var parsed=new List<RedemptionCodes241.Code>();
                    foreach(var source in sources)
                    {
                        string file=Path.Combine(fixtures,game.Id+"-"+source.Parser+".html");var codes=RedemptionCodes241.Parse(source,File.ReadAllText(file));Check(codes.Length>0,game.Id+" "+source.Parser+" real source fixture parses");parsed.AddRange(codes);
                    }
                    var merged=RedemptionCodes241.Merge(new(),parsed,now,Array.Empty<string>());Check(merged.Codes.Any(c=>c.Region=="CN")&&merged.Codes.Any(c=>c.Region=="Global"),game.Id+" separates CN and global sources");
                    if(game==Game.Genshin){Check(merged.Codes.Any(c=>c.Kind=="Livestream"&&c.Version=="7.3"),"explicit livestream version retained");Check(merged.Codes.Any(c=>c.Kind=="Permanent"),"long-term code classification available");}
                    if(game==Game.Petit){Check(!merged.Codes.Any(c=>c.Region=="CN"&&(c.Value=="PTPL1204"||c.Value=="CUPTPL1204")),"Petit international widgets never appear as CN codes");Check(merged.Codes.Single(c=>c.Value=="XBGD1204").Expires==VersionCalendar23.Time(new DateTime(2027,1,3),10),"Petit CN expiry parsed at UTC+8");}
                    var again=RedemptionCodes241.Merge(merged,Array.Empty<RedemptionCodes241.Code>(),now.AddDays(2),Array.Empty<string>());Check(again.Codes.Count==merged.Codes.Count&&again.Codes.All(c=>c.FirstSeen==now),game.Id+" missing source records keep cache and original first seen");
                }
                else report.Add("SKIP live-source parser fixtures are unavailable in this offline checkout");
                var test=new[]{new RedemptionCodes241.Code{Value="old",Kind="Permanent",Version="1.0"},new RedemptionCodes241.Code{Value="new",Kind="Permanent",Version="2.0"},new RedemptionCodes241.Code{Value="unknown",Kind="Permanent"},new RedemptionCodes241.Code{Value="live",Kind="Livestream",Version="3.0"}};
                Check(RedemptionCodes241.Sort(test,"3.0",false,now).Select(c=>c.Value).SequenceEqual(new[]{"live","new","old","unknown"}),"livestream first permanent versions newest first unknown last");
                Check(RedemptionCodes241.Sort(test,"3.0",true,now).Select(c=>c.Value).SequenceEqual(new[]{"live","old","new","unknown"}),"permanent versions sort oldest first");
                var duplicated=RedemptionCodes241.Unique(new[]{new RedemptionCodes241.Code{Value="UWTJ4N7W5SLG",Region="CN",Kind="Limited"},new RedemptionCodes241.Code{Value="uwtj4n7w5slg",Region="CN",Kind="Livestream",Version="4.8"},new RedemptionCodes241.Code{Value="UWTJ4N7W5SLG",Region="Global",Kind="Livestream"}});
                Check(duplicated.Length==2&&duplicated.Single(x=>x.Region=="CN").Kind=="Livestream","duplicate codes collapse case-insensitively per region and retain livestream metadata");
                var duplicateCache=new RedemptionCodes241.Snapshot{Codes=new(){new(){Value=" code ",Region="CN",Rewards="100",SourceUrl="https://example.invalid"},new(){Value="CODE",Region="CN",Kind="Livestream",Version="4.8"}}};
                var repairedCache=RedemptionCodes241.Merge(duplicateCache,Array.Empty<RedemptionCodes241.Code>(),now,Array.Empty<string>());
                Check(repairedCache.Codes.Count==1&&repairedCache.Codes[0].Kind=="Livestream"&&repairedCache.Codes[0].Rewards=="100"&&repairedCache.Codes[0].SourceUrl!=null,"refresh repairs duplicate cached keys and combines complementary metadata");
                const string feed="<div data-codes=\"yes\"></div><script type=\"application/json\">[{\"code\":\"LIVE-CN\",\"region\":\"CN\",\"kind\":\"Livestream\",\"version\":\"4.8\",\"rewards\":\"100 星琼\",\"expiresAt\":\"2026-12-12T16:00:00Z\",\"firstSeenAt\":\"2026-12-11T12:00:00Z\",\"source\":\"Official special program\"},{\"code\":\"OTHER-GLOBAL\",\"region\":\"Global\",\"kind\":\"Limited\",\"rewards\":\"100 Stellar Jade\"}]</script>";
                var feedParsed=RedemptionCodes241.Parse(new("fixture","https://example.invalid/codes","feed"),feed);
                Check(feedParsed.Single(x=>x.Value=="LIVE-CN").Region=="CN"&&feedParsed.Single(x=>x.Value=="LIVE-CN").Kind=="Livestream"&&feedParsed.Single(x=>x.Value=="LIVE-CN").Version=="4.8","feed region and livestream metadata preserved for CN filter");
                Check(feedParsed.Single(x=>x.Value=="OTHER-GLOBAL").Region=="Global"&&feedParsed.Single(x=>x.Value=="OTHER-GLOBAL").Kind=="Limited","global non-livestream entries remain separate");
                var knownCn=RedemptionCodes241.CurrentOfficialLivestream(Game.Rail,VersionCalendar23.Time(new DateTime(2026,12,11),20));
                Check(knownCn.Length==3&&knownCn.All(x=>x.Region=="CN"&&x.Kind=="Livestream"&&x.Version=="4.8"&&x.Expires==VersionCalendar23.Time(new DateTime(2026,12,14),0)),"4.8 CN livestream codes appear with region, version and expiry");
                Check(RedemptionCodes241.CurrentOfficialLivestream(Game.Rail,VersionCalendar23.Time(new DateTime(2026,12,14),0)).Length==0,"expired CN livestream codes are not revived");
                rejected=false;try{RedemptionCodes241.Refresh(Game.Genshin,new(),true,default).GetAwaiter().GetResult();}catch(InvalidOperationException){rejected=true;}Check(rejected,"minimal guard rejects codes network initialization");
                File.WriteAllLines(Path.Combine(folder,"validation241.txt"),report);return 0;
            }
            catch(Exception e){File.WriteAllLines(Path.Combine(folder,"validation241.txt"),report.Append("FAIL "+e));return 1;}
        }
        private static bool SourcesExist(Game game,string folder)=>RedemptionCodes241.Sources(game).All(source=>File.Exists(Path.Combine(folder,game.Id+"-"+source.Parser+".html")));
    }
}
