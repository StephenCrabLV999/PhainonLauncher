using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class RedemptionCodes241
    {
        internal sealed class Code
        {
            public string Value { get; set; }
            public string Region { get; set; } = "CN";
            public string Rewards { get; set; }
            public string Version { get; set; }
            public string Kind { get; set; } = "Limited";
            public string Source { get; set; }
            public string SourceUrl { get; set; }
            public string Note { get; set; }
            public bool Expired { get; set; }
            public bool Unverified { get; set; }
            public DateTimeOffset? Expires { get; set; }
            public DateTimeOffset? Published { get; set; }
            public DateTimeOffset FirstSeen { get; set; }
            public DateTimeOffset LastSeen { get; set; }
            internal bool IsExpired(DateTimeOffset now)=>Expired || Expires<=now;
            internal string Key=>Region+"/"+Value.Trim().ToUpperInvariant();
        }
        internal sealed class Snapshot
        {
            public DateTimeOffset? LastSuccess { get; set; }
            public List<Code> Codes { get; set; } = new();
            public string[] Failures { get; set; } = Array.Empty<string>();
        }
        internal sealed class Preferences
        {
            public Dictionary<string,bool> Used { get; set; } = new();
            public Dictionary<string,string> Profiles { get; set; } = new();
            public Dictionary<string,string> Regions { get; set; } = new();
            internal static string Key(Game game,string region,string profile,Code code)=>JsonSerializer.Serialize(new[]{game.Id,region,profile,code.Value.ToUpperInvariant()});
            internal bool IsUsed(Game game,string region,string profile,Code code)=>Used.GetValueOrDefault(Key(game,region,profile,code));
            internal void SetUsed(Game game,string region,string profile,Code code,bool used){string key=Key(game,region,profile,code);if(used)Used[key]=true;else Used.Remove(key);}
            internal static Preferences Load(string data)
            {
                try {var p=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(data,"redemption-profiles.json")))??new();p.Used??=new();p.Profiles??=new();p.Regions??=new();return p;}
                catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return new();}
            }
            internal void Save(string data)=>Atomic(Path.Combine(data,"redemption-profiles.json"),this);
        }
        internal sealed record Endpoint(string Name,string Url,string Parser);
        internal static Endpoint[] Sources(Game game)
        {
            string slug=game==Game.Genshin?"genshin":game.IsRail?"hsr":game==Game.Zenless?"zzz":"petitplanet";
            return new[]{new Endpoint("Gachafeed","https://gachafeed.moe/zh/"+slug+"/codes/","feed"),
                game==Game.Petit?new Endpoint("Petit Planet DB","https://petitplanetdb.com/zh-cn/events","petit"):new Endpoint("Gachage","https://gachage.win/zh/"+slug+"/codes/","regions")};
        }
        internal static Code[] CurrentOfficialLivestream(Game game,DateTimeOffset now)
        {
            // Gachafeed lists the global 4.8 codes but its endpoint does not expose their
            // China-server counterparts. Keep the community-posted CN codes available
            // only within the official program's known window, with the source credited.
            if(game!=Game.Rail)return Array.Empty<Code>();
            var starts=VersionCalendar23.Time(new DateTime(2026,12,11),19,30);
            var expires=VersionCalendar23.Time(new DateTime(2026,12,14),0,0);
            if(now<starts||now>=expires)return Array.Empty<Code>();
            string[] values={"7EBJM6NXLB28","6WTK4PNELT4C","UWTJ4N7W5SLG"};
            return values.Select(value=>new Code{Value=value,Region="CN",Kind="Livestream",Version="4.8",Source="TapTap · 4.8 前瞻社区记录",SourceUrl="https://www.taptap.cn/moment/880570920366768336?group_id=311675",Rewards="100 星琼",Expires=expires,Published=starts,FirstSeen=starts,LastSeen=now,Note="4.8 前瞻兑换码；请在 2026-12-14 00:00（北京时间）前兑换。"}).ToArray();
        }
        private static readonly JsonSerializerOptions Json=new(){WriteIndented=true};
        private static void Atomic<T>(string file,T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));string temporary=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {File.WriteAllText(temporary,JsonSerializer.Serialize(value,Json));File.Move(temporary,file,true);}
            finally {if(File.Exists(temporary))File.Delete(temporary);}
        }
        internal static Snapshot Load(Game game)
        {
            try {return JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(Path.Combine(AppStorage.Cache("RedemptionCodes"),game.Id+".json")))??new();}
            catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return new();}
        }
        internal static string Plain(string html)=>WebUtility.HtmlDecode(Regex.Replace(html,"<[^>]+>"," ")).Trim();
        private static string Attr(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"\\b"+Regex.Escape(name)+"=\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value);
        private static DateTimeOffset? Date(string value)=>DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var d)?d:null;
        private static string Field(JsonElement item,string key)=>item.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.String?x.GetString():null;
        private static string AnyField(JsonElement item,params string[] keys)
        {foreach(string key in keys){if(!item.TryGetProperty(key,out var value))continue;if(value.ValueKind==JsonValueKind.String)return value.GetString();if(value.ValueKind==JsonValueKind.Array)return string.Join(" ",value.EnumerateArray().Select(x=>x.ValueKind==JsonValueKind.String?x.GetString():x.ToString()));}return null;}
        private static bool IsLivestream(JsonElement item,string expiry,string firstSeen,string note)
        {
            string classification=(AnyField(item,"kind","type","category","source","sources","note","description","title")+" "+note).ToLowerInvariant();
            if(Regex.IsMatch(classification,@"livestream|live stream|special program|special-program|preview program|前瞻|直播|特別節目|特别节目"))return true;
            if(DateTimeOffset.TryParse(expiry,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var end)&&DateTimeOffset.TryParse(firstSeen,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var start))
                return end>start&&end-start<=TimeSpan.FromDays(4)&&start>=DateTimeOffset.UtcNow.AddDays(-4);
            return false;
        }
        internal static Code[] Parse(Endpoint source,string html)
        {
            if(html.Length>4*1024*1024)throw new InvalidDataException("兑换码数据源过大。");
            var list=new List<Code>();
            if(source.Parser=="feed")
            {
                foreach(Match script in Regex.Matches(html,"<script[^>]+type=\"application/json\"[^>]*>(.*?)</script>",RegexOptions.Singleline))
                {
                    using var doc=JsonDocument.Parse(script.Groups[1].Value);
                    if(doc.RootElement.ValueKind!=JsonValueKind.Array)continue;
                    foreach(var item in doc.RootElement.EnumerateArray())
                    {
                        string code=Field(item,"code");if(code==null)continue;
                        string rewards=AnyField(item,"rewards","reward"),expiry=AnyField(item,"expiresAt","expires","expiry"),first=AnyField(item,"firstSeenAt","publishedAt","discoveredAt");
                        string note=AnyField(item,"note","description","title","sources");string region=AnyField(item,"region","server","realm");
                        region=region!=null&&(region.Contains("CN",StringComparison.OrdinalIgnoreCase)||region.Contains("国服")||region.Contains("中国"))?"CN":"Global";
                        string version=Regex.Match(AnyField(item,"version","note","description","title")??"",@"(?<!\d)(\d+\.\d+)(?!\d)",RegexOptions.IgnoreCase).Groups[1].Value;
                        string sourceUrl=AnyField(item,"sourceUrl","sourceURL","url");
                        list.Add(new(){Value=code,Region=region,Rewards=rewards,Expires=Date(expiry),Published=Date(first),FirstSeen=Date(first)??default,Kind=IsLivestream(item,expiry,first,note)?"Livestream":"Limited",Version=string.IsNullOrEmpty(version)?null:version,Note=note,Expired=Field(item,"status")=="expired",Source=source.Name,SourceUrl=sourceUrl??source.Url});
                    }
                    if(list.Count>0)break;
                }
                if(!html.Contains("data-codes="))throw new InvalidDataException("兑换码页面结构已变化。");
            }
            else if(source.Parser=="regions")
            {
                foreach(Match panel in Regex.Matches(html,"<section[^>]*data-panel=\"([^\"]+)\"[^>]*>(.*?)</section>",RegexOptions.Singleline))
                {
                    string region=panel.Groups[1].Value.Contains("国服")&&!panel.Groups[1].Value.Contains("国际")?"CN":"Global";
                    foreach(Match row in Regex.Matches(panel.Groups[2].Value,"<div class=\"card code-row[^\"]*\"[^>]*data-code-row=\"([^\"]+)\"[^>]*>(.*?)(?=<div class=\"card code-row|$)",RegexOptions.Singleline))
                    {
                        string raw=row.Value;string note=Plain(Regex.Match(raw,"<div class=\"meta\">(.*)",RegexOptions.Singleline).Groups[1].Value);
                        note=Regex.Replace(note,"已过期\\s*","");
                        string version=Regex.Match(note,@"(?<!\d)(\d+\.\d+)(?=\s|版|前瞻|角色)").Groups[1].Value;
                        string link=Regex.Matches(raw,"<a[^>]*href=\"[^\"]+\"[^>]*>来源</a>").Cast<Match>().Select(m=>Attr(m.Value,"href")).FirstOrDefault();
                        list.Add(new(){Value=WebUtility.HtmlDecode(row.Groups[1].Value),Region=region,Rewards=Plain(Regex.Match(raw,"<div class=\"rewards\">(.*?)</div>",RegexOptions.Singleline).Groups[1].Value),Version=string.IsNullOrEmpty(version)?null:version,
                            Kind=note.Contains("前瞻")||note.Contains("直播码")?"Livestream":note.Contains("长期码")||note.Contains("常驻")?"Permanent":"Limited",Note=note,Source=source.Name,SourceUrl=link??source.Url,
                            Expires=Date(Attr(raw.Substring(0,raw.IndexOf('>')+1),"data-expires")),Expired=raw.StartsWith("<div class=\"card code-row is-expired"),Unverified=raw.Contains("class=\"unverified\"")});
                    }
                }
                if(!html.Contains("data-panel="))throw new InvalidDataException("兑换码页面结构已变化。");
            }
            else if(source.Parser=="petit")
            {
                foreach(Match row in Regex.Matches(html,"<div class=\"redeem-code not-prose\"(.*?)(?=<div class=\"redeem-code not-prose\"|<h[23]|$)",RegexOptions.Singleline))
                {
                    string raw=row.Value;string value=Plain(Regex.Match(raw,"<code[^>]*>(.*?)</code>",RegexOptions.Singleline).Groups[1].Value);if(value.Length==0)continue;
                    string note=Plain(Regex.Match(raw,"<p class=\"redeem-code__availability\"[^>]*>(.*?)</p>",RegexOptions.Singleline).Groups[1].Value);
                    var date=Regex.Match(note,@"(\d{4})\s*年\s*(\d{1,2})\s*月\s*(\d{1,2})\s*日\s*(\d{1,2}):(\d{2})");DateTimeOffset? expiry=null;
                    if(date.Success)expiry=VersionCalendar23.Time(new DateTime(int.Parse(date.Groups[1].Value),int.Parse(date.Groups[2].Value),int.Parse(date.Groups[3].Value)),int.Parse(date.Groups[4].Value),int.Parse(date.Groups[5].Value));
                    int headingStart=Math.Max(html.LastIndexOf("<h2",row.Index,StringComparison.Ordinal),html.LastIndexOf("<h3",row.Index,StringComparison.Ordinal));
                    string section=headingStart<0?"":Plain(Regex.Match(html.Substring(headingStart),"<h[23][^>]*>(.*?)</h[23]>",RegexOptions.Singleline).Groups[1].Value);
                    string region=section.Contains("国际服")?"Global":"CN";
                    list.Add(new(){Value=value,Region=region,Rewards=Plain(Regex.Match(raw,"<p class=\"redeem-code__reward\"[^>]*>(.*?)</p>",RegexOptions.Singleline).Groups[1].Value),Note=note,Expires=expiry,Kind=value=="XBGD1204"?"Livestream":"Limited",Source=source.Name,SourceUrl=Attr(Regex.Match(raw,"<a[^>]*class=\"link-pill\"[^>]*>").Value,"href"),Unverified=note.Contains("待核实")||note.Contains("待确认")});
                }
                if(!html.Contains("data-redeem-code"))throw new InvalidDataException("兑换码页面结构已变化。");
            }
            return list.Where(x=>!string.IsNullOrWhiteSpace(x.Value)&&x.Value.Length<=128&&!x.Value.Any(char.IsControl)&&!x.Value.Any(char.IsWhiteSpace)).Take(1000).ToArray();
        }
        internal static Snapshot Merge(Snapshot old,IEnumerable<Code> fresh,DateTimeOffset now,string[] failures)
        {
            var all=Unique(old.Codes).ToDictionary(x=>x.Key,x=>x,StringComparer.OrdinalIgnoreCase);
            foreach(var item in Unique(fresh))
            {
                var merged=item;
                if(all.TryGetValue(item.Key,out var previous))
                {
                    merged=Unique(new[]{item,previous}).First();merged.FirstSeen=previous.FirstSeen;merged.Published??=previous.Published;merged.Expires??=previous.Expires;
                    if(previous.Kind=="Permanent"&&previous.Version!=null)merged.Version=previous.Version;else merged.Version??=previous.Version;
                }
                else merged.FirstSeen=now;
                merged.LastSeen=now;all[item.Key]=merged;
            }
            // A missing entry is not proof of expiry. Keep it with its actual last-seen time.
            return new(){LastSuccess=now,Codes=all.Values.OrderByDescending(x=>x.LastSeen).Take(3000).ToList(),Failures=failures};
        }
        internal static Code[] Unique(IEnumerable<Code> codes)
        {
            return codes.Where(code=>code!=null&&!string.IsNullOrWhiteSpace(code.Value))
                .GroupBy(code=>code.Region+"/"+code.Value.Trim(),StringComparer.OrdinalIgnoreCase)
                .Select(group=>
                {
                    var ordered=group.OrderByDescending(code=>code.Kind=="Livestream")
                    .ThenByDescending(code=>code.Version!=null)
                    .ThenByDescending(code=>code.Expires.HasValue)
                    .ThenByDescending(code=>code.SourceUrl!=null)
                    .ToArray();
                    var result=ordered[0];result.Value=result.Value.Trim();
                    foreach(var other in ordered.Skip(1))
                    {
                        result.Version??=other.Version;result.Expires??=other.Expires;result.Published??=other.Published;
                        result.Source??=other.Source;result.SourceUrl??=other.SourceUrl;result.Note??=other.Note;result.Rewards??=other.Rewards;
                        if(other.LastSeen>result.LastSeen)result.LastSeen=other.LastSeen;
                        if(other.FirstSeen!=default&&(result.FirstSeen==default||other.FirstSeen<result.FirstSeen))result.FirstSeen=other.FirstSeen;
                        result.Expired|=other.Expired;
                    }
                    return result;
                })
                .ToArray();
        }
        internal static async Task<Snapshot> Refresh(Game game,Snapshot old,bool minimal,CancellationToken token)
        {
            if(minimal)throw new InvalidOperationException("极简模式不加载兑换码工具。");
            using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(22),MaxResponseContentBufferSize=4*1024*1024};client.DefaultRequestHeaders.UserAgent.ParseAdd("PhainonLauncher/2.4.1 (+https://github.com/StephenCrabLV999/PhainonLauncher)");
            var tasks=Sources(game).Select(async source=>
            {
                try {var text=await client.GetStringAsync(source.Url,token);return (Codes:Parse(source,text),Error:(string)null);}
                catch(Exception e) when(e is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException){token.ThrowIfCancellationRequested();return(Codes:Array.Empty<Code>(),Error:source.Name+" · "+e.Message);}
            }).ToArray();
            var results=await Task.WhenAll(tasks);token.ThrowIfCancellationRequested();
            string[] failures=results.Where(x=>x.Error!=null).Select(x=>x.Error).ToArray();
            if(failures.Length==tasks.Length)return new(){LastSuccess=old.LastSuccess,Codes=old.Codes,Failures=failures};
            var now=DateTimeOffset.UtcNow;
            var updated=Merge(old,results.SelectMany(x=>x.Codes).Concat(CurrentOfficialLivestream(game,now)),now,failures);Atomic(Path.Combine(AppStorage.Cache("RedemptionCodes"),game.Id+".json"),updated);return updated;
        }
        internal static IEnumerable<Code> Sort(IEnumerable<Code> codes,string current,bool oldest,DateTimeOffset now)
        {
            Version V(string s)=>Version.TryParse(s,out var v)?v:new Version(0,0);
            return codes.OrderBy(x=>x.IsExpired(now)?9:x.Kind=="Livestream"?0:x.Version==current?1:x.Kind=="Permanent"?3:2)
                .ThenBy(x=>x.Kind=="Permanent"&&string.IsNullOrEmpty(x.Version)?1:0)
                .ThenBy(x=>oldest?V(x.Version):new Version(int.MaxValue-V(x.Version).Major,int.MaxValue-V(x.Version).Minor))
                .ThenByDescending(x=>x.Published??x.FirstSeen).ThenBy(x=>x.Value,StringComparer.OrdinalIgnoreCase);
        }
    }
}
