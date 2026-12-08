using System;
using System.IO;

namespace Blockx.Services
{
    /// <summary>Minimales Fehlerprotokoll unter %APPDATA%\Blockx\error.log.</summary>
    public static class Log
    {
        public static void Error(string message, Exception? ex = null)
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                var file = Path.Combine(SettingsStore.DataDirectory, "error.log");
                if (File.Exists(file) && new FileInfo(file).Length > 1_000_000)
                    File.Delete(file);
                File.AppendAllText(file, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}{ex}{Environment.NewLine}");
            }
            catch
            {
                // Protokollieren darf nie selbst abstürzen
            }
        }
    }
}
