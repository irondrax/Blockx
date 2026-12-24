using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace Blockx.Services
{
    /// <summary>
    /// Kennt die Desktop-Ordner (eigener und öffentlicher Desktop) und meldet Änderungen darin.
    /// Alle Ereignisse werden auf dem UI-Thread ausgelöst.
    /// </summary>
    public sealed class DesktopFiles : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly List<FileSystemWatcher> _watchers = new();

        public DesktopFiles(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            foreach (var folder in Folders)
                Watch(folder);
        }

        /// <summary>
        /// Änderungen gingen verloren (Puffer der Überwachung übergelaufen, z. B. weil sehr viele Dateien auf einmal
        /// kopiert wurden) – alles neu einlesen.
        /// </summary>
        public event Action? Resync;

        /// <summary>Eine Datei wurde umbenannt (alter Pfad, neuer Pfad).</summary>
        public event Action<string, string>? Renamed;

        /// <summary>Eine Datei ist verschwunden (gelöscht oder weggeschoben).</summary>
        public event Action<string>? Deleted;

        /// <summary>Eine Datei ist neu dazugekommen.</summary>
        public event Action<string>? Created;

        /// <summary>Inhalt einer Datei hat sich geändert.</summary>
        public event Action<string>? Changed;

        public static string UserDesktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        public static string CommonDesktop => Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

        public static IEnumerable<string> Folders =>
            new[] { UserDesktop, CommonDesktop }
                .Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f))
                .Distinct(StringComparer.OrdinalIgnoreCase);

        /// <summary>Liegt die Datei direkt im (eigenen oder öffentlichen) Desktop-Ordner?</summary>
        public static bool IsOnDesktop(string path)
        {
            if (ShellItems.IsVirtual(path))
                return true; // Papierkorb, Dieser PC … gehören zum Desktop selbst
            // Nur Pfade vergleichen, ohne Zugriff auf den Datenträger: Beim Ziehen wird das für jede Datei ständig gefragt
            var parent = Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar));
            return IsFolder(parent, Environment.SpecialFolder.DesktopDirectory)
                   || IsFolder(parent, Environment.SpecialFolder.CommonDesktopDirectory);

            static bool IsFolder(string? folder, Environment.SpecialFolder special)
            {
                var desktop = Environment.GetFolderPath(special, Environment.SpecialFolderOption.DoNotVerify);
                return desktop.Length > 0 && FileOps.IsSamePath(folder, desktop);
            }
        }

        public static bool Exists(string path) =>
            ShellItems.IsVirtual(path) ? ShellItems.IsShownOnDesktop(path) : File.Exists(path) || Directory.Exists(path);

        /// <summary>
        /// Gibt es die Datei wirklich nicht mehr? Ist schon ihr Ordner nicht erreichbar (Desktop auf einem
        /// Netzlaufwerk, noch nicht bereit), ist das offen – dann behält sie ihren Platz im Block.
        /// </summary>
        public static bool IsGone(string path) =>
            !Exists(path)
            && (ShellItems.IsVirtual(path)
                || Directory.Exists(Path.GetDirectoryName(path.TrimEnd(Path.DirectorySeparatorChar))));

        private bool _disposed;

        /// <summary>Die Überwachung ist abgebrochen (z. B. Desktop auf einem Netzlaufwerk, Verbindung weg): neu anmelden.</summary>
        private void Restart(FileSystemWatcher watcher, string folder)
        {
            if (_disposed || !_watchers.Remove(watcher))
                return;
            watcher.Dispose();
            if (Watch(folder, logErrors: false))
            {
                Resync?.Invoke();
                return;
            }
            var retry = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(30) };
            retry.Tick += (_, _) =>
            {
                if (!_disposed && !Watch(folder, logErrors: false))
                    return; // Ordner noch nicht wieder da
                retry.Stop();
                if (!_disposed)
                    Resync?.Invoke(); // was inzwischen geschah, nachholen
            };
            retry.Start();
        }

        private bool Watch(string folder, bool logErrors = true)
        {
            try
            {
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
                                   | NotifyFilters.Size | NotifyFilters.Attributes
                };
                watcher.Renamed += (_, e) => Post(() => Renamed?.Invoke(e.OldFullPath, e.FullPath));
                watcher.Deleted += (_, e) => Post(() => Deleted?.Invoke(e.FullPath));
                watcher.Created += (_, e) => Post(() => Created?.Invoke(e.FullPath));
                watcher.Changed += (_, e) => Post(() => Changed?.Invoke(e.FullPath));
                watcher.Error += (_, e) =>
                {
                    Log.Error($"Überwachung des Desktops gestört: {folder}", e.GetException());
                    if (e.GetException() is InternalBufferOverflowException)
                        Post(() => Resync?.Invoke());
                    else
                        Post(() => Restart(watcher, folder));
                };
                watcher.InternalBufferSize = 64 * 1024;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
                return true;
            }
            catch (Exception ex)
            {
                if (logErrors)
                    Log.Error($"Desktop-Ordner kann nicht überwacht werden: {folder}", ex);
                return false;
            }
        }

        private void Post(Action action) => _dispatcher.BeginInvoke(action);

        public void Dispose()
        {
            _disposed = true;
            foreach (var watcher in _watchers)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            _watchers.Clear();
        }
    }
}
