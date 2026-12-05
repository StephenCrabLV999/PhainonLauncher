using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Phainon
{
    internal sealed partial class PlayTime
    {
        public sealed class Span
        {
            public long Start { get; set; }
            public long End { get; set; }
        }

        public sealed class Session
        {
            public string GameKey { get; set; }
            public string[] Processes { get; set; }
            public long Started { get; set; }
            public List<Span> Spans { get; set; }
            internal long Ticks { get { return Spans.Sum(span => span.End - span.Start); } }
        }

        internal sealed class ProcessSample
        {
            internal string Key;
            internal DateTime Start;
        }

        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        private readonly List<Session> history = new List<Session>();
        private readonly Dictionary<Game, Session> active = new Dictionary<Game, Session>();
        private DateTime previousWall;
        private long previousAwake;
        private long previousSave;
        private bool dirty, storageReadable = true, reported;

        [DllImport("kernel32.dll")]
        private static extern bool QueryUnbiasedInterruptTime(out ulong ticks);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder path, ref int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

        internal static bool TryReadProcessIdentity(int processId, out string executable, out DateTime started)
        {
            executable = null;
            started = default(DateTime);
            using (var process = OpenProcess(0x1000, false, processId))
            {
                if (process.IsInvalid) return false;
                var path = new StringBuilder(32768);
                int length = path.Capacity;
                long creation, exit, kernel, user;
                if (!QueryFullProcessImageName(process, 0, path, ref length) ||
                    !GetProcessTimes(process, out creation, out exit, out kernel, out user) || exit != 0) return false;
                executable = path.ToString();
                started = DateTime.FromFileTimeUtc(creation);
                return true;
            }
        }

        internal PlayTime(string path) { this.path = path; }

        internal void Load()
        {
            if (!File.Exists(path)) return;
            try
            {
                var saved = json.Deserialize<Dictionary<string, Session[]>>(File.ReadAllText(path));
                Session[] sessions;
                if (saved == null || !saved.TryGetValue("sessions", out sessions) || sessions == null)
                    throw new InvalidDataException();
                foreach (Session session in sessions.Where(IsValid)) history.Add(session);
            }
            catch
            {
                storageReadable = false;
                throw new IOException("游玩时长记录无法读取。本次游玩会显示在统计中。");
            }
        }

        private static bool IsValid(Session session)
        {
            return session != null && session.Processes != null && session.Spans != null &&
                session.Started > 0 && session.Started <= DateTime.MaxValue.Ticks &&
                session.Spans.All(span => span != null && span.Start > 0 && span.Start < span.End &&
                    span.End <= DateTime.MaxValue.Ticks) && Game.All.Any(game => game.PathKey == session.GameKey);
        }

        internal bool Poll(LauncherState state, Dictionary<Game, ProcessSample[]> snapshot = null)
        {
            var samples = snapshot ?? Game.All.ToDictionary(game => game, game => FindProcesses(game, state.GamePath(game)));
            ulong awake;
            long clock = QueryUnbiasedInterruptTime(out awake) ? (long)awake :
                (long)(Stopwatch.GetTimestamp() * (TimeSpan.TicksPerSecond / (double)Stopwatch.Frequency));
            bool ended = Sample(DateTime.UtcNow, clock, samples);
            if (ended || clock - previousSave >= TimeSpan.FromSeconds(20).Ticks)
            {
                previousSave = clock;
                try { Save(); reported = false; }
                catch (IOException)
                {
                    if (!reported) { reported = true; throw; }
                }
            }
            return ended;
        }

        internal static ProcessSample[] FindProcesses(Game game, string configured)
        {
            var found = new Dictionary<int, ProcessSample>();
            int userSession;
            using (var self = Process.GetCurrentProcess()) userSession = self.SessionId;
            string[] names = game.ExeFilter.Split(';').Select(Path.GetFileNameWithoutExtension).ToArray();
            foreach (string name in names)
            {
                foreach (Process process in Process.GetProcessesByName(name))
                {
                    using (process)
                    {
                        try
                        {
                            if (process.SessionId != userSession) continue;
                            if (!string.IsNullOrEmpty(configured) &&
                                string.Equals(Path.GetFileNameWithoutExtension(configured), name, StringComparison.OrdinalIgnoreCase))
                            {
                                string actual = ReadProcessPath(process.Id);
                                if (actual != null && !string.Equals(actual, configured, StringComparison.OrdinalIgnoreCase)) continue;
                            }
                            DateTime started;
                            try { started = process.StartTime.ToUniversalTime(); }
                            catch (Win32Exception) { started = DateTime.MinValue; }
                            found[process.Id] = new ProcessSample { Key = process.Id + "/" + started.Ticks, Start = started };
                        }
                        catch (InvalidOperationException) { }
                        catch (Win32Exception) { }
                    }
                }
            }
            return found.Values.ToArray();
        }

        private static string ReadProcessPath(int processId)
        {
            const uint queryLimitedInformation = 0x1000;
            using (var process = OpenProcess(queryLimitedInformation, false, processId))
            {
                if (process.IsInvalid) return null;
                var path = new StringBuilder(512);
                int length = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
            }
        }

        internal bool Sample(DateTime now, long awake, Dictionary<Game, ProcessSample[]> samples)
        {
            long wallGap = previousWall == default(DateTime) ? 0 : now.Ticks - previousWall.Ticks;
            long awakeGap = Math.Max(0, awake - previousAwake);
            long elapsed = Math.Max(0, Math.Min(wallGap, awakeGap));
            bool ended = false;
            foreach (Game game in Game.All)
            {
                var processes = samples[game];
                string[] keys = processes.Select(process => process.Key).ToArray();
                Session session;
                bool continuing = active.TryGetValue(game, out session) && keys.Intersect(session.Processes).Any();
                if (!continuing && session != null)
                {
                    active.Remove(game);
                    ended = true;
                }
                if (keys.Length == 0) continue;
                long start = now.Ticks - elapsed;
                if (!continuing)
                {
                    DateTime observed = processes.Min(process => process.Start);
                    start = previousWall == default(DateTime) || observed == DateTime.MinValue ? now.Ticks : Math.Max(start, observed.Ticks);
                    session = history.LastOrDefault(existing => existing.GameKey == game.PathKey &&
                        keys.Where(key => !key.EndsWith("/0", StringComparison.Ordinal)).Intersect(existing.Processes).Any());
                    if (session == null)
                    {
                        session = new Session { GameKey = game.PathKey, Started = Math.Min(now.Ticks, start),
                            Spans = new List<Span>() };
                        history.Add(session);
                    }
                    active[game] = session;
                    dirty = true;
                }
                session.Processes = keys;
                if (start < now.Ticks)
                {
                    Span last = session.Spans.LastOrDefault();
                    // Merge normal samples. A gap after suspend or a clock adjustment stays outside recorded time.
                    if (last != null && Math.Abs(start - last.End) < TimeSpan.FromMilliseconds(250).Ticks)
                        last.End = Math.Max(last.End, now.Ticks);
                    else session.Spans.Add(new Span { Start = start, End = now.Ticks });
                    dirty = true;
                }
            }
            previousWall = now;
            previousAwake = awake;
            return ended;
        }

        internal void Save()
        {
            if (!dirty || !storageReadable) return;
            try { LauncherState.WriteMap(path, new Dictionary<string, object> { { "sessions", history } }, json); }
            catch (UnauthorizedAccessException error) { throw new IOException("无法保存游玩时长。", error); }
            dirty = false;
        }

        internal Session[] Sessions(Game game) { return history.Where(row => row.GameKey == game.PathKey).ToArray(); }

        internal bool IsPlaying(Game game) { return game != null && active.ContainsKey(game); }

        internal static DateTime Day(DateTime local, int start) { return local.AddMinutes(-start).Date; }

        internal static Dictionary<DateTime, long> Days(IEnumerable<Session> sessions, int start)
        {
            var totals = new Dictionary<DateTime, long>();
            foreach (Span span in sessions.SelectMany(session => session.Spans))
            {
                var end = new DateTime(span.End, DateTimeKind.Utc);
                var cursor = new DateTime(span.Start, DateTimeKind.Utc);
                while (cursor < end)
                {
                    DateTime day = Day(cursor.ToLocalTime(), start);
                    DateTime boundary = day.AddDays(1).AddMinutes(start);
                    while (TimeZoneInfo.Local.IsInvalidTime(boundary)) boundary = boundary.AddMinutes(1);
                    if (TimeZoneInfo.Local.IsAmbiguousTime(boundary))
                        boundary = new DateTimeOffset(boundary, TimeZoneInfo.Local.GetAmbiguousTimeOffsets(boundary).Max()).UtcDateTime;
                    else boundary = TimeZoneInfo.ConvertTimeToUtc(boundary);
                    if (boundary <= cursor)
                    {
                        day = day.AddDays(1);
                        boundary = TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).AddMinutes(start));
                    }
                    DateTime next = boundary < end ? boundary : end;
                    long prior;
                    totals.TryGetValue(day, out prior);
                    totals[day] = prior + (next - cursor).Ticks;
                    cursor = next;
                }
            }
            return totals;
        }
    }
}
