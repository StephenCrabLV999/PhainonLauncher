using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Phainon
{
    internal static class PullSavings231
    {
        internal const long Limit = 1000000000;
        internal static bool VersionPlanRule(Rule rule) => rule.Id is "new-up" or "story" or "limited-map" or "miliastra";
        internal static readonly string[] Categories = { "日常游玩", "深渊与高难", "活动", "邮箱", "其他", "充值" };
        internal sealed class Stock
        {
            public long Currency { get; set; }
            public long Tickets { get; set; }
            public long Premium { get; set; }
        }
        internal sealed class Rule
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public string Schedule { get; set; }
            public long Currency { get; set; }
            public long Tickets { get; set; }
            public bool Enabled { get; set; } = true;
            public bool Estimated { get; set; }
            public bool PendingCurrent { get; set; }
            public int OffsetDays { get; set; }
        }
        internal sealed class EventEdit
        {
            public string At { get; set; }
            public long Currency { get; set; }
            public long Tickets { get; set; }
            public long Premium { get; set; }
            public bool Excluded { get; set; }
            public bool Estimated { get; set; }
        }
        internal sealed class TopUp
        {
            public int Price { get; set; }
            public long Base { get; set; }
            public long Bonus { get; set; }
            public int Count { get; set; }
            public bool Double { get; set; }
        }
        internal sealed class Extra
        {
            public string Id { get; set; } = Guid.NewGuid().ToString("N");
            public string Name { get; set; } = "其他收入";
            public string At { get; set; }
            public long Currency { get; set; }
            public long Tickets { get; set; }
            public string Repeat { get; set; } = "Once";
            public bool Estimated { get; set; } = true;
        }
        internal sealed class VersionPlan24
        {
            public int NewUpper { get; set; }
            public int NewLower { get; set; }
            public bool MainStory { get; set; }
            public int? StoryCount241 { get; set; }
            public int? MapCount241 { get; set; }
            public bool LimitedMap { get; set; }
            public bool Miliastra { get; set; }
        }
        internal sealed class Profile
        {
            public int RulesRevision24 { get; set; }
            public Dictionary<string, VersionPlan24> VersionPlans24 { get; set; } = new();
            public Stock Stock { get; set; } = new();
            public bool IncludePremium { get; set; }
            public bool Discount { get; set; }
            public bool UseNow { get; set; } = true;
            public string Start { get; set; }
            public string Version { get; set; }
            public int Phase { get; set; }
            public string EndOverride { get; set; }
            public bool DailyClaimedToday { get; set; } = true;
            public bool MoonClaimedToday { get; set; } = true;
            public int MoonDays { get; set; }
            public bool RenewMoon { get; set; }
            public List<Rule> Rules { get; set; } = new();
            public List<TopUp> TopUps { get; set; } = Packs();
            public List<Extra> Extras { get; set; } = new();
            public Dictionary<string, EventEdit> Edits { get; set; } = new();
        }
        internal sealed record Income(string Id, string Name, string Category, DateTimeOffset At, long Currency, long Tickets, long Premium, bool Estimated, bool Excluded = false);
        internal sealed class Result
        {
            internal Income[] Items;
            internal long Currency, Tickets, Premium, MinimumCurrency, MinimumTickets, TotalPulls, MinimumPulls, MinimumNewPulls, Remainder, Equivalent;
            internal decimal[] Slices;
        }
        internal static string Currency(Game g) => g == Game.Genshin ? "原石" : "星琼";
        internal static string Ticket(Game g) => g == Game.Genshin ? "纠缠之缘" : "星轨专票";
        internal static string Premium(Game g) => g == Game.Genshin ? "创世结晶" : "古老梦华";
        internal static List<TopUp> Packs() => new[] { (6,60,0), (30,300,30), (98,980,110), (198,1980,260), (328,3280,600), (648,6480,1600) }.Select(p => new TopUp { Price = p.Item1, Base = p.Item2, Bonus = p.Item3 }).ToList();
        internal static long PackYield(TopUp p) => p.Count <= 0 ? 0 : checked((p.Double ? 2 * p.Base : p.Base + p.Bonus) + Math.Max(0, p.Count - 1) * (p.Base + p.Bonus));
        internal static long Discounted(long pulls) => checked(pulls / 9 * 10 + pulls % 9);
        internal static DateTimeOffset Parse(string value) => new(DateTime.ParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), VersionCalendar23.Zone);
        internal static List<Rule> Defaults(Game g)
        {
            Rule R(string id, string name, int cat, string schedule, long c, long t = 0, bool estimated = false, bool enabled = true) => new() { Id = id, Name = name, Category = Categories[cat], Schedule = schedule, Currency = c, Tickets = t, Estimated = estimated, Enabled = enabled };
            var list = new List<Rule> { R("daily", g.IsRail ? "每日实训" : "每日委托", 0, "daily", 60) };
            if (g == Game.Genshin) list.AddRange(new[] {
                R("web", "米游社签到", 0, "month-end", 60, estimated:true), R("bp-free", "免费纪行", 0, "end", 60, estimated:true),
                R("bp-paid", "付费纪行（每版计划）", 0, "end", 680, 4, true, false),
                R("abyss", "深境螺旋", 1, "month-16", 800), R("theater", "幻想真境剧诗", 1, "month-1", 1000),
                R("onslaught", "幽境危战", 1, "next-wed", 450),
                R("big", "版本大活动", 2, "upper-end", 970, estimated:true), R("small-upper", "上半小活动", 2, "upper-end", 420, estimated:true), R("small-lower", "下半小活动", 2, "end", 420, estimated:true),
                R("trial-upper", "上半角色试用", 0, "trial-upper", 40), R("trial-lower", "下半角色试用", 0, "trial-lower", 40),
                R("new-up", "新UP角色额外奖励（每位）", 2, "new-up", 60, estimated:true),
                R("story", "完成主线任务", 4, "plan-story", 500, estimated:true),
                R("limited-map", "限时地图探索任务", 4, "plan-map", 400, estimated:true),
                R("miliastra", "奇域任务", 4, "plan-miliastra", 60, estimated:true),
                R("gift74", "7.4版本赠送", 2, "gift74", 0, 20, true), R("anniversary", "周年版本赠送", 2, "anniversary", 0, 20, true)
            });
            else list.AddRange(new[] {
                R("bp-paid", "无名勋礼（每版计划）", 0, "end", 680, 4, true, false), R("weekly", "每周积分奖励", 0, "weekly", 225),
                R("endgame", "混沌／虚构／末日（每期）", 1, "rotation", 800, estimated:true),
                R("big", "版本大活动", 2, "upper-end", 1200, estimated:true), R("small", "版本小活动", 2, "rail-small", 500, estimated:true),
                R("extra-big", ".2／.4额外大活动", 2, "extra-big", 1200, estimated:true),
                R("return", "回归活动（符合资格）", 2, "return", 480, estimated:true, enabled:false),
                R("signin", "每版签到10票（第7日领齐）", 2, "signin", 0, 10, true), R("extra-signin", ".0／.2／.7额外10票", 2, "extra-signin", 0, 10, true)
            });
            list.Add(R("maintenance", "版本维护补偿", 3, "update", 600)); list.Add(R("preview", "前瞻兑换码", 3, g == Game.Genshin ? "preview-friday" : "end", 300, estimated:true));
            list.Add(R("shop", "月度商店（可兑满）", 4, "month-1", 0, 5, enabled:false)); return list;
        }
        internal static Profile Normalize(Profile p, Game g)
        {
            p ??= new(); p.VersionPlans24 ??= new();
            if (g == Game.Genshin && p.RulesRevision24 < 1)
            {
                var preview = p.Rules?.FirstOrDefault(r => r.Id == "preview");
                if (preview != null && preview.Schedule == "end") preview.Schedule = "preview-friday";
                p.RulesRevision24 = 1;
            }
            foreach (var plan in p.VersionPlans24.Values)
            {
                plan.StoryCount241 ??= plan.MainStory ? 1 : 0;
                plan.MapCount241 ??= plan.LimitedMap ? 1 : 0;
                if (plan.NewUpper is < 0 or > 20 || plan.NewLower is < 0 or > 20 || plan.StoryCount241 is < 0 or > 1 || plan.MapCount241 is < 0 or > 100) throw new InvalidDataException("版本完成次数超出范围。");
            }
            p.Stock ??= new(); p.Rules ??= new(); p.TopUps ??= Packs(); p.Extras ??= new(); p.Edits ??= new();
            foreach (var rule in Defaults(g)) if (!p.Rules.Any(r => r.Id == rule.Id)) p.Rules.Add(rule);
            Check(p.Stock.Currency); Check(p.Stock.Tickets); Check(p.Stock.Premium);
            if (p.MoonDays is < 0 or > 180 || p.Phase is < 0 or > 1) throw new InvalidDataException("攒抽配置超出有效范围。");
            foreach (var r in p.Rules) { Check(r.Currency); Check(r.Tickets); if (Math.Abs(r.OffsetDays) > 42) throw new InvalidDataException("领取日期偏移不能超过42天。"); }
            foreach (var r in p.TopUps) { Check(r.Base); Check(r.Bonus); if (r.Count is < 0 or > 1000 || r.Price < 0) throw new InvalidDataException("充值次数超出有效范围。"); }
            if (p.Extras.Count > 200 || p.Edits.Count > 5000) throw new InvalidDataException("自定义条目过多。");
            foreach (var e in p.Extras) { Check(e.Currency); Check(e.Tickets); }
            return p;
        }
        internal static VersionCalendar23.Period[] ActiveVersions241(VersionCalendar23.Period[] periods,DateTimeOffset start,DateTimeOffset end) => periods.Where(v=>v.End>start && v.Upper<=end).ToArray();
        internal static void EnsurePlans241(Profile p,Game game,VersionCalendar23.Period[] periods,DateTimeOffset start,DateTimeOffset end)
        {
            if(game!=Game.Genshin)return;
            foreach(var v in ActiveVersions241(periods,start,end))
                if(!p.VersionPlans24.ContainsKey(v.Version))p.VersionPlans24[v.Version]=new(){NewUpper=1,Miliastra=true,StoryCount241=0,MapCount241=0};
        }
        internal static string[] Badges241(Profile p)
        {
            var tags=new List<string>();
            if(p.MoonDays>0 || p.RenewMoon)tags.Add("小月卡");
            if(p.Rules.Any(r=>r.Id=="bp-paid" && r.Enabled))tags.Add("大月卡");
            if(p.TopUps.Any(t=>t.Count>0))tags.Add("充值");
            if(tags.Count==0)tags.Add("0氪");return tags.ToArray();
        }
        internal static void Check(long value) { if (value < 0 || value > Limit) throw new InvalidDataException("资源数量须为0至10亿之间的整数。"); }
        private static DateTime Day(DateTimeOffset value) => value.ToOffset(VersionCalendar23.Zone).AddHours(-4).Date;
        internal static Income[] Generate(Game game, Profile p, VersionCalendar23.Period[] periods, DateTimeOffset start, DateTimeOffset end)
        {
            Normalize(p, game); if (end < start) return Array.Empty<Income>();
            if (end > start.AddYears(2).AddDays(42)) throw new InvalidDataException("计算范围超出两年版本窗口。");
            EnsurePlans241(p, game, periods, start, end);
            var items = new List<Income>(); var today = Day(start); var last = Day(end);
            void Add(string key, string name, string cat, DateTimeOffset at, long c, long t, long premium, bool estimate)
            {
                string id = game.Id + "/" + key; bool excluded = false;
                if (p.Edits.TryGetValue(id, out var edit)) { at = string.IsNullOrEmpty(edit.At) ? at : Parse(edit.At); c = edit.Currency; t = edit.Tickets; premium = edit.Premium; estimate = edit.Estimated; excluded = edit.Excluded; Check(c); Check(t); Check(premium); }
                if (at >= start && at <= end) items.Add(new Income(id, name, cat, at, c, t, premium, estimate, excluded));
            }
            foreach (var r in p.Rules.Where(r => r.Enabled))
            {
                void Grant(string key, DateTimeOffset at, DateTimeOffset expiry)
                {
                    if (at < start && r.PendingCurrent && expiry > start) at = start;
                    Add(r.Id + "/" + key, r.Name, r.Category, at.AddDays(r.OffsetDays), r.Currency, r.Tickets, 0, r.Estimated);
                }
                if (r.Schedule == "daily")
                { for (var day = today; day <= last; day = day.AddDays(1)) { if (day == today && p.DailyClaimedToday) continue; var at = VersionCalendar23.Time(day,4); Grant(day.ToString("yyyy-MM-dd"), at < start ? start : at, at.AddDays(1)); } continue; }
                if (r.Schedule.StartsWith("month-"))
                {
                    for (var month = new DateTime(today.Year,today.Month,1).AddMonths(-1); month <= end.Date; month=month.AddMonths(1))
                    { int d = r.Schedule == "month-16" ? 16 : r.Schedule == "month-end" ? DateTime.DaysInMonth(month.Year,month.Month) : 1; var at=VersionCalendar23.Time(month.AddDays(d-1),4); Grant(month.ToString("yyyy-MM"),at,r.Schedule=="month-end"?VersionCalendar23.Time(month.AddMonths(1),4):at.AddMonths(1)); } continue;
                }
                if (r.Schedule == "weekly")
                { var monday=today.AddDays(-((int)today.DayOfWeek+6)%7); for (var day=monday;day<=last;day=day.AddDays(7)) {var at=VersionCalendar23.Time(day,4);Grant(day.ToString("yyyy-MM-dd"),at,at.AddDays(7));} continue; }
                foreach (var v in periods)
                {
                    int minor=Version.Parse(v.Version).Minor; var at=v.End.AddMinutes(-1);
                    switch (r.Schedule)
                    {
                        case "trial-upper": at=v.Upper; break;
                        case "trial-lower": at=v.Lower; break;
                        case "preview-friday":
                            var monday=v.Lower.Date.AddDays(-((int)v.Lower.DayOfWeek+6)%7);
                            at=VersionCalendar23.Time(monday.AddDays(11),20); break;
                        case "new-up":
                            if(!p.VersionPlans24.TryGetValue(v.Version,out var upPlan))continue;
                            for(int phase=0;phase<2;phase++)
                            {int count=phase==0?upPlan.NewUpper:upPlan.NewLower;if(count>0)Add(r.Id+"/"+v.Version+"/"+phase,r.Name+" ×"+count,r.Category,(phase==0?v.Upper:v.Lower).AddDays(r.OffsetDays),checked(r.Currency*count),checked(r.Tickets*count),0,r.Estimated);}
                            continue;
                        case "plan-story": case "plan-map": case "plan-miliastra":
                            if(!p.VersionPlans24.TryGetValue(v.Version,out var plan))continue;
                            int count241=r.Schedule=="plan-story"?plan.StoryCount241.GetValueOrDefault():r.Schedule=="plan-map"?plan.MapCount241.GetValueOrDefault():plan.Miliastra?1:0;
                            if(count241<=0)continue;
                            var taskAt=v.End.AddMinutes(-1);
                            if(taskAt<start && r.PendingCurrent && v.End>start)taskAt=start;
                            Add(r.Id+"/"+v.Version,r.Name+(count241>1?" ×"+count241:""),r.Category,taskAt.AddDays(r.OffsetDays),checked(r.Currency*count241),checked(r.Tickets*count241),0,r.Estimated);
                            continue;
                        case "update": at=v.Upper; break;
                        case "upper-end": at=v.Lower.AddMinutes(-1); break;
                        case "end": break;
                        case "next-wed": at=VersionCalendar23.Time(v.Upper.Date.AddDays(9-((int)v.Upper.DayOfWeek+6)%7),4); break;
                        case "rail-small": if (minor is 2 or 7) at=v.Lower.AddMinutes(-1); break;
                        case "extra-big": if (minor is not (2 or 4)) continue; break;
                        case "return": if (minor is not (0 or 2 or 4 or 7)) continue; break;
                        case "gift74": if (v.Version != "7.4") continue; break;
                        case "anniversary":
                            bool contains=false; DateTime birthday=default;
                            for (int year=v.Upper.Year;year<=v.End.Year;year++) { var date=new DateTime(year,9,28); if (date>=v.Upper.Date && date<v.End.Date) {contains=true;birthday=date;break;} }
                            if (!contains) continue; at=VersionCalendar23.Time(birthday); if(at<v.Upper)at=v.Upper; break;
                        case "signin": at=v.Upper.AddDays(6); break;
                        case "extra-signin": if (minor is not (0 or 2 or 7)) continue; break;
                        case "rotation":
                            var first=v.Upper.Date.AddDays(((int)DayOfWeek.Monday-(int)v.Upper.DayOfWeek+7)%7); var firstAt=VersionCalendar23.Time(first,4); if(firstAt<v.Upper)firstAt=firstAt.AddDays(7);
                            for(int i=0;i<3;i++)Grant(v.Version+"/"+i,firstAt.AddDays(i*14),i==2?v.End:firstAt.AddDays((i+1)*14)); continue;
                        default: continue;
                    }
                    Grant(v.Version,at,v.End);
                }
            }
            int covered=p.MoonDays; if(p.RenewMoon && covered==0)covered=30;
            for (var day=today;day<=last;day=day.AddDays(1))
            {
                int index=(day-today).Days;
                if (p.RenewMoon && index>=covered)covered+=30;
                if (index>=covered)continue;
                if (p.RenewMoon && (p.MoonDays==0 && index==0 || index>=p.MoonDays && (index-p.MoonDays)%30==0))
                {var buy=VersionCalendar23.Time(day,4);Add("moon-buy/"+day.ToString("yyyy-MM-dd"),"计划购买小月卡",Categories[0],buy<start?start:buy,0,0,300,false);}
                if(index==0 && p.MoonDays>0 && p.MoonClaimedToday)continue;
                var at=VersionCalendar23.Time(day,4);Add("moon/"+day.ToString("yyyy-MM-dd"),"小月卡每日奖励",Categories[0],at<start?start:at,90,0,0,false);
            }
            long topup=p.TopUps.Sum(PackYield); if(topup>0)Add("topup","充值试算",Categories[5],start,0,0,topup,false);
            foreach(var e in p.Extras)
            {
                var seed=Parse(e.At);int first=0;
                if(seed<start && e.Repeat!="Once")
                    first=e.Repeat=="Monthly"?Math.Max(0,(start.Year-seed.Year)*12+start.Month-seed.Month):Math.Max(0,(int)((start-seed).TotalDays/(e.Repeat=="Daily"?1:e.Repeat=="Weekly"?7:42)));
                DateTimeOffset Occurrence(int i)=>e.Repeat=="Monthly"?seed.AddMonths(i):seed.AddDays(i*(e.Repeat=="Daily"?1:e.Repeat=="Weekly"?7:42));
                var at=e.Repeat=="Once"?seed:Occurrence(first);
                for(int i=first,steps=0;steps<800 && at<=end;i++,steps++)
                {
                    Add("extra/"+e.Id+"/"+i,e.Name,Categories[4],at,e.Currency,e.Tickets,0,e.Estimated);
                    if(e.Repeat=="Once")break;
                    at=Occurrence(i+1);
                }
            }
            return items.OrderBy(x=>x.At).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        }
        internal static Result Calculate(Profile p, Income[] generated, DateTimeOffset start, DateTimeOffset end)
        {
            var list=generated.Where(x=>!x.Excluded && x.At>=start && x.At<=end).ToArray(); var minimum=list.Where(x=>!x.Estimated).ToArray();
            var r=new Result { Items=list, Currency=list.Sum(x=>x.Currency), Tickets=list.Sum(x=>x.Tickets), Premium=list.Sum(x=>x.Premium), MinimumCurrency=minimum.Sum(x=>x.Currency), MinimumTickets=minimum.Sum(x=>x.Tickets) };
            long existing=p.Stock.Currency+(p.IncludePremium?p.Stock.Premium:0), available=existing+r.Currency+(p.IncludePremium?r.Premium:0);
            r.TotalPulls=p.Stock.Tickets+r.Tickets+available/160; r.Remainder=available%160;
            r.MinimumPulls=p.Stock.Tickets+r.MinimumTickets+(existing+r.MinimumCurrency+(p.IncludePremium?minimum.Sum(x=>x.Premium):0))/160;
            r.MinimumNewPulls=r.MinimumTickets+(r.MinimumCurrency+(p.IncludePremium?minimum.Sum(x=>x.Premium):0))/160;
            r.Equivalent=Discounted(r.TotalPulls);
            r.Slices=Categories.Select(cat=>list.Where(x=>x.Category==cat).Sum(x=>x.Tickets+(x.Currency+(p.IncludePremium?x.Premium:0))/160m)).ToArray();return r;
        }
        internal static Dictionary<string,long> Import(Game game,string text)
        {
            if(text.Length>1048576)throw new InvalidDataException("资源文件不能超过1MB。");
            var found=new Dictionary<string,long>();
            string Key(string key)=>new string(key.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            string Field(string key)
            {
                key=Key(key);
                if(new[]{"currency","gems","gem",game.IsRail?"星琼":"原石",game.IsRail?"stellarjade":"primogems",game.IsRail?"stellarjades":"primogem"}.Contains(key))return "Currency";
                if(new[]{"tickets","ticket","pulls","抽数",game.IsRail?"星轨专票":"纠缠之缘",game.IsRail?"starrailspecialpass":"intertwinedfate",game.IsRail?"starrailspecialpasses":"intertwinedfates"}.Contains(key))return "Tickets";
                if(new[]{"premium",game.IsRail?"古老梦华":"创世结晶",game.IsRail?"oneiricshard":"genesiscrystals",game.IsRail?"oneiricshards":"genesiscrystal"}.Contains(key))return "Premium";
                return null;
            }
            void Read(string key,string number)
            { string field=Field(key); if(field==null)return; if(!decimal.TryParse(number,NumberStyles.Number,CultureInfo.InvariantCulture,out var n)||n!=decimal.Truncate(n)||n<0||n>Limit)throw new InvalidDataException("资源数量须为0至10亿之间的整数。"); if(found.ContainsKey(field))throw new InvalidDataException("同一资源出现多次，请检查导入文件。");found[field]=(long)n; }
            if(text.TrimStart('\uFEFF',' ','\r','\n','\t').StartsWith("{"))
            {
                using var doc=JsonDocument.Parse(text.TrimStart('\uFEFF'),new JsonDocumentOptions{MaxDepth=12});var root=doc.RootElement;
                if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("未识别到当前游戏的资源，可先导出模板。");
                if(root.TryGetProperty("game",out var declared) && declared.GetString()!=game.Id)throw new InvalidDataException("导入文件属于其他游戏，请先切换游戏。");
                if(root.TryGetProperty("games",out var games)) { if(!games.TryGetProperty(game.Id,out root))throw new InvalidDataException("文件中没有当前游戏的资源。"); }
                if(root.TryGetProperty("stock",out var stock))root=stock;
                if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("未识别到当前游戏的资源，可先导出模板。");
                foreach(var prop in root.EnumerateObject())if(Field(prop.Name)!=null)Read(prop.Name,prop.Value.ValueKind==JsonValueKind.String?prop.Value.GetString():prop.Value.GetRawText());
            }
            else
            {
                foreach(string line in text.Split('\n'))
                {
                    var cells=new List<string>();var cell=new StringBuilder();bool quoted=false;
                    for(int i=0;i<line.Length;i++)
                    {
                        char ch=line[i];if(ch=='"'){if(quoted&&i+1<line.Length&&line[i+1]=='"'){cell.Append('"');i++;}else quoted=!quoted;}
                        else if(!quoted && ch is ',' or ';' or '\t' or '=' or ':' or '：'){cells.Add(cell.ToString().Trim());cell.Clear();}else cell.Append(ch);
                    }
                    cells.Add(cell.ToString().Trim());if(cells.Count==2)Read(cells[0],cells[1]);
                }
            }
            if(found.Count==0)throw new InvalidDataException("未识别到当前游戏的资源，可先导出模板。");return found;
        }
        internal static string Template(Game g, Stock stock)=>JsonSerializer.Serialize(new{format="PhainonPullSavings",version=1,game=g.Id,stock=new Dictionary<string,long>{{Currency(g),stock.Currency},{Ticket(g),stock.Tickets},{Premium(g),stock.Premium}}},new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
    }
    internal sealed partial class LauncherState
    {
        internal PullSavings231.Profile SavingsProfile(Game game)
        {
            try {var text=Get(settings,"Savings231-"+game.Id) as string;return PullSavings231.Normalize(string.IsNullOrEmpty(text)?new():JsonSerializer.Deserialize<PullSavings231.Profile>(text),game);}
            catch(JsonException){return PullSavings231.Normalize(new(),game);}
        }
        internal void SaveSavingsProfile(Game game,PullSavings231.Profile p)=>ChangeSettings(new Dictionary<string,object>{{"Savings231-"+game.Id,JsonSerializer.Serialize(PullSavings231.Normalize(p,game))}});
    }
}
