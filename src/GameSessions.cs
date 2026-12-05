using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class GameLaunch
        {
            public Process Process;
            public bool WithPlugin;
            public string Phase;
            public bool WithTouchUi;
            public string FirstError;
        }

        private readonly Dictionary<Game, GameLaunch> launches = new Dictionary<Game, GameLaunch>();
        private DispatcherTimer launchTimer;

        private void LaunchGame(Game target, bool plugin)
        {
            if (launches.Count > 0) CheckLaunches();
            if (launches.ContainsKey(target)) return;
            bool touch = state.UseTouchUi(target);
            if (plugin && pluginEdits.Count > 0) SavePlugin();
            string overlayNotice = null;
            if (target.IsRail && File.Exists(state.GamePath(target)))
            {
                try { overlayNotice = ApplyVeritasOverlayPreference(VeritasDirectory); }
                catch (IOException) { overlayNotice = "无法保存 Veritas 的显示设置。"; }
                catch (UnauthorizedAccessException) { overlayNotice = "无法写入 Veritas 的显示设置。"; }
            }
            var process = plugin || touch ? state.StartPlugin(target, touch, plugin) : state.LaunchDirect(target);
            if (process == null) throw new InvalidOperationException("Windows 未返回游戏启动进程。");
            string phase = plugin || touch ? "启动中" : "运行中";
            launches.Add(target, new GameLaunch { Process = process, WithPlugin = plugin || touch, WithTouchUi = touch, Phase = phase });
            SetStatus(overlayNotice ?? (target.Name + " " + phase + "。"), overlayNotice != null);
            if (page == HomePage) RenderHome();
            if (launchTimer == null)
            {
                launchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                launchTimer.Tick += (s, e) => Run(CheckLaunches);
            }
            launchTimer.Start();
        }

        private void CheckLaunches()
        {
            bool update = false;
            foreach (var entry in launches.ToArray())
            {
                var session = entry.Value;
                bool exited = session.Process.HasExited;
                var lines = session.WithPlugin ? state.PluginStatus() : new string[0];
                string phase = lines.Length > 0 ? lines[0] : "";
                if (phase == "error" && session.Phase != "启动失败")
                {
                    session.Phase = "启动失败";
                    session.FirstError = entry.Key.Name + "启动失败。 " + (lines.Length > 1 ? lines[1] : "");
                    if (session.WithTouchUi && lines.Contains("touch-error"))
                    {
                        state.RecordTouchUiFailure(entry.Key, lines.Length > 1 ? lines[1] : "触屏组件启动失败。");
                        session.FirstError += " 移动端界面已停用，可使用桌面模式重试。";
                    }
                    SetStatus(session.FirstError, true);
                    update = true;
                }
                else if (phase == "running" && session.Phase == "启动中" && !exited)
                {
                    if (session.WithTouchUi) state.ClearTouchUiFailure(entry.Key);
                    session.Phase = "进程已启动";
                    SetStatus(entry.Key.Name + "进程已启动。");
                    update = true;
                }
                if (!exited) continue;
                int code = session.Process.ExitCode;
                if (!session.WithPlugin) session.Process.Dispose();
                launches.Remove(entry.Key);
                update = true;
                if (session.FirstError != null) SetStatus(session.FirstError, true);
                else if (code == 0 && phase != "error")
                    SetStatus(entry.Key.Name + "已退出。");
                else
                    SetStatus(entry.Key.Name + "会话已结束。 " +
                        (phase == "error" && lines.Length > 1 ? lines[1] : "退出代码 " + code + "。"), true);
            }
            if (update && page == HomePage) RenderHome();
            if (launches.Count == 0) launchTimer.Stop();
        }
    }
}
