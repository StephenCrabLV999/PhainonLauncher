using Microsoft.Win32;

namespace Phainon
{
    internal static class TrayPreference
    {
        private const string KeyPath = @"Software\PhainonLauncher";
        private const string ValueName = "DefaultCloseToTray";

        public static bool Enabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
                    return key != null && object.Equals(key.GetValue(ValueName), 1);
            }
        }

        public static void Set(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                key.SetValue(ValueName, enabled ? 1 : 0, RegistryValueKind.DWord);
        }

        public static void Clear()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, true))
                if (key != null) key.DeleteValue(ValueName, false);
        }
    }
}
