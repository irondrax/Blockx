using System;
using System.IO;

namespace Blockx.Services
{
    /// <summary>Minimales Fehlerprotokoll unter %APPDATA%\Blockx\error.log.</summary>
    public static class Log
    {
        private const long MaxSize = 1_000_000;

        /// <summary>Die Protokolldatei.</summary>
        public static string FilePath => Path.Combine(SettingsStore.DataDirectory, "error.log");

        /// <summary>Gemeldet wird auch aus Hintergrund-Threads – gleichzeitig ginge sonst eine Meldung verloren.</summary>
        private static readonly object WriteLock = new();

        /// <summary>
        /// Ist das Protokoll zu groß, wird es zu error.old.log (ein älteres wird ersetzt) – die letzten Meldungen
        /// bleiben so erhalten, insgesamt höchstens etwa doppelt so viel Platz.
        /// </summary>
        internal static void Rotate(string file, long maxSize)
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length <= maxSize)
                return;
            var old = Path.Combine(info.DirectoryName ?? "", Path.GetFileNameWithoutExtension(file) + ".old" + info.Extension);
            File.Move(file, old, overwrite: true);
        }

        public static void Error(string message, Exception? ex = null) =>
            Write($"{message}{Environment.NewLine}{ex}");

        /// <summary>Hinweis ohne Fehler (z. B. die Startzeit) – eine Zeile.</summary>
        public static void Info(string message) => Write(message);

        private static void Write(string text)
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                var file = FilePath;
                lock (WriteLock)
                {
                    Rotate(file, MaxSize);
                    File.AppendAllText(file, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}{Environment.NewLine}");
                }
            }
            catch
            {
                // Protokollieren darf nie selbst abstürzen
            }
        }
    }
}
