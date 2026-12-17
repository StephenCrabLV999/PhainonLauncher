using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;

namespace Phainon
{
    internal sealed class AppModel : INotifyPropertyChanged
    {
        public LauncherState State { get; }
        public PlayTime PlayTime { get; }
        internal GameRuntime Runtime { get; } = new();
        internal bool HasComponentSession => LauncherState.ProcessRunning(session) || petit != null && !petit.HasExited;
        internal bool UpdateInstallationPending;
        internal Func<Game, bool> BlockGameLaunch24;
        public Game Game { get; private set; }
        public event PropertyChangedEventHandler PropertyChanged;
        public event Action<string, bool> Notice;
        public event Action Tick;
        private Process session;
        private PetitFpsSession petit;
        private string petitPhase;
        private bool withComponent, touch;
        private Game launched;
        private string lastError;
        private bool tracking;
        private bool restoringData;
        private readonly DispatcherQueueTimer timer;
        public AppModel(LauncherState state, DispatcherQueue queue)
        {
            State = state; Game = state.SelectedGame; tracking = state.PlayTimeEnabled;
            PlayTime = new PlayTime(state.PlayTimePath);
            Runtime.Poll(state);
            try { PlayTime.Load(); } catch (Exception e) { queue.TryEnqueue(() => Notice?.Invoke(e.Message, true)); }
            timer = queue.CreateTimer(); timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += (s, e) =>
            {
                try
                {
                    Runtime.Poll(State); ApplyTimingPreference(); if (tracking) PlayTime.Poll(State, Runtime.Samples);
                    if (petit != null)
                    {
                        var status = petit.ReadStatus(); string phase = status.FirstOrDefault();
                        if (phase != petitPhase && (phase == "error" || phase == "applied")) Notice?.Invoke(status.ElementAtOrDefault(1) ?? "星布谷地解帧会话已更新。", phase == "error");
                        petitPhase = phase;
                        if (petit.HasExited) { petit.Dispose(); petit = null; }
                    }
                    if (session != null)
                    {
                        var status = withComponent ? State.PluginStatus() : Array.Empty<string>();
                        if (status.FirstOrDefault() == "error")
                        {
                            if (touch && status.Contains("touch-error")) State.RecordTouchUiFailure(launched, status.ElementAtOrDefault(1) ?? "启动失败");
                            string message = status.ElementAtOrDefault(1) ?? "游戏启动失败";
                            Runtime.Failed(launched);
                            if (lastError != message) { lastError = message; Notice?.Invoke(message, true); }
                        }
                        if (!LauncherState.ProcessRunning(session))
                        { State.ReleasePluginProcess(session); session = null; withComponent = touch = false; Notice?.Invoke("游戏会话已结束。", false); }
                    }
                    Tick?.Invoke();
                }
                catch (Exception error) { Notice?.Invoke(error.Message, true); }
            };
            timer.Start();
        }
        public void Select(Game value)
        {
            if (Game == value) return;
            State.Select(value); Game = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Game)));
        }
        public void Start()
        {
            if (BlockGameLaunch24?.Invoke(Game) == true) throw new InvalidOperationException("游戏正在下载或更新，请先完成当前任务。");
            if (UpdateInstallationPending) throw new InvalidOperationException("正在准备更新，请稍候。");
            Runtime.Poll(State);
            if (Runtime.IsActive(Game)) { Notice?.Invoke("游戏会话正在运行。", false); return; }
            if (LauncherState.ProcessRunning(session) && withComponent && (State.UsePlugin(Game) || State.UseTouchUi(Game)))
            { Notice?.Invoke("已有插件会话正在运行，请结束后再启动另一款游戏的插件。", false); return; }
            bool requestedTouch = State.UseTouchUi(Game), plugin = State.UsePlugin(Game), component = plugin || requestedTouch;
            if (plugin && !State.PluginRuntimeReady) throw new InvalidOperationException("缺少插件运行环境，请在设置中检查运行环境。");
            Runtime.Begin(Game);
            Process process;
            try
            {
                if (component)
                { State.ReleasePluginProcess(session); session = null; lastError = null; touch = requestedTouch; withComponent = true; launched = Game; process = session = State.StartPlugin(Game, touch, plugin); }
                else process = State.LaunchDirect(Game);
            }
            catch { Runtime.Failed(Game); throw; }
            Notice?.Invoke("正在启动" + Game.ShortName + "。", false);
            if (Game == Phainon.Game.Petit && State.PetitFpsEnabled)
            {
                try { petit?.Dispose(); petit = PetitFpsSession.Start(State, process); petitPhase = null; }
                catch (Win32Exception error) when (error.NativeErrorCode == 1223) { Notice?.Invoke("已取消解帧授权，星布谷地继续正常运行。", false); }
                catch (Exception error) { Notice?.Invoke("星布谷地已启动，解帧未启用：" + error.Message, true); }
            }
            if (!component) process.Dispose();
        }
        public string Duration(Game game) { return FormatDuration(PlayTime.Sessions(game).Sum(s => s.Ticks)); }
        public static string FormatDuration(long ticks)
        { var time = TimeSpan.FromTicks(ticks); return time.TotalHours >= 1 ? (int)time.TotalHours + " 小时 " + time.Minutes + " 分钟" : (int)time.TotalMinutes + " 分钟"; }
        internal void ApplyTimingPreference()
        {
            if (tracking == State.PlayTimeEnabled) return;
            if (tracking) { PlayTime.Poll(State, Runtime.Samples); PlayTime.Save(); }
            PlayTime.PauseTracking(); tracking = State.PlayTimeEnabled;
        }
        public void Dispose()
        { timer.Stop(); petit?.Dispose(); if (restoringData) return; Runtime.Poll(State); ApplyTimingPreference(); if (tracking) PlayTime.Poll(State, Runtime.Samples); PlayTime.Save(); }
        internal void BeginDataRestore()
        {
            Runtime.Poll(State);
            if (Phainon.Game.All.Any(Runtime.IsActive) || HasComponentSession)
                throw new InvalidOperationException("请先结束游戏及插件会话，再导入备份。");
            timer.Stop(); PlayTime.Save(); restoringData = true;
        }
        internal void CancelDataRestore() { restoringData = false; timer.Start(); }
    }
}
