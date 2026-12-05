using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private IntPtr nativeWindow;
        private int originalWindowStyle;
        private bool nativeFadeActive;
        private bool changingFadeStyle;
        private int requestedFadeStyle;
        private byte nativeAlpha = 255;
        private DispatcherTimer fadeTimer, trayTimer;
        private Forms.NotifyIcon tray;
        private bool exitRequested, confirmingClose;
        private WindowState previousWindowState = WindowState.Normal;
        private const int ExtendedStyle = -20, LayeredStyle = 0x80000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowStyle(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowStyle(IntPtr window, int index, int style);
        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr window, uint color, byte alpha, uint flags);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        private delegate IntPtr SubclassCallback(IntPtr window, uint message, IntPtr wParam, IntPtr lParam,
            UIntPtr id, UIntPtr data);
        [DllImport("comctl32.dll")]
        private static extern bool SetWindowSubclass(IntPtr window, SubclassCallback callback, UIntPtr id, UIntPtr data);
        [DllImport("comctl32.dll")]
        private static extern bool RemoveWindowSubclass(IntPtr window, SubclassCallback callback, UIntPtr id);
        [DllImport("comctl32.dll")]
        private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        private SubclassCallback fadeSubclass;

        private void InitializeNativeWindow()
        {
            nativeWindow = new WindowInteropHelper(this).Handle;
            ApplyRoundedCorners(nativeWindow);
            HwndSource.FromHwnd(nativeWindow).AddHook(HandleShellMessage);
            fadeSubclass = FilterFadeStyle;
        }

        private IntPtr FilterFadeStyle(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
        {
            IntPtr result = DefSubclassProc(window, message, wParam, lParam);
            if (changingFadeStyle && message == 0x007C && wParam.ToInt64() == ExtendedStyle)
                Marshal.WriteInt32(lParam, sizeof(int), requestedFadeStyle);
            return result;
        }

        private void SetFadeStyle(int style)
        {
            // WPF normally restores its preferred extended style during WM_STYLECHANGING.
            bool subclassed = SetWindowSubclass(nativeWindow, fadeSubclass, new UIntPtr(1), UIntPtr.Zero);
            requestedFadeStyle = style;
            changingFadeStyle = true;
            try { SetWindowStyle(nativeWindow, ExtendedStyle, style); }
            finally
            {
                changingFadeStyle = false;
                if (subclassed) RemoveWindowSubclass(nativeWindow, fadeSubclass, new UIntPtr(1));
            }
        }

        private IntPtr HandleShellMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x0011) exitRequested = true;
            if (upgradeExitMessage != 0 && message == upgradeExitMessage)
            {
                handled = true;
                Dispatcher.BeginInvoke(new Action(() => { exitRequested = true; Close(); }));
            }
            return IntPtr.Zero;
        }

        private static readonly int upgradeExitMessage = RegisterWindowMessage("PhainonLauncher.RequestExit");

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string message);

        private string AskCloseBehavior(out bool remember)
        {
            confirmingClose = true;
            try
            {
                var dialog = new Window {
                    Title = "关闭 PhainonLauncher", Width = 435, SizeToContent = SizeToContent.Height,
                    ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.None, ShowInTaskbar = false,
                    Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Canvas,
                    Foreground = Ink, FontFamily = FontFamily, Resources = Resources
                };
                
                var body = new System.Windows.Controls.StackPanel { Margin = new Thickness(25) };
                var heading = new System.Windows.Controls.DockPanel();
                var cancel = Action("取消关闭", null, (s, e) => dialog.DialogResult = false);
                cancel.Content = Glyph("\uE8BB", 12, Muted);
                cancel.Background = Transparent;
                cancel.BorderBrush = Transparent;
                cancel.Padding = new Thickness(9, 3, 9, 3);
                cancel.IsCancel = true;
                System.Windows.Controls.DockPanel.SetDock(cancel, System.Windows.Controls.Dock.Right);
                heading.Children.Add(cancel);
                heading.Children.Add(Label("关闭启动器", 23, Ink, FontWeights.SemiBold));
                body.Children.Add(heading);
                var explanation = Label("可以收起窗口到托盘，也可以退出启动器。", 13, Muted);
                explanation.TextWrapping = TextWrapping.Wrap;
                explanation.Margin = new Thickness(0, 8, 0, 17);
                body.Children.Add(explanation);
                var keep = new System.Windows.Controls.CheckBox { Content = "不再提示", Foreground = Ink, FontSize = 13 };
                body.Children.Add(keep);
                string choice = null;
                var actions = new System.Windows.Controls.StackPanel {
                    Orientation = System.Windows.Controls.Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 19, 0, 0)
                };
                var minimize = Action("最小化到托盘", null, (s, e) => { choice = "Tray"; dialog.DialogResult = true; });
                minimize.IsDefault = true;
                Emphasize(minimize);
                actions.Children.Add(minimize);
                var exit = Action("直接退出", null, (s, e) => { choice = "Exit"; dialog.DialogResult = true; });
                exit.Margin = new Thickness(8, 0, 0, 0);
                actions.Children.Add(exit);
                body.Children.Add(actions);
                dialog.Content = body;
                bool accepted = ShowLauncherDialog(dialog, true) == true;
                remember = accepted && keep.IsChecked == true;
                return accepted ? choice : null;
            }
            finally { confirmingClose = false; }
        }

        private static void ApplyRoundedCorners(IntPtr window)
        {
            int round = 2;
            DwmSetWindowAttribute(window, 33, ref round, sizeof(int));
        }

        private bool BeginNativeFade(byte alpha)
        {
            originalWindowStyle = GetWindowStyle(nativeWindow, ExtendedStyle);
            SetFadeStyle(originalWindowStyle | LayeredStyle);
            nativeFadeActive = SetLayeredWindowAttributes(nativeWindow, 0, alpha, 2);
            if (!nativeFadeActive) SetFadeStyle(originalWindowStyle);
            else nativeAlpha = alpha;
            return nativeFadeActive;
        }

        private void EndNativeFade()
        {
            SetFadeStyle(originalWindowStyle);
            ApplyRoundedCorners(nativeWindow);
            nativeFadeActive = false;
            nativeAlpha = 255;
        }

        private void AnimateNativeWindow(bool dismiss, Action complete)
        {
            if (fadeTimer != null) fadeTimer.Stop();
            byte initial = nativeAlpha;
            var clock = Stopwatch.StartNew();
            fadeTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            fadeTimer.Tick += (sender, args) =>
            {
                double fraction = Math.Min(1, clock.Elapsed.TotalMilliseconds / 210);
                double eased = dismiss ? fraction * fraction : 1 - Math.Pow(1 - fraction, 3);
                nativeAlpha = (byte)Math.Round(initial + ((dismiss ? 0 : 255) - initial) * eased);
                bool frameWritten = SetLayeredWindowAttributes(nativeWindow, 0, nativeAlpha, 2);
                if (fraction < 1 && frameWritten) return;
                fadeTimer.Stop();
                complete();
            };
            fadeTimer.Start();
        }

        private void PrepareTray()
        {
            StateChanged += (sender, args) =>
            {
                if (WindowState == WindowState.Minimized) return;
                previousWindowState = WindowState;
                if (trayTimer != null) trayTimer.Stop();
                if (tray != null) tray.Visible = false;
            };
            Closed += (sender, args) =>
            {
                if (trayTimer != null) trayTimer.Stop();
                if (fadeTimer != null) fadeTimer.Stop();
                if (tray == null) return;
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                if (tray.Icon != null) tray.Icon.Dispose();
                tray.Dispose();
            };
        }

        private void MinimizeToTray()
        {
            EnsureTrayIcon();
            tray.Visible = true;
            WindowState = WindowState.Minimized;
            if (trayTimer == null)
            {
                trayTimer = new DispatcherTimer();
                trayTimer.Tick += (sender, args) =>
                {
                    trayTimer.Stop();
                    if (WindowState == WindowState.Minimized) Hide();
                };
            }
            trayTimer.Interval = TimeSpan.FromMilliseconds(SystemParameters.MinimizeAnimation ? 240 : 1);
            trayTimer.Start();
        }

        private void EnsureTrayIcon()
        {
            if (tray != null) return;
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开启动器", null, (sender, args) => RestoreWindow());
            menu.Items.Add("退出", null, (sender, args) => { exitRequested = true; Close(); });
            tray = new Forms.NotifyIcon {
                Text = Title, Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip = menu
            };
            tray.DoubleClick += (sender, args) => RestoreWindow();
            tray.MouseClick += (sender, args) =>
            {
                if (args.Button == Forms.MouseButtons.Left && WindowState == WindowState.Minimized)
                    RestoreWindow();
            };
        }

        private void RestoreWindow()
        {
            if (trayTimer != null) trayTimer.Stop();
            if (!IsVisible) Show();
            WindowState = previousWindowState;
            Activate();
            if (tray != null) tray.Visible = false;
        }
    }
}
