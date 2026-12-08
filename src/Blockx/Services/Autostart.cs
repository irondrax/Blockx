using System;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>Start mit Windows über HKCU\Software\Microsoft\Windows\CurrentVersion\Run.</summary>
    public static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Blockx";

        private static string Command => $"\"{Environment.ProcessPath}\"";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                    return key?.GetValue(ValueName) is string value
                           && string.Equals(value, Command, StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (enabled)
                    key.SetValue(ValueName, Command);
                else
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            catch (Exception ex)
            {
                Log.Error("Autostart konnte nicht geändert werden", ex);
            }
        }
    }
}
