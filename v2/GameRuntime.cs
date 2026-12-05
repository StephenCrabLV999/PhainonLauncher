using System;
using System.Collections.Generic;
using System.Linq;

namespace Phainon
{
    internal sealed class GameRuntime
    {
        private readonly Dictionary<Game, DateTime> pending = new();
        private readonly HashSet<Game> running = new();
        private readonly HashSet<Game> own = new();
        internal Dictionary<Game, PlayTime.ProcessSample[]> Samples { get; private set; } = new();
        internal event Action<Game, bool> Started;
        internal event Action<Game> Ended;
        internal bool IsRunning(Game game) => running.Contains(game);
        internal bool IsStarting(Game game) => pending.ContainsKey(game);
        internal bool IsActive(Game game) => IsRunning(game) || IsStarting(game);
        internal void Begin(Game game) { pending[game] = DateTime.UtcNow; own.Add(game); }
        internal void Failed(Game game) { pending.Remove(game); if (!running.Contains(game)) own.Remove(game); }
        internal void Poll(LauncherState state)
        {
            Samples = Game.All.ToDictionary(game => game, game => PlayTime.FindProcesses(game, state.GamePath(game)));
            foreach (var game in Game.All)
            {
                bool live = Samples[game].Length != 0;
                if (live && running.Add(game)) { pending.Remove(game); Started?.Invoke(game, own.Contains(game)); }
                if (!live && running.Remove(game)) { own.Remove(game); pending.Remove(game); Ended?.Invoke(game); }
                if (pending.TryGetValue(game, out var since) && DateTime.UtcNow - since > TimeSpan.FromSeconds(120)) Failed(game);
            }
        }
    }
}
