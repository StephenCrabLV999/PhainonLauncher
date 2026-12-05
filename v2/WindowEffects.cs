using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;

namespace Phainon
{
    internal static class WindowEffects
    {
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetStyle(IntPtr handle, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetStyle(IntPtr handle, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr handle, uint color, byte alpha, uint flags);
        [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr handle, out uint color, out byte alpha, out uint flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr handle, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
        internal static void Prepare(Window window, Window owner)
        {
            IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            SetStyle(handle, -8, WinRT.Interop.WindowNative.GetWindowHandle(owner));
            SetStyle(handle, -20, new IntPtr(GetStyle(handle, -20).ToInt64() | 0x80000));
            SetLayeredWindowAttributes(handle, 0, 0, 2);
            int corners = 2; DwmSetWindowAttribute(handle, 33, ref corners, 4);
        }
        internal static void Focus(Window window)
        { IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(window); ShowWindow(handle, 9); SetForegroundWindow(handle); }
        internal static byte Alpha(Window window) => GetLayeredWindowAttributes(WinRT.Interop.WindowNative.GetWindowHandle(window), out _, out byte alpha, out _) ? alpha : (byte)255;
        internal static async Task Fade(Window window, byte from, byte to, int duration, CancellationToken token)
        {
            IntPtr handle = WinRT.Interop.WindowNative.GetWindowHandle(window); var clock = Stopwatch.StartNew();
            do
            {
                if (token.IsCancellationRequested) return;
                double progress = duration == 0 ? 1 : Math.Min(1, clock.Elapsed.TotalMilliseconds / duration);
                double eased = progress * progress * (3 - 2 * progress);
                SetLayeredWindowAttributes(handle, 0, (byte)Math.Clamp((int)Math.Round(from + (to - from) * eased), 0, 255), 2);
                if (progress >= 1) return;
                await Task.Delay(16);
            } while (true);
        }
    }
}
