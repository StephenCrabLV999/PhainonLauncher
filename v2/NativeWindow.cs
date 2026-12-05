using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace Phainon
{
    internal sealed class NativeWindow : IDisposable
    {
        private readonly MainWindow window;
        private readonly IntPtr handle;
        private readonly Action requestClose;
        private readonly Subclass callback;
        private IntPtr icon;
        private bool added;
        public bool AllowClose;
        private static readonly uint UpgradeMessage = RegisterWindowMessage("PhainonLauncher.RequestExit");
        private readonly uint restoreMessage;
        private readonly System.Collections.Generic.Dictionary<uint, Game> gameMessages = new();
        private const uint TrayMessage = 0x8001;
        [DllImport("user32.dll", EntryPoint = "GetDpiForWindow")] internal static extern uint Dpi(IntPtr window);
        private delegate IntPtr Subclass(IntPtr h, uint message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr h, Subclass proc, UIntPtr id, UIntPtr data);
        [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr h, Subclass proc, UIntPtr id);
        [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr h, uint message, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint processId);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr ExtractIcon(IntPtr instance, string path, uint index);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint action, ref NotifyData data);
        [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string title);
        [DllImport("user32.dll")] private static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr owner, IntPtr rect);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
        private delegate bool WindowEnumerator(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowEnumerator callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
        [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MinMax { public Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyData
        {
            public uint Size; public IntPtr Window; public uint Id, Flags, Message; public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
            public uint State, StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
            public uint InfoFlags; public Guid Guid; public IntPtr BalloonIcon;
        }
        public NativeWindow(MainWindow window, Action close)
        {
            this.window = window; requestClose = close; handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            restoreMessage = RegisterWindowMessage("PhainonLauncher.Restore." + App.StableHash(window.DataDirectory));
            foreach (var game in Game.All) gameMessages.Add(RegisterWindowMessage(GameMessage(window.DataDirectory, game)), game);
            callback = Hook; SetWindowSubclass(handle, callback, new UIntPtr(20), UIntPtr.Zero);
        }
        private NotifyData Data() { return new NotifyData { Size = (uint)Marshal.SizeOf<NotifyData>(), Window = handle,
            Id = 1, Flags = 1 | 2 | 4, Message = TrayMessage, Icon = icon, Tip = "PhainonLauncher" }; }
        private IntPtr Hook(IntPtr h, uint message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data)
        {
            if (message == 0x24)
            {
                var bounds = Marshal.PtrToStructure<MinMax>(lp); double dpi = Dpi(h) / 96d;
                var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(window.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
                bounds.MinTrack = new Point { X = Math.Min(area.Width, (int)(850 * dpi)), Y = Math.Min(area.Height, (int)(600 * dpi)) }; Marshal.StructureToPtr(bounds, lp, false); return IntPtr.Zero;
            }
            if (message == 0x0010 && !AllowClose) { window.DispatcherQueue.TryEnqueue(() => requestClose()); return IntPtr.Zero; }
            if (message == UpgradeMessage) { window.DispatcherQueue.TryEnqueue(window.Quit); return IntPtr.Zero; }
            if (message == restoreMessage) { window.DispatcherQueue.TryEnqueue(Restore); return IntPtr.Zero; }
            if (gameMessages.TryGetValue(message, out var requestedGame))
            { window.DispatcherQueue.TryEnqueue(() => { window.OpenGameHome(requestedGame); Restore(); }); return IntPtr.Zero; }
            if (message == TrayMessage)
            {
                if ((uint)lp.ToInt64() == 0x0203 || (uint)lp.ToInt64() == 0x0202) Restore();
                if ((uint)lp.ToInt64() == 0x0205)
                {
                    var menu = CreatePopupMenu(); AppendMenu(menu, 0, new UIntPtr(1), L10n.T("打开启动器")); AppendMenu(menu, 0, new UIntPtr(2), L10n.T("退出"));
                    GetCursorPos(out var cursor); SetForegroundWindow(handle);
                    uint selected = TrackPopupMenu(menu, 0x100 | 0x2, cursor.X, cursor.Y, 0, handle, IntPtr.Zero); DestroyMenu(menu);
                    if (selected == 1) Restore(); else if (selected == 2) window.DispatcherQueue.TryEnqueue(window.Quit);
                }
            }
            return DefSubclassProc(h, message, wp, lp);
        }
        public void HideToTray()
        {
            if (icon == IntPtr.Zero) icon = ExtractIcon(IntPtr.Zero, Environment.ProcessPath, 0);
            var data = Data(); if (!added) added = Shell_NotifyIcon(0, ref data);
            if (!added) throw new IOException("无法创建托盘图标，窗口保持打开。");
            window.AppWindow.Hide();
        }
        internal void Minimize() => ShowWindow(handle, 6);
        public void Restore()
        {
            void Show() { window.AppWindow.Show(); ShowWindow(handle, 9); SetForegroundWindow(handle); }
            if (!window.AppWindow.IsVisible) window.Reveal(Show); else Show();
        }
        private static string GameMessage(string data, Game game) => "PhainonLauncher.Home." + App.StableHash(data) + "." + GameNavigation.Key(game);
        public static void ActivateExisting(string data, Game game = null)
        {
            uint restore = RegisterWindowMessage(game == null ? "PhainonLauncher.Restore." + App.StableHash(data) : GameMessage(data, game));
            foreach (var process in new[] { "PhainonLauncher", "PhainonLauncher.App" }.SelectMany(Process.GetProcessesByName))
            { using (process) { if (process.Id == Environment.ProcessId) continue; int id = process.Id; AllowSetForegroundWindow((uint)id);
                EnumWindows((window, parameter) => { GetWindowThreadProcessId(window, out int owner); if (owner == id) PostMessage(window, restore, IntPtr.Zero, IntPtr.Zero); return true; }, IntPtr.Zero);
            } }
        }
        public void Dispose()
        { var data = Data(); if (added) Shell_NotifyIcon(2, ref data); if (icon != IntPtr.Zero) DestroyIcon(icon); RemoveWindowSubclass(handle, callback, new UIntPtr(20)); }
    }
}
