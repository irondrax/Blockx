using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Blockx.Models;
using Blockx.Native;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>
    /// Ein Block auf dem Desktop. Zeigt eine Auswahl von Desktop-Dateien sortiert und scrollbar an.
    /// Die Dateien bleiben im Desktop-Ordner; ihre echten Desktop-Symbole liegen verdeckt hinter dem Block.
    /// Ein Ordner-Block zeigt stattdessen live den Inhalt eines beliebigen Ordners an.
    /// </summary>
    public partial class BlockWindow : Window
    {
        private readonly App _app;
        private readonly ObservableCollection<BlockItem> _items = new();
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _retryTimer;
        private readonly DispatcherTimer _colorTimer;
        private bool _menuOpen;
        private string _emptyText = "Dateien hierher ziehen";
        private bool _dragHover;

        /// <summary>Privatmodus: Inhalte sind gerade durch Platzhalter ersetzt (die Vorlagen reagieren darauf).</summary>
        public static readonly DependencyProperty ContentHiddenProperty =
            DependencyProperty.Register(nameof(ContentHidden), typeof(bool), typeof(BlockWindow), new PropertyMetadata(false));

        public bool ContentHidden
        {
            get => (bool)GetValue(ContentHiddenProperty);
            private set => SetValue(ContentHiddenProperty, value);
        }
        private Color? _appliedColor;
        private bool? _darkText;

        // Spalten der Detailansicht (Reihenfolge wie in der XAML)
        /// <summary>Eine Spalte der Detailansicht: Titel, Sortierung, Zellvorlage (BlockWindow.xaml), Standardbreite.</summary>
        private sealed record ColumnInfo(DetailColumn Column, string Title, SortMode Sort, string Template, double DefaultWidth);

        private static readonly ColumnInfo[] DetailColumns =
        {
            new(DetailColumn.Name, "Name", SortMode.Name, "NameCellTemplate", 170),
            new(DetailColumn.Modified, "Änderungsdatum", SortMode.Date, "DateCellTemplate", 120),
            new(DetailColumn.Type, "Typ", SortMode.Type, "TypeCellTemplate", 110),
            new(DetailColumn.Size, "Größe", SortMode.Size, "SizeCellTemplate", 70),
            new(DetailColumn.Created, "Erstellungsdatum", SortMode.Created, "CreatedCellTemplate", 120),
            new(DetailColumn.Extension, "Erweiterung", SortMode.Extension, "ExtensionCellTemplate", 70)
        };

        /// <summary>Welche Spalte der Detailansicht welche Angabe zeigt (die Spalten baut BuildDetailColumns).</summary>
        private readonly Dictionary<GridViewColumn, ColumnInfo> _columnInfo = new();

        private IntPtr _hwnd;
        private BlockAppearance _appearance = new();
        private int _iconGeneration;

        // Drag & Drop aus dem Block heraus
        private Point _dragStart;
        private BlockItem? _pressedItem;
        private bool _deferSelection;
        private bool _isDraggingOut;
        private bool _dragCancelled; // mit Esc abgebrochen

        // Ordner-Block
        private string? _currentFolder;
        private FileSystemWatcher? _watcher;
        private bool _watcherErrorLogged;
        private bool _scrollToTop;

        // Position: nur was der Nutzer selbst verschiebt, wird gespeichert
        private bool _userMoving;
        private NativeMethods.RECT _moveStartRect;

        // Magnetisches Einrasten (in physischen Pixeln, beim Start des Verschiebens ermittelt)
        private readonly List<NativeMethods.RECT> _snapBlocks = new();
        private readonly List<NativeMethods.RECT> _snapAreas = new();
        private int _snapGap;
        private int _snapRange;
        private ItemGrid? _itemGrid;

        // Eigenes Verschieben (statt der Windows-Schleife – dort greifen Snap und Kacheln)
        private bool _movePending;
        private bool _moveActive;
        private NativeMethods.POINT _moveCursorStart;
        private NativeMethods.RECT _moveWindowStart;
        private bool _restoringFromSnap;
        private static bool _arrangedApiMissing;
        private bool _displaced;

        // Tabs: zuletzt gezeigter Unterordner je Ordner-Tab, Tab beim Herausziehen
        private readonly Dictionary<string, string> _tabFolders = new();
        private int _dragSourceTab = -1;

        // Widget-Block: das gezeigte Widget (null = normaler Block oder unbekanntes Widget)
        private PowerWidget? _widget;
        private NoteWidget? _note;

        /// <summary>Gesamtzeit (Stopwatch-Ticks), die das erste Einlesen der Blöcke gedauert hat – für die Startzeit im Protokoll.</summary>
        internal static long LoadedRefreshTicks;

        public BlockWindow(App app, BlockConfig config)
        {
            _app = app;
            Config = config;
            InitializeComponent();

            // Dieselbe Schrift wie die Beschriftungen der Desktopsymbole (normalerweise Segoe UI)
            if (SystemFonts.IconFontFamily is FontFamily iconFont && !string.IsNullOrWhiteSpace(iconFont.Source))
                FontFamily = iconFont;

            _colorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _colorTimer.Tick += (_, _) =>
            {
                _colorTimer.Stop();
                ApplyColor(CurrentColor());
            };

            config.EnsureTabs();
            ContentHidden = Config.Privacy switch
            {
                PrivacySetting.On => true,
                PrivacySetting.Off => false,
                _ => app.Settings.PrivacyMode
            };
            _currentFolder = config.Tab.PortalPath;
            ItemsList.ItemsSource = _items;
            if (config.IsWidget)
                CreateWidget();
            UpdateTitle();
            ApplyAppearance(app.Appearance);
            ApplyView();
            RestorePlacement();

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _refreshTimer.Tick += (_, _) =>
            {
                _refreshTimer.Stop();
                Refresh(onlyIfChanged: true);
            };

            // Ordner-Block, dessen Ordner fehlt (z. B. USB-Stick abgezogen): regelmäßig neu nachsehen
            _retryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _retryTimer.Tick += (_, _) => Refresh(onlyIfChanged: true);

            SourceInitialized += OnSourceInitialized;
            Loaded += (_, _) =>
            {
                long start = Stopwatch.GetTimestamp();
                Refresh();
                UpdateGlass();
                LoadedRefreshTicks += Stopwatch.GetTimestamp() - start;
            };
            DpiChanged += (_, _) => UpdateGlass();
            LocationChanged += (_, _) => OnBoundsChanged();
            SizeChanged += (_, _) => OnBoundsChanged();
            StateChanged += (_, _) =>
            {
                // Blöcke sollen nie maximiert/minimiert werden (z. B. durch Aero Snap)
                if (WindowState != WindowState.Normal)
                    WindowState = WindowState.Normal;
            };

            DragEnter += OnDragOver;
            DragOver += OnDragOver;
            DragLeave += (_, _) =>
            {
                DropHighlight.Visibility = Visibility.Collapsed;
                InsertMarker.Visibility = Visibility.Collapsed;
                SetDropTarget(null);
            };
            Drop += OnDrop;
            // Mit Esc abgebrochen: Die Datei bleibt im Block, auch wenn die Maus gerade über dem Desktop steht
            ItemsList.QueryContinueDrag += (_, e) => _dragCancelled |= e.EscapePressed;
            PreviewMouseRightButtonUp += OnRightClick;
            // Spaltenbreite in der Detailansicht gezogen -> merken (der Griff am Spaltenkopf ist ein Thumb)
            ItemsList.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, e) =>
            {
                if (FindParent<GridViewColumnHeader>(e.OriginalSource as DependencyObject) != null)
                    SaveColumnWidths();
            }), handledEventsToo: true); // der Spaltenkopf markiert das Ereignis als erledigt
            PreviewMouseWheel += OnPreviewMouseWheel;
            PreviewMouseUp += (_, e) =>
            {
                // „Zurück“-Taste der Maus
                if (e.ChangedButton == MouseButton.XButton1 && IsInSubfolder)
                {
                    NavigateUp();
                    e.Handled = true;
                }
            };
            Closed += (_, _) => ReleaseResources();
            // Akzentfarbe von Windows geändert -> Auswahl, Reiter-Strich usw. nachziehen
            SystemTheme.Changed += UpdateStateBrushes;
            Closed += (_, _) => SystemTheme.Changed -= UpdateStateBrushes;
            ClipboardFiles.CutChanged += UpdateCutMarks;
            Closed += (_, _) => ClipboardFiles.CutChanged -= UpdateCutMarks;
            MouseMove += (_, _) => ContinueMove();
            MouseEnter += (_, _) => UpdatePrivacy();
            MouseLeave += (_, _) => SchedulePrivacyUpdate();
            DragEnter += (_, _) =>
            {
                _dragHover = true;
                UpdatePrivacy();
            };
            DragLeave += (_, _) =>
            {
                _dragHover = false;
                SchedulePrivacyUpdate();
            };
            Drop += (_, _) =>
            {
                _dragHover = false;
                SchedulePrivacyUpdate();
            };
            MouseLeftButtonUp += (_, _) => EndMove(commit: true);
            LostMouseCapture += (_, _) => EndMove(commit: true);
            ItemsList.LostMouseCapture += (_, _) => EndLasso();
        }

        public BlockConfig Config { get; }

        /// <summary>Privatmodus für diesen Block: eigene Wahl oder wie in den Einstellungen.</summary>
        private bool IsPrivate => Config.Privacy switch
        {
            PrivacySetting.On => true,
            PrivacySetting.Off => false,
            _ => _app.Settings.PrivacyMode
        };

        /// <summary>Privatmodus: Inhalte zeigen, solange die Maus über dem Block ist (oder ein Menü offen ist).</summary>
        public void UpdatePrivacy()
        {
            bool reveal = IsMouseOver || _menuOpen || (SearchActive && IsActive) || _note?.IsEditing == true || _dragHover || _isDraggingOut
                || _movePending || _moveActive || _userMoving;
            ContentHidden = IsPrivate && !reveal;
        }

        /// <summary>
        /// Nach dem Verlassen sofort wieder verbergen – aber erst, wenn WPF den Mausstatus
        /// aktualisiert hat (verhindert Flackern bei kurzen Zwischen-Ereignissen wie dem Einfangen der Maus).
        /// </summary>
        private void SchedulePrivacyUpdate()
        {
            if (IsPrivate)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, UpdatePrivacy);
        }

        private void SetPrivacy(PrivacySetting setting)
        {
            Config.Privacy = setting;
            UpdatePrivacy();
            UpdateTitle(); // Ordnerpfade in Tooltips verbergen/zeigen
            _app.SaveSettings();
        }

        /// <summary>Der gerade gezeigte Tab.</summary>
        private BlockTab Tab => Config.Tab;

        /// <summary>Titelleiste sichtbar? Bei mehreren Tabs immer – dort sitzen die Reiter.</summary>
        private bool IsTitleBarShown =>
            Config.Tabs.Count > 1 || Config.TitleBar switch
            {
                TitleBarMode.Show => true,
                TitleBarMode.Hide => false,
                _ => _appearance.ShowTitleBar
            };

        private void SetTitleBarMode(TitleBarMode mode)
        {
            Config.TitleBar = mode;
            UpdateTitle();
            _app.SaveSettings();
        }

        /// <summary>Ordner, den ein Ordner-Block gerade zeigt (kann ein Unterordner sein).</summary>
        public string? CurrentFolder => _currentFolder;

        private bool IsInSubfolder =>
            Tab.IsPortal && _currentFolder != null && !FileOps.IsSamePath(_currentFolder, Tab.PortalPath);

        private GridView DetailsView => (GridView)ItemsList.Resources["DetailsView"];

        /// <summary>
        /// Fenster aufgegeben: Eine verspätete Ordner-Meldung darf die Überwachung nicht wieder starten,
        /// sonst bliebe das geschlossene Fenster für immer im Speicher.
        /// </summary>
        private bool _released;

        /// <summary>Beendet die Ordner-Überwachung (das Fenster wird geschlossen oder ersetzt).</summary>
        public void ReleaseResources()
        {
            _released = true;
            _retryTimer.Stop();
            _refreshTimer.Stop();
            _colorTimer.Stop();
            _lassoScrollTimer?.Stop();
            StopWatching();
            _widget?.Stop();
            _note?.Stop();
        }

        // =====================================================================
        //  Widget-Block
        // =====================================================================

        private void CreateWidget()
        {
            ItemsList.Visibility = Visibility.Collapsed;
            EmptyState.Visibility = Visibility.Collapsed;
            WidgetHost.Visibility = Visibility.Visible;
            if (Tab.Widget == WidgetKinds.Power)
            {
                _widget = new PowerWidget(Tab, _app.SaveSettings);
                WidgetHost.Child = _widget;
                return;
            }
            if (Tab.Widget == WidgetKinds.Note)
            {
                _note = new NoteWidget(Tab.Id);
                WidgetHost.Child = _note;
                _note.IsKeyboardFocusWithinChanged += (_, _) => SchedulePrivacyUpdate();
                return;
            }

            // Von einer neueren Version angelegt: Block behalten, aber sagen, warum er leer ist
            EmptyGlyph.Text = "\uE7BA";
            EmptyHint.Text = "Dieses Widget kennt diese Version von Blockx nicht.";
            EmptyTip.Visibility = Visibility.Collapsed;
            EmptyState.Visibility = Visibility.Visible;
        }

        private void WidgetHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            BeginMove();
            e.Handled = true;
        }

        private ContextMenu BuildWidgetMenu()
        {
            var menu = new ContextMenu();
            if (_widget != null)
            {
                _widget.AddMenuEntries(menu.Items);
                menu.Items.Add(new Separator());
            }
            if (_note != null)
            {
                menu.Items.Add(MenuEntry("Block umbenennen", BeginRename));
                var titleBar = MenuEntry("Titelleiste anzeigen",
                    () => SetTitleBarMode(IsTitleBarShown ? TitleBarMode.Hide : TitleBarMode.Show));
                titleBar.IsCheckable = true;
                titleBar.IsChecked = IsTitleBarShown;
                menu.Items.Add(titleBar);
            }
            menu.Items.Add(LockEntry());
            menu.Items.Add(MenuEntry("Einstellungen…", _app.OpenSettings));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Widget ausblenden", () => _app.SetWidgetVisible(Config, false)));
            menu.Items.Add(MenuEntry("Widget-Block entfernen…", () => _app.DeleteBlock(this)));
            return menu;
        }

        /// <summary>Fenster-Handle (bleibt gespeichert, auch wenn das Fenster von außen zerstört wurde).</summary>
        public IntPtr Handle => _hwnd;

        // =====================================================================
        //  Desktop-Ebene
        // =====================================================================

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;

            // Nicht in Alt+Tab anzeigen
            long exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            exStyle = (exStyle | NativeMethods.WS_EX_TOOLWINDOW) & ~NativeMethods.WS_EX_APPWINDOW;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

            // Ohne Maximieren-/Minimieren-Knopf bietet Windows 11 weder Snap-Layouts noch Kacheln an
            long style = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_STYLE).ToInt64();
            style &= ~(NativeMethods.WS_MAXIMIZEBOX | NativeMethods.WS_MINIMIZEBOX);
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_STYLE, new IntPtr(style));
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER
                | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED);

            ExcludeFromPeek();
            AttachToDesktop();
            HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);

            // Ältere Einstellungen (ohne Pixel-Position): aktuelle Position einmalig übernehmen
            if (Config.Placement == null)
                StoreHomePlacement();
            ApplyPlacement();
            UpdateGlass();
        }

        /// <summary>
        /// Block bleibt sichtbar, wenn Windows per Aero Peek nur ein Fenster zeigt
        /// (Maus über einer Vorschau in der Taskleiste oder „Desktop kurz anzeigen“).
        /// </summary>
        private void ExcludeFromPeek()
        {
            try
            {
                int on = 1;
                int hr = NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_EXCLUDED_FROM_PEEK, ref on, sizeof(int));
                if (hr != 0)
                    Log.Error($"Block konnte nicht von Aero Peek ausgenommen werden (0x{hr:X8})");
            }
            catch (Exception ex)
            {
                Log.Error("Block konnte nicht von Aero Peek ausgenommen werden", ex);
            }
        }

        /// <summary>
        /// Macht das Desktop-Fenster (Progman) zum Besitzer dieses Fensters.
        /// Dadurch bleibt der Block bei „Desktop anzeigen“ (Win+D) sichtbar.
        /// </summary>
        public void AttachToDesktop()
        {
            if (_hwnd == IntPtr.Zero)
                return;
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, progman);
            NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case NativeMethods.WM_MOUSEMOVE:
                    // Win32 meldet Bewegungen auch dann, wenn WPFs Mauszustand hängt –
                    // erst prüfen, wenn WPF die Bewegung selbst verarbeitet hat
                    if (((long)wParam & (NativeMethods.MK_LBUTTON | NativeMethods.MK_RBUTTON)) == 0
                        && (DateTime.UtcNow - _lastInputCheck).TotalMilliseconds >= 250)
                    {
                        _lastInputCheck = DateTime.UtcNow;
                        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => RecoverStuckInput(fromMouseMove: true));
                    }
                    break;
                case NativeMethods.WM_MOUSELEAVE:
                    Dispatcher.BeginInvoke(DispatcherPriority.Input, () => RecoverStuckInput(fromMouseMove: false));
                    break;
                case NativeMethods.WM_SYSCOMMAND:
                    // Gesperrt: auch nicht über den Windows-Befehl „Verschieben“
                    if (IsLocked && ((int)wParam.ToInt64() & 0xFFF0) == NativeMethods.SC_MOVE)
                        handled = true;
                    break;
                case NativeMethods.WM_ENTERSIZEMOVE:
                    _userMoving = true;
                    _app.OnBlockMoving(this); // Symbole weg, bevor die Kante sich bewegt
                    NativeMethods.GetWindowRect(hwnd, out _moveStartRect);
                    PrepareSnapping();
                    PrepareItemSnapping();
                    break;
                case NativeMethods.WM_MOVING:
                case NativeMethods.WM_SIZING:
                    if (_userMoving && lParam != IntPtr.Zero)
                    {
                        _app.OnBlockMoving(this); // vor der ersten Bewegung: Desktop-Symbole aus dem Weg
                        var proposed = Marshal.PtrToStructure<NativeMethods.RECT>(lParam);
                        var before = proposed;
                        bool sizing = msg == NativeMethods.WM_SIZING;
                        bool changed = SnapRect(ref proposed, !sizing, wParam.ToInt32());
                        if (sizing)
                        {
                            // Hat der Magnet eine Kante gesetzt, hat er Vorrang vor dem Symbol-Raster
                            bool magnetH = proposed.Left != before.Left || proposed.Right != before.Right;
                            bool magnetV = proposed.Top != before.Top || proposed.Bottom != before.Bottom;
                            changed |= SnapSizeToItems(ref proposed, wParam.ToInt32(), magnetH, magnetV);
                        }
                        if (changed)
                        {
                            Marshal.StructureToPtr(proposed, lParam, false);
                            handled = true;
                            return new IntPtr(1);
                        }
                    }
                    break;
                case NativeMethods.WM_WINDOWPOSCHANGED:
                    // Hat Windows den Block doch eingerastet (Win+Pfeil, Snap-Layouts)? -> zurück an seinen Platz
                    if (!_userMoving && !_restoringFromSnap && IsArrangedByWindows())
                    {
                        _restoringFromSnap = true;
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, RestoreFromSnap);
                    }
                    break;
                case NativeMethods.WM_EXITSIZEMOVE:
                    // Der Nutzer hat den Block verschoben oder seine Größe geändert -> neue feste Position.
                    // (Ein bloßer Klick auf die Titelleiste ändert nichts.)
                    _userMoving = false;
                    _app.EndBlockMove(this);
                    SchedulePrivacyUpdate();
                    if (NativeMethods.GetWindowRect(hwnd, out var endRect)
                        && (endRect.Left != _moveStartRect.Left || endRect.Top != _moveStartRect.Top
                            || endRect.Right != _moveStartRect.Right || endRect.Bottom != _moveStartRect.Bottom))
                    {
                        StoreHomePlacement();
                        _app.SaveSettings();
                    }
                    break;
                case NativeMethods.WM_DISPLAYCHANGE:
                    _app.ScheduleMonitorCheck();
                    break;
            }

            if (msg == NativeMethods.WM_WINDOWPOSCHANGING)
            {
                // immer ganz unten bleiben – Blöcke liegen nie über anderen Programmen
                var pos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
                if ((pos.flags & NativeMethods.SWP_NOZORDER) == 0)
                {
                    pos.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
                    Marshal.StructureToPtr(pos, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        // =====================================================================
        //  Position, Größe, Aussehen
        // =====================================================================

        /// <summary>Startwert für neue Blöcke und ältere Einstellungen (WPF-Einheiten).</summary>
        private void RestorePlacement()
        {
            Width = Math.Max(MinWidth, Config.Width);
            Height = Math.Max(MinHeight, Config.Height);
            Left = Config.Left;
            Top = Config.Top;
        }

        private void OnBoundsChanged()
        {
            UpdateGlass();
            if (!IsLoaded)
                return;
            if (_userMoving)
                _app.OnBlockMoving(this); // Desktop-Symbole folgen sofort, nicht erst nach dem Loslassen
            _app.ScheduleLayout(); // Desktop-Symbole wandern mit dem Block mit
        }

        /// <summary>Liegt der Block gerade vorübergehend woanders, weil sein Bildschirm fehlt?</summary>
        public bool IsDisplaced => _displaced;

        /// <summary>Merkt sich die aktuelle Position als feste Position des Blocks (in physischen Pixeln).</summary>
        private void StoreHomePlacement()
        {
            if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
                return;
            var monitor = Monitors.Nearest(rect);
            var work = monitor?.WorkArea ?? rect;
            Config.Placement = new BlockPlacement
            {
                X = rect.Left,
                Y = rect.Top,
                Width = rect.Right - rect.Left,
                Height = rect.Bottom - rect.Top,
                Dpi = monitor?.Dpi ?? 96,
                MonitorLeft = work.Left,
                MonitorTop = work.Top,
                MonitorRight = work.Right,
                MonitorBottom = work.Bottom
            };
            if (WindowState == WindowState.Normal)
            {
                Config.Left = Left;
                Config.Top = Top;
                Config.Width = ActualWidth;
                Config.Height = ActualHeight;
            }
            _displaced = false;
        }

        /// <summary>
        /// Stellt den Block an seine gespeicherte Position. Fehlt der Bildschirm dafür, rückt der Block
        /// vorübergehend an die entsprechende Stelle des nächstgelegenen Bildschirms – ohne dass die
        /// gespeicherte Position verloren geht. Kommt der Bildschirm zurück, wandert der Block heim.
        /// </summary>
        public void ApplyPlacement()
        {
            var p = Config.Placement;
            if (_hwnd == IntPtr.Zero || p == null || _userMoving || p.Width <= 0 || p.Height <= 0)
                return;
            var monitors = Monitors.GetAll();
            if (monitors.Count == 0)
                return; // Bildschirme werden gerade umgeschaltet

            var home = new NativeMethods.RECT { Left = p.X, Top = p.Y, Right = p.X + p.Width, Bottom = p.Y + p.Height };

            // Ist die Titelleiste auf einem Bildschirm zu sehen? Dann ist der Block „zu Hause“.
            int titleHeight = (int)Math.Round(30 * p.Dpi / 96.0);
            var title = home;
            title.Bottom = Math.Min(home.Bottom, home.Top + titleHeight);
            bool homeAvailable = Monitors.VisibleFraction(title, monitors) >= 0.4;

            int x, y, width, height;
            if (homeAvailable)
            {
                var monitor = Monitors.Nearest(title) ?? monitors[0];
                double scale = monitor.Dpi / (double)Math.Max(1, p.Dpi);
                x = p.X;
                y = p.Y;
                width = (int)Math.Round(p.Width * scale);
                height = (int)Math.Round(p.Height * scale);
            }
            else
            {
                // Bildschirm fehlt: an die gleiche relative Stelle des nächstgelegenen Bildschirms
                var monitor = Monitors.Nearest(home) ?? monitors.FirstOrDefault(m => m.IsPrimary);
                var work = monitor.WorkArea;
                double scale = monitor.Dpi / (double)Math.Max(1, p.Dpi);
                width = Math.Min((int)Math.Round(p.Width * scale), work.Right - work.Left);
                height = Math.Min((int)Math.Round(p.Height * scale), work.Bottom - work.Top);
                x = work.Left + (int)Math.Round(Fraction(p.X, p.MonitorLeft, p.MonitorRight, p.Width) * (work.Right - work.Left - width));
                y = work.Top + (int)Math.Round(Fraction(p.Y, p.MonitorTop, p.MonitorBottom, p.Height) * (work.Bottom - work.Top - height));
            }
            _displaced = !homeAvailable;

            if (NativeMethods.GetWindowRect(_hwnd, out var current)
                && current.Left == x && current.Top == y
                && current.Right - current.Left == width && current.Bottom - current.Top == height)
                return;

            // Zweimal setzen: Wechselt der Block dabei auf einen Bildschirm mit anderer Skalierung,
            // passt Windows die Größe beim ersten Mal an – der zweite Aufruf stellt sie genau ein.
            const uint flags = NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE;
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height, flags);
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height, flags);
        }

        // =====================================================================
        //  Magnetisch: an anderen Blöcken und am Bildschirmrand einrasten
        // =====================================================================

        private void PrepareSnapping()
        {
            _snapBlocks.Clear();
            _snapAreas.Clear();
            if (!_app.Settings.SnapBlocks)
                return;

            foreach (var other in _app.Blocks)
            {
                if (other != this && other.IsVisible && other.Handle != IntPtr.Zero
                    && NativeMethods.GetWindowRect(other.Handle, out var rect))
                    _snapBlocks.Add(rect);
            }
            foreach (var monitor in Monitors.GetAll())
                _snapAreas.Add(monitor.WorkArea);

            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            _snapGap = (int)Math.Round(Math.Clamp(_app.Settings.SnapGap, 0, 40) * scale);
            // Reichweite des Magneten – mindestens so groß wie der Abstand, damit sich Blöcke nie berühren
            _snapRange = (int)Math.Round(Math.Max(14 * scale, _snapGap + 6 * scale));
        }

        /// <summary>
        /// Verändert das Rechteck, das Windows beim Verschieben (WM_MOVING) bzw. Ziehen am Rand (WM_SIZING)
        /// vorschlägt, so dass der Block mit Abstand an Nachbarn und Bildschirmrändern einrastet.
        /// Mit gedrückter Strg-Taste lässt er sich frei bewegen.
        /// </summary>
        private bool SnapRect(ref NativeMethods.RECT r, bool moving, int sizingEdge)
        {
            if (_snapBlocks.Count == 0 && _snapAreas.Count == 0)
                return false;
            if (NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) < 0)
                return false;

            bool left = moving || sizingEdge is 1 or 4 or 7;
            bool right = moving || sizingEdge is 2 or 5 or 8;
            bool top = moving || sizingEdge is 3 or 4 or 5;
            bool bottom = moving || sizingEdge is 6 or 7 or 8;

            int g = _snapGap;
            int range = _snapRange;
            var lefts = new List<int>();
            var rights = new List<int>();
            var tops = new List<int>();
            var bottoms = new List<int>();

            foreach (var o in _snapBlocks)
            {
                bool sideBySide = r.Top < o.Bottom + range && r.Bottom > o.Top - range;
                bool stacked = r.Left < o.Right + range && r.Right > o.Left - range;
                if (sideBySide)
                {
                    lefts.Add(o.Right + g);   // rechts neben dem anderen Block
                    rights.Add(o.Left - g);   // links neben dem anderen Block
                    tops.Add(o.Top);          // obere Kanten bündig
                    bottoms.Add(o.Bottom);    // untere Kanten bündig
                }
                if (stacked)
                {
                    tops.Add(o.Bottom + g);   // unter dem anderen Block
                    bottoms.Add(o.Top - g);   // über dem anderen Block
                    lefts.Add(o.Left);        // linke Kanten bündig
                    rights.Add(o.Right);      // rechte Kanten bündig
                }
            }
            foreach (var w in _snapAreas)
            {
                if (r.Left >= w.Right || r.Right <= w.Left || r.Top >= w.Bottom || r.Bottom <= w.Top)
                    continue; // anderer Bildschirm
                lefts.Add(w.Left + g);
                rights.Add(w.Right - g);
                tops.Add(w.Top + g);
                bottoms.Add(w.Bottom - g);
            }

            int dLeft = left ? Nearest(r.Left, lefts, range) : int.MaxValue;
            int dRight = right ? Nearest(r.Right, rights, range) : int.MaxValue;
            int dTop = top ? Nearest(r.Top, tops, range) : int.MaxValue;
            int dBottom = bottom ? Nearest(r.Bottom, bottoms, range) : int.MaxValue;

            var original = r;
            if (moving)
            {
                int dx = Math.Abs(dLeft) <= Math.Abs(dRight) ? dLeft : dRight;
                int dy = Math.Abs(dTop) <= Math.Abs(dBottom) ? dTop : dBottom;
                if (dx != int.MaxValue)
                {
                    r.Left += dx;
                    r.Right += dx;
                }
                if (dy != int.MaxValue)
                {
                    r.Top += dy;
                    r.Bottom += dy;
                }
            }
            else
            {
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                int minWidth = (int)Math.Ceiling(MinWidth * scale);
                int minHeight = (int)Math.Ceiling(MinHeight * scale);
                if (dLeft != int.MaxValue && r.Right - (r.Left + dLeft) >= minWidth)
                    r.Left += dLeft;
                if (dRight != int.MaxValue && (r.Right + dRight) - r.Left >= minWidth)
                    r.Right += dRight;
                if (dTop != int.MaxValue && r.Bottom - (r.Top + dTop) >= minHeight)
                    r.Top += dTop;
                if (dBottom != int.MaxValue && (r.Bottom + dBottom) - r.Top >= minHeight)
                    r.Bottom += dBottom;
            }

            return r.Left != original.Left || r.Top != original.Top || r.Right != original.Right || r.Bottom != original.Bottom;
        }

        // =====================================================================
        //  Größe an den Symbolen einrasten (ganze Spalten und Zeilen)
        // =====================================================================

        /// <summary>Misst beim Start des Größe-Änderns Rand, Scrollleiste und Elemente des Blocks.</summary>
        private void PrepareItemSnapping()
        {
            _itemGrid = null;
            if (!_app.Settings.SnapSizeToItems || ItemsList.Items.Count == 0)
                return;
            var viewer = FindChild<ScrollViewer>(ItemsList);
            if (viewer == null || viewer.ViewportWidth <= 0 || viewer.ViewportHeight <= 0)
                return;

            double scrollBar = 9;
            if (viewer.Template?.FindName("PART_VerticalScrollBar", viewer) is ScrollBar bar)
            {
                if (bar.ActualWidth > 0)
                    scrollBar = bar.ActualWidth;
                else if (!double.IsNaN(bar.Width) && bar.Width > 0)
                    scrollBar = bar.Width;
            }
            if (Tab.View == ViewMode.Icons)
                scrollBar = 0; // liegt über dem Rand (OverlayScrollViewer), kostet keine Breite
            bool barShown = viewer.ComputedVerticalScrollBarVisibility == Visibility.Visible;

            var heights = new List<double>(ItemsList.Items.Count);
            double cellWidth = 0;
            for (int i = 0; i < ItemsList.Items.Count; i++)
            {
                if (ItemsList.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container
                    || container.DesiredSize.Height <= 0)
                    return; // noch nicht gemessen -> diesmal ohne Raster
                heights.Add(container.DesiredSize.Height);
                if (Tab.View == ViewMode.Icons)
                    cellWidth = Math.Max(cellWidth, container.DesiredSize.Width);
            }

            _itemGrid = new ItemGrid
            {
                ChromeWidth = ActualWidth - viewer.ViewportWidth - (barShown ? scrollBar : 0),
                ChromeHeight = ActualHeight - viewer.ViewportHeight,
                ScrollBarWidth = scrollBar,
                CellWidth = cellWidth,
                ItemHeights = heights,
                MinWidth = MinWidth,
                MinHeight = MinHeight
            };
        }

        /// <summary>
        /// Rastet die gezogenen Kanten so ein, dass ganze Symbolspalten und -zeilen hineinpassen.
        /// Richtungen, in denen der Magnet schon eingerastet hat, bleiben unverändert. Strg = frei.
        /// </summary>
        private bool SnapSizeToItems(ref NativeMethods.RECT r, int sizingEdge, bool skipHorizontal, bool skipVertical)
        {
            var grid = _itemGrid;
            if (grid == null || grid.IsEmpty || NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) < 0)
                return false;

            bool left = sizingEdge is 1 or 4 or 7;
            bool right = sizingEdge is 2 or 5 or 8;
            bool top = sizingEdge is 3 or 4 or 5;
            bool bottom = sizingEdge is 6 or 7 or 8;

            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double width = (r.Right - r.Left) / scale;
            double height = (r.Bottom - r.Top) / scale;
            var original = r;

            if ((left || right) && !skipHorizontal)
            {
                int px = ToPixels(grid.SnapWidth(width, height), scale);
                if (right)
                    r.Right = r.Left + px;
                else
                    r.Left = r.Right - px;
                width = px / scale;
            }
            if ((top || bottom) && !skipVertical)
            {
                int px = ToPixels(grid.SnapHeight(width, height), scale);
                if (bottom)
                    r.Bottom = r.Top + px;
                else
                    r.Top = r.Bottom - px;
            }
            return r.Left != original.Left || r.Top != original.Top || r.Right != original.Right || r.Bottom != original.Bottom;
        }

        /// <summary>Aufrunden, damit die letzte Spalte nicht wegen eines Bruchteils umbricht.</summary>
        private static int ToPixels(double dip, double scale) => (int)Math.Ceiling(dip * scale - 0.01);

        // =====================================================================
        //  Eigenes Verschieben – ohne Snap/Kacheln von Windows 11
        // =====================================================================

        /// <summary>Position gesperrt – nur dieser Block oder alle (Einstellungen)?</summary>
        private bool IsLocked => _app.Settings.LockAllBlocks || Config.Locked;

        /// <summary>Linke Maustaste auf Titelleiste bzw. freier Fläche gedrückt: Verschieben vorbereiten.</summary>
        private void BeginMove()
        {
            if (IsLocked)
                return;
            if (_hwnd == IntPtr.Zero
                || !NativeMethods.GetCursorPos(out _moveCursorStart)
                || !NativeMethods.GetWindowRect(_hwnd, out _moveWindowStart))
                return;
            _movePending = true;
            _moveActive = false;
            CaptureMouse();
            // Desktop-Symbole schon beim Drücken der Maustaste wegräumen – bis der Block sich bewegt,
            // hat der Explorer sie längst nicht mehr auf dem Bildschirm. Ein bloßer Klick legt sie
            // beim Loslassen wieder hinter den Block (unsichtbar).
            _app.OnBlockMoving(this);
        }

        private void ContinueMove()
        {
            if (!_movePending && !_moveActive)
                return;
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                EndMove(commit: true);
                return;
            }
            if (_moveActive && NativeMethods.GetKeyState(NativeMethods.VK_ESCAPE) < 0)
            {
                // Esc: zurück an den Ausgangspunkt
                NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, _moveWindowStart.Left, _moveWindowStart.Top, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                EndMove(commit: false);
                return;
            }
            if (!NativeMethods.GetCursorPos(out var cursor))
                return;

            int dx = cursor.X - _moveCursorStart.X;
            int dy = cursor.Y - _moveCursorStart.Y;
            if (!_moveActive)
            {
                // erst ab der üblichen Mindeststrecke – ein Klick (z. B. auf einen Reiter) verschiebt nichts
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance * scale
                    && Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance * scale)
                    return;
                _moveActive = true;
                _userMoving = true;
                PrepareSnapping();
                _app.OnBlockMoving(this); // Desktop-Symbole verschwinden, bevor sich der Block bewegt
            }

            var r = _moveWindowStart;
            r.Left += dx;
            r.Right += dx;
            r.Top += dy;
            r.Bottom += dy;
            SnapRect(ref r, moving: true, sizingEdge: 0);
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        }

        // =====================================================================
        //  Hängende Maus lösen (kein Hover, kein Ziehen mehr)
        // =====================================================================

        private DateTime _lastInputCheck;
        private DateTime _lastStuckLog;
        private bool _hoverLost;

        /// <summary>
        /// Prüft bei Mausbewegungen ohne gedrückte Taste, ob WPFs Mauszustand hängt: Maus noch eingefangen,
        /// ein Ablauf (Verschieben, Auswahlrechteck) nicht beendet, Popups übrig oder WPF weiß nicht, dass die
        /// Maus über dem Block ist. Löst das und schreibt einmal pro Minute eine Zeile ins Protokoll.
        /// </summary>
        private void RecoverStuckInput(bool fromMouseMove)
        {
            if (_isDraggingOut || _menuOpen || Mouse.LeftButton == MouseButtonState.Pressed
                || Mouse.RightButton == MouseButtonState.Pressed)
                return;

            var problems = new List<string>();
            try
            {
                if (_movePending || _moveActive)
                {
                    problems.Add($"Verschieben offen (pending={_movePending}, active={_moveActive})");
                    EndMove(commit: true);
                }
                if (_lassoPending)
                {
                    problems.Add("Auswahlrechteck offen");
                    EndLasso();
                }
                if (Mouse.Captured is DependencyObject captured && IsInThisWindow(captured))
                {
                    problems.Add("eingefangen von " + Describe(captured));
                    Mouse.Capture(null);
                }
                var popups = StrayPopups();
                if (popups.Count > 0)
                    problems.Add("offene Popups: " + string.Join(", ", popups));

                if (fromMouseMove)
                {
                    var over = Mouse.DirectlyOver as DependencyObject;
                    // WPF hat die Bewegung schon verarbeitet: zeigt es trotzdem nicht auf diesen Block, hängt es
                    bool lost = IsMouseOverHwnd() && (over == null || !IsInThisWindow(over));
                    if (lost)
                        Mouse.Synchronize();
                    // einmal kann ein Zufall sein (Maus gerade erst im Block) – erst beim zweiten Mal melden
                    if (lost && _hoverLost)
                        problems.Add("Maus laut WPF über " + (over == null ? "nichts" : Describe(over)));
                    _hoverLost = lost;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Mauszustand prüfen", ex);
                return;
            }

            if (problems.Count == 0)
                return;
            Mouse.Synchronize();
            if ((DateTime.UtcNow - _lastStuckLog).TotalMinutes >= 1)
            {
                _lastStuckLog = DateTime.UtcNow;
                Log.Info($"Maus hing im Block {Config.DisplayName}: {string.Join("; ", problems)} – zurückgesetzt.");
            }
        }

        /// <summary>Liegt der Mauszeiger wirklich über diesem Fenster – und kein anderes darüber (laut Windows)?</summary>
        private bool IsMouseOverHwnd() =>
            _hwnd != IntPtr.Zero && NativeMethods.GetCursorPos(out var p) && NativeMethods.WindowFromPoint(p) == _hwnd;

        private bool IsInThisWindow(DependencyObject element)
        {
            if (element is Visual or System.Windows.Media.Media3D.Visual3D)
                return PresentationSource.FromDependencyObject(element)?.RootVisual == this;
            return element is FrameworkContentElement fce && Window.GetWindow(fce.Parent ?? this) == this;
        }

        private static string Describe(DependencyObject element)
        {
            var name = element.GetType().Name;
            if (element is FrameworkElement { DataContext: BlockItem item })
                name += $" ({item.FileName})";
            else if (element is FrameworkElement { Name.Length: > 0 } fe)
                name += $" ({fe.Name})";
            return name;
        }

        /// <summary>Das Popup, zu dessen Fenster diese Wurzel gehört (der Inhalt eines Popups hat es als Parent).</summary>
        private static Popup? PopupOf(Visual root)
        {
            DependencyObject current = root;
            for (int depth = 0; depth < 4; depth++)
            {
                if (current is FrameworkElement { Parent: Popup popup })
                    return popup;
                if (VisualTreeHelper.GetChildrenCount(current) == 0)
                    return null;
                current = VisualTreeHelper.GetChild(current, 0);
            }
            return null;
        }

        /// <summary>Tooltips und Menüs dieses Blocks, die noch offen sind, obwohl kein Menü offen sein sollte – schließen.</summary>
        private List<string> StrayPopups()
        {
            var found = new List<string>();
            foreach (PresentationSource source in PresentationSource.CurrentSources)
            {
                if (source.RootVisual is not Visual root || PopupOf(root) is not Popup popup || !popup.IsOpen)
                    continue;
                var target = popup.PlacementTarget ?? popup.Parent as DependencyObject ?? popup;
                if (!IsInThisWindow(target))
                    continue;
                if (target is TextBox)
                    continue; // Menü des Such- oder Umbenennen-Felds (Kopieren, Einfügen) – gewollt offen
                var child = popup.Child?.GetType().Name ?? "Popup";
                if ((popup.Child ?? popup.TemplatedParent) is ContextMenu menu)
                {
                    found.Add("Menü");
                    menu.IsOpen = false;
                }
                else if (popup.Child is ToolTip || popup.TemplatedParent is ToolTip)
                {
                    // ein Tooltip, das gerade unter der Maus gezeigt wird, ist normal – nur Reste zählen
                    if (!IsMouseOver)
                    {
                        found.Add("Tooltip");
                        popup.IsOpen = false;
                    }
                }
                else
                {
                    found.Add(child);
                }
            }
            return found;
        }

        private void EndMove(bool commit)
        {
            if (!_movePending && !_moveActive)
                return;
            bool wasActive = _moveActive;
            _movePending = false;
            _moveActive = false;
            _userMoving = false;
            if (IsMouseCaptured)
                ReleaseMouseCapture();
            SchedulePrivacyUpdate();
            _app.EndBlockMove(this); // auch nach einem bloßen Klick: Symbole zurück hinter den Block

            if (wasActive && commit && NativeMethods.GetWindowRect(_hwnd, out var end)
                && (end.Left != _moveWindowStart.Left || end.Top != _moveWindowStart.Top))
            {
                StoreHomePlacement();
                _app.SaveSettings();
            }
        }

        private bool IsArrangedByWindows()
        {
            if (_arrangedApiMissing || _hwnd == IntPtr.Zero)
                return false;
            try
            {
                return NativeMethods.IsWindowArranged(_hwnd);
            }
            catch (EntryPointNotFoundException)
            {
                _arrangedApiMissing = true; // ältere Windows-Version
                return false;
            }
        }

        private void RestoreFromSnap()
        {
            try
            {
                // Eingerastet-Zustand aufheben (nur wenn sichtbar – ausgeblendete Blöcke bleiben ausgeblendet)
                if (IsVisible)
                    NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
                ApplyPlacement();
            }
            finally
            {
                _restoringFromSnap = false;
            }
        }

        /// <summary>Verschiebung zum nächsten Einrastpunkt innerhalb der Reichweite (int.MaxValue = keiner).</summary>
        private static int Nearest(int value, List<int> candidates, int range)
        {
            int best = int.MaxValue;
            foreach (var c in candidates)
            {
                int d = c - value;
                if (Math.Abs(d) <= range && Math.Abs(d) < Math.Abs(best))
                    best = d;
            }
            return best;
        }

        /// <summary>Relative Lage (0–1) eines Blocks innerhalb des Arbeitsbereichs, in dem er gespeichert wurde.</summary>
        private static double Fraction(int position, int areaStart, int areaEnd, int size)
        {
            int room = areaEnd - areaStart - size;
            if (room <= 0)
                return 0;
            return Math.Clamp((position - areaStart) / (double)room, 0, 1);
        }

        /// <summary>Wendet das gemeinsame Design aller Blöcke an.</summary>
        public void ApplyAppearance(BlockAppearance appearance)
        {
            _appearance = appearance.Normalized();
            var a = _appearance;

            // Ecken
            double r = a.CornerRadius;
            double inner = Math.Max(0, r - 1);
            Frame.CornerRadius = new CornerRadius(r);
            TitleBar.CornerRadius = new CornerRadius(inner, inner, 0, 0);
            DropHighlight.CornerRadius = new CornerRadius(inner);

            // Titelleiste
            TitleBar.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(a.TitleBarOpacity * 200), 0, 0, 0));
            Frame.BorderThickness = new Thickness(a.BorderOpacity > 0 ? 1 : 0);

            _appliedColor = null;
            ApplyColor(CurrentColor());
            ApplySizes();
            UpdateGlass();
        }

        /// <summary>Farbe des Blocks: aus dem Design oder – wenn eingeschaltet – aus dem Hintergrundbild dahinter.</summary>
        private Color CurrentColor()
        {
            var fallback = BlockAppearance.TryParseColor(_appearance.Color) ?? Color.FromRgb(0x1E, 0x1E, 0x1E);
            if (!_appearance.AdaptColorToWallpaper || _hwnd == IntPtr.Zero || _app.Wallpaper == null
                || !NativeMethods.GetWindowRect(_hwnd, out var rect))
                return fallback;
            return _app.Wallpaper.AverageColor(rect) is Color average ? ToneDown(average) : fallback;
        }

        /// <summary>Etwas entsättigt und abgedunkelt – wirkt ruhiger und hält Text lesbar.</summary>
        private static Color ToneDown(Color c)
        {
            double gray = 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            static byte Mix(double value, double gray) => (byte)Math.Clamp(Math.Round((value * 0.85 + gray * 0.15) * 0.78), 0, 255);
            return Color.FromRgb(Mix(c.R, gray), Mix(c.G, gray), Mix(c.B, gray));
        }

        /// <summary>Setzt Hintergrundfarbe, passende Schriftfarbe und Rahmen.</summary>
        private void ApplyColor(Color color)
        {
            if (_appliedColor == color)
                return;
            _appliedColor = color;
            var a = _appearance;

            // Farbschicht – minimal sichtbar, damit der Block auch bei 0 % noch Mausklicks annimmt
            BackgroundBrush.Color = color;
            BackgroundBrush.Opacity = Math.Max(a.Opacity, 0.02);

            // Lesbare Schriftfarbe je nach Hintergrund
            double luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
            bool darkText = luminance > 0.6 && a.Opacity >= 0.45;
            if (_darkText != darkText)
            {
                _darkText = darkText;
                Foreground = darkText ? new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)) : Brushes.White;
                Resources["ItemTextEffect"] = darkText ? null : CreateTextShadow();
                UpdateStateBrushes();
            }

            // Rahmen
            byte borderAlpha = (byte)Math.Round(a.BorderOpacity * 255);
            Frame.BorderBrush = new SolidColorBrush(darkText
                ? Color.FromArgb(borderAlpha, 0, 0, 0)
                : Color.FromArgb(borderAlpha, 0xFF, 0xFF, 0xFF));
        }

        /// <summary>
        /// Farben für Hover, Auswahl, aktiven Reiter, Auswahlrechteck und Ablage-Rahmen: aus der Windows-Akzentfarbe,
        /// auf hellen Blöcken (dunkler Text) dunkler, auf dunklen heller – so sind sie auf jedem Block gut zu sehen.
        /// </summary>
        private void UpdateStateBrushes()
        {
            bool darkText = _darkText == true;
            var accent = SystemTheme.AccentBase;
            // auf dunklem Grund aufhellen, auf hellem etwas abdunkeln
            Color line = darkText ? Mix(accent, Colors.Black, 0.15) : Mix(accent, Colors.White, 0.35);

            static Color Mix(Color a, Color b, double amount) => Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * amount),
                (byte)Math.Round(a.G + (b.G - a.G) * amount),
                (byte)Math.Round(a.B + (b.B - a.B) * amount));
            static SolidColorBrush Brush(Color c, byte alpha)
            {
                var brush = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
                brush.Freeze();
                return brush;
            }

            Resources["ItemHoverBrush"] = Brush(darkText ? Colors.Black : Colors.White, darkText ? (byte)0x14 : (byte)0x22);
            Resources["ActiveTabBrush"] = Brush(darkText ? Colors.Black : Colors.White, darkText ? (byte)0x1F : (byte)0x38);
            Resources["ItemSelectedBrush"] = Brush(line, darkText ? (byte)0x40 : (byte)0x55);
            Resources["ItemSelectedBorder"] = Brush(line, 0xB0);
            Resources["AccentLine"] = Brush(line, 0xFF);
            Resources["SelectionFill"] = Brush(line, 0x40);
            Resources["SelectionStroke"] = Brush(line, 0xE0);
            Resources["DropFill"] = Brush(line, 0x20);
            Resources["EditorBackground"] = Brush(darkText ? Colors.White : Colors.Black, darkText ? (byte)0xCC : (byte)0x66);
        }

        /// <summary>Enger, kräftiger Schatten wie bei den Beschriftungen der Desktopsymbole.</summary>
        private static DropShadowEffect CreateTextShadow() =>
            new() { Direction = 315, ShadowDepth = 1, BlurRadius = 2, Opacity = 1, Color = Colors.Black };

        /// <summary>Farbe nach Verschieben/Größe/Bildwechsel nachführen – höchstens alle 150 ms.</summary>
        private void ScheduleColorUpdate()
        {
            if (_appearance.AdaptColorToWallpaper && !_colorTimer.IsEnabled)
                _colorTimer.Start();
        }

        /// <summary>Symbol- und Schriftgröße: Schrift aus dem Design, Symbole wahlweise je Block.</summary>
        private void ApplySizes()
        {
            var a = _appearance;
            double iconSize = Tab.IconSize switch
            {
                IconSizeChoice.Small => 32,
                IconSizeChoice.Medium => 48,
                IconSizeChoice.Large => 64,
                IconSizeChoice.ExtraLarge => 72,
                _ => a.IconSize
            };
            // kleinere Symbole für die Ansichten „Liste“ und „Details“
            double rowIconSize = Tab.IconSize switch
            {
                IconSizeChoice.Small => 16,
                IconSizeChoice.Medium => 24,
                IconSizeChoice.Large => 32,
                IconSizeChoice.ExtraLarge => 48,
                _ => Math.Max(16, Math.Round(a.FontSize * 1.6))
            };

            double lineHeight = Math.Round(a.FontSize * 1.3);
            Resources["IconSize"] = iconSize;
            Resources["RowIconSize"] = rowIconSize;
            Resources["TileWidth"] = Math.Max(iconSize + 38, a.FontSize * 6.5);
            Resources["ItemFontSize"] = a.FontSize;
            Resources["ItemLineHeight"] = lineHeight;
            Resources["ItemTextMaxHeight"] = lineHeight * 2 + 1;
            Resources["ItemTextMinHeight"] = lineHeight * 2; // immer zwei Zeilen, damit die Symbolreihen blockübergreifend fluchten
            TitleText.FontSize = a.FontSize + 1;
            TitleEditor.FontSize = a.FontSize + 1;
            EmptyHint.FontSize = a.FontSize;
            EmptyTip.FontSize = Math.Max(9, a.FontSize - 1);
            UpdateTitle(); // Tab-Reiter mit neuer Schriftgröße
        }

        /// <summary>Darstellungsstil des Blocks: Symbole, Liste oder Details.</summary>
        private void ApplyView()
        {
            // Nur bei Symbolen: In „Liste“ und „Details“ würde die Leiste über dem Text liegen
            bool overlay = Tab.View == ViewMode.Icons;
            if (overlay != ItemsList.Resources.Contains(typeof(ScrollViewer)))
            {
                if (overlay)
                    ItemsList.Resources[typeof(ScrollViewer)] = FindResource("OverlayScrollViewer");
                else
                    ItemsList.Resources.Remove(typeof(ScrollViewer));
            }

            switch (Tab.View)
            {
                case ViewMode.Details:
                    DetailsView.ColumnHeaderContainerStyle = Tab.ShowDetailsHeader
                        ? null
                        : (Style)FindResource("HiddenColumnHeader");
                    ItemsList.ItemTemplate = null;
                    ItemsList.ItemContainerStyle = (Style)FindResource("BlockRowContainer");
                    ItemsList.ItemsPanel = (ItemsPanelTemplate)FindResource("StackItemsPanel");
                    ScrollViewer.SetHorizontalScrollBarVisibility(ItemsList, ScrollBarVisibility.Auto);
                    BuildDetailColumns();
                    ItemsList.View = DetailsView;
                    break;

                case ViewMode.List:
                    ItemsList.View = null;
                    ItemsList.ItemTemplate = (DataTemplate)FindResource("BlockListTemplate");
                    ItemsList.ItemContainerStyle = (Style)FindResource("BlockItemContainer");
                    ItemsList.ItemsPanel = (ItemsPanelTemplate)FindResource("StackItemsPanel");
                    ScrollViewer.SetHorizontalScrollBarVisibility(ItemsList, ScrollBarVisibility.Disabled);
                    break;

                default:
                    ItemsList.View = null;
                    ItemsList.ItemTemplate = (DataTemplate)FindResource("BlockItemTemplate");
                    ItemsList.ItemContainerStyle = (Style)FindResource("BlockItemContainer");
                    ItemsList.ItemsPanel = (ItemsPanelTemplate)FindResource("WrapItemsPanel");
                    ScrollViewer.SetHorizontalScrollBarVisibility(ItemsList, ScrollBarVisibility.Disabled);
                    break;
            }
        }

        // ---------------------------------------------------------------------
        //  Eigene Reihenfolge (per Ziehen im Block)
        // ---------------------------------------------------------------------

        /// <summary>In „Symbole“ und „Liste“ lässt sich per Ziehen umsortieren (Details sortiert per Spaltenkopf).</summary>
        private bool CanReorder => Tab.View != ViewMode.Details && !SearchFiltering; // gefiltert stimmen die Einfügestellen nicht

        /// <summary>Bis wann im Ordner-Block nichts aus der Reihenfolge entfernt wird (Kopieren läuft evtl. noch).</summary>
        private DateTime _keepOrderUntil;

        /// <summary>Gehört das Element zum gerade gezeigten Inhalt dieses Tabs?</summary>
        private bool IsShownHere(string path) =>
            Tab.IsPortal
                ? _currentFolder != null && FileOps.IsSamePath(Path.GetDirectoryName(path.TrimEnd('\\', '/')), _currentFolder)
                : Tab.Items.Contains(path, StringComparer.OrdinalIgnoreCase);

        /// <summary>Ersetzt die Reihenfolge des gezeigten Inhalts (in Ordner-Blöcken nur die des gezeigten Ordners).</summary>
        private void SetShownOrder(IEnumerable<string> order)
        {
            var list = order.ToList();
            var set = new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
            Tab.CustomOrder = Tab.CustomOrder
                .Where(p => !set.Contains(p) && !IsShownHere(p))
                .Concat(list)
                .ToList();
        }

        /// <summary>Pfade vergessen, die nicht mehr in diesem Tab sind.</summary>
        private void PruneOrder(IReadOnlyCollection<BlockItem> listed)
        {
            if (Tab.CustomOrder.Count == 0)
                return;
            int removed;
            if (Tab.IsPortal)
            {
                if (DateTime.Now < _keepOrderUntil)
                    return;
                var present = new HashSet<string>(listed.Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
                removed = Tab.CustomOrder.RemoveAll(p => IsShownHere(p) && !present.Contains(p));
            }
            else
            {
                var items = new HashSet<string>(Tab.Items, StringComparer.OrdinalIgnoreCase);
                removed = Tab.CustomOrder.RemoveAll(p => !items.Contains(p));
            }
            if (removed > 0)
                _app.SaveSettingsDelayed();
        }

        /// <summary>Umbenannt: Platz in der eigenen Reihenfolge mitnehmen.</summary>
        public void RenameInOrder(string oldPath, string newPath)
        {
            foreach (var tab in Config.Tabs)
            {
                int index = tab.CustomOrder.FindIndex(p => string.Equals(p, oldPath, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                    continue;
                tab.CustomOrder[index] = newPath;
                _app.SaveSettingsDelayed();
            }
        }

        /// <summary>
        /// Einfügestelle unter einem Punkt (in Koordinaten der Liste) und das Rechteck der Marke dafür.
        /// Symbole: in der Zeile unter dem Punkt vor oder hinter das nächste Symbol. Liste: über oder unter die Zeile.
        /// </summary>
        private (int Index, Rect Marker)? InsertionAt(Point point)
        {
            var boxes = new List<(int Index, Rect Bounds)>();
            for (int i = 0; i < _items.Count; i++)
            {
                if (ItemsList.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem container && container.IsVisible)
                    boxes.Add((i, container.TransformToAncestor(ItemsList).TransformBounds(new Rect(container.RenderSize))));
            }
            if (boxes.Count == 0)
                return null;

            const double thickness = 2;
            if (Tab.View == ViewMode.List)
            {
                foreach (var (index, b) in boxes)
                {
                    if (point.Y < b.Top + b.Height / 2)
                        return (index, new Rect(b.Left, b.Top - thickness / 2, b.Width, thickness));
                }
                var lastRow = boxes[^1];
                return (lastRow.Index + 1, new Rect(lastRow.Bounds.Left, lastRow.Bounds.Bottom - thickness / 2, lastRow.Bounds.Width, thickness));
            }

            // Zeilen des Umbruchs: Elemente mit gleicher Oberkante
            var rows = boxes.GroupBy(b => Math.Round(b.Bounds.Top)).OrderBy(g => g.Key).Select(g => g.OrderBy(b => b.Bounds.Left).ToList()).ToList();
            var row = rows.LastOrDefault(r => r[0].Bounds.Top <= point.Y) ?? rows[0];
            if (row == rows[^1] && point.Y > row.Max(b => b.Bounds.Bottom))
            {
                // unter der letzten Zeile: ans Ende
                var last = boxes[^1];
                return (last.Index + 1, new Rect(last.Bounds.Right - thickness / 2, last.Bounds.Top, thickness, last.Bounds.Height));
            }
            double height = row.Max(b => b.Bounds.Height);
            foreach (var (index, b) in row)
            {
                if (point.X < b.Left + b.Width / 2)
                    return (index, new Rect(b.Left - thickness / 2, b.Top, thickness, height));
            }
            var end = row[^1];
            return (end.Index + 1, new Rect(end.Bounds.Right - thickness / 2, end.Bounds.Top, thickness, height));
        }

        /// <summary>Zeigt die Einfügemarke (null = verstecken).</summary>
        private void ShowInsertMarker(Rect? marker)
        {
            if (marker is not { } r || r.IsEmpty)
            {
                InsertMarker.Visibility = Visibility.Collapsed;
                return;
            }
            Canvas.SetLeft(InsertMarker, r.X);
            Canvas.SetTop(InsertMarker, r.Y);
            InsertMarker.Width = r.Width;
            InsertMarker.Height = r.Height;
            InsertMarker.Visibility = Visibility.Visible;
        }

        /// <summary>Im Block gezogen: die markierten Elemente an die Einfügestelle legen.</summary>
        private void ReorderSelected(int insertIndex)
        {
            var shown = _items.Select(i => i.Path).ToList();
            var moving = ItemsList.SelectedItems.Cast<BlockItem>().Select(i => i.Path).ToList();
            if (moving.Count == 0)
                return;
            var order = CustomOrder.Move(shown, moving, insertIndex);
            if (Tab.SortBy == SortMode.Custom && order.SequenceEqual(shown, StringComparer.OrdinalIgnoreCase))
                return;
            SetShownOrder(order);
            Tab.SortBy = SortMode.Custom;
            _app.SaveSettings();
            Refresh();
        }

        /// <summary>Von außen abgelegte Elemente an der Einfügestelle eintragen (nur bei eigener Reihenfolge).</summary>
        private void InsertDropped(IReadOnlyList<string> paths, int? insertIndex)
        {
            if (insertIndex is not int index || paths.Count == 0 || Tab.SortBy != SortMode.Custom)
                return;
            SetShownOrder(CustomOrder.Insert(_items.Select(i => i.Path).ToList(), paths, index));
            _keepOrderUntil = DateTime.Now.AddSeconds(30);
            _app.SaveSettingsDelayed();
        }

        private void SetView(ViewMode mode)
        {
            Tab.View = mode;
            ApplyView();
            _app.SaveSettings();
        }

        private void SetDetailsHeader(bool show)
        {
            Tab.ShowDetailsHeader = show;
            ApplyView();
            _app.SaveSettings();
        }

        private void SetIconSize(IconSizeChoice size)
        {
            Tab.IconSize = size;
            ApplySizes();
            _app.SaveSettingsDelayed();
        }

        /// <summary>Strg + Mausrad: Symbole dieses Blocks vergrößern/verkleinern.</summary>
        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control || e.Delta == 0 || Tab.IsWidget)
                return;
            e.Handled = true;
            int current = Tab.IconSize == IconSizeChoice.Default ? (int)IconSizeChoice.Medium : (int)Tab.IconSize;
            int next = Math.Clamp(current + (e.Delta > 0 ? 1 : -1), (int)IconSizeChoice.Small, (int)IconSizeChoice.ExtraLarge);
            if (next != (int)Tab.IconSize)
                SetIconSize((IconSizeChoice)next);
        }

        /// <summary>Pfeil am Spaltenkopf, nach dem gerade sortiert wird.</summary>
        private void UpdateSortIndicators()
        {
            foreach (var column in DetailsView.Columns)
            {
                if (!_columnInfo.TryGetValue(column, out var info))
                    continue;
                column.Header = Tab.SortBy == info.Sort
                    ? $"{info.Title} {(Tab.SortDescending ? "\u25BE" : "\u25B4")}"
                    : info.Title;
            }
        }

        // ---------------------------------------------------------------------
        //  Spalten der Detailansicht: Auswahl und Breiten je Tab
        // ---------------------------------------------------------------------

        /// <summary>Baut die Spalten des Tabs: gewählte Spalten in der gespeicherten Reihenfolge und Breite.</summary>
        private void BuildDetailColumns()
        {
            var columns = DetailsView.Columns;
            if (!_columnOrderHooked)
            {
                _columnOrderHooked = true;
                columns.CollectionChanged += (_, e) =>
                {
                    if (!_buildingColumns && e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Move)
                        SaveColumnOrder();
                };
            }
            _buildingColumns = true;
            try
            {
                columns.Clear();
                _columnInfo.Clear();
                foreach (var kind in Tab.EffectiveColumns())
                {
                    var info = DetailColumns.First(c => c.Column == kind);
                    double width = Tab.ColumnWidths != null && Tab.ColumnWidths.TryGetValue(kind, out var saved) && saved >= 16
                        ? saved
                        : info.DefaultWidth;
                    var column = new GridViewColumn
                    {
                        Header = info.Title,
                        Width = width,
                        CellTemplate = (DataTemplate)FindResource(info.Template)
                    };
                    _columnInfo[column] = info;
                    columns.Add(column);
                }
            }
            finally
            {
                _buildingColumns = false;
            }
            UpdateSortIndicators();
        }

        private bool _columnOrderHooked;
        private bool _buildingColumns;

        /// <summary>Spaltenkopf an eine andere Stelle gezogen: Reihenfolge für diesen Tab merken.</summary>
        private void SaveColumnOrder()
        {
            var order = DetailsView.Columns.Where(_columnInfo.ContainsKey).Select(c => _columnInfo[c].Column).ToList();
            if (order.SequenceEqual(Tab.EffectiveColumns()))
                return;
            Tab.SetColumns(order);
            _app.SaveSettingsDelayed();
        }

        private void ResetColumnOrder()
        {
            Tab.SetColumns(Tab.DefaultOrderOf(Tab.EffectiveColumns()));
            BuildDetailColumns();
            _app.SaveSettings();
        }

        /// <summary>Merkt sich die Spaltenbreiten des Tabs (nach dem Ziehen oder Doppelklick am Spaltenrand).</summary>
        private void SaveColumnWidths()
        {
            if (Tab.View != ViewMode.Details)
                return;
            var widths = Tab.ColumnWidths ?? new Dictionary<DetailColumn, double>();
            bool changed = false;
            foreach (var column in DetailsView.Columns)
            {
                if (!_columnInfo.TryGetValue(column, out var info))
                    continue;
                double width = double.IsNaN(column.Width) ? column.ActualWidth : column.Width;
                if (width <= 0 || double.IsNaN(width))
                    continue;
                width = Math.Round(width);
                if (!widths.TryGetValue(info.Column, out var old) || Math.Abs(old - width) >= 0.5)
                {
                    widths[info.Column] = width;
                    changed = true;
                }
            }
            if (!changed)
                return;
            Tab.ColumnWidths = widths;
            _app.SaveSettingsDelayed();
        }

        private void SetColumnVisible(DetailColumn column, bool visible)
        {
            if (column == DetailColumn.Name)
                return;
            var chosen = Tab.EffectiveColumns();
            if (visible && !chosen.Contains(column))
                chosen.Add(column);
            else if (!visible)
                chosen.Remove(column);
            Tab.SetColumns(chosen); // neue Spalte ans Ende, sonst bleibt die eigene Reihenfolge
            BuildDetailColumns();
            _app.SaveSettings();
        }

        private void ResetColumnWidths()
        {
            Tab.ColumnWidths = null;
            BuildDetailColumns();
            _app.SaveSettings();
        }

        /// <summary>Einträge zum Ein-/Ausblenden der Spalten (Block-Menü → Ansicht → Spalten, Rechtsklick auf den Spaltenkopf).</summary>
        private void AddColumnEntries(ItemsControl menu)
        {
            var shown = Tab.EffectiveColumns();
            // gezeigte Spalten in ihrer Reihenfolge, danach die ausgeblendeten
            var ordered = shown.Select(c => DetailColumns.First(i => i.Column == c))
                .Concat(DetailColumns.Where(i => !shown.Contains(i.Column)));
            foreach (var info in ordered)
            {
                bool visible = shown.Contains(info.Column);
                var entry = MenuEntry(info.Title, () => SetColumnVisible(info.Column, !visible), info.Column != DetailColumn.Name);
                entry.IsCheckable = true;
                entry.IsChecked = visible;
                menu.Items.Add(entry);
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Spaltenbreiten zurücksetzen", ResetColumnWidths, Tab.ColumnWidths != null));
            menu.Items.Add(MenuEntry("Reihenfolge zurücksetzen", ResetColumnOrder,
                !shown.SequenceEqual(Tab.DefaultOrderOf(shown))));
            menu.Items.Add(new MenuItem { Header = "Tipp: Spaltenkopf ziehen zum Verschieben", IsEnabled = false });
        }

        /// <summary>Klick auf einen Spaltenkopf sortiert nach dieser Spalte (erneuter Klick dreht die Richtung um).</summary>
        private void DetailsHeader_Click(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is not GridViewColumnHeader { Column: { } column })
                return;
            if (!_columnInfo.TryGetValue(column, out var info))
                return;

            var mode = info.Sort;
            if (Tab.SortBy == mode)
            {
                Tab.SortDescending = !Tab.SortDescending;
            }
            else
            {
                Tab.SortBy = mode;
                Tab.SortDescending = false;
            }
            _app.SaveSettings();
            Refresh();
        }

        // Zuletzt gebaute Ausschnitte – beim reinen Verschieben ändern sie sich nicht
        private (double W, double H, double R) _glassClipKey = (-1, -1, -1);

        /// <summary>
        /// Hält die unscharfe Ebene als fertiges Bild vor: die teure Unschärfe wird nur neu berechnet,
        /// wenn sich der Bildausschnitt ändert – nicht bei jedem Hover über einem Symbol.
        /// </summary>
        private static void SetBlurCache(UIElement element, bool blurred, double dpi)
        {
            if (!blurred)
            {
                element.CacheMode = null;
                return;
            }
            if (element.CacheMode is BitmapCache cache && Math.Abs(cache.RenderAtScale - dpi) < 0.001)
                return;
            element.CacheMode = new BitmapCache(dpi) { SnapsToDevicePixels = true };
        }

        /// <summary>Zeichnet den passenden Ausschnitt des Hintergrundbilds (unscharf) hinter den Block.</summary>
        public void UpdateGlass()
        {
            ScheduleColorUpdate();
            var wallpaper = _app.Wallpaper;
            if (wallpaper?.Image == null || _hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
            {
                GlassHost.Visibility = Visibility.Collapsed;
                return;
            }

            double radius = _appearance.Blur * BlockAppearance.MaxBlurRadius;
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double pad = radius;              // in DIP – damit die Ränder nicht ausfransen
            double padPx = pad * dpi;         // in physischen Pixeln

            bool blurred = radius > 0.5;
            GlassRect.Margin = new Thickness(-pad);
            GlassBlur.Radius = radius;
            GlassRect.Effect = blurred ? GlassBlur : null;
            SetBlurCache(GlassRect, blurred, dpi);
            GlassBrush.ImageSource = wallpaper.Image;
            GlassBrush.Viewbox = wallpaper.ToImageRect(
                rect.Left - padPx, rect.Top - padPx,
                rect.Right - rect.Left + 2 * padPx, rect.Bottom - rect.Top + 2 * padPx);

            double r = _appearance.CornerRadius;
            double w = Math.Max(0, ActualWidth), h = Math.Max(0, ActualHeight);
            if (_glassClipKey != (w, h, r))
            {
                var clip = new RectangleGeometry(new Rect(0, 0, w, h), r, r);
                clip.Freeze();
                GlassHost.Clip = clip;
                _glassClipKey = (w, h, r);
            }
            GlassHost.Visibility = Visibility.Visible;
        }

        public void UpdateTitle()
        {
            string title = Tab.Name;
            if (IsInSubfolder)
            {
                var relative = Path.GetRelativePath(Tab.PortalPath!, _currentFolder!);
                title += " \u203A " + relative.Replace(Path.DirectorySeparatorChar.ToString(), " \u203A ");
            }
            bool editing = TitleEditor.Visibility == Visibility.Visible;
            bool hasTabs = Config.Tabs.Count > 1;
            TitleText.Text = title;
            TitleText.ToolTip = Tab.IsPortal && !IsPrivate ? _currentFolder : null;
            TitleText.Visibility = !hasTabs && !editing ? Visibility.Visible : Visibility.Collapsed;
            bool showBar = editing || IsTitleBarShown;
            TitleRow.Height = new GridLength(showBar ? 30 : 14);
            TitleBar.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
            MoveGrip.Visibility = showBar ? Visibility.Collapsed : Visibility.Visible;
            // Gesperrt: Der Griff verspricht kein Verschieben mehr (Doppelklick und Rechtsklick darauf gehen weiter)
            MoveGrip.Cursor = IsLocked ? null : Cursors.SizeAll;
            MoveGrip.Child.Visibility = IsLocked ? Visibility.Hidden : Visibility.Visible;
            // Ohne Titelleiste nutzt ein Widget die ganze Höhe – seine freie Fläche verschiebt den Block ohnehin.
            // Eine Notiz hat keine freie Fläche, sie lässt den Griff oben frei.
            bool wholeBlock = !showBar && Tab.Widget != WidgetKinds.Note;
            Grid.SetRow(WidgetHost, wholeBlock ? 0 : 2);
            Grid.SetRowSpan(WidgetHost, wholeBlock ? 3 : 1);
            TabStrip.Visibility = hasTabs && !editing ? Visibility.Visible : Visibility.Collapsed;
            if (hasTabs)
                RebuildTabStrip(title);
            else
                TabStrip.Children.Clear();
            BackButton.Visibility = IsInSubfolder ? Visibility.Visible : Visibility.Collapsed;
            OpenFolderButton.Visibility = Tab.IsPortal ? Visibility.Visible : Visibility.Collapsed;
        }

        // =====================================================================
        //  Tabs
        // =====================================================================

        /// <summary>Baut die Reiter in der Titelleiste neu auf (nur bei mehr als einem Tab).</summary>
        private void RebuildTabStrip(string activeTitle)
        {
            TabStrip.Children.Clear();
            for (int i = 0; i < Config.Tabs.Count; i++)
            {
                var tab = Config.Tabs[i];
                bool active = i == Config.ActiveTab;
                var text = new TextBlock
                {
                    Text = active ? activeTitle : tab.Name,
                    FontSize = TitleText.FontSize,
                    FontWeight = FontWeights.Normal,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                text.SetResourceReference(EffectProperty, "ItemTextEffect");

                // Aktiver Tab: schmaler Strich in der Akzentfarbe (wie in Windows 11)
                var content = new Grid();
                content.Children.Add(text);
                if (active)
                {
                    var marker = new Border
                    {
                        Width = 16,
                        Height = 3,
                        CornerRadius = new CornerRadius(1.5),
                        VerticalAlignment = VerticalAlignment.Bottom,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, 1),
                        IsHitTestVisible = false
                    };
                    marker.SetResourceReference(Border.BackgroundProperty, "AccentLine");
                    content.Children.Add(marker);
                }

                var header = new Border
                {
                    Style = (Style)FindResource("TabHeader"),
                    Tag = active ? "active" : null,
                    DataContext = tab,
                    Child = content,
                    ToolTip = tab.IsPortal && !IsPrivate ? $"{tab.Name}\n{tab.PortalPath}" : tab.Name
                };
                int index = i;
                // Klick wechselt den Tab; die Titelleiste darunter verschiebt den Block wie gewohnt
                header.MouseLeftButtonDown += (_, _) => ActivateTab(index);
                // Dateien über einen Reiter ziehen öffnet diesen Tab – dann einfach im Block loslassen
                header.DragEnter += (_, _) => ActivateTab(index);
                TabStrip.Children.Add(header);
            }
        }

        /// <summary>Zeigt einen anderen Tab an.</summary>
        public void ActivateTab(int index)
        {
            if (index < 0 || index >= Config.Tabs.Count || index == Config.ActiveTab)
                return;
            RememberFolder();
            Config.ActiveTab = index;
            ShowActiveTab();
            _app.SaveSettingsDelayed();
        }

        /// <summary>Fügt einen Tab hinzu und zeigt ihn an.</summary>
        public void AddTab(BlockTab tab)
        {
            RememberFolder();
            Config.Tabs.Add(tab);
            Config.ActiveTab = Config.Tabs.Count - 1;
            ShowActiveTab();
            _app.SaveSettings();
        }

        /// <summary>Verschiebt den aktiven Tab um eine Stelle nach links (-1) oder rechts (+1).</summary>
        private void MoveTab(int delta)
        {
            int from = Config.ActiveTab;
            int to = from + delta;
            if (to < 0 || to >= Config.Tabs.Count)
                return;
            (Config.Tabs[from], Config.Tabs[to]) = (Config.Tabs[to], Config.Tabs[from]);
            Config.ActiveTab = to;
            UpdateTitle();
            _app.SaveSettings();
        }

        /// <summary>Tabs wurden von außen geändert (entfernt, gelöst, zusammengeführt).</summary>
        public void OnTabsChanged()
        {
            Config.EnsureTabs();
            ShowActiveTab();
        }

        private void RememberFolder()
        {
            if (Tab.IsPortal && _currentFolder != null)
                _tabFolders[Tab.Id] = _currentFolder;
        }

        private void ShowActiveTab()
        {
            var tab = Tab;
            _currentFolder = null;
            if (tab.IsPortal)
            {
                _currentFolder = _tabFolders.TryGetValue(tab.Id, out var folder)
                                 && FileOps.IsSubPathOf(folder, tab.PortalPath!)
                                 && FolderProbe.Exists(folder, Dispatcher, ScheduleRefresh) != false
                    ? folder
                    : tab.PortalPath;
            }
            else
            {
                StopWatching();
                _retryTimer.Stop();
            }

            CloseSearch(focusList: false);
            ItemsList.UnselectAll();
            _scrollToTop = true;
            ApplySizes();
            ApplyView();
            UpdateTitle();
            Refresh();
        }

        // =====================================================================
        //  Inhalt laden und überwachen
        // =====================================================================

        public void ScheduleRefresh()
        {
            if (_released)
                return;
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }

        public void Refresh() => Refresh(onlyIfChanged: false);

        /// <summary>F5 bzw. Menü → Aktualisieren: Inhalt neu lesen und einen hängenden Mauszustand zurücksetzen.</summary>
        private void RefreshAndReset()
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                EndMove(commit: true);
                EndLasso();
                if (Mouse.Captured is DependencyObject held && IsInThisWindow(held))
                    Mouse.Capture(null);
                _pressedItem = null;
                _deferSelection = false;
                Mouse.Synchronize();
            }
            Refresh();
        }

        /// <param name="onlyIfChanged">
        /// Bei Änderungsmeldungen: Liste und Symbole nur neu aufbauen, wenn sich der Inhalt wirklich
        /// geändert hat (Ordner melden z. B. jede Schreibzugriff auf eine Datei).
        /// </param>
        private void Refresh(bool onlyIfChanged)
        {
            if (_released || Tab.IsWidget)
                return; // geschlossen bzw. zeigt keine Dateien
            List<BlockItem> list;
            string emptyText;
            bool complete = true;
            if (Tab.IsPortal)
            {
                // Unterordner verschwunden? -> zurück zum Ordner des Blocks
                if (IsInSubfolder && FolderProbe.Exists(_currentFolder!, Dispatcher, ScheduleRefresh) == false)
                {
                    _currentFolder = Tab.PortalPath;
                    UpdateTitle();
                }

                // Netzlaufwerke werden im Hintergrund geprüft – ein ausgeschaltetes NAS darf Blockx nicht anhalten
                bool? reachable = FolderProbe.Exists(_currentFolder!, Dispatcher, ScheduleRefresh);
                bool exists = false;
                complete = false;
                list = reachable == true ? ReadFolder(_currentFolder!, out exists, out complete) : new List<BlockItem>();
                emptyText = exists ? "Dieser Ordner ist leer"
                    : reachable == null ? "Ordner wird geöffnet …"
                    : $"Ordner nicht gefunden:\n{_currentFolder}";
                UpdateWatcher(exists);
            }
            else
            {
                list = ReadDesktopItems();
                emptyText = "Dateien hierher ziehen";
            }

            var sorted = Tab.SortBy == SortMode.Custom
                ? CustomOrder.Apply(BlockItem.Sort(list, SortMode.Name, false), i => i.Path, Tab.CustomOrder)
                : BlockItem.Sort(list, Tab.SortBy, Tab.SortDescending);
            // Ordner gerade nicht erreichbar (USB-Stick, Netzlaufwerk): die eigene Reihenfolge behalten
            if (complete)
                PruneOrder(list);
            if (onlyIfChanged && !_scrollToTop && _emptyText == emptyText && BlockItem.SameContent(_items, sorted))
                return;

            var selected = new HashSet<string>(ItemsList.SelectedItems.Cast<BlockItem>().Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
            var scrollViewer = FindChild<ScrollViewer>(ItemsList);
            double offset = _scrollToTop ? 0 : scrollViewer?.VerticalOffset ?? 0;
            if (_scrollToTop)
            {
                _scrollToTop = false;
                scrollViewer?.ScrollToHome();
            }

            _items.Clear();
            foreach (var item in sorted)
                _items.Add(item);

            foreach (var item in _items.Where(i => selected.Contains(i.Path)))
                ItemsList.SelectedItems.Add(item);

            _emptyText = emptyText;
            UpdateEmptyState();
            UpdateSortIndicators();

            if (scrollViewer != null && offset > 0)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => scrollViewer.ScrollToVerticalOffset(offset));

            LoadIcons();
        }

        private List<BlockItem> ReadDesktopItems()
        {
            var list = new List<BlockItem>();
            foreach (var path in Tab.Items)
            {
                try
                {
                    if (ShellItems.IsVirtual(path))
                    {
                        if (ShellItems.IsShownOnDesktop(path))
                            list.Add(BlockItem.FromShellItem(path));
                    }
                    else if (Directory.Exists(path))
                        list.Add(BlockItem.From(new DirectoryInfo(path)));
                    else if (File.Exists(path))
                        list.Add(BlockItem.From(new FileInfo(path)));
                }
                catch (Exception ex)
                {
                    Log.Error($"Datei konnte nicht gelesen werden: {path}", ex);
                }
            }
            return list;
        }

        /// <summary>Liest einen Ordner wie der Explorer (ohne versteckte und Systemdateien).</summary>
        /// <param name="complete">false, wenn das Lesen mittendrin gescheitert ist.</param>
        private static List<BlockItem> ReadFolder(string folder, out bool exists, out bool complete)
        {
            var list = new List<BlockItem>();
            exists = false;
            complete = false;
            try
            {
                var dir = new DirectoryInfo(folder);
                if (!dir.Exists)
                    return list;
                exists = true;

                var options = new EnumerationOptions
                {
                    AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                    IgnoreInaccessible = true
                };
                foreach (var info in dir.EnumerateFileSystemInfos("*", options))
                    list.Add(BlockItem.From(info));
                complete = true;
            }
            catch (Exception ex)
            {
                Log.Error($"Ordner konnte nicht gelesen werden: {folder}", ex);
            }
            return list;
        }

        // =====================================================================
        //  Ordner-Block: Ordner überwachen und darin navigieren
        // =====================================================================

        private void UpdateWatcher(bool folderExists)
        {
            if (!folderExists)
            {
                StopWatching();
                _retryTimer.Start();
                return;
            }
            _retryTimer.Stop();

            if (_watcher != null && FileOps.IsSamePath(_watcher.Path, _currentFolder))
                return;

            StopWatching();
            try
            {
                var watcher = new FileSystemWatcher(_currentFolder!)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
                                   | NotifyFilters.Size | NotifyFilters.Attributes
                };
                watcher.Created += OnFolderChanged;
                watcher.Deleted += OnFolderChanged;
                watcher.Changed += OnFolderChanged;
                watcher.Renamed += OnFolderChanged;
                watcher.Renamed += (_, e) => Dispatcher.InvokeAsync(() => RenameInOrder(e.OldFullPath, e.FullPath));
                watcher.Error += (_, _) => Dispatcher.InvokeAsync(() =>
                {
                    StopWatching();
                    ScheduleRefresh();
                });
                watcher.EnableRaisingEvents = true;
                _watcher = watcher;
            }
            catch (Exception ex)
            {
                // z. B. Netzlaufwerk ohne Änderungsmeldungen -> regelmäßig neu einlesen
                if (!_watcherErrorLogged)
                {
                    _watcherErrorLogged = true;
                    Log.Error($"Ordner kann nicht überwacht werden: {_currentFolder}", ex);
                }
                _retryTimer.Start();
            }
        }

        private void OnFolderChanged(object sender, FileSystemEventArgs e) => Dispatcher.InvokeAsync(ScheduleRefresh);

        private void StopWatching()
        {
            if (_watcher == null)
                return;
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }

        /// <summary>Leerzustand: leerer Block bzw. Ordner – oder bei der Suche „keine Treffer“.</summary>
        private void UpdateEmptyState()
        {
            int shown = ItemsList.Items.Count; // gefilterte Ansicht
            if (SearchFiltering && _items.Count > 0)
            {
                EmptyHint.Text = $"Keine Treffer für „{SearchBox.Text.Trim()}“";
                EmptyGlyph.Text = "\uE721";
                EmptyTip.Visibility = Visibility.Collapsed;
                SearchCount.Text = $"{shown} von {_items.Count}";
            }
            else
            {
                EmptyHint.Text = _emptyText;
                bool dropHere = !Tab.IsPortal;
                EmptyGlyph.Text = dropHere ? "\uE896"                              // Pfeil in die Ablage
                    : _emptyText.StartsWith("Ordner nicht gefunden") ? "\uE7BA"     // Warnung
                    : _emptyText.StartsWith("Ordner wird") ? "\uE895"              // Laden
                    : "\uE8B7";                                                    // leerer Ordner
                EmptyTip.Visibility = dropHere ? Visibility.Visible : Visibility.Collapsed;
                SearchCount.Text = SearchFiltering ? $"{shown} von {_items.Count}" : "";
            }
            EmptyState.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // =====================================================================
        //  Suche im Block (Strg+F)
        // =====================================================================

        /// <summary>Ist die Suchleiste offen?</summary>
        private bool SearchActive => SearchBar.Visibility == Visibility.Visible;

        /// <summary>Wird gerade gefiltert (Suchleiste offen und etwas eingegeben)?</summary>
        private bool SearchFiltering => SearchActive && !ItemSearch.IsEmpty(SearchBox.Text);

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            // Strg+F überall im Block, nicht nur in der Dateiliste (z. B. nach Klick auf freie Fläche)
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && TitleEditor.Visibility != Visibility.Visible)
            {
                OpenSearch();
                e.Handled = true;
                return;
            }
            base.OnPreviewKeyDown(e);
        }

        public void OpenSearch()
        {
            if (Tab.IsWidget)
                return;
            SearchBar.Visibility = Visibility.Visible;
            Activate();
            UpdatePrivacy();
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        private void CloseSearch(bool focusList = true)
        {
            if (!SearchActive)
                return;
            SearchBar.Visibility = Visibility.Collapsed;
            SearchBox.Text = ""; // hebt den Filter auf (TextChanged)
            ApplySearchFilter();
            if (focusList)
                ItemsList.Focus();
            SchedulePrivacyUpdate();
        }

        private void ApplySearchFilter()
        {
            var view = CollectionViewSource.GetDefaultView(_items);
            var query = SearchBox.Text;
            SearchPlaceholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (SearchFiltering)
                view.Filter = o => o is BlockItem item && ItemSearch.Matches(item.FileName, query);
            else if (view.Filter != null)
                view.Filter = null;
            // markierte, aber ausgefilterte Dateien nicht versehentlich mit löschen
            foreach (var hidden in ItemsList.SelectedItems.Cast<BlockItem>().Where(i => !ItemsList.Items.Contains(i)).ToList())
                ItemsList.SelectedItems.Remove(hidden);
            if (ItemsList.Items.Count > 0 && SearchFiltering && ItemsList.SelectedItems.Count == 0)
                ItemsList.SelectedIndex = 0;
            UpdateEmptyState();
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplySearchFilter();

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    CloseSearch();
                    break;
                case Key.Enter:
                    var target = ItemsList.SelectedItem as BlockItem
                                 ?? (ItemsList.Items.Count > 0 ? ItemsList.Items[0] as BlockItem : null);
                    if (target != null)
                        OpenItems(new List<BlockItem> { target });
                    break;
                case Key.Down when ItemsList.Items.Count > 0:
                    if (ItemsList.SelectedIndex < 0)
                        ItemsList.SelectedIndex = 0;
                    if (ItemsList.ItemContainerGenerator.ContainerFromIndex(ItemsList.SelectedIndex) is ListBoxItem container)
                        container.Focus();
                    else
                        ItemsList.Focus();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        private void SearchClose_Click(object sender, RoutedEventArgs e) => CloseSearch();

        private void NavigateTo(string folder)
        {
            if (!Tab.IsPortal || !Directory.Exists(folder))
                return;
            ItemsList.UnselectAll();
            CloseSearch(focusList: false);
            _currentFolder = folder;
            _scrollToTop = true;
            UpdateTitle();
            Refresh();
        }

        private void NavigateUp()
        {
            if (!IsInSubfolder)
                return;
            var previous = _currentFolder!;
            var parent = Path.GetDirectoryName(previous.TrimEnd(Path.DirectorySeparatorChar));
            if (parent == null || !FileOps.IsSubPathOf(parent, Tab.PortalPath!))
                parent = Tab.PortalPath!;
            NavigateTo(parent);

            // den Ordner markieren, aus dem man kommt
            var cameFrom = _items.FirstOrDefault(i => FileOps.IsSamePath(i.Path, previous));
            if (cameFrom != null)
            {
                ItemsList.SelectedItem = cameFrom;
                ItemsList.ScrollIntoView(cameFrom);
            }
        }

        /// <summary>Der Ordner des Blocks wurde geändert: von vorn anfangen.</summary>
        public void ResetPortal()
        {
            _tabFolders.Remove(Tab.Id);
            _currentFolder = Tab.PortalPath;
            _watcherErrorLogged = false;
            StopWatching();
            ItemsList.UnselectAll();
            _scrollToTop = true;
            UpdateTitle();
            Refresh();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e) => NavigateUp();

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder();

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            SchedulePrivacyUpdate(); // zurück in der offenen Suche: Dateien wieder zeigen
        }

        /// <summary>
        /// Klick auf den Desktop, in einen anderen Block oder in ein anderes Fenster: Auswahl aufheben –
        /// wie bei den Desktop-Symbolen. Nicht, solange ein Menü dieses Blocks offen ist oder gezogen wird.
        /// </summary>
        protected override void OnDeactivated(EventArgs e)
        {
            base.OnDeactivated(e);
            SchedulePrivacyUpdate(); // offene Suche zählt nur, solange der Block aktiv ist
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (IsActive || _menuOpen || _isDraggingOut || _lassoPending)
                    return;
                ItemsList.UnselectAll();
            });
        }

        /// <summary>Lädt die Symbole nach und nach, damit das Fenster sofort erscheint.</summary>
        private void LoadIcons()
        {
            int generation = ++_iconGeneration;
            foreach (var item in _items.ToList())
            {
                // Schon geladen (Aktualisieren, Tab-Wechsel): sofort zeigen, damit nichts kurz verschwindet
                if (ShellIcons.TryGetLoaded(item.Path, item.Modified, out var loaded))
                {
                    item.Icon = loaded;
                    continue;
                }
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    if (generation == _iconGeneration)
                        item.Icon = ShellIcons.Get(item.Path, item.Modified);
                });
            }
        }

        // =====================================================================
        //  Titelleiste: verschieben und umbenennen
        // =====================================================================

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (TitleEditor.Visibility == Visibility.Visible)
                return;

            if (e.ClickCount == 2)
            {
                BeginRename();
                return;
            }

            BeginMove();
            e.Handled = true;
        }

        public void BeginRename()
        {
            if (Tab.IsWidget && _note == null)
                return;
            TitleEditor.Text = Tab.Name;
            TitleEditor.Visibility = Visibility.Visible;
            UpdateTitle(); // blendet die Titelleiste zum Umbenennen ein, Titel und Reiter aus
            Activate();
            TitleEditor.Focus();
            TitleEditor.SelectAll();
        }

        private void EndRename(bool commit)
        {
            if (TitleEditor.Visibility != Visibility.Visible)
                return;
            TitleEditor.Visibility = Visibility.Collapsed;

            var newName = TitleEditor.Text.Trim();
            if (commit && newName.Length > 0 && newName != Tab.Name)
                _app.RenameBlock(this, newName);
            else
                UpdateTitle();
        }

        private void TitleEditor_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                EndRename(true);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                EndRename(false);
                e.Handled = true;
            }
        }

        private void TitleEditor_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => EndRename(true);

        // =====================================================================
        //  Dateien hineinziehen
        // =====================================================================

        /// <summary>Eigenes Format beim Ziehen aus einem Block – enthält auch Systemsymbole (Papierkorb …).</summary>
        private const string BlockxItemsFormat = "Blockx.Items";

        private IDataObject? _draggedData;
        private string[]? _draggedPaths;

        /// <summary>
        /// Was gezogen wird: aus einem Block alle Elemente, vom Desktop auch Systemsymbole wie den
        /// Papierkorb (die Windows nicht als Datei übergibt), sonst die Dateien.
        /// Das Ergebnis gilt für den ganzen Ziehvorgang (DragOver kommt bei jeder Mausbewegung).
        /// </summary>
        private string[]? DraggedPaths(IDataObject data)
        {
            if (ReferenceEquals(data, _draggedData))
                return _draggedPaths;
            string[]? paths = null;
            try
            {
                if (data.GetDataPresent(BlockxItemsFormat) && data.GetData(BlockxItemsFormat) is string[] own && own.Length > 0)
                {
                    paths = own;
                }
                else
                {
                    var shell = ShellItems.PathsFromShellIdList(data);
                    if (shell != null && shell.Any(ShellItems.IsVirtual))
                        paths = shell.ToArray();
                    else if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                        paths = files;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Gezogene Elemente konnten nicht gelesen werden", ex);
            }
            _draggedData = data;
            _draggedPaths = paths;
            return paths;
        }

        /// <summary>Der Papierkorb im Block, über dem gerade gezogen wird (Dateien darauf werden gelöscht).</summary>
        private static ListBoxItem? RecycleBinUnder(DragEventArgs e)
        {
            var container = FindParent<ListBoxItem>(e.OriginalSource as DependencyObject);
            return container?.DataContext is BlockItem item && ShellItems.IsRecycleBin(item.Path) ? container : null;
        }

        /// <summary>
        /// Der Ordner im Block, in den die gezogenen Dateien beim Loslassen kämen. Lässt sich zugleich umsortieren,
        /// zählt nur die Mitte des Ordners – an seinen Rändern bleibt die Einfügestelle davor oder dahinter.
        /// </summary>
        private ListBoxItem? FolderUnder(DragEventArgs e, string[] files)
        {
            var container = FindParent<ListBoxItem>(e.OriginalSource as DependencyObject);
            if (container?.DataContext is not BlockItem { IsDirectory: true, IsVirtual: false } folder
                || files.Any(ShellItems.IsVirtual)                               // Systemsymbole sind keine Dateien
                || files.Any(f => FileOps.IsSubPathOf(folder.Path, f)))          // der Ordner selbst oder einer darüber
                return null;
            if (CanReorder && (IsMovingWithinBlock || Tab.SortBy == SortMode.Custom))
            {
                var point = e.GetPosition(container);
                bool middle = Tab.View == ViewMode.List
                    ? CustomOrder.IsOnto(point.Y, container.ActualHeight)
                    : CustomOrder.IsOnto(point.X, container.ActualWidth);
                if (!middle)
                    return null;
            }
            return container;
        }

        private ListBoxItem? _dropTarget;

        private void SetDropTarget(ListBoxItem? container)
        {
            if (ReferenceEquals(_dropTarget, container))
                return;
            if (_dropTarget != null)
                _dropTarget.Tag = null;
            _dropTarget = container;
            if (container != null)
                container.Tag = "DropTarget";
        }

        private DragDropEffects GetDropEffect(DragEventArgs e)
        {
            if (Tab.IsWidget)
                return DragDropEffects.None;
            var files = DraggedPaths(e.Data);
            if (files == null || files.Length == 0)
                return DragDropEffects.None;

            // Auf den Papierkorb im Block: Dateien löschen – auch aus diesem Block
            if (RecycleBinUnder(e) != null)
                return files.Any(f => !ShellItems.IsVirtual(f)) && e.AllowedEffects.HasFlag(DragDropEffects.Move)
                    ? DragDropEffects.Move
                    : DragDropEffects.None;

            // Auf einen Ordner im Block: hinein verschieben oder kopieren wie im Explorer
            if (FolderUnder(e, files)?.DataContext is BlockItem folder)
                return GetFolderDropEffect(e, files, folder.Path);

            // Nicht in den Tab zurück, aus dem gerade gezogen wird (ein anderer Tab desselben Blocks geht)
            // Innerhalb desselben Tabs: umsortieren (in „Symbole“ und „Liste“)
            if (IsMovingWithinBlock)
                return CanReorder && e.AllowedEffects.HasFlag(DragDropEffects.Move) ? DragDropEffects.Move : DragDropEffects.None;
            if (Tab.IsPortal)
            {
                // Systemsymbole lassen sich nicht in einen Ordner kopieren
                if (files.Any(ShellItems.IsVirtual))
                    return DragDropEffects.None;
                return GetFolderDropEffect(e, files, _currentFolder);
            }
            if (files.All(f => Tab.Items.Contains(f, StringComparer.OrdinalIgnoreCase)))
                return DragDropEffects.None;

            // Dateien vom Desktop werden nur zugeordnet, nicht verschoben.
            // Der Papierkorb erlaubt beim Ziehen oft nur „Verknüpfen“ – auch das reicht zum Zuordnen.
            if (files.All(DesktopFiles.IsOnDesktop))
            {
                if (e.AllowedEffects.HasFlag(DragDropEffects.Move))
                    return DragDropEffects.Move;
                if (e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                    return DragDropEffects.Copy;
                return e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : DragDropEffects.None;
            }

            bool copy = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
            if (copy && e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Move))
                return DragDropEffects.Move;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            return DragDropEffects.None;
        }

        /// <summary>
        /// Ordner-Block oder Ordner im Block: wie im Explorer – auf demselben Laufwerk verschieben, sonst kopieren.
        /// Strg = kopieren, Umschalt = verschieben.
        /// </summary>
        private static DragDropEffects GetFolderDropEffect(DragEventArgs e, string[] files, string? folder)
        {
            if (folder == null || !Directory.Exists(folder))
                return DragDropEffects.None;

            var sources = files.Select(f => f.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).ToList();
            if (sources.All(f => FileOps.IsSamePath(Path.GetDirectoryName(f), folder)))
                return DragDropEffects.None; // liegt schon hier
            if (sources.Any(f => FileOps.IsSubPathOf(folder, f) && Directory.Exists(f))) // Pfadvergleich zuerst, der ist schnell
                return DragDropEffects.None; // Ordner in sich selbst

            bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
            bool shift = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0;
            string? targetRoot = Path.GetPathRoot(folder);
            bool sameDrive = sources.All(f => string.Equals(Path.GetPathRoot(f), targetRoot, StringComparison.OrdinalIgnoreCase));
            bool copy = ctrl || (!shift && !sameDrive);

            if (copy && e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Move))
                return DragDropEffects.Move;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            return DragDropEffects.None;
        }

        /// <summary>Wird gerade ein Element dieses Tabs innerhalb des Blocks gezogen?</summary>
        private bool IsMovingWithinBlock => _isDraggingOut && Config.ActiveTab == _dragSourceTab;

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = GetDropEffect(e);
            // Papierkorb oder Ordner, auf dem die Dateien landen würden (statt im Block)
            var target = e.Effects == DragDropEffects.None || DraggedPaths(e.Data) is not { } files
                ? null
                : RecycleBinUnder(e) ?? FolderUnder(e, files);
            SetDropTarget(target);
            DropHighlight.Visibility = e.Effects == DragDropEffects.None || target != null || IsMovingWithinBlock
                ? Visibility.Collapsed
                : Visibility.Visible;
            // Einfügemarke: beim Umsortieren und beim Hineinziehen in einen Block mit eigener Reihenfolge
            bool marker = e.Effects != DragDropEffects.None && target == null && CanReorder
                          && (IsMovingWithinBlock || Tab.SortBy == SortMode.Custom);
            ShowInsertMarker(marker ? InsertionAt(e.GetPosition(ItemsList))?.Marker : null);
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            DropHighlight.Visibility = Visibility.Collapsed;
            InsertMarker.Visibility = Visibility.Collapsed;
            SetDropTarget(null);
            var effect = GetDropEffect(e);
            bool onRecycleBin = RecycleBinUnder(e) != null;
            var files = DraggedPaths(e.Data);
            var folder = files == null ? null : (FolderUnder(e, files)?.DataContext as BlockItem)?.Path;
            _draggedData = null;
            _draggedPaths = null;
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (effect == DragDropEffects.None || files == null)
                return;

            if (onRecycleBin)
            {
                // Wie auf dem Desktop: in den Papierkorb (Windows fragt ggf. nach)
                var real = files.Where(f => !ShellItems.IsVirtual(f)).ToList();
                Dispatcher.BeginInvoke(() =>
                {
                    FileOps.Recycle(real);
                    ScheduleRefresh();
                });
                return;
            }

            if (folder != null)
            {
                bool copyInto = effect == DragDropEffects.Copy;
                Dispatcher.BeginInvoke(() =>
                {
                    // Bei gleichem Namen fragt Windows nach
                    FileOps.TransferInto(files, folder, copyInto);
                    ScheduleRefresh();
                });
                return;
            }

            int? insertAt = CanReorder ? InsertionAt(e.GetPosition(ItemsList))?.Index : null;
            if (IsMovingWithinBlock)
            {
                // Im Block umsortiert
                if (insertAt is int index)
                    ReorderSelected(index);
                return;
            }

            // Wir melden der Quelle „nichts passiert“ (Effects = None), damit z. B. der Desktop
            // die Datei nicht selbst verschiebt. Die eigentliche Arbeit folgt nach dem Drag-Vorgang.
            bool copy = effect == DragDropEffects.Copy;
            Dispatcher.BeginInvoke(() => AcceptFiles(files, copy, insertAt));
        }

        /// <summary>
        /// Dateien, die schon auf dem Desktop liegen, werden nur dem Block zugeordnet.
        /// Dateien aus anderen Ordnern werden zuerst auf den Desktop verschoben (Strg = kopiert).
        /// </summary>
        private void AcceptFiles(string[] files, bool copy, int? insertAt = null)
        {
            if (Tab.IsPortal)
            {
                // Ordner-Block: Dateien landen im angezeigten Ordner
                if (_currentFolder != null)
                {
                    var real = files.Where(f => !ShellItems.IsVirtual(f)).ToList();
                    var folder = _currentFolder;
                    // schon im Ordner (nur an eine andere Stelle gezogen) oder wirklich hineinübertragen
                    var placed = real.Where(f => FileOps.IsSamePath(Path.GetDirectoryName(f.TrimEnd(Path.DirectorySeparatorChar)), folder)).ToList();
                    placed.AddRange(FileOps.TransferInto(real, folder, copy));
                    InsertDropped(placed, insertAt);
                }
                ScheduleRefresh();
                return;
            }

            // Systemsymbole nur, wenn sie wirklich auf dem Desktop liegen (nicht z. B. aus dem Navigationsbereich)
            var onDesktopView = files.Any(ShellItems.IsVirtual) ? DesktopFolderView.VirtualItemNames() : null;
            files = files.Where(f => !ShellItems.IsVirtual(f) || onDesktopView == null || onDesktopView.Contains(f)).ToArray();

            var onDesktop = files.Where(DesktopFiles.IsOnDesktop).ToList();
            var external = files.Where(f => !DesktopFiles.IsOnDesktop(f)).ToList();
            var toAssign = new List<string>(onDesktop);

            if (external.Count > 0)
            {
                // nur, was wirklich auf den Desktop kam – nicht eine gleichnamige Datei, die der Nutzer behalten hat
                toAssign.AddRange(FileOps.TransferInto(external, DesktopFiles.UserDesktop, copy));
            }
            InsertDropped(toAssign, insertAt);
            _app.Assign(toAssign, this);
        }

        // =====================================================================
        //  Elemente anklicken, öffnen und herausziehen
        // =====================================================================

        private void ItemsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStart = e.GetPosition(this);
            _pressedItem = ItemFromSource(e.OriginalSource);
            _deferSelection = false;

            if (_pressedItem == null)
            {
                // Klick auf freie Fläche (nicht auf die Scrollleiste): Auswahl aufheben und
                // beim Ziehen ein Auswahlrechteck aufspannen. Verschoben wird der Block oben am Rand.
                var source = e.OriginalSource as DependencyObject;
                if (FindParent<ScrollBar>(source) == null && FindParent<GridViewColumnHeader>(source) == null)
                {
                    if (e.ClickCount == 1)
                    {
                        e.Handled = true;
                        BeginLasso(e);
                    }
                    else if (Keyboard.Modifiers == ModifierKeys.None)
                    {
                        ItemsList.UnselectAll();
                    }
                }
                return;
            }

            // Bei Mehrfachauswahl: Auswahl erst beim Loslassen ändern, damit man alle zusammen ziehen kann
            if (e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None
                && ItemsList.SelectedItems.Count > 1 && ItemsList.SelectedItems.Contains(_pressedItem))
            {
                _deferSelection = true;
                e.Handled = true;
                ItemsList.Focus();
            }
        }

        private void ItemsList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_lassoPending)
            {
                ContinueLasso();
                return;
            }
            if (_pressedItem == null || e.LeftButton != MouseButtonState.Pressed)
                return;

            var pos = e.GetPosition(this);
            if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            var pressed = _pressedItem;
            _pressedItem = null;
            _deferSelection = false;

            if (!ItemsList.SelectedItems.Contains(pressed))
            {
                ItemsList.SelectedItems.Clear();
                ItemsList.SelectedItems.Add(pressed);
            }

            var paths = ItemsList.SelectedItems.Cast<BlockItem>().Select(i => i.Path).ToArray();
            var data = new DataObject();
            var files = paths.Where(p => !ShellItems.IsVirtual(p)).ToArray();
            if (files.Length > 0)
                data.SetData(DataFormats.FileDrop, files);
            data.SetData(BlockxItemsFormat, paths); // samt Papierkorb & Co. – für andere Blöcke

            _dragCancelled = false;
            _isDraggingOut = true;
            _dragSourceTab = Config.ActiveTab;
            try
            {
                DragDrop.DoDragDrop(ItemsList, data, DragDropEffects.Move | DragDropEffects.Copy | DragDropEffects.Link);

                // Auf den freien Desktop gezogen? -> aus dem Block nehmen und dort ablegen
                // (bei Ordner-Blöcken verschiebt/kopiert der Desktop die Dateien selbst)
                if (!_dragCancelled && !Tab.IsPortal
                    && NativeMethods.GetCursorPos(out var cursor)
                    && DesktopHook.IsDesktopWindow(NativeMethods.WindowFromPoint(cursor)))
                {
                    var spacing = DesktopFolderView.GetSpacing();
                    cursor.X -= spacing.X / 2;
                    cursor.Y -= spacing.Y / 4;
                    _app.Unassign(paths.Where(DesktopFiles.Exists).ToList(), cursor);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Ziehen fehlgeschlagen", ex);
            }
            finally
            {
                _isDraggingOut = false;
                _dragSourceTab = -1;
                // WPF verliert nach Ziehen mitunter den Mauszustand – sonst kein Hover und kein Ziehen mehr
                if (Mouse.Captured is DependencyObject held && IsInThisWindow(held))
                    Mouse.Capture(null);
                Mouse.Synchronize();
                SchedulePrivacyUpdate();
            }
            ScheduleRefresh();
        }

        private void ItemsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_lassoPending)
            {
                EndLasso();
                e.Handled = true;
                return;
            }
            if (_deferSelection && _pressedItem != null)
            {
                ItemsList.SelectedItems.Clear();
                ItemsList.SelectedItems.Add(_pressedItem);
            }
            _deferSelection = false;
            _pressedItem = null;
        }

        // =====================================================================
        //  Auswahlrechteck (wie im Explorer)
        // =====================================================================

        private bool _lassoPending;             // Maustaste auf freier Fläche gedrückt
        private bool _lassoActive;              // Rechteck wird gezogen
        private Point _lassoOrigin;             // Startpunkt im Inhalt (samt Scrollposition)
        private ModifierKeys _lassoModifiers;   // Strg = umkehren, Umschalt = hinzufügen
        private HashSet<BlockItem> _lassoBase = new();
        private ScrollViewer? _lassoScroll;
        private DispatcherTimer? _lassoScrollTimer;

        private Vector LassoScrollOffset =>
            _lassoScroll == null ? default : new Vector(_lassoScroll.HorizontalOffset, _lassoScroll.VerticalOffset);

        private void BeginLasso(MouseButtonEventArgs e)
        {
            _lassoScroll = FindChild<ScrollViewer>(ItemsList);
            _lassoModifiers = Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift);
            _lassoBase = _lassoModifiers == ModifierKeys.None
                ? new HashSet<BlockItem>()
                : new HashSet<BlockItem>(ItemsList.SelectedItems.Cast<BlockItem>());
            if (_lassoModifiers == ModifierKeys.None)
                ItemsList.UnselectAll();

            _lassoOrigin = e.GetPosition(ItemsList) + LassoScrollOffset;
            _lassoPending = true;
            _lassoActive = false;
            ItemsList.Focus();
            ItemsList.CaptureMouse();
        }

        private void ContinueLasso()
        {
            if (!_lassoPending)
                return;
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                EndLasso();
                return;
            }
            if (NativeMethods.GetKeyState(NativeMethods.VK_ESCAPE) < 0)
            {
                // Esc: alte Auswahl zurück
                ApplyLassoSelection(Rect.Empty);
                EndLasso();
                return;
            }

            var pos = Mouse.GetPosition(ItemsList);
            var origin = _lassoOrigin - LassoScrollOffset;
            if (!_lassoActive)
            {
                if (Math.Abs(pos.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(pos.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance)
                    return;
                _lassoActive = true;
                SelectionBox.Visibility = Visibility.Visible;
                if (_lassoScrollTimer == null)
                {
                    _lassoScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                    _lassoScrollTimer.Tick += (_, _) => AutoScrollLasso();
                }
                _lassoScrollTimer.Start();
            }

            var rect = new Rect(origin, pos);
            Canvas.SetLeft(SelectionBox, rect.X);
            Canvas.SetTop(SelectionBox, rect.Y);
            SelectionBox.Width = rect.Width;
            SelectionBox.Height = rect.Height;
            ApplyLassoSelection(rect);
        }

        /// <summary>Markiert alle Elemente, die das Rechteck berührt (Rect.Empty = nur die alte Auswahl).</summary>
        private void ApplyLassoSelection(Rect rect)
        {
            bool toggle = (_lassoModifiers & ModifierKeys.Control) != 0;
            foreach (var item in _items)
            {
                if (ItemsList.ItemContainerGenerator.ContainerFromItem(item) is not ListViewItem container || !container.IsVisible)
                    continue;
                bool hit = !rect.IsEmpty
                           && container.TransformToAncestor(ItemsList).TransformBounds(new Rect(container.RenderSize)).IntersectsWith(rect);
                bool before = _lassoBase.Contains(item);
                bool select = toggle ? before != hit : before || hit;
                if (container.IsSelected != select)
                    container.IsSelected = select;
            }
        }

        /// <summary>Maus über oder unter dem Block: beim Ziehen mitscrollen.</summary>
        private void AutoScrollLasso()
        {
            if (!_lassoActive || _lassoScroll == null)
                return;
            const double edge = 12;
            double y = Mouse.GetPosition(ItemsList).Y;
            double delta = 0;
            if (y < edge)
                delta = -Math.Min(40, (edge - y) / 2 + 4);
            else if (y > ItemsList.ActualHeight - edge)
                delta = Math.Min(40, (y - ItemsList.ActualHeight + edge) / 2 + 4);
            if (delta == 0)
                return;

            double before = _lassoScroll.VerticalOffset;
            _lassoScroll.ScrollToVerticalOffset(before + delta);
            _lassoScroll.UpdateLayout();
            if (Math.Abs(_lassoScroll.VerticalOffset - before) > 0.1)
                ContinueLasso();
        }

        private void EndLasso()
        {
            if (!_lassoPending)
                return;
            _lassoPending = false;
            _lassoActive = false;
            _lassoScrollTimer?.Stop();
            _lassoBase = new HashSet<BlockItem>();
            SelectionBox.Visibility = Visibility.Collapsed;
            if (ItemsList.IsMouseCaptured)
                ItemsList.ReleaseMouseCapture();
        }

        private void ItemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;
            // Doppelklick auf den Spaltenrand passt die Breite an -> danach merken
            if (FindParent<GridViewColumnHeader>(e.OriginalSource as DependencyObject) != null)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, SaveColumnWidths);
                return;
            }
            var item = ItemFromSource(e.OriginalSource);
            if (item != null)
            {
                OpenItems(new List<BlockItem> { item });
                e.Handled = true;
            }
        }

        private void ItemsList_KeyDown(object sender, KeyEventArgs e)
        {
            var selected = SelectedItems();
            if ((e.Key == Key.Back || (e.Key == Key.System && e.SystemKey == Key.Left)) && IsInSubfolder)
            {
                NavigateUp();
                e.Handled = true;
                return;
            }
            switch (e.Key)
            {
                case Key.Enter when selected.Count > 0:
                    OpenItems(selected);
                    break;
                case Key.Delete when selected.Count > 0:
                    RecycleItems(selected);
                    break;
                case Key.F2 when selected.Count == 1 && !selected[0].IsVirtual:
                    RenameItem(selected[0]);
                    break;
                case Key.C when Keyboard.Modifiers == ModifierKeys.Control && selected.Count > 0:
                    CopyItems(selected, cut: false);
                    break;
                case Key.X when Keyboard.Modifiers == ModifierKeys.Control && selected.Count > 0:
                    CopyItems(selected, cut: true);
                    break;
                case Key.V when Keyboard.Modifiers == ModifierKeys.Control:
                    PasteItems();
                    break;
                case Key.F5:
                    RefreshAndReset();
                    break;
                case Key.A when Keyboard.Modifiers == ModifierKeys.Control:
                    ItemsList.SelectAll();
                    break;
                case Key.Escape when SearchActive:
                    CloseSearch();
                    break;
                case Key.Escape when ClipboardFiles.AnyCut:
                    ClipboardFiles.CancelCut();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        private List<BlockItem> SelectedItems() => ItemsList.SelectedItems.Cast<BlockItem>().ToList();

        /// <summary>Im Ordner-Block öffnet ein einzelner Ordner sich im Block selbst, sonst wie gewohnt.</summary>
        private void OpenItems(List<BlockItem> items)
        {
            if (Tab.IsPortal && items.Count == 1 && items[0].IsDirectory && !items[0].IsVirtual)
                NavigateTo(items[0].Path);
            else
                items.ForEach(Open);
        }

        private void Open(BlockItem item)
        {
            if (item.IsVirtual)
            {
                // Papierkorb, Dieser PC …: über die Shell öffnen
                if (!ShellItems.Invoke(item.Path, null, _hwnd))
                    Dialogs.Show(null, $"„{item.DisplayName}“ konnte nicht geöffnet werden.", "Blockx",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(item.Path)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(item.Path) ?? ""
                })?.Dispose();
            }
            catch (Exception ex)
            {
                Dialogs.Show(null, $"„{item.DisplayName}“ konnte nicht geöffnet werden.\n\n{ex.Message}", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static void ShowInExplorer(BlockItem item)
        {
            try
            {
                Process.Start("explorer.exe", $"/select,\"{item.Path}\"")?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("Explorer konnte nicht geöffnet werden", ex);
            }
        }

        private void RenameItem(BlockItem item)
        {
            int nameLength = item.IsDirectory ? item.FileName.Length : Path.GetFileNameWithoutExtension(item.FileName).Length;
            var newName = InputDialog.Ask("Umbenennen", "Neuer Name:", item.FileName, nameLength);
            if (newName == null || newName == item.FileName)
                return;
            try
            {
                ShellIcons.Forget(item.Path);
                FileOps.Rename(item.Path, newName);
            }
            catch (Exception ex)
            {
                Dialogs.Show(null, $"Umbenennen nicht möglich.\n\n{ex.Message}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            ScheduleRefresh();
        }

        /// <summary>Nimmt Dateien aus dem Block; ihre Symbole erscheinen rechts neben dem Block auf dem Desktop.</summary>
        private void RemoveFromBlock(IReadOnlyCollection<BlockItem> items)
        {
            NativeMethods.POINT? place = null;
            if (NativeMethods.GetWindowRect(_hwnd, out var rect))
                place = new NativeMethods.POINT { X = rect.Right + 16, Y = rect.Top };
            _app.Unassign(items.Select(i => i.Path).ToList(), place);
        }

        private void RecycleItems(IReadOnlyCollection<BlockItem> items)
        {
            // Systemsymbole lassen sich nicht löschen
            var paths = items.Where(i => !i.IsVirtual).Select(i => i.Path).ToList();
            if (paths.Count == 0)
                return;
            FileOps.Recycle(paths);
            ScheduleRefresh();
        }

        /// <summary>Legt die Dateien in die Zwischenablage – zum Einfügen in Blöcken, im Explorer oder in anderen Programmen.</summary>
        private static void CopyItems(IReadOnlyCollection<BlockItem> items, bool cut)
        {
            var paths = items.Where(i => !i.IsVirtual).Select(i => i.Path).ToArray(); // Systemsymbole sind keine Dateien
            if (paths.Length == 0)
                return;
            try
            {
                ClipboardFiles.Put(paths, cut);
            }
            catch (Exception ex)
            {
                ShowClipboardError(ex);
            }
        }

        private static void ShowClipboardError(Exception ex)
        {
            Log.Error("Zwischenablage nicht verfügbar", ex);
            Dialogs.Show(null, $"Die Zwischenablage ist gerade nicht verfügbar.\n\n{ex.Message}", "Blockx",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>
        /// Fügt Dateien aus der Zwischenablage ein: ausgeschnittene kommen in diesen Block, von kopierten entsteht
        /// eine Kopie (im angezeigten Ordner bzw. auf dem Desktop).
        /// </summary>
        private void PasteItems()
        {
            string[] files;
            bool cut;
            uint sequence;
            try
            {
                files = ClipboardFiles.Read(out cut, out sequence);
            }
            catch (Exception ex)
            {
                ShowClipboardError(ex);
                return;
            }
            var folder = Tab.IsPortal ? _currentFolder : DesktopFiles.UserDesktop;
            if (files.Length == 0 || Tab.IsWidget || folder == null || !Directory.Exists(folder))
                return;
            if (files.Any(f => FileOps.IsSubPathOf(folder, f)))
            {
                Dialogs.Show(null, "Ein Ordner lässt sich nicht in sich selbst einfügen.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (cut)
            {
                AcceptFiles(files, copy: false);
                // Alles angekommen: Ausschneiden ist erledigt. Abgebrochenes bleibt in der Zwischenablage.
                if (files.All(f => !DesktopFiles.Exists(f)
                                   || (Tab.IsPortal ? FileOps.IsSamePath(Path.GetDirectoryName(f), folder) : DesktopFiles.IsOnDesktop(f))))
                    ClipboardFiles.Clear(sequence);
                return;
            }

            var placed = FileOps.TransferInto(files, folder, copy: true, duplicate: true);
            InsertDropped(placed, null);
            if (Tab.IsPortal)
                ScheduleRefresh();
            else
                _app.Assign(placed, this);
        }

        /// <summary>Untermenü „Neu“: Ordner und die Dateitypen, die auch der Explorer anbietet.</summary>
        private MenuItem NewMenu()
        {
            var root = new MenuItem { Header = "Neu", IsEnabled = !Tab.IsPortal || _currentFolder != null };
            void Add(string title, string glyph, Action action)
            {
                var entry = MenuEntry(title.Replace("_", "__"), action); // ein einzelner Unterstrich wäre eine Tastenmarke
                entry.Icon = MenuIcons.Glyph(glyph);
                root.Items.Add(entry);
            }

            Add("Ordner", "\uE8B7", () => CreateNew("Neuer Ordner", null));
            root.Items.Add(new Separator());
            foreach (var (type, title) in NewFiles.Types().Select(t => (t, BlockItem.GetTypeName(t.Extension)))
                         .OrderBy(t => t.Item2, StringComparer.CurrentCultureIgnoreCase))
            {
                string name = type.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) ? "Neues Textdokument" : $"Neu - {title}";
                Add(title, "\uE8A5", () => CreateNew(FileOps.SanitizeFileName(name), type));
            }
            return root;
        }

        /// <summary>
        /// Fragt nach dem Namen und legt einen Ordner (type = null) oder eine Datei an: im angezeigten Ordner bzw. auf
        /// dem Desktop, dann gleich diesem Block zugeordnet.
        /// </summary>
        private void CreateNew(string name, NewFileType? type)
        {
            var folder = Tab.IsPortal ? _currentFolder : DesktopFiles.UserDesktop;
            if (folder == null)
                return;
            string extension = type?.Extension ?? "";
            var suggestion = NewFiles.FreeName(name, extension, n => Path.Exists(Path.Combine(folder, n)));
            var chosen = InputDialog.Ask(type == null ? "Neuer Ordner" : "Neue Datei", "Name:", suggestion, suggestion.Length - extension.Length);
            if (chosen == null)
                return;
            // Windows lässt Punkte und Leerzeichen am Ende weg – der gemerkte Pfad muss dazu passen
            chosen = type == null ? chosen.TrimEnd('.', ' ') : NewFiles.WithExtension(chosen, extension, NewFiles.IsKnownExtension);
            try
            {
                if (chosen.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new IOException("Diese Zeichen sind in Namen nicht erlaubt: \\ / : * ? \" < > |");
                if (!Directory.Exists(folder))
                    throw new IOException($"Der Ordner wurde nicht gefunden:\n{folder}");
                var path = Path.Combine(folder, chosen);
                NewFiles.Create(path, type);
                InsertDropped(new[] { path }, null);
                if (Tab.IsPortal)
                    ScheduleRefresh();
                else
                    _app.Assign(new[] { path }, this);
            }
            catch (Exception ex)
            {
                Log.Error($"Neu anlegen fehlgeschlagen: {chosen}", ex);
                Dialogs.Show(null, $"Anlegen nicht möglich.\n\n{ex.Message}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void UpdateCutMarks()
        {
            foreach (var item in _items)
                item.IsCut = ClipboardFiles.IsCut(item.Path);
        }

        private async void ShareItems(IReadOnlyCollection<BlockItem> items)
        {
            var paths = items.Where(i => !i.IsVirtual).Select(i => i.Path).ToList();
            if (paths.Count == 0)
                return;
            if (await WindowsShare.ShowAsync(paths, _hwnd) is { } problem)
                Dialogs.Show(null, $"Teilen ist nicht möglich.\n\n{problem}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        /// <summary>Zeigt den Windows-Dialog „Öffnen mit“ – in einem eigenen Thread, damit die Blöcke nicht darauf warten.</summary>
        private void OpenWith(BlockItem item)
        {
            string path = item.Path;
            var thread = new System.Threading.Thread(() =>
            {
                string? error = null;
                try
                {
                    var info = new NativeMethods.OPENASINFO
                    {
                        pcszFile = path,
                        oaifInFlags = NativeMethods.OAIF_ALLOW_REGISTRATION | NativeMethods.OAIF_EXEC
                    };
                    int hr = NativeMethods.SHOpenWithDialog(IntPtr.Zero, ref info);
                    if (hr < 0 && hr != NativeMethods.HRESULT_CANCELLED)
                        error = Marshal.GetExceptionForHR(hr)?.Message ?? $"0x{hr:X8}";
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                if (error == null)
                    return;
                Log.Error($"„Öffnen mit“ fehlgeschlagen: {path}: {error}");
                Dispatcher.BeginInvoke(() => Dialogs.Show(null, $"„Öffnen mit“ hat nicht funktioniert.\n\n{error}", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning));
            }) { IsBackground = true, Name = "Blockx Öffnen mit" };
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        }

        private void ShowProperties(BlockItem item)
        {
            if (item.IsVirtual)
                ShellItems.Invoke(item.Path, "properties", _hwnd);
            else
                NativeMethods.SHObjectProperties(_hwnd, NativeMethods.SHOP_FILEPATH, item.Path, null);
        }

        // =====================================================================
        //  Kontextmenüs
        // =====================================================================

        private void OnRightClick(object sender, MouseButtonEventArgs e)
        {
            if (FindParent<TextBox>(e.OriginalSource as DependencyObject) != null)
                return; // Umbenennen-Feld hat sein eigenes Menü

            if (Tab.IsWidget)
            {
                ShowMenu(BuildWidgetMenu());
                e.Handled = true;
                return;
            }

            var tabHeader = TabFromSource(e.OriginalSource);
            if (tabHeader != null)
            {
                ActivateTab(Config.Tabs.IndexOf(tabHeader));
                ShowMenu(BuildTabMenu());
                e.Handled = true;
                return;
            }

            // Rechtsklick auf einen Spaltenkopf: Spalten auswählen (wie im Explorer)
            if (Tab.View == ViewMode.Details && FindParent<GridViewColumnHeader>(e.OriginalSource as DependencyObject) != null)
            {
                var columnsMenu = new ContextMenu();
                AddColumnEntries(columnsMenu);
                ShowMenu(columnsMenu);
                e.Handled = true;
                return;
            }

            var item = ItemFromSource(e.OriginalSource);
            if (item != null)
            {
                if (!ItemsList.SelectedItems.Contains(item))
                {
                    ItemsList.SelectedItems.Clear();
                    ItemsList.SelectedItems.Add(item);
                }
                ShowMenu(BuildItemMenu());
            }
            else
            {
                ShowMenu(BuildBlockMenu());
            }
            e.Handled = true;
        }

        private void ShowMenu(ContextMenu menu)
        {
            _menuOpen = true;
            menu.Closed += (_, _) =>
            {
                _menuOpen = false;
                SchedulePrivacyUpdate();
            };
            MenuIcons.Apply(menu);
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        private ContextMenu BuildItemMenu()
        {
            var selected = SelectedItems();
            var first = selected[0];
            var menu = new ContextMenu();

            var open = MenuEntry("Öffnen", () => OpenItems(selected));
            open.FontWeight = FontWeights.Bold;
            menu.Items.Add(open);
            bool singleFolder = selected.Count == 1 && first.IsDirectory && !first.IsVirtual;
            bool anyFile = selected.Any(i => !i.IsVirtual);
            if (selected.Count == 1 && !first.IsVirtual && !first.IsDirectory)
            {
                bool possible = FileClipboard.CanOpenWith(first.Extension);
                var openWith = MenuEntry("Öffnen mit…", () => OpenWith(first), possible);
                if (!possible)
                {
                    openWith.ToolTip = "Für Programme und Verknüpfungen nicht möglich.";
                    ToolTipService.SetShowOnDisabled(openWith, true);
                }
                menu.Items.Add(openWith);
            }
            if (Tab.IsPortal && singleFolder)
                menu.Items.Add(MenuEntry("In neuem Fenster öffnen", () => Open(first)));
            if (!first.IsVirtual)
                menu.Items.Add(MenuEntry("Im Explorer anzeigen", () => ShowInExplorer(first)));
            if (singleFolder)
                menu.Items.Add(MenuEntry("Als Ordner-Block anzeigen", () => _app.CreatePortal(first.Path)));
            if (selected.Count == 1 && ShellItems.IsRecycleBin(first.Path))
            {
                menu.Items.Add(MenuEntry("Papierkorb leeren", () =>
                {
                    ShellItems.EmptyRecycleBin(_hwnd);
                    _app.CheckRecycleBin();
                }, ShellItems.RecycleBinIsEmpty() != true));
            }
            menu.Items.Add(new Separator());
            if (anyFile)
            {
                menu.Items.Add(MenuEntry("Ausschneiden", () => CopyItems(selected, cut: true), true, "Strg+X"));
                menu.Items.Add(MenuEntry("Kopieren", () => CopyItems(selected, cut: false), true, "Strg+C"));
                menu.Items.Add(MenuEntry("Umbenennen", () => RenameItem(first), selected.Count == 1 && !first.IsVirtual, "F2"));
                bool filesOnly = selected.All(i => i.IsVirtual || !i.IsDirectory);
                bool shareable = selected.All(i => i.IsVirtual || FileClipboard.CanShare(i.Extension));
                var share = MenuEntry("Teilen…", () => ShareItems(selected), filesOnly && shareable);
                share.ToolTip = !filesOnly ? "Ordner lassen sich in Windows nicht teilen."
                    : !shareable ? "Verknüpfungen lassen sich in Windows nicht teilen, nur die Datei selbst."
                    : "Teilen-Fenster von Windows, z. B. für Link zu Windows.";
                ToolTipService.SetShowOnDisabled(share, true);
                menu.Items.Add(share);
                var delete = MenuEntry("Löschen", () => RecycleItems(selected), true, "Entf");
                delete.ToolTip = "Kommt in den Papierkorb.";
                menu.Items.Add(delete);
                menu.Items.Add(new Separator());
            }
            if (!Tab.IsPortal)
                menu.Items.Add(MenuEntry("Aus Block entfernen (auf den Desktop legen)", () => RemoveFromBlock(selected)));
            menu.Items.Add(MenuEntry("Eigenschaften", () => ShowProperties(first), selected.Count == 1));
            return menu;
        }

        /// <summary>
        /// Menü auf der freien Fläche und der Titelleiste. Oben steht, was man im Block oft braucht; alles, was den
        /// Block selbst einrichtet, liegt gesammelt unter „Dieser Block“.
        /// </summary>
        private ContextMenu BuildBlockMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(NewMenu());
            menu.Items.Add(MenuEntry("Einfügen", PasteItems, ClipboardFiles.HasFiles(), "Strg+V"));
            menu.Items.Add(new Separator());

            menu.Items.Add(ViewMenu());
            menu.Items.Add(SortMenu());
            if (_items.Count > 0)
                menu.Items.Add(MenuEntry("Suchen…", OpenSearch, true, "Strg+F"));
            menu.Items.Add(new Separator());

            if (IsInSubfolder)
                menu.Items.Add(MenuEntry("Zurück", NavigateUp, true, "Rücktaste"));
            var explorer = MenuEntry("Im Explorer öffnen", OpenFolder);
            explorer.ToolTip = Tab.IsPortal ? "Öffnet den Ordner dieses Blocks." : "Öffnet den Desktop-Ordner, in dem die Dateien liegen.";
            menu.Items.Add(explorer);
            menu.Items.Add(new Separator());

            menu.Items.Add(ThisBlockMenu());
            var create = new MenuItem { Header = "Neuer Block" };
            create.Items.Add(MenuEntry("Leerer Block…", _app.CreateBlockInteractive));
            create.Items.Add(MenuEntry("Ordner-Block…", _app.CreatePortalInteractive));
            create.Items.Add(MenuEntry("Widget-Block…", _app.CreateWidgetInteractive));
            menu.Items.Add(create);
            menu.Items.Add(MenuEntry("Einstellungen…", _app.OpenSettings));
            return menu;
        }

        /// <summary>„Dieser Block“: Name, Sperre, Tabs, automatisch einsortieren und entfernen.</summary>
        private MenuItem ThisBlockMenu()
        {
            var root = new MenuItem { Header = "Dieser Block" };
            root.Items.Add(MenuEntry(Config.Tabs.Count > 1 ? "Tab umbenennen" : "Block umbenennen", BeginRename));
            root.Items.Add(LockEntry());
            var tabs = new MenuItem { Header = "Tabs" };
            AddTabEntries(tabs.Items);
            root.Items.Add(tabs);
            root.Items.Add(new Separator());

            if (Tab.IsPortal)
            {
                root.Items.Add(MenuEntry("Anderen Ordner wählen…", () => _app.ChangePortalFolder(this)));
            }
            else
            {
                // Ordner-Blöcke zeigen ihren Ordner, dorthin lässt sich nichts einsortieren
                var tab = Tab;
                bool isTarget = _app.IsNewItemsTarget(tab);
                var newItems = MenuEntry("Neue Desktop-Dateien hierher einsortieren", () => _app.SetNewItemsTarget(isTarget ? null : tab));
                newItems.IsCheckable = true;
                newItems.IsChecked = isTarget;
                newItems.ToolTip = "Dateien, die neu auf dem Desktop landen (Downloads, Screenshots, neue Verknüpfungen), kommen automatisch in diesen Block.";
                root.Items.Add(newItems);
                root.Items.Add(TypeRulesMenu(tab));
            }
            root.Items.Add(new Separator());
            root.Items.Add(MenuEntry(Tab.IsPortal ? "Ordner-Block entfernen…" : "Block entfernen…", () => _app.DeleteBlock(this)));
            return root;
        }

        /// <summary>„Ansicht“: Darstellung, Größe, Spalten, Titelleiste und Privatmodus an einer Stelle.</summary>
        private MenuItem ViewMenu()
        {
            var view = new MenuItem { Header = "Ansicht" };
            view.Items.Add(ViewEntry("Symbole", ViewMode.Icons));
            view.Items.Add(ViewEntry("Liste", ViewMode.List));
            view.Items.Add(ViewEntry("Details", ViewMode.Details));
            view.Items.Add(new Separator());

            var size = new MenuItem { Header = "Symbolgröße" };
            size.Items.Add(SizeEntry("Wie im Design", IconSizeChoice.Default));
            size.Items.Add(new Separator());
            size.Items.Add(SizeEntry("Klein", IconSizeChoice.Small));
            size.Items.Add(SizeEntry("Mittel", IconSizeChoice.Medium));
            size.Items.Add(SizeEntry("Groß", IconSizeChoice.Large));
            size.Items.Add(SizeEntry("Sehr groß", IconSizeChoice.ExtraLarge));
            size.Items.Add(new Separator());
            size.Items.Add(new MenuItem { Header = "Tipp: Strg + Mausrad", IsEnabled = false });
            view.Items.Add(size);

            // Nur, wo es sie gibt
            if (Tab.View == ViewMode.Details)
            {
                var header = MenuEntry("Kopfzeile anzeigen", () => SetDetailsHeader(!Tab.ShowDetailsHeader));
                header.IsCheckable = true;
                header.IsChecked = Tab.ShowDetailsHeader;
                view.Items.Add(header);
                var columnsEntry = new MenuItem { Header = "Spalten" };
                AddColumnEntries(columnsEntry);
                view.Items.Add(columnsEntry);
            }
            view.Items.Add(new Separator());

            var titleBar = new MenuItem { Header = "Titelleiste" };
            titleBar.Items.Add(TitleBarEntry(_appearance.ShowTitleBar ? "Wie in den Einstellungen (an)" : "Wie in den Einstellungen (aus)", TitleBarMode.Default));
            titleBar.Items.Add(TitleBarEntry("Anzeigen", TitleBarMode.Show));
            titleBar.Items.Add(TitleBarEntry("Ausblenden", TitleBarMode.Hide));
            if (Config.Tabs.Count > 1)
            {
                titleBar.Items.Add(new Separator());
                titleBar.Items.Add(new MenuItem { Header = "Blöcke mit Tabs zeigen die Titelleiste immer", IsEnabled = false });
            }
            view.Items.Add(titleBar);

            var privacy = new MenuItem { Header = "Privatmodus" };
            privacy.Items.Add(PrivacyEntry(_app.Settings.PrivacyMode ? "Wie in den Einstellungen (an)" : "Wie in den Einstellungen (aus)", PrivacySetting.Default));
            privacy.Items.Add(PrivacyEntry("An – Dateien erst beim Darüberfahren zeigen", PrivacySetting.On));
            privacy.Items.Add(PrivacyEntry("Aus", PrivacySetting.Off));
            view.Items.Add(privacy);
            view.Items.Add(new Separator());
            view.Items.Add(MenuEntry("Aktualisieren", RefreshAndReset, true, "F5"));
            return view;
        }

        private MenuItem SortMenu()
        {
            var sort = new MenuItem { Header = "Sortieren nach" };
            sort.Items.Add(SortEntry("Name", SortMode.Name));
            sort.Items.Add(SortEntry("Typ", SortMode.Type));
            sort.Items.Add(SortEntry("Änderungsdatum", SortMode.Date));
            sort.Items.Add(SortEntry("Größe", SortMode.Size));
            sort.Items.Add(SortEntry("Erstellungsdatum", SortMode.Created));
            sort.Items.Add(SortEntry("Dateierweiterung", SortMode.Extension));
            var custom = SortEntry("Eigene Reihenfolge", SortMode.Custom);
            custom.ToolTip = "Symbole im Block an die gewünschte Stelle ziehen – die anderen rücken nach.";
            sort.Items.Add(custom);
            sort.Items.Add(new Separator());
            sort.Items.Add(DirectionEntry("Aufsteigend", false));
            sort.Items.Add(DirectionEntry("Absteigend", true));
            return sort;
        }

        /// <summary>Menü beim Rechtsklick auf einen Tab-Reiter.</summary>
        private ContextMenu BuildTabMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(MenuEntry("Tab umbenennen", BeginRename));
            menu.Items.Add(new Separator());
            AddTabEntries(menu.Items);
            return menu;
        }

        private void AddTabEntries(ItemCollection items)
        {
            items.Add(MenuEntry("Neuer Tab…", () => _app.AddTabInteractive(this)));
            items.Add(MenuEntry("Neuer Ordner-Tab…", () => _app.AddPortalTabInteractive(this)));

            if (Config.Tabs.Count > 1)
            {
                items.Add(new Separator());
                items.Add(MenuEntry("Tab nach links", () => MoveTab(-1), Config.ActiveTab > 0));
                items.Add(MenuEntry("Tab nach rechts", () => MoveTab(1), Config.ActiveTab < Config.Tabs.Count - 1));
                items.Add(MenuEntry("Tab als eigenen Block lösen", () => _app.DetachTab(this)));
                items.Add(MenuEntry("Tab entfernen…", () => _app.RemoveTab(this)));
            }

            var others = _app.Blocks.Where(w => w != this && !w.Config.IsWidget).ToList();
            if (others.Count > 0)
            {
                items.Add(new Separator());
                var merge = new MenuItem { Header = "Als Tab in anderen Block einfügen" };
                foreach (var other in others)
                {
                    var target = other;
                    merge.Items.Add(MenuEntry(other.Config.DisplayName, () => _app.MergeInto(this, target)));
                }
                items.Add(merge);
            }
        }

        private MenuItem ViewEntry(string header, ViewMode mode)
        {
            var entry = MenuEntry(header, () => SetView(mode));
            entry.IsCheckable = true;
            entry.IsChecked = Tab.View == mode;
            return entry;
        }

        private MenuItem PrivacyEntry(string header, PrivacySetting setting)
        {
            var entry = MenuEntry(header, () => SetPrivacy(setting));
            entry.IsCheckable = true;
            entry.IsChecked = Config.Privacy == setting;
            return entry;
        }

        private MenuItem TitleBarEntry(string header, TitleBarMode mode)
        {
            var entry = MenuEntry(header, () => SetTitleBarMode(mode));
            entry.IsCheckable = true;
            entry.IsChecked = Config.TitleBar == mode;
            return entry;
        }

        private MenuItem SizeEntry(string header, IconSizeChoice size)
        {
            var entry = MenuEntry(header, () => SetIconSize(size));
            entry.IsCheckable = true;
            entry.IsChecked = Tab.IconSize == size;
            return entry;
        }

        private MenuItem SortEntry(string header, SortMode mode)
        {
            var entry = MenuEntry(header, () =>
            {
                // Eigene Reihenfolge: gespeicherte Ordnung, Neues in der jetzigen Reihenfolge dahinter
                if (mode == SortMode.Custom && Tab.SortBy != SortMode.Custom)
                    SetShownOrder(CustomOrder.Apply(_items.Select(i => i.Path).ToList(), p => p, Tab.CustomOrder));
                Tab.SortBy = mode;
                _app.SaveSettings();
                Refresh();
            });
            entry.IsCheckable = true;
            entry.IsChecked = Tab.SortBy == mode;
            return entry;
        }

        private MenuItem DirectionEntry(string header, bool descending)
        {
            var entry = MenuEntry(header, () =>
            {
                Tab.SortDescending = descending;
                _app.SaveSettings();
                Refresh();
            }, Tab.SortBy != SortMode.Custom);
            entry.IsCheckable = true;
            entry.IsChecked = Tab.SortDescending == descending && Tab.SortBy != SortMode.Custom;
            return entry;
        }

        /// <summary>Untermenü „Dateitypen hierher einsortieren“: Regeln nach Dateityp für neue Desktop-Dateien.</summary>
        private MenuItem TypeRulesMenu(BlockTab tab)
        {
            var menu = new MenuItem { Header = "Dateitypen hierher einsortieren" };
            menu.ToolTip = "Neue Dateien dieses Typs kommen automatisch in diesen Block. Bestehende Block-Inhalte bleiben, wie sie sind.";

            var names = _app.NewItemsTargets().ToDictionary(t => t.Tab.Id, t => t.Name);
            foreach (var (key, name) in FileTypes.Categories)
            {
                if (key == FileTypes.Custom)
                    continue;
                string category = key;
                string? current = _app.TypeRuleTabId(category);
                bool here = current == tab.Id;
                var entry = MenuEntry(name, () => _app.SetTypeRuleTarget(category, here ? null : tab));
                entry.IsCheckable = true;
                entry.IsChecked = here;
                if (!here && current != null && names.TryGetValue(current, out var other))
                    entry.InputGestureText = "jetzt: " + other;
                menu.Items.Add(entry);
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Eigene Endungen…", () => _app.OpenSettings(SettingsPage.General)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Desktop jetzt nach Regeln einsortieren…", _app.SortDesktopByRules));
            return menu;
        }

        private MenuItem LockEntry()
        {
            bool all = _app.Settings.LockAllBlocks;
            var entry = MenuEntry("Position sperren", () => _app.SetLocked(Config.Id, !Config.Locked), !all);
            entry.IsCheckable = true;
            entry.IsChecked = IsLocked;
            entry.ToolTip = all
                ? "Alle Blöcke sind gesperrt. Ändern unter Einstellungen → Allgemein → Anordnen."
                : "Der Block lässt sich dann nicht mehr verschieben. Seine Größe bleibt änderbar.";
            ToolTipService.SetShowOnDisabled(entry, true);
            return entry;
        }

        private static MenuItem MenuEntry(string header, Action action, bool enabled = true, string? gesture = null)
        {
            var entry = new MenuItem { Header = header, IsEnabled = enabled, InputGestureText = gesture ?? "" };
            entry.Click += (_, _) => action();
            return entry;
        }

        /// <summary>Öffnet den angezeigten Ordner (bzw. den Desktop-Ordner) im Explorer.</summary>
        private void OpenFolder()
        {
            var folder = Tab.IsPortal ? _currentFolder ?? Tab.PortalPath! : DesktopFiles.UserDesktop;
            if (Tab.IsPortal && !Directory.Exists(folder))
            {
                Dialogs.Show(null, $"Der Ordner wurde nicht gefunden:\n{folder}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                Process.Start("explorer.exe", $"\"{folder}\"")?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("Explorer konnte nicht geöffnet werden", ex);
            }
        }

        // =====================================================================
        //  Hilfsfunktionen für den visuellen Baum
        // =====================================================================

        /// <summary>Der Tab, dessen Reiter angeklickt wurde (null = kein Reiter).</summary>
        private BlockTab? TabFromSource(object source)
        {
            var node = source as DependencyObject;
            while (node != null && node != TitleBar)
            {
                if (node is Border { DataContext: BlockTab tab } header && header.Parent == TabStrip)
                    return tab;
                node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private static BlockItem? ItemFromSource(object source)
        {
            var container = FindParent<ListBoxItem>(source as DependencyObject);
            return container?.DataContext as BlockItem;
        }

        private static T? FindParent<T>(DependencyObject? node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T match)
                    return match;
                node = node is Visual || node is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                    return match;
                var deeper = FindChild<T>(child);
                if (deeper != null)
                    return deeper;
            }
            return null;
        }
    }
}
