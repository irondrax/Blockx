using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Blockx.Services
{
    /// <summary>
    /// Prüft, ob ein Ordner erreichbar ist – bei Netzlaufwerken im Hintergrund. Ein ausgeschaltetes NAS oder
    /// ein getrenntes Netzlaufwerk lässt <see cref="Directory.Exists(string)"/> sonst mehrere Sekunden hängen,
    /// und mit ihm alle Blöcke. Nur vom UI-Thread benutzen.
    /// </summary>
    internal static class FolderProbe
    {
        /// <summary>So lange gilt ein Ergebnis für ein Netzlaufwerk, danach wird im Hintergrund neu geprüft.</summary>
        private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(5);

        private sealed class Entry
        {
            public bool? Exists;
            public DateTime Checked = DateTime.MinValue;
            public bool Running;
            public readonly List<Action> Waiting = new();
        }

        private static readonly Dictionary<string, Entry> Entries = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gibt es den Ordner? Lokale Ordner werden sofort geprüft. Bei Netzlaufwerken kommt das zuletzt
        /// bekannte Ergebnis (null = noch unbekannt); ist es veraltet, wird im Hintergrund neu geprüft und
        /// <paramref name="changed"/> auf dem UI-Thread aufgerufen, wenn sich etwas geändert hat.
        /// </summary>
        public static bool? Exists(string folder, Dispatcher dispatcher, Action changed)
        {
            if (!IsNetworkPath(folder))
                return Directory.Exists(folder);

            if (!Entries.TryGetValue(folder, out var entry))
                Entries[folder] = entry = new Entry();
            if (!entry.Waiting.Contains(changed))
                entry.Waiting.Add(changed);
            if (!entry.Running && DateTime.UtcNow - entry.Checked > MaxAge)
            {
                entry.Running = true;
                Task.Run(() =>
                {
                    bool exists;
                    try
                    {
                        exists = Directory.Exists(folder);
                    }
                    catch
                    {
                        exists = false;
                    }
                    dispatcher.BeginInvoke(() =>
                    {
                        bool differs = entry.Exists != exists;
                        entry.Exists = exists;
                        entry.Checked = DateTime.UtcNow;
                        entry.Running = false;
                        var waiting = entry.Waiting.ToArray();
                        entry.Waiting.Clear();
                        if (differs)
                        {
                            foreach (var action in waiting)
                                action();
                        }
                    });
                });
            }
            return entry.Exists;
        }

        /// <summary>Liegt der Pfad auf einem Netzlaufwerk (\\server\… oder verbundener Laufwerksbuchstabe)?</summary>
        public static bool IsNetworkPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return true;
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
                return false;
            if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
                return true;
            try
            {
                var root = Path.GetPathRoot(path);
                return !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network;
            }
            catch
            {
                return false;
            }
        }
    }
}
