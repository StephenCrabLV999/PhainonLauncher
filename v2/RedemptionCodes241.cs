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
            internal string Key=>Region+"/"+Value.ToUpperInvariant();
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
                        list.Add(new(){Value=code,Region="Global",Rewards=Field(item,"rewards"),Expires=Date(Field(item,"expiresAt")),Published=Date(Field(item,"firstSeenAt")),Expired=Field(item,"status")=="expired",Source=source.Name,SourceUrl=source.Url});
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
            var all=old.Codes.ToDictionary(x=>x.Key,x=>x,StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var item in fresh)
            {
                if(all.TryGetValue(item.Key,out var previous))
                {
                    item.FirstSeen=previous.FirstSeen;item.Published??=previous.Published;item.Expires??=previous.Expires;if(item.Kind=="Limited")item.Kind=previous.Kind;if(previous.Kind=="Permanent"&&previous.Version!=null)item.Version=previous.Version;else item.Version??=previous.Version;
                    if(seen.Contains(item.Key))
                    {
                        item.Expires??=previous.Expires;item.Expired|=previous.Expired;
                        item.Kind=item.Kind=="Limited"?previous.Kind:item.Kind;
                        if(string.IsNullOrEmpty(item.Note))item.Note=previous.Note;
                    }
                }
                else item.FirstSeen=now;
                item.LastSeen=now;all[item.Key]=item;seen.Add(item.Key);
            }
            // A missing entry is not proof of expiry. Keep it with its actual last-seen time.
            return new(){LastSuccess=now,Codes=all.Values.OrderByDescending(x=>x.LastSeen).Take(3000).ToList(),Failures=failures};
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
            var updated=Merge(old,results.SelectMany(x=>x.Codes),DateTimeOffset.UtcNow,failures);Atomic(Path.Combine(AppStorage.Cache("RedemptionCodes"),game.Id+".json"),updated);return updated;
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
