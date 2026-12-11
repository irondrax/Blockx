using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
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

        internal static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private static DispatcherTimer? _saveTimer;
        private static AppSettings? _pending;

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
                    if (settings != null)
                        return settings;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Einstellungen konnten nicht geladen werden", ex);
                TryBackupBrokenFile();
            }
            return new AppSettings();
        }

        /// <summary>Speichert sofort.</summary>
        public static void Save(AppSettings settings)
        {
            _saveTimer?.Stop();
            _pending = null;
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
            }
            catch (Exception ex)
            {
                Log.Error("Einstellungen konnten nicht gespeichert werden", ex);
            }
        }

        /// <summary>Speichert kurz verzögert (z. B. während ein Block verschoben wird).</summary>
        public static void SaveDelayed(AppSettings settings)
        {
            _pending = settings;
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

        /// <summary>Schreibt ausstehende Änderungen sofort (beim Beenden).</summary>
        public static void Flush()
        {
            if (_pending != null)
                Save(_pending);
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
