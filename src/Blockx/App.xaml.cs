using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Blockx.Models;
using Blockx.Native;
using Blockx.Services;
using Blockx.Views;

namespace Blockx
{
    public partial class App : Application
    {
        private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(160));

        private readonly List<FenceWindow> _windows = new();
        private Mutex? _singleInstance;
        private TrayIcon? _tray;
        private DesktopHook? _hook;
        private DispatcherTimer? _watchdog;
        private IntPtr _progman;
        private bool _errorShown;

        public AppSettings Settings { get; private set; } = new();

        /// <summary>Sind die Blöcke gerade ausgeblendet?</summary>
        public bool IsHidden { get; private set; }

        // =====================================================================
        //  Start und Ende
        // =====================================================================

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _singleInstance = new Mutex(true, @"Local\Blockx.SingleInstance", out bool isFirst);
            if (!isFirst)
            {
                _singleInstance.Dispose();
                _singleInstance = null;
                MessageBox.Show("Blockx läuft bereits.\nDas Symbol findest du im Infobereich der Taskleiste.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnUnhandledException;

            Settings = SettingsStore.Load();

            // Nach einem Absturz: versteckte Desktop-Symbole wiederherstellen
            if (Settings.DesktopIconsHiddenByBlockx)
            {
                DesktopIcons.SetVisible(true);
                Settings.DesktopIconsHiddenByBlockx = false;
                SaveSettings();
            }

            try
            {
                Directory.CreateDirectory(Settings.FencesRoot);
            }
            catch (Exception ex)
            {
                Log.Error("Blockx-Ordner konnte nicht angelegt werden", ex);
            }

            // Erster Start: einen Beispiel-Block anlegen
            if (Settings.Fences.Count == 0)
                CreateFence("Blockx");

            foreach (var config in Settings.Fences.ToList())
                OpenWindow(config);

            _tray = new TrayIcon(this);

            _hook = new DesktopHook();
            _hook.DesktopDoubleClick += () => Dispatcher.BeginInvoke(() =>
            {
                if (Settings.HideOnDesktopDoubleClick)
                    ToggleAll();
            });

            // Überwacht Neustarts des Explorers und hängt die Blöcke wieder an den Desktop
            _progman = NativeMethods.FindWindow("Progman", null);
            _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _watchdog.Tick += (_, _) => Watchdog();
            _watchdog.Start();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _watchdog?.Stop();
            _hook?.Dispose();
            _tray?.Dispose();

            if (Settings.DesktopIconsHiddenByBlockx)
            {
                DesktopIcons.SetVisible(true);
                Settings.DesktopIconsHiddenByBlockx = false;
            }

            if (_singleInstance != null)
            {
                SettingsStore.Save(Settings);
                _singleInstance.ReleaseMutex();
                _singleInstance.Dispose();
            }
            base.OnExit(e);
        }

        public void ExitApp() => Shutdown();

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Error("Unbehandelter Fehler", e.Exception);
            e.Handled = true;
            if (!_errorShown)
            {
                _errorShown = true;
                MessageBox.Show($"In Blockx ist ein Fehler aufgetreten:\n\n{e.Exception.Message}\n\nDetails stehen in {Path.Combine(SettingsStore.DataDirectory, "error.log")}.",
                    "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public void SaveSettings() => SettingsStore.Save(Settings);

        public void SaveSettingsDelayed() => SettingsStore.SaveDelayed(Settings);

        // =====================================================================
        //  Blöcke verwalten
        // =====================================================================

        private FenceWindow OpenWindow(FenceConfig config)
        {
            if (string.IsNullOrWhiteSpace(config.FolderPath))
                config.FolderPath = UniqueFolderFor(config.Name);
            try
            {
                Directory.CreateDirectory(config.FolderPath);
            }
            catch (Exception ex)
            {
                Log.Error($"Ordner konnte nicht angelegt werden: {config.FolderPath}", ex);
            }

            var window = new FenceWindow(this, config);
            _windows.Add(window);
            window.Show();
            if (IsHidden)
                window.Hide();
            return window;
        }

        private string UniqueFolderFor(string name)
        {
            var baseName = FileOps.SanitizeFileName(name);
            var path = Path.Combine(Settings.FencesRoot, baseName);
            int n = 2;
            while (Settings.Fences.Any(f => FileOps.IsSamePath(f.FolderPath, path)))
                path = Path.Combine(Settings.FencesRoot, $"{baseName} ({n++})");
            return path;
        }

        private FenceConfig CreateFence(string name)
        {
            var work = SystemParameters.WorkArea;
            double offset = (Settings.Fences.Count % 8) * 32;
            var config = new FenceConfig
            {
                Name = name,
                FolderPath = UniqueFolderFor(name),
                Left = work.Left + 80 + offset,
                Top = work.Top + 80 + offset
            };
            Settings.Fences.Add(config);
            SaveSettings();
            return config;
        }

        public void CreateFenceInteractive()
        {
            var name = InputDialog.Ask("Neuer Block", "Name des neuen Blocks:", "Neuer Block");
            if (name == null)
                return;
            if (IsHidden)
                ToggleAll();
            OpenWindow(CreateFence(name));
        }

        /// <summary>Benennt einen Block um – der zugehörige Ordner wird mit umbenannt.</summary>
        public bool RenameFence(FenceWindow window, string newName)
        {
            var config = window.Config;
            var oldFolder = config.FolderPath;
            var parent = Path.GetDirectoryName(oldFolder) ?? Settings.FencesRoot;
            var newFolder = Path.Combine(parent, FileOps.SanitizeFileName(newName));

            bool folderChanges = !string.Equals(oldFolder, newFolder, StringComparison.Ordinal);
            bool onlyCase = string.Equals(oldFolder, newFolder, StringComparison.OrdinalIgnoreCase);

            if (folderChanges && !onlyCase && (Directory.Exists(newFolder) || File.Exists(newFolder)))
            {
                MessageBox.Show($"Es gibt bereits einen Ordner „{Path.GetFileName(newFolder)}“.\nBitte wähle einen anderen Namen.",
                    "Blockx", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }

            if (folderChanges && Directory.Exists(oldFolder))
            {
                window.StopWatcher();
                try
                {
                    if (onlyCase)
                    {
                        // nur Groß-/Kleinschreibung geändert -> über einen Zwischennamen umbenennen
                        var temp = oldFolder + ".blockx-tmp";
                        Directory.Move(oldFolder, temp);
                        Directory.Move(temp, newFolder);
                    }
                    else
                    {
                        Directory.Move(oldFolder, newFolder);
                    }
                }
                catch (Exception ex)
                {
                    window.StartWatcher();
                    MessageBox.Show($"Der Ordner konnte nicht umbenannt werden (ist eine Datei darin geöffnet?).\n\n{ex.Message}",
                        "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
                config.FolderPath = newFolder;
                window.StartWatcher();
                window.Refresh();
            }

            config.Name = newName;
            window.UpdateTitle();
            SaveSettings();
            return true;
        }

        /// <summary>Entfernt einen Block. Sein Inhalt wird zurück auf den Desktop verschoben.</summary>
        public void DeleteFence(FenceWindow window)
        {
            var config = window.Config;
            var answer = MessageBox.Show(
                $"Block „{config.Name}“ entfernen?\n\nAlle Dateien und Ordner darin werden zurück auf den Desktop verschoben.",
                "Blockx", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
                return;

            window.StopWatcher();
            try
            {
                if (Directory.Exists(config.FolderPath))
                {
                    var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    var entries = Directory.EnumerateFileSystemEntries(config.FolderPath).ToList();
                    FileOps.TransferInto(entries, desktop, copy: false);

                    if (Directory.EnumerateFileSystemEntries(config.FolderPath).Any())
                    {
                        window.StartWatcher();
                        window.Refresh();
                        MessageBox.Show("Nicht alle Dateien konnten auf den Desktop verschoben werden.\nDer Block bleibt deshalb bestehen.",
                            "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    Directory.Delete(config.FolderPath);
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Block konnte nicht entfernt werden: {config.FolderPath}", ex);
            }

            Settings.Fences.Remove(config);
            _windows.Remove(window);
            window.Close();
            SaveSettings();
        }

        public void OpenFencesRoot()
        {
            try
            {
                Directory.CreateDirectory(Settings.FencesRoot);
                Process.Start("explorer.exe", $"\"{Settings.FencesRoot}\"");
            }
            catch (Exception ex)
            {
                Log.Error("Explorer konnte nicht geöffnet werden", ex);
            }
        }

        // =====================================================================
        //  Alle Blöcke aus-/einblenden (Doppelklick auf den Desktop)
        // =====================================================================

        public void ToggleAll()
        {
            IsHidden = !IsHidden;

            foreach (var window in _windows)
            {
                if (IsHidden)
                    FadeOut(window);
                else
                    FadeIn(window);
            }

            if (IsHidden)
            {
                if (Settings.HideDesktopIconsToo && DesktopIcons.AreVisible())
                {
                    DesktopIcons.SetVisible(false);
                    Settings.DesktopIconsHiddenByBlockx = true;
                    SaveSettings();
                }
            }
            else if (Settings.DesktopIconsHiddenByBlockx)
            {
                DesktopIcons.SetVisible(true);
                Settings.DesktopIconsHiddenByBlockx = false;
                SaveSettings();
            }
        }

        private void FadeOut(FenceWindow window)
        {
            var animation = new DoubleAnimation(0, FadeDuration);
            animation.Completed += (_, _) =>
            {
                if (IsHidden)
                    window.Hide();
            };
            window.BeginAnimation(UIElement.OpacityProperty, animation);
        }

        private static void FadeIn(FenceWindow window)
        {
            window.BeginAnimation(UIElement.OpacityProperty, null);
            window.Opacity = 0;
            window.Show();
            window.AttachToDesktop();
            window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, FadeDuration));
        }

        // =====================================================================
        //  Explorer-Neustart abfangen
        // =====================================================================

        private void Watchdog()
        {
            var progman = NativeMethods.FindWindow("Progman", null);
            if (progman == IntPtr.Zero)
                return; // Explorer startet gerade neu

            bool desktopChanged = progman != _progman;
            _progman = progman;

            foreach (var window in _windows.ToList())
            {
                if (window.Handle == IntPtr.Zero)
                    continue;

                if (!NativeMethods.IsWindow(window.Handle))
                {
                    // Fenster wurde mit dem alten Explorer zerstört -> neu erstellen
                    _windows.Remove(window);
                    window.StopWatcher();
                    OpenWindow(window.Config);
                }
                else if (desktopChanged)
                {
                    window.AttachToDesktop();
                }
            }
        }
    }
}
