using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Blockx.Models;
using Blockx.Native;
using Blockx.Services;
using Blockx.Views;

namespace Blockx
{
    /// <summary>Bereiche des Einstellungsfensters.</summary>
    public enum SettingsPage
    {
        Design,
        General,
        Layouts,
        Updates,
        Info
    }

    /// <summary>
    /// Grundprinzip von Blockx: Die Dateien bleiben ganz normal im Desktop-Ordner.
    /// Ein Block merkt sich nur, welche Desktop-Dateien er anzeigt, und schiebt deren echte
    /// Desktop-Symbole hinter sich, damit sie nicht doppelt zu sehen sind.
    /// </summary>
    public partial class App : Application
    {
        private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(160));
        private const int MaxLayoutRetries = 4;
        private static readonly TimeSpan LayoutDelay = TimeSpan.FromMilliseconds(400);

        private readonly List<FenceWindow> _windows = new();
        private Mutex? _singleInstance;
        private TrayIcon? _tray;
        private DesktopHook? _hook;
        private DesktopFiles? _desktop;
        private DispatcherTimer? _watchdog;
        private DispatcherTimer? _layoutTimer;
        private DispatcherTimer? _pruneTimer;
        private DispatcherTimer? _memoryTimer;
        private SettingsWindow? _settingsWindow;

        /// <summary>Blockx wird gerade beendet (Tray → Beenden, Neustart nach Update) – keine Rückfragen mehr.</summary>
        public bool IsShuttingDown { get; private set; }
        private DispatcherTimer? _updateTimer;
        private DispatcherTimer? _monitorTimer;
        private DispatcherTimer? _snapshotTimer;
        private DispatcherTimer? _trimTimer;
        private DispatcherTimer? _newItemsTimer;
        private DispatcherTimer? _recycleBinTimer;
        private bool? _recycleBinEmpty;
        private readonly HashSet<string> _pendingNewItems = new(StringComparer.OrdinalIgnoreCase);
        private string _monitorSignature = "";
        private int _monitorPasses;
        private IntPtr _progman;
        private int _layoutRetries;
        private bool _errorShown;
        private DateTime _snapshotCheckedDay;

        public AppSettings Settings { get; private set; } = new();

        /// <summary>Gemeinsames Aussehen aller Blöcke.</summary>
        public FenceAppearance Appearance => Settings.Appearance ??= new FenceAppearance();

        /// <summary>Hintergrundbild für den Glaseffekt.</summary>
        public WallpaperImage? Wallpaper { get; private set; }

        /// <summary>Zuletzt gefundene neue Version (null = keine bekannt).</summary>
        public UpdateInfo? AvailableUpdate { get; private set; }

        /// <summary>Gespeicherte Layouts (Einstellungen → Layouts).</summary>
        public LayoutSnapshots Snapshots { get; } =
            new(SettingsStore.SnapshotDirectory, SettingsStore.Options);

        /// <summary>Alle offenen Blöcke.</summary>
        public IReadOnlyList<FenceWindow> Blocks => _windows;

        /// <summary>Sind die Blöcke gerade ausgeblendet?</summary>
        public bool IsHidden { get; private set; }

        // =====================================================================
        //  Start und Ende
        // =====================================================================

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            long startTick = Environment.TickCount64;
            var clock = Stopwatch.StartNew();

            // Vom Installer: nur Autostart ein- oder ausschalten, ohne Oberfläche
            if (Autostart.HandleCommandLine(e.Args))
            {
                Shutdown();
                return;
            }
            bool autostarted = e.Args.Contains(Autostart.AutostartArgument, StringComparer.OrdinalIgnoreCase);

            // Hell/dunkel und Akzentfarbe wie in Windows (Menüs, Einstellungen, Dialoge)
            SystemTheme.Initialize(this);

            // Nach einem Update: auf das Ende der alten Version warten, Reste aufräumen
            bool justUpdated = Updater.HandleStartupArguments(e.Args);
            if (!justUpdated)
                Task.Run(Updater.CleanUpOldFiles); // wartet ggf. auf eine gesperrte .old-Datei – nicht beim Start

            _singleInstance = new Mutex(true, @"Local\Blockx.SingleInstance", out bool isFirst);
            if (!isFirst)
            {
                _singleInstance.Dispose();
                _singleInstance = null;
                // Doppelt gestartet durch den Autostart (z. B. Aufgabe und alter Run-Eintrag): still beenden
                if (autostarted)
                {
                    Shutdown();
                    return;
                }
                Dialogs.Show(null, "Blockx läuft bereits.\nDas Symbol findest du im Infobereich der Taskleiste.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnUnhandledException;

            Settings = SettingsStore.Load();
            FenceItem.HideFileExtensions = Settings.HideFileExtensions;

            // Nach einem Absturz: versteckte Desktop-Symbole wiederherstellen
            if (Settings.DesktopIconsHiddenByBlockx)
            {
                DesktopIcons.SetVisible(true);
                Settings.DesktopIconsHiddenByBlockx = false;
            }

            // Ältere Einstellungen: jeder Block bekommt seinen Inhalt als ersten Tab
            foreach (var config in Settings.Fences)
                config.EnsureTabs();

            MigrateFromFolders();
            MigrateAppearance();
            RestoreRecycledNames();
            CleanUpAssignments();

            Wallpaper = new WallpaperImage(Dispatcher);

            // Erster Start: einen leeren Block anlegen (ein Widget-Block allein zählt nicht)
            if (Settings.Fences.All(f => f.IsWidget))
                CreateFence("Blockx");
            SaveSettings();
            var settingsTime = clock.Elapsed;

            // WPF liest und zeichnet einen Block schon beim Anzeigen – der erste Block trägt dazu den
            // einmaligen Start von WPF (Design, Schriften, Grafik)
            long refreshBefore = FenceWindow.LoadedRefreshTicks;
            var firstBlockTime = TimeSpan.Zero;
            int opened = 0;
            foreach (var config in Settings.Fences.Where(f => !f.Hidden).ToList())
            {
                OpenWindow(config);
                if (++opened == 1)
                    firstBlockTime = clock.Elapsed - settingsTime;
            }
            var blocksTime = clock.Elapsed - settingsTime;

            // Startzeit ins Protokoll, sobald alle Blöcke gezeichnet sind (nicht nach einem Update: dort wartet
            // Blockx zuerst auf das Ende der alten Version)
            if (!justUpdated)
                _startupReport = new StartupReport(autostarted, startTick, settingsTime, firstBlockTime,
                    blocksTime - firstBlockTime, Math.Max(0, opened - 1), refreshBefore, _windows, Dispatcher);

            _layoutTimer = new DispatcherTimer { Interval = LayoutDelay };
            _layoutTimer.Tick += (_, _) =>
            {
                _layoutTimer.Stop();
                ApplyLayout();
            };

            _pruneTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _pruneTimer.Tick += (_, _) =>
            {
                _pruneTimer.Stop();
                PruneMissingItems();
            };

            DesktopFolderView.ScreenProblemFound += WarnPlacementProblem;
            DesktopFolderView.Calibrated += ScheduleLayout;
            _desktop = new DesktopFiles(Dispatcher);
            _desktop.Renamed += OnDesktopItemRenamed;
            _desktop.Deleted += _ => RestartTimer(_pruneTimer);
            _newItemsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _newItemsTimer.Tick += (_, _) =>
            {
                _newItemsTimer.Stop();
                SortInNewItems();
            };
            _desktop.Created += path =>
            {
                // Eine eben hinzugefügte Datei taucht ggf. erst jetzt in der Desktop-Ansicht auf
                RefreshAll();
                ScheduleLayout();

                // Neue Dateien gesammelt in den gewählten Block bzw. nach Dateityp einsortieren
                if (Settings.NewItemsTabId != null || Settings.TypeRules.Count > 0)
                {
                    _pendingNewItems.Add(path);
                    RestartTimer(_newItemsTimer);
                }
            };
            _desktop.Changed += path =>
            {
                var owner = FindOwner(path);
                owner?.ScheduleRefresh();
            };
            _desktop.Resync += () =>
            {
                // Meldungen gingen verloren: alles neu einlesen, Verschwundenes aufräumen, Symbole neu legen
                RefreshAll();
                RestartTimer(_pruneTimer);
                ScheduleLayout();
            };

            Wallpaper.Changed += () =>
            {
                foreach (var window in _windows)
                    window.UpdateGlass();
            };

            // Symbole der Blöcke hinter die Blöcke legen, sobald alles angezeigt wird
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, ScheduleLayout);
            // Abdeckung fürs Verschieben einmal anlegen – nicht erst mitten im Mausdruck
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, CreateCover);

            // Alles Weitere erst, wenn die Blöcke gezeichnet und gefüllt sind – die Blöcke sollen zuerst erscheinen
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => FinishStartup(justUpdated));
        }

        /// <summary>Zweiter Teil des Starts: Infobereich, Timer, Maus-Hook, Watchdog und Hintergrundprüfungen.</summary>
        private void FinishStartup(bool justUpdated)
        {
            if (IsShuttingDown)
                return;
            var clock = Stopwatch.StartNew();

            _tray = new TrayIcon(this);
            if (justUpdated)
                _tray.ShowNotification("Blockx wurde aktualisiert", $"Jetzt läuft Version {Updater.CurrentVersion.ToString(3)}.");
            // Andere Desktop-Organizer suchen (im Hintergrund) – meldet sich über den Infobereich
            DesktopRivals.DetectAsync(OnRivalDetected);

            // Regelmäßig (höchstens einmal am Tag) nach Updates suchen – erste Prüfung kurz nach dem Start
            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
            _updateTimer.Tick += async (_, _) =>
            {
                _updateTimer.Interval = TimeSpan.FromHours(3);
                await CheckForUpdatesInBackgroundAsync();
            };
            _updateTimer.Start();

            // Einmal am Tag das Layout sichern (kurz nach dem Start, dann stündlich nachsehen)
            _snapshotTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
            _snapshotTimer.Tick += (_, _) =>
            {
                _snapshotTimer.Interval = TimeSpan.FromHours(1);
                CreateDailySnapshot();
            };
            _snapshotTimer.Start();

            UpdateDesktopHook();

            // Monitor angesteckt/abgesteckt: Blöcke an ihre Plätze bringen
            _monitorSignature = Monitors.Signature();
            _monitorTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _monitorTimer.Tick += (_, _) =>
            {
                _monitorTimer.Stop();
                ApplyPlacementToAll();
                // Windows verschiebt Fenster nach einer Änderung manchmal selbst noch einmal -> nachprüfen
                if (--_monitorPasses > 0)
                {
                    _monitorTimer.Interval = TimeSpan.FromSeconds(4);
                    _monitorTimer.Start();
                }
            };

            // Überwacht Neustarts des Explorers und die Desktop-Einstellungen
            _progman = NativeMethods.FindWindow("Progman", null);
            _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _watchdog.Tick += (_, _) => Watchdog();
            _watchdog.Start();

            // Speicher, den nur der Start gebraucht hat, an Windows zurückgeben
            ScheduleMemoryTrim(TimeSpan.FromSeconds(30));

            // Speicherstand ins Protokoll: nach einer Minute, dann alle 10 Minuten
            _memoryTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _memoryTimer.Tick += (_, _) =>
            {
                _memoryTimer.Interval = TimeSpan.FromMinutes(10);
                LogMemory();
            };
            _memoryTimer.Start();
            UpdateRecycleBinWatch();

            _startupReport?.SetRest(clock.Elapsed);

            // Start geschafft: Vorrang (Autostart-Aufgabe) und „nie drosseln“ zurücknehmen –
            // im Alltag soll Blockx andere Programme nicht ausbremsen
            NativeMethods.SetPowerThrottling(letWindowsDecide: true);
            try
            {
                using var self = Process.GetCurrentProcess();
                if (self.PriorityClass is ProcessPriorityClass.AboveNormal or ProcessPriorityClass.High)
                    self.PriorityClass = ProcessPriorityClass.Normal;
            }
            catch (Exception ex)
            {
                Log.Error("Priorität konnte nicht zurückgesetzt werden", ex);
            }

            // Alten, von Windows verzögerten Autostart auf die Aufgabenplanung umstellen
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => Task.Run(Autostart.Migrate));
        }

        /// <summary>Zeitpunkt, zu dem verwalteter Code beginnt – trennt „.NET lädt“ von „Blockx startet“.</summary>
        private static readonly long ManagedStartTick;

        /// <summary>Rechenzeit, gelesene Daten und Auslastung beim Übergang von .NET zu Blockx (für das Startprotokoll).</summary>
        private static readonly NativeMethods.StartSample? ManagedStartSample;

        static App()
        {
            ManagedStartTick = Environment.TickCount64;
            ManagedStartSample = NativeMethods.TakeStartSample();
            // Während des Starts nicht drosseln: Ohne sichtbares Fenster würde Windows 11 Blockx sonst als
            // Hintergrundprozess sparsam (Effizienzkerne, niedriger Takt) laufen lassen. FinishStartup nimmt das zurück.
            NativeMethods.SetPowerThrottling(letWindowsDecide: false);
        }

        private StartupReport? _startupReport;

        /// <summary>
        /// Misst, wie lange der Start gedauert hat, und schreibt es als eine Zeile ins Protokoll: Laden von
        /// Windows/.NET, die Schritte in Blockx bis alle Blöcke gezeichnet sind, und der Rest des Starts danach.
        /// Beim Autostart zusätzlich die Zeit seit dem Start des Explorers (≈ Anmeldung).
        /// </summary>
        private sealed class StartupReport
        {
            private readonly bool _autostarted;
            private readonly long _startTick;
            private readonly TimeSpan _settings;
            private readonly TimeSpan _firstBlock;
            private readonly TimeSpan _otherBlocks;
            private readonly int _otherCount;
            private readonly long _refreshBefore;
            private readonly long _refreshAfterBlocks;
            private int _pending;
            private long _visibleTick;
            private DateTime _visibleTime;
            private long _refreshAtVisible;
            private NativeMethods.StartSample? _visibleSample;
            private TimeSpan? _rest;
            private bool _written;
            private readonly DispatcherTimer _fallback;

            public StartupReport(bool autostarted, long startTick, TimeSpan settings, TimeSpan firstBlock, TimeSpan otherBlocks,
                int otherCount, long refreshBefore, IReadOnlyList<FenceWindow> blocks, Dispatcher dispatcher)
            {
                _autostarted = autostarted;
                _startTick = startTick;
                _settings = settings;
                _firstBlock = firstBlock;
                _otherBlocks = otherBlocks;
                _otherCount = otherCount;
                _refreshBefore = refreshBefore;
                _refreshAfterBlocks = FenceWindow.LoadedRefreshTicks;
                _pending = blocks.Count;
                foreach (var block in blocks)
                    block.ContentRendered += OnRendered;

                // Falls ein Block nie gezeichnet wird: trotzdem nach 15 s protokollieren
                _fallback = new DispatcherTimer(TimeSpan.FromSeconds(15), DispatcherPriority.Background, (_, _) =>
                {
                    if (_visibleTick == 0)
                        MarkVisible();
                    _rest ??= TimeSpan.Zero;
                    Write();
                }, dispatcher);
                _fallback.Start();
                if (_pending == 0)
                    MarkVisible();
            }

            private void OnRendered(object? sender, EventArgs e)
            {
                if (sender is FenceWindow block)
                    block.ContentRendered -= OnRendered;
                if (--_pending == 0 && _visibleTick == 0)
                    MarkVisible();
            }

            private void MarkVisible()
            {
                _visibleTick = Environment.TickCount64;
                _visibleTime = DateTime.Now;
                _visibleSample = NativeMethods.TakeStartSample();
                _refreshAtVisible = FenceWindow.LoadedRefreshTicks;
                Write();
            }

            public void SetRest(TimeSpan rest)
            {
                _rest = rest;
                Write();
            }

            private void Write()
            {
                if (_written || _visibleTick == 0 || _rest == null)
                    return;
                _written = true;
                _fallback.Stop();
                try
                {
                    static string S(double seconds) => FormattableString.Invariant($"{Math.Max(0, seconds):0.0} s");

                    double total = (_visibleTick - _startTick) / 1000.0;
                    double refresh = (_refreshAtVisible - _refreshBefore) / (double)Stopwatch.Frequency;
                    double refreshLater = (_refreshAtVisible - _refreshAfterBlocks) / (double)Stopwatch.Frequency;
                    double blocks = _firstBlock.TotalSeconds + _otherBlocks.TotalSeconds;
                    double drawing = total - _settings.TotalSeconds - blocks - refreshLater;
                    double mainToStartup = (_startTick - ManagedStartTick) / 1000.0;

                    string process;
                    string dotnet;
                    string extraction;
                    using (var self = Process.GetCurrentProcess())
                    {
                        double age = (_visibleTime - self.StartTime).TotalSeconds;
                        process = $"{S(age)} nach dem Prozessstart";
                        dotnet = S(age - (_visibleTick - ManagedStartTick) / 1000.0);
                        extraction = DescribeWpfFiles(self);
                    }
                    if (ManagedStartSample is { } atStart)
                        dotnet += $" ({StartupFigures.LoadDetail(atStart.Cpu, atStart.ReadBytes, atStart.Reads)})";
                    string load = "";
                    if (ManagedStartSample is { } before && _visibleSample is { } after)
                        load = $" Rechner dabei zu {StartupFigures.SystemLoad(after.SystemIdle - before.SystemIdle, after.SystemTotal - before.SystemTotal)} % ausgelastet.";
                    if (extraction.Length > 0)
                        extraction = $" {extraction}.";

                    string logon = "";
                    if (_autostarted)
                    {
                        var explorers = Process.GetProcessesByName("explorer");
                        try
                        {
                            var times = explorers.Select(p =>
                            {
                                try { return (DateTime?)p.StartTime; }
                                catch { return null; }
                            }).Where(t => t != null).ToList();
                            if (times.Count > 0)
                                logon = $"{S((_visibleTime - times.Min()!.Value).TotalSeconds)} nach dem Start des Explorers, ";
                        }
                        finally
                        {
                            foreach (var p in explorers)
                                p.Dispose();
                        }
                    }

                    string others = _otherCount == 0 ? ""
                        : $", {_otherCount} {(_otherCount == 1 ? "weiterer Block" : "weitere Blöcke")} {S(_otherBlocks.TotalSeconds)}";
                    Log.Info($"{(_autostarted ? "Autostart" : "Start")}: Blöcke sichtbar {logon}{process}. " +
                             $"Laden: Windows/.NET {dotnet}, bis zum Start von Blockx {S(mainToStartup)}. " +
                             $"Blockx: Einstellungen {S(_settings.TotalSeconds)}, erster Block {S(_firstBlock.TotalSeconds)}{others} " +
                             $"(darin Inhalte lesen {S(refresh)}), Zeichnen {S(drawing)} (zusammen {S(total)}).{load} " +
                             $"Danach Infobereich und Hintergrunddienste {S(_rest.Value.TotalSeconds)}. " +
                             FormattableString.Invariant($"Windows seit {Environment.TickCount64 / 1000} s an, {Environment.ProcessorCount} Kerne.") +
                             extraction);
                }
                catch (Exception ex)
                {
                    Log.Error("Startzeit konnte nicht ermittelt werden", ex);
                }
            }

            /// <summary>
            /// Woher die WPF-Systemdateien kamen: Die Einzeldatei-exe entpackt sie nach %TEMP%\.net und nutzt sie danach
            /// wieder – fehlen sie dort (z. B. von der Speicheroptimierung gelöscht), wird beim Start neu entpackt.
            /// </summary>
            private static string DescribeWpfFiles(Process self)
            {
                try
                {
                    foreach (ProcessModule module in self.Modules)
                    {
                        using (module)
                        {
                            if (!string.Equals(module.ModuleName, "wpfgfx_cor3.dll", StringComparison.OrdinalIgnoreCase))
                                continue;
                            string path = module.FileName;
                            bool besideExe = string.Equals(Path.GetDirectoryName(path),
                                Path.GetDirectoryName(Environment.ProcessPath), StringComparison.OrdinalIgnoreCase);
                            return StartupFigures.ExtractionNote(File.GetCreationTime(path), self.StartTime, besideExe);
                        }
                    }
                }
                catch
                {
                    // nur eine Zusatzangabe
                }
                return "";
            }
        }

        // =====================================================================
        //  Papierkorb im Block: Symbol leer/voll aktuell halten
        // =====================================================================

        /// <summary>Prüft nur, solange ein Block den Papierkorb enthält.</summary>
        private void UpdateRecycleBinWatch()
        {
            bool needed = FindOwner(ShellItems.RecycleBin) != null;
            if (!needed)
            {
                _recycleBinTimer?.Stop();
                _recycleBinEmpty = null;
                return;
            }
            if (_recycleBinTimer == null)
            {
                _recycleBinTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
                _recycleBinTimer.Tick += (_, _) =>
                {
                    if (FindOwner(ShellItems.RecycleBin) == null)
                        UpdateRecycleBinWatch();
                    else
                        CheckRecycleBin();
                };
            }
            if (!_recycleBinTimer.IsEnabled)
                _recycleBinTimer.Start();
        }

        /// <summary>Papierkorb gefüllt oder geleert? Dann zeigt der Block das passende Symbol.</summary>
        public void CheckRecycleBin()
        {
            var empty = ShellItems.RecycleBinIsEmpty();
            if (empty == null || empty == _recycleBinEmpty)
                return;
            bool first = _recycleBinEmpty == null;
            _recycleBinEmpty = empty;
            if (!first)
                FindOwner(ShellItems.RecycleBin)?.ScheduleRefresh();
        }

        /// <summary>Speicherstand ins Protokoll (zum Nachvollziehen, was Blockx belegt).</summary>
        private void LogMemory()
        {
            try
            {
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                const double mb = 1024 * 1024;
                Log.Info($"Speicher: Arbeitsspeicher {process.WorkingSet64 / mb:0} MB, privat {process.PrivateMemorySize64 / mb:0} MB, "
                         + $"verwaltet {GC.GetTotalMemory(false) / mb:0} MB, Symbole im Cache {ShellIcons.CachedCount}, Blöcke {_windows.Count}");
            }
            catch (Exception ex)
            {
                Log.Error("Speicherstand nicht lesbar", ex);
            }
        }

        /// <summary>Einmalig (nicht periodisch) aufräumen, sobald Blockx ruhig ist.</summary>
        private void ScheduleMemoryTrim(TimeSpan delay)
        {
            if (_trimTimer == null)
            {
                _trimTimer = new DispatcherTimer(DispatcherPriority.ApplicationIdle);
                _trimTimer.Tick += (_, _) =>
                {
                    _trimTimer.Stop();
                    TrimMemory();
                };
            }
            _trimTimer.Stop();
            _trimTimer.Interval = delay;
            _trimTimer.Start();
        }

        private static void TrimMemory()
        {
            try
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
                GC.WaitForPendingFinalizers();
                GC.Collect();
                NativeMethods.SetProcessWorkingSetSize(NativeMethods.GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
            }
            catch (Exception ex)
            {
                Log.Error("Speicher konnte nicht freigegeben werden", ex);
            }
        }

        /// <summary>
        /// Der systemweite Maus-Hook läuft nur, solange „Doppelklick auf freien Desktop“
        /// eingeschaltet ist – sonst sieht Blockx keinen einzigen Mausklick.
        /// </summary>
        public void UpdateDesktopHook()
        {
            if (Settings.HideOnDesktopDoubleClick)
            {
                if (_hook != null)
                    return;
                _hook = new DesktopHook();
                _hook.DesktopDoubleClick += () => Dispatcher.BeginInvoke(() =>
                {
                    if (Settings.HideOnDesktopDoubleClick)
                        ToggleAll();
                });
            }
            else if (_hook != null)
            {
                _hook.Dispose();
                _hook = null;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _watchdog?.Stop();
            _monitorTimer?.Stop();
            _snapshotTimer?.Stop();
            _updateTimer?.Stop();
            _trimTimer?.Stop();
            _memoryTimer?.Stop();
            _newItemsTimer?.Stop();
            _recycleBinTimer?.Stop();
            _hook?.Dispose();
            _desktop?.Dispose();
            Wallpaper?.Dispose();
            SystemTheme.Shutdown();
            _cover?.Close();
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

        /// <summary>Beenden über das Tray-Menü.</summary>
        public void ExitApp()
        {
            bool anyItems = Settings.Fences.Any(f => f.Tabs.Any(t => t.Items.Count > 0));
            bool arrange = false;
            if (anyItems)
            {
                switch (Settings.ArrangeIconsOnExit)
                {
                    case ArrangeOnExit.Always:
                        arrange = true;
                        break;
                    case ArrangeOnExit.Ask:
                        var answer = Dialogs.Show(null, 
                            "Blockx beenden?\n\n" +
                            "Ja: Die Desktop-Symbole, die in Blöcken liegen, werden wieder ordentlich auf dem Desktop angeordnet.\n\n" +
                            "Nein: Die Symbole bleiben gestapelt hinter den Blöcken liegen – beim nächsten Start von Blockx ist alles wieder wie vorher.\n\n" +
                            "(Diese Frage lässt sich in den Einstellungen abschalten.)",
                            "Blockx", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No);
                        if (answer == MessageBoxResult.Cancel)
                            return;
                        arrange = answer == MessageBoxResult.Yes;
                        break;
                }
            }

            if (arrange)
            {
                if (Settings.DesktopIconsHiddenByBlockx)
                    DesktopIcons.SetVisible(true);
                DesktopFolderView.ArrangeAllIcons();
            }
            IsShuttingDown = true;
            Shutdown();
        }

        // =====================================================================
        //  Einstellungen und Design
        // =====================================================================

        public void OpenSettings() => OpenSettings(null);

        /// <param name="page">Bereich, der angezeigt werden soll (null = zuletzt gezeigter).</param>
        /// <param name="checkForUpdates">Gleich nach Updates suchen.</param>
        public void OpenSettings(SettingsPage? page, bool checkForUpdates = false)
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(this);
                _settingsWindow.Closed += (_, _) =>
                {
                    _settingsWindow = null;
                    if (!IsShuttingDown)
                        ScheduleMemoryTrim(TimeSpan.FromSeconds(5));
                };
                _settingsWindow.Show();
            }
            else if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            if (page is SettingsPage p)
                _settingsWindow.ShowPage(p);
            _settingsWindow.Activate();
            if (checkForUpdates)
                _settingsWindow.StartUpdateCheck();
        }

        // =====================================================================
        //  Updates
        // =====================================================================

        /// <summary>Fragt bei GitHub nach einer neuen Version. Fehler werden weitergereicht.</summary>
        public async Task<UpdateInfo?> CheckForUpdatesAsync()
        {
            var update = await Updater.CheckAsync();
            AvailableUpdate = update;
            Settings.LastUpdateCheck = DateTime.Now;
            SaveSettings();
            return update;
        }

        private async Task CheckForUpdatesInBackgroundAsync()
        {
            if (!Settings.CheckForUpdates)
                return;
            if (Settings.LastUpdateCheck is DateTime last && DateTime.Now - last < TimeSpan.FromHours(20) && AvailableUpdate == null)
                return;

            try
            {
                var update = await CheckForUpdatesAsync();
                if (update != null && Settings.NotifiedUpdateVersion != update.Tag)
                {
                    Settings.NotifiedUpdateVersion = update.Tag;
                    SaveSettings();
                    _tray?.ShowNotification(
                        $"Blockx {update.Version.ToString(3)} ist verfügbar",
                        "Klicke hier, um das Update anzusehen und zu installieren.",
                        () => OpenSettings(SettingsPage.Updates));
                }
            }
            catch (Exception ex)
            {
                // ohne Internet o. Ä. – still ignorieren, beim nächsten Mal erneut versuchen
                Log.Error("Automatische Update-Suche fehlgeschlagen", ex);
            }
        }

        /// <summary>Die neue Blockx.exe liegt bereit: neu starten.</summary>
        public void RestartAfterUpdate()
        {
            Updater.RestartIntoNewVersion();
            IsShuttingDown = true;
            Shutdown();
        }

        /// <summary>Dateiendungen in den Blöcken ein- oder ausblenden; alle Blöcke zeigen danach die neuen Namen.</summary>
        public void SetHideFileExtensions(bool hide)
        {
            if (Settings.HideFileExtensions == hide)
                return;
            Settings.HideFileExtensions = hide;
            FenceItem.HideFileExtensions = hide;
            SaveSettings();
            foreach (var window in _windows)
                window.ScheduleRefresh();
        }

        /// <summary>Privatmodus ein-/ausschalten (Einstellungen oder Tray).</summary>
        public void SetPrivacyMode(bool enabled)
        {
            if (Settings.PrivacyMode == enabled)
                return;
            Settings.PrivacyMode = enabled;
            SaveSettings();
            foreach (var window in _windows)
            {
                window.UpdatePrivacy();
                window.UpdateTitle(); // Ordnerpfade in Tooltips verbergen/zeigen
            }
        }

        /// <summary>Zeigt ein Design probeweise auf allen Blöcken an (ohne zu speichern).</summary>
        public void PreviewAppearance(FenceAppearance appearance)
        {
            foreach (var window in _windows)
                window.ApplyAppearance(appearance);
        }

        /// <summary>Wendet das gespeicherte Design auf alle Blöcke an.</summary>
        public void ApplyAppearanceToAll() => PreviewAppearance(Appearance);

        /// <summary>Früher hatte jeder Block eigene Farbe/Transparenz – die des ersten Blocks wird übernommen.</summary>
        private void MigrateAppearance()
        {
            if (Settings.Appearance == null)
            {
                var appearance = new FenceAppearance();
                var first = Settings.Fences.FirstOrDefault(f => f.Color != null || f.Opacity != null);
                if (first != null)
                {
                    if (FenceAppearance.TryParseColor(first.Color) != null)
                        appearance.Color = first.Color!;
                    if (first.Opacity is double opacity)
                        appearance.Opacity = opacity;
                }
                Settings.Appearance = appearance;
            }
            Settings.Appearance = Settings.Appearance.Normalized();

            foreach (var fence in Settings.Fences)
            {
                fence.Color = null;
                fence.Opacity = null;
            }
        }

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

        private static void RestartTimer(DispatcherTimer? timer)
        {
            if (timer == null)
                return;
            timer.Stop();
            timer.Start();
        }

        // =====================================================================
        //  Daten von Blockx 1.0 übernehmen (Dateien lagen in eigenen Ordnern)
        // =====================================================================

        private void MigrateFromFolders()
        {
            var desktop = DesktopFiles.UserDesktop;
            foreach (var config in Settings.Fences)
            {
                if (string.IsNullOrEmpty(config.FolderPath))
                    continue;

                var folder = config.FolderPath;
                try
                {
                    if (Directory.Exists(folder))
                    {
                        var entries = Directory.EnumerateFileSystemEntries(folder)
                            .Where(p => (File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                            .ToList();
                        FileOps.TransferInto(entries, desktop, copy: false);

                        foreach (var entry in entries)
                        {
                            var moved = Path.Combine(desktop, Path.GetFileName(entry));
                            var items = config.Tabs[0].Items;
                            if (!DesktopFiles.Exists(entry) && DesktopFiles.Exists(moved) && !items.Contains(moved, StringComparer.OrdinalIgnoreCase))
                                items.Add(moved);
                        }

                        if (Directory.EnumerateFileSystemEntries(folder)
                            .Any(p => (File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) == 0))
                            continue; // nicht alles verschoben -> beim nächsten Start erneut versuchen

                        Directory.Delete(folder, recursive: true);
                        var parent = Path.GetDirectoryName(folder);
                        if (parent != null && Path.GetFileName(parent) == "Blockx" && !Directory.EnumerateFileSystemEntries(parent).Any())
                            Directory.Delete(parent);
                    }
                    config.FolderPath = null;
                }
                catch (Exception ex)
                {
                    Log.Error($"Alter Block-Ordner konnte nicht übernommen werden: {folder}", ex);
                }
            }
        }

        /// <summary>
        /// Ältere Versionen haben aus dem Papierkorb gezogene Dateien unter ihrem internen Namen ($R…)
        /// auf den Desktop gelegt. Solche Dateien bekommen ihren ursprünglichen Namen zurück.
        /// </summary>
        private void RestoreRecycledNames()
        {
            string? sid = null;
            foreach (var tab in Settings.Fences.SelectMany(f => f.Tabs).Where(t => t.HoldsDesktopFiles))
            {
                for (int i = 0; i < tab.Items.Count; i++)
                {
                    var path = tab.Items[i];
                    if (!RecycleBinEntry.HasInternalName(path) || !DesktopFiles.IsOnDesktop(path))
                        continue;
                    try
                    {
                        bool isFolder = Directory.Exists(path);
                        if (!isFolder && !File.Exists(path))
                            continue;
                        sid ??= System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
                        var root = Path.GetPathRoot(path);
                        if (sid == null || string.IsNullOrEmpty(root))
                            return;
                        // so hieß der Eintrag im Papierkorb – dort liegt noch seine Info-Datei
                        var recycled = Path.Combine(root, "$Recycle.Bin", sid, Path.GetFileName(path));
                        var original = RecycleBinEntry.OriginalName(recycled);
                        if (original == null)
                            continue;
                        var target = Path.Combine(Path.GetDirectoryName(path)!, original);
                        if (File.Exists(target) || Directory.Exists(target))
                            continue; // Name schon vergeben – lieber nichts überschreiben
                        if (isFolder)
                            Directory.Move(path, target);
                        else
                            File.Move(path, target);
                        tab.Items[i] = target;
                        RecycleBinEntry.DeleteInfo(recycled);
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"Ursprünglicher Name für {path} konnte nicht wiederhergestellt werden", ex);
                    }
                }
            }
        }

        /// <summary>Entfernt Einträge, die es nicht mehr gibt, und Doppelungen zwischen Blöcken.</summary>
        private void CleanUpAssignments()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tab in Settings.Fences.SelectMany(f => f.Tabs))
            {
                tab.Items = tab.HoldsDesktopFiles
                    ? tab.Items.Where(p => !DesktopFiles.IsGone(p) && seen.Add(p)).ToList()
                    : new List<string>(); // Ordner-Tabs zeigen ihren Ordner, Widgets gar keine Dateien
            }
        }

        // =====================================================================
        //  Zuordnung Desktop-Datei <-> Block
        // =====================================================================

        private FenceWindow? FindOwner(string path) =>
            _windows.FirstOrDefault(w => w.Config.Tabs.Any(t => t.Items.Contains(path, StringComparer.OrdinalIgnoreCase)));

        /// <summary>Ordnet Desktop-Dateien dem gezeigten Tab eines Blocks zu (und entfernt sie aus allen anderen Tabs).</summary>
        public void Assign(IEnumerable<string> paths, FenceWindow target) => Assign(paths, target, target.Config.Tab);

        /// <summary>Ordnet Desktop-Dateien einem bestimmten Tab eines Blocks zu (und entfernt sie aus allen anderen Tabs).</summary>
        private void Assign(IEnumerable<string> paths, FenceWindow target, FenceTab targetTab)
        {
            if (!targetTab.HoldsDesktopFiles)
                return;
            var list = paths.Where(DesktopFiles.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (list.Count == 0)
                return;

            foreach (var window in _windows)
            {
                bool changed = false;
                foreach (var tab in window.Config.Tabs.Where(t => t != targetTab))
                    changed |= tab.Items.RemoveAll(p => list.Contains(p, StringComparer.OrdinalIgnoreCase)) > 0;
                if (changed)
                    window.ScheduleRefresh();
            }
            foreach (var path in list)
            {
                if (!targetTab.Items.Contains(path, StringComparer.OrdinalIgnoreCase))
                    targetTab.Items.Add(path);
            }
            target.ScheduleRefresh();
            SaveSettings();
            ScheduleLayout();
            UpdateRecycleBinWatch();
        }

        // =====================================================================
        //  Neue Desktop-Dateien automatisch einsortieren
        // =====================================================================

        /// <summary>Block und Tab, in die neue Desktop-Dateien kommen (null = aus oder Ziel gibt es nicht mehr).</summary>
        private (FenceWindow Window, FenceTab Tab)? FindNewItemsTarget() => FindTarget(Settings.NewItemsTabId);

        /// <summary>Block und Tab mit dieser Id, sofern er Dateien aufnehmen kann (kein Ordner-Portal).</summary>
        private (FenceWindow Window, FenceTab Tab)? FindTarget(string? id)
        {
            if (id == null)
                return null;
            foreach (var window in _windows)
            {
                var tab = window.Config.Tabs.FirstOrDefault(t => t.Id == id);
                if (tab != null)
                    return tab.HoldsDesktopFiles ? (window, tab) : null;
            }
            return null;
        }

        /// <summary>Der Tab, in den neue Desktop-Dateien kommen (null = aus oder Ziel gibt es nicht mehr).</summary>
        public FenceTab? NewItemsTab
        {
            get
            {
                var id = Settings.NewItemsTabId;
                return id == null ? null : Settings.Fences.SelectMany(f => f.Tabs).FirstOrDefault(t => t.Id == id && t.HoldsDesktopFiles);
            }
        }

        /// <summary>Ist dieser Tab das Ziel für neue Desktop-Dateien?</summary>
        public bool IsNewItemsTarget(FenceTab tab) => Settings.NewItemsTabId == tab.Id && tab.HoldsDesktopFiles;

        /// <summary>Legt fest, in welchen Tab neue Desktop-Dateien kommen (null = nicht einsortieren).</summary>
        public void SetNewItemsTarget(FenceTab? tab)
        {
            string? id = tab != null && tab.HoldsDesktopFiles ? tab.Id : null;
            if (Settings.NewItemsTabId == id)
                return;
            Settings.NewItemsTabId = id;
            _pendingNewItems.Clear();
            SaveSettings();
            _settingsWindow?.RefreshNewItemsTarget();
        }

        /// <summary>Alle Tabs, die neue Desktop-Dateien aufnehmen können, mit Anzeigenamen.</summary>
        public IEnumerable<(FenceTab Tab, string Name)> NewItemsTargets()
        {
            foreach (var config in Settings.Fences)
            {
                // Blöcke mit Tabs: Tab samt seinem Block (alle Tabs), damit gleichnamige Tabs unterscheidbar sind
                foreach (var tab in config.Tabs.Where(t => t.HoldsDesktopFiles))
                    yield return (tab, config.Tabs.Count > 1 ? $"{tab.Name}  (Block {config.DisplayName})" : tab.Name);
            }
        }

        private void SortInNewItems()
        {
            var paths = _pendingNewItems.ToList();
            _pendingNewItems.Clear();
            var fallback = FindNewItemsTarget();
            var rules = Settings.TypeRules;

            var groups = new Dictionary<FenceTab, (FenceWindow Window, List<string> Paths)>();
            foreach (var path in paths)
            {
                if (!DesktopFiles.Exists(path)
                    || !DesktopFiles.IsOnDesktop(path)
                    || FindOwner(path) != null   // z. B. per Drag & Drop schon in einen bestimmten Block gelegt
                    || IsHiddenOrSystem(path))
                    continue;

                bool isDirectory = Directory.Exists(path);
                if (!isDirectory && FileTypes.IsUnfinishedDownload(path))
                {
                    // Erst nach dem Umbenennen (.crdownload -> .jpg) steht der richtige Typ fest
                    _pendingNewItems.Add(path);
                    continue;
                }

                var rule = rules.Count > 0 ? FileTypes.Match(path, isDirectory, rules) : null;
                var target = (rule != null ? FindTarget(rule.TabId) : null) ?? fallback;
                if (target is not var (window, tab))
                    continue;
                if (!groups.TryGetValue(tab, out var group))
                    groups[tab] = group = (window, new List<string>());
                group.Paths.Add(path);
            }

            foreach (var (tab, group) in groups)
                Assign(group.Paths, group.Window, tab);
        }

        // ---------------------------------------------------------------------
        //  Regeln nach Dateityp
        // ---------------------------------------------------------------------

        /// <summary>
        /// Sortiert alle Dateien und Ordner auf dem Desktop nach den Typ-Regeln ein – lose wie solche in anderen
        /// Blöcken. Fragt vorher nach und legt einen Snapshot an, mit dem sich alles zurückholen lässt.
        /// </summary>
        public void SortDesktopByRules()
        {
            var targets = NewItemsTargets().ToList();
            var validIds = targets.Select(t => t.Tab.Id).ToHashSet();
            if (!Settings.TypeRules.Any(r => validIds.Contains(r.TabId)))
            {
                var answer = Dialogs.Show(null, 
                    "Es sind noch keine Regeln nach Dateityp eingerichtet.\n\n" +
                    "Lege fest, welcher Block z. B. Bilder oder Dokumente bekommt: Einstellungen → Allgemein → Regeln nach Dateityp " +
                    "oder Rechtsklick auf einen Block → Dateitypen hierher einsortieren.\n\nEinstellungen jetzt öffnen?",
                    "Blockx", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.Yes, "Einstellungen öffnen", "Abbrechen");
                if (answer == MessageBoxResult.Yes)
                    OpenSettings(SettingsPage.General);
                return;
            }

            // In welchem Tab liegt jede Desktop-Datei gerade?
            var currentTab = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tab in Settings.Fences.SelectMany(f => f.Tabs).Where(t => t.HoldsDesktopFiles))
            {
                foreach (var path in tab.Items)
                    currentTab.TryAdd(path, tab.Id);
            }

            var entries = new List<(string Path, bool IsDirectory, string? CurrentTabId)>();
            foreach (var folder in DesktopFiles.Folders)
            {
                try
                {
                    foreach (var path in Directory.EnumerateFileSystemEntries(folder))
                    {
                        if (IsHiddenOrSystem(path))
                            continue;
                        entries.Add((path, Directory.Exists(path), currentTab.TryGetValue(path, out var id) ? id : null));
                    }
                }
                catch (Exception ex)
                {
                    Log.Error($"Desktop-Ordner konnte nicht gelesen werden: {folder}", ex);
                }
            }

            var plan = FileTypes.PlanResort(entries, Settings.TypeRules, validIds);
            if (plan.Count == 0)
            {
                Dialogs.Show(null, "Alles ist schon nach deinen Regeln einsortiert.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var names = targets.ToDictionary(t => t.Tab.Id, t => t.Name);
            int fromBlocks = plan.Count(p => currentTab.ContainsKey(p.Path));
            var lines = plan.GroupBy(p => p.TabId)
                .OrderByDescending(g => g.Count())
                .Select(g => $"   {g.Count()} → „{names.GetValueOrDefault(g.Key, "?")}“");
            string text =
                $"{plan.Count} {(plan.Count == 1 ? "Datei wird" : "Dateien werden")} nach deinen Regeln einsortiert:\n\n" +
                string.Join("\n", lines) +
                (fromBlocks > 0 ? $"\n\nDavon {(fromBlocks == 1 ? "kommt 1" : $"kommen {fromBlocks}")} aus anderen Blöcken." : "") +
                "\n\nDateien ohne passende Regel bleiben, wo sie sind. Rückgängig machen: Einstellungen → Layouts → " +
                "Snapshot „Vor dem Einsortieren nach Regeln“.\n\nJetzt einsortieren?";
            if (Dialogs.Show(null, text, "Blockx – nach Regeln einsortieren", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.Yes, "Einsortieren", "Abbrechen")
                != MessageBoxResult.Yes)
                return;

            try
            {
                Snapshots.Create(Settings.Fences, SnapshotKind.BeforeRules, DateTime.Now, skipIfUnchanged: false);
            }
            catch (Exception ex)
            {
                Log.Error("Snapshot vor dem Einsortieren fehlgeschlagen", ex);
            }

            foreach (var group in plan.GroupBy(p => p.TabId))
            {
                if (FindTarget(group.Key) is var (window, tab))
                    Assign(group.Select(p => p.Path).ToList(), window, tab);
            }
        }

        /// <summary>Der Tab, in den neue Dateien dieser Gruppe kommen (null = keine Regel).</summary>
        public string? TypeRuleTabId(string category) =>
            Settings.TypeRules.FirstOrDefault(r => r.Category == category)?.TabId;

        /// <summary>Setzt das Ziel einer Gruppe (Block-Menü). null nimmt die Regel weg.</summary>
        public void SetTypeRuleTarget(string category, FenceTab? tab)
        {
            var rules = Settings.TypeRules.Where(r => r.Category != category).ToList();
            if (tab != null && tab.HoldsDesktopFiles)
                rules.Add(new TypeRule { Category = category, TabId = tab.Id });
            SetTypeRules(rules);
        }

        /// <summary>Übernimmt alle Regeln (Einstellungen).</summary>
        public void SetTypeRules(IEnumerable<TypeRule> rules)
        {
            var normalized = FileTypes.Normalize(rules);
            if (JsonSerializer.Serialize(normalized) == JsonSerializer.Serialize(Settings.TypeRules))
                return;
            Settings.TypeRules = normalized;
            SaveSettings();
            _settingsWindow?.RefreshRules();
        }

        /// <summary>
        /// Versteckte und Systemdateien (desktop.ini, Sperrdateien von Office …) zeigt der Desktop nicht.
        /// Ordner werden einsortiert, auch wenn sie das System-Attribut tragen – das setzt Windows bei
        /// Ordnern mit eigenem Symbol, und der Desktop zeigt sie ganz normal an.
        /// </summary>
        private static bool IsHiddenOrSystem(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.Hidden) != 0)
                    return true;
                if ((attributes & FileAttributes.Directory) != 0)
                    return false;
                return (attributes & FileAttributes.System) != 0
                       || Path.GetFileName(path).StartsWith("~$", StringComparison.Ordinal);
            }
            catch
            {
                return true; // nicht lesbar -> lieber in Ruhe lassen
            }
        }

        /// <summary>
        /// Nimmt Dateien aus ihrem Block heraus. Die Desktop-Symbole werden ab der angegebenen
        /// Bildschirmposition (physische Pixel) in einem Raster abgelegt.
        /// </summary>
        internal void Unassign(IReadOnlyList<string> paths, NativeMethods.POINT? placeAt, int gridWidthPx = 0)
        {
            foreach (var window in _windows)
            {
                bool changed = false;
                foreach (var tab in window.Config.Tabs)
                    changed |= tab.Items.RemoveAll(p => paths.Contains(p, StringComparer.OrdinalIgnoreCase)) > 0;
                if (changed)
                    window.ScheduleRefresh();
            }
            SaveSettings();

            if (placeAt is NativeMethods.POINT point)
            {
                if (gridWidthPx <= 0)
                    gridWidthPx = DesktopFolderView.GetSpacing().X * 4;
                DesktopFolderView.PlaceItemsInGrid(paths, point, gridWidthPx);
            }
        }

        private void OnDesktopItemRenamed(string oldPath, string newPath)
        {
            // Noch nicht einsortiert (z. B. Download .crdownload -> .pdf gleich nach dem Anlegen): neuen Namen merken
            if (_pendingNewItems.Remove(oldPath))
            {
                _pendingNewItems.Add(newPath);
                RestartTimer(_newItemsTimer);
            }

            var owner = FindOwner(oldPath);
            if (owner == null)
                return;
            foreach (var tab in owner.Config.Tabs)
            {
                int index = tab.Items.FindIndex(p => string.Equals(p, oldPath, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                    tab.Items[index] = newPath;
            }
            owner.RenameInOrder(oldPath, newPath);
            SaveSettings();
            owner.ScheduleRefresh();
            ScheduleLayout();
        }

        /// <summary>
        /// Entfernt Dateien, die nicht mehr existieren. Läuft verzögert, weil manche Programme beim
        /// Speichern die Datei kurz löschen und neu anlegen.
        /// </summary>
        private void PruneMissingItems()
        {
            bool changed = false;
            foreach (var window in _windows)
            {
                int removed = 0;
                foreach (var tab in window.Config.Tabs)
                    removed += tab.Items.RemoveAll(DesktopFiles.IsGone);
                if (removed > 0)
                {
                    changed = true;
                    window.ScheduleRefresh();
                }
            }
            if (changed)
                SaveSettings();
        }

        private void RefreshAll()
        {
            // Ordner-Blöcke überwachen ihren Ordner selbst, Widgets haben keine Dateien
            foreach (var window in _windows.Where(w => w.Config.Tab.HoldsDesktopFiles))
                window.ScheduleRefresh();
        }

        // =====================================================================
        //  Desktop-Symbole hinter die Blöcke legen
        // =====================================================================

        // ---------------------------------------------------------------------
        //  Symbole folgen dem Block, während er verschoben oder vergrößert wird
        // ---------------------------------------------------------------------

        private DispatcherTimer? _liveMoveTimer;

        /// <summary>Blöcke, die gerade bewegt werden, mit ihren Symbolen (null = Mitziehen nicht möglich).</summary>
        private readonly Dictionary<FenceWindow, List<string>?> _liveMoving = new();

        /// <summary>Blöcke, deren Symbole während der Bewegung außerhalb aller Monitore liegen.</summary>
        private readonly HashSet<FenceWindow> _hiddenMoving = new();

        /// <summary>Deckt die alte Stelle eines bewegten Blocks kurz mit dem Hintergrundbild ab.</summary>
        private DesktopCover? _cover;
        private NativeMethods.POINT _liveSpacing;

        /// <summary>
        /// Der Nutzer bewegt einen Block gerade (Verschieben oder Größe ändern). Beim ersten Aufruf
        /// verschwinden seine Desktop-Symbole außerhalb aller Monitore; nur wenn Windows das nicht
        /// zulässt, folgen sie dem Block stattdessen.
        /// </summary>
        public void OnBlockMoving(FenceWindow window)
        {
            if (!_liveMoving.ContainsKey(window))
            {
                var paths = window.Config.Tabs.SelectMany(t => t.Items).Where(DesktopFiles.Exists).ToList();
                if (_liveMoving.Count == 0)
                    _liveSpacing = DesktopFolderView.GetSpacing();
                bool begun = DesktopFolderView.BeginLiveMove(window, paths);
                _liveMoving[window] = begun ? paths : null;
                if (begun && DesktopFolderView.HideLiveMove(window))
                    _hiddenMoving.Add(window);
                if (paths.Count > 0)
                    CoverOldPlace(window);
            }
            if (_hiddenMoving.Contains(window))
                return; // Symbole sind weg – nichts nachzuziehen
            if (_liveMoveTimer == null)
            {
                // höchstens etwa 20-mal je Sekunde – reicht fürs Auge und belastet den Explorer kaum
                _liveMoveTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
                _liveMoveTimer.Tick += (_, _) =>
                {
                    _liveMoveTimer.Stop();
                    MoveIconsWithBlocks();
                };
            }
            if (!_liveMoveTimer.IsEnabled)
                _liveMoveTimer.Start();
        }

        private void MoveIconsWithBlocks()
        {
            foreach (var (window, paths) in _liveMoving)
            {
                if (paths == null || _hiddenMoving.Contains(window) || window.Handle == IntPtr.Zero
                    || !NativeMethods.GetWindowRect(window.Handle, out var rect))
                    continue;
                // dieselben Plätze wie beim normalen Anordnen (ApplyLayout) – nach dem Loslassen springt nichts
                var slots = IconSlots.Behind(rect.Left, rect.Top, rect.Right, rect.Bottom, _liveSpacing.X, _liveSpacing.Y, paths.Count);
                DesktopFolderView.LiveMoveTo(window, slots);
            }
        }

        /// <summary>Der Nutzer hat den Block losgelassen: Symbole gleich endgültig (mit Nachprüfung) anordnen.</summary>
        public void EndBlockMove(FenceWindow window)
        {
            _cover?.HideAfter(TimeSpan.FromMilliseconds(400));
            if (!_liveMoving.Remove(window))
                return; // nur geklickt, nicht bewegt
            _hiddenMoving.Remove(window);
            DesktopFolderView.EndLiveMove(window);
            if (_liveMoving.Count == 0)
                _liveMoveTimer?.Stop();
            // nach der Nachricht, die das Verschieben beendet – nicht mitten in der Fensterbehandlung
            Dispatcher.BeginInvoke(() =>
            {
                MoveIconsWithBlocks(); // letzter Schritt für noch bewegte Blöcke
                _layoutTimer?.Stop();
                _layoutRetries = 0;
                ApplyLayout();
            });
        }

        /// <summary>
        /// Legt über die jetzige Stelle des Blocks (noch verdeckt) den passenden Ausschnitt des Hintergrundbilds.
        /// Gibt der Block die Stelle frei, sieht man dort Hintergrund – auch wenn der Explorer die weggeräumten
        /// Symbole noch nicht neu gezeichnet hat.
        /// </summary>
        private void CoverOldPlace(FenceWindow window)
        {
            try
            {
                if (_cover is not { IsAlive: true } cover
                    || window.Handle == IntPtr.Zero || !NativeMethods.GetWindowRect(window.Handle, out var rect))
                    return;
                if (Wallpaper?.RenderRegion(rect) is { } image)
                    cover.ShowAt(rect, window.Handle, image, TimeSpan.FromMilliseconds(1500));
            }
            catch (Exception ex)
            {
                Log.Error("Abdeckung beim Verschieben fehlgeschlagen", ex);
            }
        }

        private void CreateCover()
        {
            if (_cover != null)
            {
                // Mit dem alten Explorer zerstört: altes WPF-Fenster freigeben
                try
                {
                    _cover.Close();
                }
                catch (Exception ex)
                {
                    Log.Error("Alte Abdeckung konnte nicht geschlossen werden", ex);
                }
                _cover = null;
            }
            try
            {
                var cover = new DesktopCover();
                cover.Initialize();
                _cover = cover;
            }
            catch (Exception ex)
            {
                Log.Error("Abdeckung fürs Verschieben konnte nicht angelegt werden", ex);
            }
        }

        /// <summary>Legt die Symbole aller Blöcke kurz verzögert neu hinter die Blöcke.</summary>
        public void ScheduleLayout()
        {
            _layoutRetries = 0;
            if (_layoutTimer != null)
                _layoutTimer.Interval = LayoutDelay;
            RestartTimer(_layoutTimer);
        }

        private void ApplyLayout()
        {
            try
            {
                DesktopFolderView.EnsureFreePositioning();

                var spacing = DesktopFolderView.GetSpacing();
                var placements = new List<(string, NativeMethods.POINT)>();
                var hiddenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var window in _windows)
                {
                    if (_hiddenMoving.Contains(window))
                        continue; // wird gerade bewegt – Symbole bleiben bis zum Loslassen außer Sicht
                    if (window.Handle == IntPtr.Zero || !NativeMethods.IsWindow(window.Handle)
                        || !NativeMethods.GetWindowRect(window.Handle, out var rect))
                        continue;
                    // auch die Dateien der gerade nicht gezeigten Tabs liegen hinter dem Block –
                    // jedes Symbol auf einem eigenen Platz, gestapelte schiebt Windows sonst weg
                    var paths = window.Config.Tabs.SelectMany(t => t.Items).Where(DesktopFiles.Exists).ToList();
                    var slots = IconSlots.Behind(rect.Left, rect.Top, rect.Right, rect.Bottom, spacing.X, spacing.Y, paths.Count);
                    for (int i = 0; i < paths.Count; i++)
                    {
                        placements.Add((paths[i], new NativeMethods.POINT { X = slots[i].X, Y = slots[i].Y }));
                        if (!ShellItems.IsVirtual(paths[i]) && IsHiddenOrSystem(paths[i]))
                            hiddenFiles.Add(paths[i]);
                    }
                }

                bool lastAttempt = _layoutRetries >= MaxLayoutRetries;
                int placed = DesktopFolderView.PositionItems(placements, centerOnPoint: false, reportMissing: lastAttempt, hiddenFiles);

                // Neue Dateien erscheinen manchmal erst mit Verzögerung in der Desktop-Ansicht –
                // mit wachsendem Abstand erneut versuchen (0,4 / 0,8 / 1,6 / 3,2 s)
                if (placed < placements.Count && !lastAttempt)
                {
                    if (_layoutTimer != null)
                        _layoutTimer.Interval = LayoutDelay * (1 << _layoutRetries);
                    _layoutRetries++;
                    _layoutTimer?.Start();
                }
                else if (placed < placements.Count)
                {
                    WarnPlacementProblem();
                }
            }
            catch (Exception ex)
            {
                Log.Error("Anordnen der Desktop-Symbole fehlgeschlagen", ex);
            }
        }

        private bool _placementWarned;

        /// <summary>
        /// Einmal je Sitzung Bescheid geben, wenn Desktop-Symbole dauerhaft sichtbar bleiben –
        /// sonst sieht es so aus, als lägen die Dateien doppelt da.
        /// </summary>
        private void WarnPlacementProblem()
        {
            var problem = DesktopFolderView.LastProblem;
            if (_placementWarned || problem == null)
                return;
            _placementWarned = true;
            string text = DesktopFolderView.IsElevated()
                ? "Blockx läuft als Administrator und kann deshalb die Desktop-Symbole nicht hinter die Blöcke legen. Starte Blockx bitte ohne Administratorrechte."
                : DesktopRivals.Current is { } rival
                    ? RivalText(rival)
                    : $"Einige Desktop-Symbole ließen sich nicht hinter die Blöcke legen. Details: {Path.Combine(SettingsStore.DataDirectory, "error.log")}";
            _tray?.ShowNotification("Desktop-Symbole bleiben sichtbar", text);
        }

        private static string RivalText(DesktopRivals.Finding rival) =>
            $"{rival.Name} ist {(rival.Running ? "aktiv" : "installiert")} und bestimmt selbst, wo die Desktop-Symbole angezeigt werden – " +
            $"Blockx kann sie deshalb nicht verdecken. Deinstalliere {rival.Name} (Einstellungen → Apps → Installierte Apps) und starte Windows neu.";

        /// <summary>Ein anderer Desktop-Organizer läuft: gleich beim Start Bescheid geben.</summary>
        private void OnRivalDetected(DesktopRivals.Finding? rival)
        {
            if (rival == null)
                return;
            Log.Error($"{rival.Name} gefunden ({rival.Evidence}). Es steuert die Desktop-Symbole selbst und kann sie sichtbar halten.");
            if (rival.Running && !_placementWarned)
            {
                _placementWarned = true;
                _tray?.ShowNotification($"{rival.Name} ist aktiv", RivalText(rival));
            }
        }

        /// <summary>Tray: Alle freien Desktop-Symbole ordentlich anordnen, Block-Symbole bleiben verdeckt.</summary>
        public void ArrangeLooseIcons()
        {
            DesktopFolderView.ArrangeAllIcons();
            ScheduleLayout();
        }

        // =====================================================================
        //  Bildschirme: Blöcke fehlender Monitore vorübergehend umziehen
        // =====================================================================

        /// <summary>Die Bildschirm-Anordnung hat sich (vielleicht) geändert: Blöcke gleich neu platzieren.</summary>
        public void ScheduleMonitorCheck()
        {
            if (_monitorTimer == null)
                return;
            // andere Monitor-Anordnung: Desktop-Koordinaten beim nächsten Anordnen neu messen
            DesktopFolderView.InvalidateCalibration();
            _monitorSignature = Monitors.Signature();
            _monitorPasses = 2;
            _monitorTimer.Stop();
            _monitorTimer.Interval = TimeSpan.FromSeconds(1.5);
            _monitorTimer.Start();
        }

        private void ApplyPlacementToAll()
        {
            try
            {
                foreach (var window in _windows)
                    window.ApplyPlacement();
                ScheduleLayout();
            }
            catch (Exception ex)
            {
                Log.Error("Blöcke konnten nicht neu platziert werden", ex);
            }
        }

        // =====================================================================
        //  Layout-Snapshots
        // =====================================================================

        private void CreateDailySnapshot()
        {
            // Unverändertes Layout ergibt keinen Snapshot – dann nicht stündlich alle Snapshots neu einlesen
            if (_snapshotCheckedDay == DateTime.Today)
                return;
            try
            {
                if (!Snapshots.HasDaily(DateTime.Today))
                    Snapshots.Create(Settings.Fences, SnapshotKind.Daily, DateTime.Now, skipIfUnchanged: true);
                _snapshotCheckedDay = DateTime.Today;
            }
            catch (Exception ex)
            {
                Log.Error("Täglicher Snapshot fehlgeschlagen", ex);
            }
        }

        /// <summary>Speichert das aktuelle Layout sofort (Knopf in den Einstellungen).</summary>
        public LayoutSnapshot? CreateManualSnapshot() =>
            Snapshots.Create(Settings.Fences, SnapshotKind.Manual, DateTime.Now, skipIfUnchanged: false);

        /// <summary>
        /// Stellt ein gespeichertes Layout wieder her: Blöcke, Positionen, Tabs, Dateien, Ansicht und Sortierung.
        /// Vorher wird das aktuelle Layout gesichert, damit sich das rückgängig machen lässt.
        /// </summary>
        public void RestoreSnapshot(LayoutSnapshot snapshot)
        {
            try
            {
                Snapshots.Create(Settings.Fences, SnapshotKind.BeforeRestore, DateTime.Now, skipIfUnchanged: true);
            }
            catch (Exception ex)
            {
                Log.Error("Sicherung vor dem Wiederherstellen fehlgeschlagen", ex);
            }

            if (IsHidden)
            {
                ToggleAll();
                RestoreDesktopIcons(); // gleich werden Symbole platziert – nicht auf das Einblenden warten
            }

            // Alte Blöcke merken: Dateien, die danach in keinem Block mehr liegen, kommen sichtbar an ihre Stelle
            var oldBlocks = new List<(List<string> Items, NativeMethods.POINT TopLeft, int Width)>();
            foreach (var window in _windows)
            {
                if (window.Handle != IntPtr.Zero && NativeMethods.GetWindowRect(window.Handle, out var rect))
                {
                    oldBlocks.Add((window.Config.Tabs.SelectMany(t => t.Items).ToList(),
                        new NativeMethods.POINT { X = rect.Left, Y = rect.Top }, rect.Right - rect.Left));
                }
                window.ReleaseResources();
                window.Close();
            }
            _windows.Clear();

            Settings.Fences = LayoutSnapshots.CloneFences(snapshot.Fences, SettingsStore.Options);
            CleanUpAssignments();
            if (Settings.Fences.All(f => f.IsWidget))
                CreateFence("Blockx");
            SaveSettings();

            foreach (var config in Settings.Fences.Where(f => !f.Hidden).ToList())
                OpenWindow(config);
            _settingsWindow?.RefreshLocks();

            var assigned = new HashSet<string>(Settings.Fences.SelectMany(f => f.Tabs).SelectMany(t => t.Items),
                StringComparer.OrdinalIgnoreCase);
            foreach (var (items, topLeft, width) in oldBlocks)
            {
                var loose = items.Where(p => !assigned.Contains(p) && DesktopFiles.Exists(p)).ToList();
                if (loose.Count > 0)
                    DesktopFolderView.PlaceItemsInGrid(loose, topLeft, width);
            }
            ScheduleLayout();
            UpdateRecycleBinWatch();
        }

        // =====================================================================
        //  Blöcke verwalten
        // =====================================================================

        private FenceWindow OpenWindow(FenceConfig config)
        {
            var window = new FenceWindow(this, config);
            _windows.Add(window);
            window.Show();
            if (IsHidden)
                window.Hide();
            return window;
        }

        private FenceConfig CreateFence(string name, string? portalPath = null)
        {
            var work = SystemParameters.WorkArea;
            double offset = (Settings.Fences.Count % 8) * 32;
            var config = new FenceConfig
            {
                Tabs = { new FenceTab { Name = name, PortalPath = portalPath } },
                Left = work.Left + 80 + offset,
                Top = work.Top + 80 + offset
            };
            if (portalPath != null)
            {
                config.Width = 380;
                config.Height = 280;
            }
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

        /// <summary>Sperrt die Position eines Blocks oder gibt sie wieder frei (Block-Menü und Einstellungen).</summary>
        public void SetLocked(string blockId, bool locked)
        {
            var config = Settings.Fences.FirstOrDefault(f => f.Id == blockId);
            if (config == null || config.Locked == locked)
                return;
            config.Locked = locked;
            SaveSettings();
            _windows.FirstOrDefault(w => w.Config == config)?.UpdateTitle(); // Griff anpassen
            _settingsWindow?.RefreshLocks();
        }

        /// <summary>Sperrt die Position aller Blöcke auf einmal oder hebt das wieder auf (Einstellungen).</summary>
        public void SetAllLocked(bool locked)
        {
            if (Settings.LockAllBlocks == locked)
                return;
            Settings.LockAllBlocks = locked;
            SaveSettings();
            foreach (var window in _windows)
                window.UpdateTitle(); // Griff anpassen
            _settingsWindow?.RefreshLocks();
        }

        // ---------- Widget-Blöcke ----------

        /// <summary>Der Block des Energie-Widgets, auch wenn er gerade einzeln ausgeblendet ist (null = nicht angelegt).</summary>
        public FenceConfig? PowerWidgetBlock =>
            Settings.Fences.FirstOrDefault(f => f.IsWidget && f.Tab.Widget == WidgetKinds.Power);

        /// <summary>Legt den Widget-Block mit dem Energie-Widget an. Gibt es ihn schon, wird er nur eingeblendet.</summary>
        public void CreateWidgetInteractive()
        {
            if (PowerWidgetBlock is { } existing)
            {
                SetWidgetVisible(existing, true);
                return;
            }

            if (IsHidden)
                ToggleAll();
            var config = CreateFence("Energie");
            config.Tab.Widget = WidgetKinds.Power;
            config.TitleBar = TitleBarMode.Hide;
            config.Width = 292;
            config.Height = 200;
            SaveSettings();
            OpenWindow(config);
        }

        /// <summary>
        /// Blendet einen Widget-Block einzeln ein oder aus. Ausgeblendet gibt es kein Fenster – Position und Größe
        /// bleiben in den Einstellungen.
        /// </summary>
        public void SetWidgetVisible(FenceConfig config, bool visible)
        {
            if (visible && IsHidden)
                ToggleAll();

            var window = _windows.FirstOrDefault(w => w.Config == config);
            config.Hidden = !visible;
            SaveSettings();

            if (visible && window == null)
            {
                OpenWindow(config);
            }
            else if (!visible && window != null)
            {
                _windows.Remove(window);
                window.ReleaseResources();
                window.Close();
            }
        }

        // ---------- Ordner-Blöcke (zeigen einen beliebigen Ordner live an) ----------

        /// <summary>Fragt nach einem Ordner und zeigt ihn als neuen Ordner-Block an.</summary>
        public void CreatePortalInteractive()
        {
            var folder = AskForFolder("Ordner für den neuen Ordner-Block wählen", null);
            if (folder != null)
                CreatePortal(folder);
        }

        /// <summary>Zeigt einen Ordner als Ordner-Block an. Der Ordner selbst bleibt, wo er ist.</summary>
        public void CreatePortal(string folder)
        {
            folder = NormalizeFolder(folder);
            if (!CheckPortalFolder(folder))
                return;

            if (IsHidden)
                ToggleAll();
            OpenWindow(CreateFence(PortalName(folder), folder));
        }

        /// <summary>Lässt einen Ordner-Block einen anderen Ordner anzeigen.</summary>
        public void ChangePortalFolder(FenceWindow window)
        {
            var tab = window.Config.Tab;
            var folder = AskForFolder("Anderen Ordner für diesen Ordner-Tab wählen", tab.PortalPath);
            if (folder == null || !CheckPortalFolder(folder))
                return;

            // Hieß der Tab wie sein Ordner, heißt er künftig wie der neue Ordner
            if (tab.PortalPath != null && tab.Name == PortalName(tab.PortalPath))
                tab.Name = PortalName(folder);
            tab.PortalPath = folder;
            SaveSettings();
            window.ResetPortal();
        }

        private static string NormalizeFolder(string folder)
        {
            folder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (folder.EndsWith(':'))
                folder += Path.DirectorySeparatorChar; // Laufwerk, z. B. „D:\“
            return folder;
        }

        private static string? AskForFolder(string title, string? initial)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = title,
                Multiselect = false
            };
            if (initial != null && Directory.Exists(initial))
                dialog.InitialDirectory = initial;
            return dialog.ShowDialog() == true ? dialog.FolderName : null;
        }

        private static bool CheckPortalFolder(string folder)
        {
            if (!Directory.Exists(folder))
            {
                Dialogs.Show(null, $"Der Ordner wurde nicht gefunden:\n{folder}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (DesktopFiles.Folders.Any(d => FileOps.IsSamePath(d, folder)))
            {
                Dialogs.Show(null, "Der Desktop selbst kann nicht als Ordner-Block angezeigt werden.\n\n" +
                                "Für Dateien auf dem Desktop gibt es die normalen Blöcke: einfach die Dateien hineinziehen.",
                    "Blockx", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            return true;
        }

        private static string PortalName(string folder)
        {
            var name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrEmpty(name) ? folder : name;
        }

        /// <summary>Benennt den gezeigten Tab um (bei nur einem Tab ist das der Name des Blocks).</summary>
        public void RenameFence(FenceWindow window, string newName)
        {
            window.Config.Tab.Name = newName;
            window.UpdateTitle();
            SaveSettings();
        }

        // ---------- Tabs ----------

        public void AddTabInteractive(FenceWindow window)
        {
            var name = InputDialog.Ask("Neuer Tab", "Name des neuen Tabs:", "Neuer Tab");
            if (name != null)
                window.AddTab(new FenceTab { Name = name });
        }

        public void AddPortalTabInteractive(FenceWindow window)
        {
            var folder = AskForFolder("Ordner für den neuen Ordner-Tab wählen", null);
            if (folder == null)
                return;
            folder = NormalizeFolder(folder);
            if (CheckPortalFolder(folder))
                window.AddTab(new FenceTab { Name = PortalName(folder), PortalPath = folder });
        }

        /// <summary>Entfernt den gezeigten Tab. Seine Desktop-Dateien kommen rechts neben dem Block auf den Desktop.</summary>
        public void RemoveTab(FenceWindow window)
        {
            var config = window.Config;
            if (config.Tabs.Count <= 1)
            {
                DeleteFence(window);
                return;
            }

            var tab = config.Tab;
            var question = tab.IsPortal
                ? $"Tab „{tab.Name}“ entfernen?\n\nDer Ordner und alle Dateien darin bleiben unverändert erhalten:\n{tab.PortalPath}"
                : $"Tab „{tab.Name}“ entfernen?\n\nDie Dateien bleiben auf dem Desktop und werden neben dem Block abgelegt.";
            if (Dialogs.Show(null, question, "Blockx", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, "Entfernen", "Abbrechen") != MessageBoxResult.Yes)
                return;

            var items = tab.Items.ToList();
            config.Tabs.Remove(tab);
            window.OnTabsChanged();
            SaveSettings();

            if (items.Count > 0 && window.Handle != IntPtr.Zero && NativeMethods.GetWindowRect(window.Handle, out var rect))
                DesktopFolderView.PlaceItemsInGrid(items, new NativeMethods.POINT { X = rect.Right + 16, Y = rect.Top }, DesktopFolderView.GetSpacing().X * 4);
        }

        /// <summary>Macht aus dem gezeigten Tab einen eigenen Block, etwas versetzt neben dem alten.</summary>
        public void DetachTab(FenceWindow window)
        {
            var config = window.Config;
            if (config.Tabs.Count <= 1)
                return;

            var tab = config.Tab;
            config.Tabs.Remove(tab);
            window.OnTabsChanged();

            var detached = new FenceConfig
            {
                Tabs = { tab },
                Left = window.Left + 40,
                Top = window.Top + 40,
                Width = window.ActualWidth,
                Height = window.ActualHeight
            };
            Settings.Fences.Add(detached);
            SaveSettings();
            OpenWindow(detached);
            ScheduleLayout(); // Desktop-Symbole wandern mit dem Tab in den neuen Block
        }

        /// <summary>Fügt alle Tabs eines Blocks als Tabs in einen anderen Block ein; der erste Block verschwindet.</summary>
        public void MergeInto(FenceWindow source, FenceWindow target)
        {
            if (source == target || !_windows.Contains(target) || source.Config.IsWidget || target.Config.IsWidget)
                return;

            int first = target.Config.Tabs.Count;
            target.Config.Tabs.AddRange(source.Config.Tabs);
            source.Config.Tabs.Clear();

            Settings.Fences.Remove(source.Config);
            _windows.Remove(source);
            source.ReleaseResources();
            source.Close();

            target.Config.ActiveTab = first;
            target.OnTabsChanged();
            SaveSettings();
            ScheduleLayout(); // Desktop-Symbole wandern mit in den anderen Block
        }

        /// <summary>Entfernt einen Block. Die Dateien bleiben auf dem Desktop und werden dort sichtbar abgelegt.</summary>
        public void DeleteFence(FenceWindow window)
        {
            var config = window.Config;
            string question;
            if (config.Tabs.Count > 1)
                question = $"Block mit den Tabs {config.DisplayName} entfernen?\n\n" +
                           "Dateien auf dem Desktop bleiben dort und werden an der Stelle des Blocks abgelegt. Ordner von Ordner-Tabs bleiben unverändert.";
            else if (config.IsWidget)
                question = "Widget-Block entfernen?\n\nEr lässt sich über „Neuer Widget-Block…“ jederzeit neu anlegen. " +
                           "Zum vorübergehenden Verbergen reicht „Widget ausblenden“.";
            else if (config.Tab.IsPortal)
                question = $"Ordner-Block „{config.Tab.Name}“ entfernen?\n\nDer Ordner und alle Dateien darin bleiben unverändert erhalten:\n{config.Tab.PortalPath}";
            else
                question = $"Block „{config.Tab.Name}“ entfernen?\n\nDie Dateien bleiben auf dem Desktop und werden an der Stelle des Blocks abgelegt.";
            var answer = Dialogs.Show(null, question, "Blockx", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, "Entfernen", "Abbrechen");
            if (answer != MessageBoxResult.Yes)
                return;

            var items = config.Tabs.SelectMany(t => t.Items).ToList();
            NativeMethods.POINT? topLeft = null;
            int width = 0;
            if (window.Handle != IntPtr.Zero && NativeMethods.GetWindowRect(window.Handle, out var rect))
            {
                topLeft = new NativeMethods.POINT { X = rect.Left, Y = rect.Top };
                width = rect.Right - rect.Left;
            }

            Settings.Fences.Remove(config);
            _windows.Remove(window);
            window.ReleaseResources();
            window.Close();
            SaveSettings();

            if (items.Count > 0 && topLeft != null)
                DesktopFolderView.PlaceItemsInGrid(items, topLeft.Value, width);
        }

        // =====================================================================
        //  Alle Blöcke aus-/einblenden (Doppelklick auf den Desktop)
        // =====================================================================

        /// <summary>Zählt jedes Aus-/Einblenden: Was von einem überholten Durchgang noch aussteht, verfällt.</summary>
        private int _fadeRun;

        public void ToggleAll()
        {
            IsHidden = !IsHidden;
            int run = ++_fadeRun;
            if (IsHidden)
            {
                foreach (var window in _windows)
                    FadeOut(window, run);

                // Die Desktop-Symbole werden immer mit ausgeblendet – sonst wären die Symbole
                // zu sehen, die hinter den Blöcken liegen.
                if (DesktopIcons.AreVisible())
                {
                    DesktopIcons.SetVisible(false);
                    Settings.DesktopIconsHiddenByBlockx = true;
                    SaveSettings();
                }
            }
            else
            {
                _trimTimer?.Stop(); // wieder in Gebrauch: jetzt keinen Speicher freigeben, das würde stocken
                FadeInAll(run);
            }
        }

        private void FadeOut(FenceWindow window, int run)
        {
            var animation = new DoubleAnimation(0, FadeDuration);
            animation.Completed += (_, _) =>
                // Erst das letzte, ganz durchsichtige Bild zeichnen lassen: Windows zeigt beim nächsten
                // Einblenden zuerst das alte Bild des Fensters – ein Rest davon würde kurz aufblitzen
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    if (run != _fadeRun)
                        return;
                    window.Hide();
                    ScheduleMemoryTrim(TimeSpan.FromSeconds(5)); // ausgeblendet: Speicher im Leerlauf freigeben
                });
            window.BeginAnimation(UIElement.OpacityProperty, animation);
        }

        /// <summary>
        /// Blendet alle Blöcke gemeinsam ein: erst durchsichtig anzeigen und zeichnen lassen, dann die Animation
        /// starten (sonst läuft sie schon, während noch gezeichnet wird, und springt), zuletzt die Desktop-Symbole.
        /// </summary>
        private void FadeInAll(int run)
        {
            foreach (var window in _windows)
            {
                if (window.IsVisible)
                    continue; // blendet gerade noch aus -> von dort aus weiter
                window.Opacity = 0; // vor dem Lösen der alten Animation, damit nie der volle Wert durchscheint
                window.BeginAnimation(UIElement.OpacityProperty, null);
                window.Show();
                window.AttachToDesktop();
            }

            // Priorität unter „Render“: läuft erst, wenn die Blöcke einmal gezeichnet sind
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (run != _fadeRun)
                    return;
                foreach (var window in _windows)
                    window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, FadeDuration));

                // Die Symbole erst zurückholen, wenn die Blöcke sie wieder verdecken – vorher lägen sie sichtbar gestapelt
                var timer = new DispatcherTimer { Interval = FadeDuration.TimeSpan + TimeSpan.FromMilliseconds(60) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    if (run == _fadeRun)
                        RestoreDesktopIcons();
                };
                timer.Start();
            });
        }

        /// <summary>Blendet die Desktop-Symbole wieder ein, wenn Blockx sie ausgeblendet hat.</summary>
        private void RestoreDesktopIcons()
        {
            if (!Settings.DesktopIconsHiddenByBlockx)
                return;
            DesktopIcons.SetVisible(true);
            Settings.DesktopIconsHiddenByBlockx = false;
            SaveSettings();
            ScheduleLayout();
        }

        // =====================================================================
        //  Explorer-Neustart und Desktop-Einstellungen überwachen
        // =====================================================================

        private void Watchdog()
        {
            var progman = NativeMethods.FindWindow("Progman", null);
            if (progman == IntPtr.Zero)
                return; // Explorer startet gerade neu

            bool desktopChanged = progman != _progman;
            _progman = progman;

            // Monitor dazugekommen oder weg, ohne dass eine Meldung kam (z. B. kurz nach der Anmeldung)?
            if (Monitors.Signature() != _monitorSignature)
                ScheduleMonitorCheck();

            foreach (var window in _windows.ToList())
            {
                if (window.Handle == IntPtr.Zero)
                    continue;

                if (!NativeMethods.IsWindow(window.Handle))
                {
                    // Fenster wurde mit dem alten Explorer zerstört -> neu erstellen
                    window.ReleaseResources();
                    _windows.Remove(window);
                    try
                    {
                        window.Close(); // altes WPF-Fenster freigeben
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Altes Block-Fenster konnte nicht geschlossen werden", ex);
                    }
                    OpenWindow(window.Config);
                    desktopChanged = true;
                }
                else if (desktopChanged)
                {
                    window.AttachToDesktop();
                }
            }

            // Abdeckung fürs Verschieben: mit dem alten Explorer zerstört -> neu anlegen, sonst neu zuordnen
            if (_cover != null && !_cover.IsAlive)
                CreateCover();
            else if (desktopChanged)
                _cover?.AttachToDesktop();

            // Hat jemand „Symbole automatisch anordnen“ wieder eingeschaltet? -> Symbole zurücklegen
            if (DesktopFolderView.EnsureFreePositioning() || desktopChanged)
                ScheduleLayout();
        }
    }
}
