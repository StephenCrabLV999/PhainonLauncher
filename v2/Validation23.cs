using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Phainon
{
    internal static class UpdateNoticePolicy23
    {
        internal static bool Announce(LauncherState state, string version, HashSet<string> seen) => state.AvailableUpdateNotices && seen.Add(version);
    }
    internal static class Validation23
    {
        private sealed class Handler : HttpMessageHandler
        {
            internal Func<Uri, HttpResponseMessage> Reply;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => Task.FromResult(Reply(request.RequestUri));
        }
        internal static int Run(string folder)
        {
            Directory.CreateDirectory(folder); var report = new List<string>();
            void Assert(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
            try
            {
                var now = VersionCalendar23.Time(new DateTime(2026, 12, 5), 10); var none = Array.Empty<VersionCalendar23.Correction>();
                var gi = VersionCalendar23.Generate(Game.Genshin, now, none); var rail = VersionCalendar23.Generate(Game.Rail, now, none); var zzz = VersionCalendar23.Generate(Game.Zenless, now, none);
                Assert(gi.Single(p => p.Version == "7.3").Lower == VersionCalendar23.Time(new DateTime(2027, 1, 5), 18), "Genshin lower anchor");
                Assert(rail.Single(p => p.Version == "4.8").Lower == VersionCalendar23.Time(new DateTime(2027, 1, 13), 12), "Rail lower anchor");
                Assert(gi.Single(p => p.Version == "8.0").Upper.Date == new DateTime(2027, 8, 25) && rail.Single(p => p.Version == "5.0").Upper.Date == new DateTime(2027, 2, 3), ".8 to next .0 rollover");
                Assert(zzz.Length == 4 && zzz.Last().Version == "3.7" && zzz.Last().Upper.Date == new DateTime(2027, 4, 7), "Zenless must stop at 3.7");
                Assert(VersionCalendar23.Generate(Game.Zenless, now.AddYears(4), none).Length == 4, "unknown future Zenless versions must not hide known versions");
                Assert(gi.Zip(gi.Skip(1)).All(pair => pair.Second.Upper - pair.First.Upper == TimeSpan.FromDays(42)), "42-day intervals");
                Assert(gi.Any(p => p.Upper.Year == 2028) && gi.All(p => p.Upper.Date <= now.Date.AddYears(2)), "two-year horizon including leap year");
                Assert(VersionCalendar23.Generate(Game.Genshin, now.AddYears(4), none).Any(p => p.Upper.Year == 2032), "rolling horizon must stay two years ahead on future launches");
                var ann = VersionCalendar23.Anniversary(Game.Genshin, now); Assert(ann.Number == 7 && ann.Date.Year == 2027, "anniversary number");
                Assert(VersionCalendar23.Anniversary(Game.Rail, now).Number == 4 && VersionCalendar23.Anniversary(Game.Zenless, now).Number == 3, "other anniversary numbers");
                Assert(VersionCalendar23.Anniversary(Game.Genshin, VersionCalendar23.Time(new DateTime(2027, 9, 28), 23)).Today, "birthday applies all day");
                Assert(VersionCalendar23.Anniversary(Game.Genshin, VersionCalendar23.Time(new DateTime(2027, 9, 29))).Number == 8, "birthday next-year transition");
                Assert(VersionCalendar23.Remaining(now.AddSeconds(1), now).Contains("1 分钟") && VersionCalendar23.Remaining(now, now) == "已开启", "minute precision and exact boundary");
                var changed = new[] { new VersionCalendar23.Correction { Game = Game.Genshin.Id, Version = "7.3", Upper = "2026-12-17T10:15", Lower = "2027-01-06T18:30" } };
                var adjusted = VersionCalendar23.Generate(Game.Genshin, now, changed);
                Assert(adjusted.Single(p => p.Version == "7.4").Upper.Date == new DateTime(2027, 1, 28) && adjusted.Single(p => p.Version == "7.3").Lower.Minute == 30, "date correction propagation and custom times");
                bool refused = false; try { VersionCalendar23.Generate(Game.Genshin, now, new[] { new VersionCalendar23.Correction { Game = Game.Genshin.Id, Version = "7.3", Lower = "2026-12-15T12:00" } }); } catch (ArgumentException) { refused = true; } Assert(refused, "invalid phase order rejected");
                var state = new LauncherState(Path.Combine(folder, "data"), AppContext.BaseDirectory); state.SaveCalendarCorrections(changed);
                var reload = new LauncherState(Path.Combine(folder, "data"), AppContext.BaseDirectory); Assert(reload.CalendarCorrections.Single().Upper == changed[0].Upper, "corrections persist in backed-up launcher settings");
                state.RecordAvailableUpdate("2.3.1"); state.RecordUpdateCheck(); var seen = new HashSet<string>();
                Assert(UpdateNoticePolicy23.Announce(state, "2.3.1", seen) && !UpdateNoticePolicy23.Announce(state, "2.3.1", seen) && UpdateNoticePolicy23.Announce(state, "2.3.1", new()), "new launch can announce an unhandled version regardless of previous notification");
                report.Add("PASS: calendar anchors, 42-day cadence, rollover, two-year/leap-year horizon, Zenless stop, anniversary, minute boundary, correction persistence and launch notice policy.");
                Assert(DeltaUpdate221.Allowed("2.3", "2.3.1", null) && DeltaUpdate221.Allowed("2.3.1", "2.3.2", null), "adjacent patch routes");
                Assert(!DeltaUpdate221.Allowed("2.3", "2.3.2", null) && !DeltaUpdate221.Allowed("2.3", "2.4.1", "2.3.2") && !DeltaUpdate221.Allowed("2.3.1.1", "2.3.2", null), "skipped and cross-series patch routes refused");
                using var rsa = RSA.Create(2048); var source = new GitHubUpdate221.Source { Repository = "test/PhainonLauncher", Branch = "main", PublicKey = rsa.ExportSubjectPublicKeyInfoPem() };
                byte[] Sign(byte[] raw) => Encoding.ASCII.GetBytes(Convert.ToBase64String(rsa.SignData(raw, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
                var manifest = new GitHubUpdate221.Manifest { Product = "PhainonLauncher", Version = "2.3.2", Tag = "v2.3.2", Channel = "stable", File = "PhainonLauncher-2.3.2-Setup.exe", Size = 1000000, SHA256 = new string('A',64), WindowsBuild = 19041, Architecture = "x64", MinimumUpdater = "2.2.1", Notes = "test", Deltas = new[] { new DeltaUpdate221.Artifact { BaseVersion = "2.3.1", File = DeltaUpdate221.FileName("2.3.1", "2.3.2"), Size = 1000, SHA256 = new string('B',64), BaseFingerprint = new string('C',64) } } };
                byte[] extended = JsonSerializer.SerializeToUtf8Bytes(manifest); manifest.Deltas = null; byte[] legacy = JsonSerializer.SerializeToUtf8Bytes(manifest);
                bool extendedMissing = false, damaged = false;
                var handler = new Handler { Reply = uri => {
                    bool modern = uri.AbsolutePath.Contains("-v2."); if (modern && extendedMissing) return new HttpResponseMessage(HttpStatusCode.NotFound);
                    byte[] raw = modern ? extended : legacy;
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(uri.AbsolutePath.EndsWith(".sig") ? damaged && modern ? Sign(legacy) : Sign(raw) : raw) };
                } }; using var client = new HttpClient(handler);
                var latest = GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.3.1").GetAwaiter().GetResult(); Assert(latest.Deltas?.Single().BaseVersion == "2.3.1", "extended signed index selected");
                Assert(DeltaUpdate221.Select(latest, folder, "2.3") == null, "no multi-hop delta from skipped base");
                extendedMissing = true; Assert(GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.3.1").GetAwaiter().GetResult().Deltas == null, "404 extended index falls back to compatible full index");
                extendedMissing = false; damaged = true; refused = false; try { GitHubUpdate221.Check(source, false, CancellationToken.None, client, "2.3.1").GetAwaiter().GetResult(); } catch (InvalidDataException) { refused = true; } Assert(refused, "invalid extended signature must fail closed");
                report.Add("PASS: adjacent-only patch delta rules; signed extended index, legacy fallback, skipped-base full selection and tamper rejection.");
                state.CompleteOnboarding(); state.SetUpdatePreferences(false, false); state.SetReleaseNoticeEnabled(false); state.SetCloseBehavior("Exit"); state.SetLanguage("zh-CN"); state.SaveCalendarCorrections(none);
                File.WriteAllLines(Path.Combine(folder, "validation-2.3.txt"), report); return 0;
            }
            catch (Exception error) { report.Add("FAIL: " + error); File.WriteAllLines(Path.Combine(folder, "validation-2.3.txt"), report); return 1; }
        }
    }
}
