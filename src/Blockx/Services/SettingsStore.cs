using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Windows.Threading;
using Blockx.Models;

namespace Blockx.Services
{
    /// <summary>Lädt und speichert die Einstellungen als JSON unter %APPDATA%\Blockx.</summary>
    public static class SettingsStore
    {
        public static readonly string DataDirectory =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Blockx");

        private static readonly string SettingsFile = Path.Combine(DataDirectory, "settings.json");

        /// <summary>Ordner der Layout-Snapshots.</summary>
        public static readonly string SnapshotDirectory = Path.Combine(DataDirectory, "Snapshots");

        internal static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private static DispatcherTimer? _saveTimer;
        private static AppSettings? _pending;

        /// <summary>So oft in Folge ist das Speichern gescheitert (z. B. Datei vom Virenscanner gesperrt).</summary>
        private static int _failures;
        private const int MaxRetries = 10;

        public static AppSettings Load()
        {
            var (state, settings, error) = SettingsReader.Read<AppSettings>(SettingsFile, Options, TimeSpan.FromSeconds(2));
            if (settings != null)
            {
                if (settings.FromOldFormat)
                    KeepOldFile();
                return settings;
            }

            settings = new AppSettings();
            if (state == SettingsReader.State.Unreadable)
            {
                // Nicht mit leeren Einstellungen weitermachen: die Blöcke aus dem neuesten Snapshot übernehmen
                Log.Error("Einstellungen konnten nicht geladen werden", error);
                TryBackupBrokenFile();
                settings.Blocks = SettingsReader.NewestBlocks(SnapshotDirectory, Options);
                Log.Info(settings.Blocks.Count > 0
                    ? $"{settings.Blocks.Count} Blöcke aus dem neuesten Snapshot übernommen."
                    : "Kein Snapshot vorhanden – Blockx beginnt mit leeren Einstellungen.");
            }
            return settings;
        }

        /// <summary>Speichert sofort. Ist die Datei gerade gesperrt, versucht Blockx es kurz darauf erneut.</summary>
        public static void Save(AppSettings settings)
        {
            _saveTimer?.Stop();
            _pending = null;
            if (TrySave(settings))
                return;
            _pending = settings;
            if (_failures <= MaxRetries)
                StartTimer();
        }

        /// <summary>Beim Beenden: Es gibt kein Später mehr, darum kurz warten und gleich noch einmal versuchen.</summary>
        public static void SaveOnExit(AppSettings settings)
        {
            _saveTimer?.Stop();
            _pending = null;
            for (int attempt = 0; attempt < 5 && !TrySave(settings); attempt++)
                Thread.Sleep(100);
        }

        private static bool TrySave(AppSettings settings)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                var tmp = SettingsFile + ".tmp";
                using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, settings, Options);
                    // erst wirklich auf der Platte, dann umbenennen – sonst bleibt nach einem Stromausfall
                    // womöglich eine leere settings.json zurück
                    stream.Flush(flushToDisk: true);
                }
                File.Move(tmp, SettingsFile, overwrite: true);
                _failures = 0;
                return true;
            }
            catch (Exception ex)
            {
                if (_failures++ == 0)
                    Log.Error("Einstellungen konnten nicht gespeichert werden", ex);
                return false;
            }
        }

        /// <summary>Speichert kurz verzögert (z. B. während ein Block verschoben wird).</summary>
        public static void SaveDelayed(AppSettings settings)
        {
            _pending = settings;
            StartTimer();
        }

        private static void StartTimer()
        {
            if (_saveTimer == null)
            {
                _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                _saveTimer.Tick += (_, _) =>
                {
                    _saveTimer.Stop();
                    if (_pending != null)
                        Save(_pending);
                };
            }
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        /// <summary>Versionen bis 1.9 können das neue Format nicht lesen: ihre letzte Datei einmalig aufheben.</summary>
        private static void KeepOldFile()
        {
            try
            {
                File.Copy(SettingsFile, Path.Combine(DataDirectory, "settings-1.9.json"), overwrite: true);
            }
            catch (Exception ex)
            {
                Log.Error("Bisherige Einstellungen konnten nicht gesichert werden", ex);
            }
        }

        private static void TryBackupBrokenFile()
        {
            try
            {
                File.Copy(SettingsFile, SettingsFile + ".defekt", overwrite: true);
            }
            catch
            {
                // egal
            }
        }
    }
}
