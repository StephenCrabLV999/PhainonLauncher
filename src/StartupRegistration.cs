using System;
using System.IO;
using Microsoft.Win32;

namespace Phainon
{
    internal static class StartupRegistration
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Entry = "PhainonLauncher";

        public static bool IsEnabled(string launcher)
        {
            using (RegistryKey startup = Registry.CurrentUser.OpenSubKey(RunKey))
                return startup != null && Matches(startup.GetValue(Entry) as string, launcher);
        }

        public static void SetEnabled(string launcher, bool enabled)
        {
            using (RegistryKey startup = enabled ? Registry.CurrentUser.CreateSubKey(RunKey) : Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (startup == null) return;
                Update(startup, launcher, enabled);
            }
        }

        internal static bool Matches(string registered, string launcher)
        {
            return string.Equals(registered, Command(launcher), StringComparison.OrdinalIgnoreCase);
        }

        internal static string Command(string launcher)
        {
            return "\"" + Path.GetFullPath(launcher) + "\"";
        }

        internal static void Update(RegistryKey startup, string launcher, bool enabled)
        {
            if (enabled) startup.SetValue(Entry, Command(launcher), RegistryValueKind.String);
            else if (Matches(startup.GetValue(Entry) as string, launcher)) startup.DeleteValue(Entry, false);
        }
    }
}
