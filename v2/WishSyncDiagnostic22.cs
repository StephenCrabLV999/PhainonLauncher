using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;

namespace Phainon
{
    internal static partial class WishSync
    {
        // Diagnostics deliberately never write the URL, authorization or account data.
        internal static int DiagnoseLocalGenshin(string destination, bool fetchRecords)
        {
            Directory.CreateDirectory(destination); string report = Path.Combine(destination, "genshin-sync-diagnostic.txt");
            try
            {
                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhainonLauncher");
                using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "launcher.json")));
                string executable = config.RootElement.GetProperty("GamePath").GetString();
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(fetchRecords ? 300 : 90));
                var candidates = FindSessions(Game.Genshin, executable, cancellation.Token);
                File.WriteAllText(report, "Recognized official cache sessions: " + candidates.Length + Environment.NewLine);
                File.AppendAllText(report, "Sessions with explicit timestamps: " + candidates.Count(s => s.Timestamp > 0) + Environment.NewLine);
                using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(10) };
                foreach (var session in candidates.Take(8))
                {
                    try
                    {
                        FetchPage(client, "https://" + session.Host + ApiPath + "?" + session.Query + "&gacha_type=301&page=1&size=1&end_id=0", cancellation.Token).GetAwaiter().GetResult();
                        File.AppendAllText(report, "PASS: current local cache produced an accepted official history API response. No user data changed." + Environment.NewLine);
                        if (fetchRecords)
                        {
                            var account = FetchRecords(client, session, new Progress<string>(_ => { }), cancellation.Token).GetAwaiter().GetResult();
                            int count = account?.Records.Count ?? 0;
                            var analyzed = account == null ? Array.Empty<WishResult>() : WishResult.Analyze(Game.Genshin, account.Records.Values, account.Timezone);
                            File.AppendAllText(report, "PASS: complete official synchronization and analysis, " + count + " records; " + analyzed.Length + " analyzed. No account identifiers, authorization or records saved." + Environment.NewLine);
                        }
                        return 0;
                    }
                    catch (WishAuthorizationException) { File.AppendAllText(report, "Expired/rejected cached authorization." + Environment.NewLine); }
                }
                File.AppendAllText(report, "REFRESH REQUIRED: open the in-game history with the current account, then retry." + Environment.NewLine); return 2;
            }
            catch (Exception error)
            {
                string detail = error is InvalidDataException && !error.Message.Contains("https:") ? " " + error.Message : "";
                File.AppendAllText(report, "Diagnostic result: " + error.GetType().Name + detail + ". No URL or account data logged." + Environment.NewLine); return 3;
            }
        }
    }
}
