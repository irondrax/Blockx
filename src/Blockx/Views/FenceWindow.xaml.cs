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
    /// </summary>
    public partial class FenceWindow : Window
    {
        private readonly App _app;
        private readonly ObservableCollection<FenceItem> _items = new();
        private readonly DispatcherTimer _refreshTimer;

        private IntPtr _hwnd;
        private FenceAppearance _appearance = new();
        private int _iconGeneration;

        // Drag & Drop aus dem Block heraus
        private Point _dragStart;
        private FenceItem? _pressedItem;
        private bool _deferSelection;
        private bool _isDraggingOut;

        public FenceWindow(App app, FenceConfig config)
        {
            _app = app;
            Config = config;
            InitializeComponent();

            ItemsList.ItemsSource = _items;
            TitleText.Text = config.Name;
            ApplyAppearance(app.Appearance);
            RestorePlacement();

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _refreshTimer.Tick += (_, _) =>
            {
                _refreshTimer.Stop();
                Refresh();
            };

            SourceInitialized += OnSourceInitialized;
            Loaded += (_, _) =>
            {
                Refresh();
                UpdateGlass();
            };
            DpiChanged += (_, _) => UpdateGlass();
            LocationChanged += (_, _) =>
            {
                UpdateGlass();
                SavePlacement();
            };
            SizeChanged += (_, _) =>
            {
                UpdateGlass();
                SavePlacement();
            };
            StateChanged += (_, _) =>
            {
                // Blöcke sollen nie maximiert/minimiert werden (z. B. durch Aero Snap)
                if (WindowState != WindowState.Normal)
                    WindowState = WindowState.Normal;
            };

            DragEnter += OnDragOver;
            DragOver += OnDragOver;
            DragLeave += (_, _) => DropHighlight.Visibility = Visibility.Collapsed;
            Drop += OnDrop;
            PreviewMouseRightButtonUp += OnRightClick;
        }

        public FenceConfig Config { get; }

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

            AttachToDesktop();
            HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
            UpdateGlass();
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

        private void RestorePlacement()
        {
            Width = Math.Max(MinWidth, Config.Width);
            Height = Math.Max(MinHeight, Config.Height);
            Left = Config.Left;
            Top = Config.Top;

            // Liegt der Block außerhalb aller Bildschirme (z. B. Monitor abgesteckt)? -> zurückholen
            double vl = SystemParameters.VirtualScreenLeft;
            double vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth;
            double vb = vt + SystemParameters.VirtualScreenHeight;
            if (Left + 60 > vr || Left + Width - 60 < vl || Top + 30 > vb || Top < vt - 10)
            {
                var work = SystemParameters.WorkArea;
                Left = work.Left + 80;
                Top = work.Top + 80;
            }
        }

        private void SavePlacement()
        {
            if (!IsLoaded || WindowState != WindowState.Normal)
                return;
            Config.Left = Left;
            Config.Top = Top;
            Config.Width = ActualWidth;
            Config.Height = ActualHeight;
            _app.SaveSettingsDelayed();
            _app.ScheduleLayout(); // Desktop-Symbole wandern mit dem Block mit
        }

        /// <summary>Wendet das gemeinsame Design aller Blöcke an.</summary>
        public void ApplyAppearance(FenceAppearance appearance)
        {
            _appearance = appearance.Normalized();
            var a = _appearance;

            // Farbschicht – minimal sichtbar, damit der Block auch bei 0 % noch Mausklicks annimmt
            var color = FenceAppearance.TryParseColor(a.Color) ?? Color.FromRgb(0x1E, 0x1E, 0x1E);
            BackgroundBrush.Color = color;
            BackgroundBrush.Opacity = Math.Max(a.Opacity, 0.02);

            // Ecken
            double r = a.CornerRadius;
            double inner = Math.Max(0, r - 1);
            Frame.CornerRadius = new CornerRadius(r);
            TitleBar.CornerRadius = new CornerRadius(inner, inner, 0, 0);
            DropHighlight.CornerRadius = new CornerRadius(inner);

            // Titelleiste
            TitleBar.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(a.TitleBarOpacity * 200), 0, 0, 0));

            // Lesbare Schriftfarbe je nach Hintergrund
            double luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
            bool darkText = luminance > 0.6 && a.Opacity >= 0.45;
            Foreground = darkText ? new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)) : Brushes.White;
            Resources["ItemTextEffect"] = darkText
                ? null
                : new DropShadowEffect { ShadowDepth = 1, BlurRadius = 3, Opacity = 0.9, Color = Colors.Black };

            // Rahmen
            byte borderAlpha = (byte)Math.Round(a.BorderOpacity * 255);
            Frame.BorderBrush = new SolidColorBrush(darkText
                ? Color.FromArgb(borderAlpha, 0, 0, 0)
                : Color.FromArgb(borderAlpha, 0xFF, 0xFF, 0xFF));
            Frame.BorderThickness = new Thickness(a.BorderOpacity > 0 ? 1 : 0);

            // Symbol- und Schriftgröße
            double lineHeight = Math.Round(a.FontSize * 1.3);
            Resources["IconSize"] = a.IconSize;
            Resources["TileWidth"] = Math.Max(a.IconSize + 38, a.FontSize * 6.5);
            Resources["ItemFontSize"] = a.FontSize;
            Resources["ItemLineHeight"] = lineHeight;
            Resources["ItemTextMaxHeight"] = lineHeight * 2 + 1;
            TitleText.FontSize = a.FontSize + 1;
            TitleEditor.FontSize = a.FontSize + 1;
            EmptyHint.FontSize = a.FontSize;

            UpdateGlass();
        }

        /// <summary>Zeichnet den passenden Ausschnitt des Hintergrundbilds (unscharf) hinter den Block.</summary>
        public void UpdateGlass()
        {
            var wallpaper = _app.Wallpaper;
            if (wallpaper?.Image == null || _hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
            {
                GlassHost.Visibility = Visibility.Collapsed;
                return;
            }

            double radius = _appearance.Blur * FenceAppearance.MaxBlurRadius;
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double pad = radius;              // in DIP – damit die Ränder nicht ausfransen
            double padPx = pad * dpi;         // in physischen Pixeln

            GlassRect.Margin = new Thickness(-pad);
            GlassBlur.Radius = radius;
            GlassRect.Effect = radius > 0.5 ? GlassBlur : null;
            GlassBrush.ImageSource = wallpaper.Image;
            GlassBrush.Viewbox = wallpaper.ToImageRect(
                rect.Left - padPx, rect.Top - padPx,
                rect.Right - rect.Left + 2 * padPx, rect.Bottom - rect.Top + 2 * padPx);

            double r = _appearance.CornerRadius;
            GlassHost.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, ActualWidth), Math.Max(0, ActualHeight)), r, r);
            GlassHost.Visibility = Visibility.Visible;
        }

        public void UpdateTitle() => TitleText.Text = Config.Name;

        // =====================================================================
        //  Inhalt laden und überwachen
        // =====================================================================

        public void ScheduleRefresh()
        {
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }

        public void Refresh()
        {
            var selected = new HashSet<string>(ItemsList.SelectedItems.Cast<FenceItem>().Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
            var scrollViewer = FindChild<ScrollViewer>(ItemsList);
            double offset = scrollViewer?.VerticalOffset ?? 0;

            var list = new List<FenceItem>();
            foreach (var path in Config.Items)
            {
                try
                {
                    if (Directory.Exists(path))
                        list.Add(FenceItem.From(new DirectoryInfo(path)));
                    else if (File.Exists(path))
                        list.Add(FenceItem.From(new FileInfo(path)));
                }
                catch (Exception ex)
                {
                    Log.Error($"Datei konnte nicht gelesen werden: {path}", ex);
                }
            }

            var sorted = FenceItem.Sort(list, Config.SortBy, Config.SortDescending);

            _items.Clear();
            foreach (var item in sorted)
                _items.Add(item);

            foreach (var item in _items.Where(i => selected.Contains(i.Path)))
                ItemsList.SelectedItems.Add(item);

            EmptyHint.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (scrollViewer != null && offset > 0)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => scrollViewer.ScrollToVerticalOffset(offset));

            LoadIcons();
        }

        /// <summary>Lädt die Symbole nach und nach, damit das Fenster sofort erscheint.</summary>
        private void LoadIcons()
        {
            int generation = ++_iconGeneration;
            foreach (var item in _items.ToList())
            {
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

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // Maustaste bereits losgelassen
            }
        }

        public void BeginRename()
        {
            TitleEditor.Text = Config.Name;
            TitleText.Visibility = Visibility.Collapsed;
            TitleEditor.Visibility = Visibility.Visible;
            Activate();
            TitleEditor.Focus();
            TitleEditor.SelectAll();
        }

        private void EndRename(bool commit)
        {
            if (TitleEditor.Visibility != Visibility.Visible)
                return;
            TitleEditor.Visibility = Visibility.Collapsed;
            TitleText.Visibility = Visibility.Visible;

            var newName = TitleEditor.Text.Trim();
            if (commit && newName.Length > 0 && newName != Config.Name)
                _app.RenameFence(this, newName);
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

        private DragDropEffects GetDropEffect(DragEventArgs e)
        {
            if (_isDraggingOut || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return DragDropEffects.None;
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
                return DragDropEffects.None;
            if (files.All(f => Config.Items.Contains(f, StringComparer.OrdinalIgnoreCase)))
                return DragDropEffects.None;

            // Dateien vom Desktop werden nur zugeordnet, nicht verschoben
            if (files.All(DesktopFiles.IsOnDesktop))
                return e.AllowedEffects.HasFlag(DragDropEffects.Move) ? DragDropEffects.Move : DragDropEffects.Copy;

            bool copy = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
            if (copy && e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Move))
                return DragDropEffects.Move;
            if (e.AllowedEffects.HasFlag(DragDropEffects.Copy))
                return DragDropEffects.Copy;
            return DragDropEffects.None;
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = GetDropEffect(e);
            DropHighlight.Visibility = e.Effects == DragDropEffects.None ? Visibility.Collapsed : Visibility.Visible;
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            DropHighlight.Visibility = Visibility.Collapsed;
            var effect = GetDropEffect(e);
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (effect == DragDropEffects.None || e.Data.GetData(DataFormats.FileDrop) is not string[] files)
                return;

            // Wir melden der Quelle „nichts passiert“ (Effects = None), damit z. B. der Desktop
            // die Datei nicht selbst verschiebt. Die eigentliche Arbeit folgt nach dem Drag-Vorgang.
            bool copy = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
            Dispatcher.BeginInvoke(() => AcceptFiles(files, copy));
        }

        /// <summary>
        /// Wie bei Fences: Dateien, die schon auf dem Desktop liegen, werden nur dem Block zugeordnet.
        /// Dateien aus anderen Ordnern werden zuerst auf den Desktop verschoben (Strg = kopiert).
        /// </summary>
        private void AcceptFiles(string[] files, bool copy)
        {
            var onDesktop = files.Where(DesktopFiles.IsOnDesktop).ToList();
            var external = files.Where(f => !DesktopFiles.IsOnDesktop(f)).ToList();
            var toAssign = new List<string>(onDesktop);

            if (external.Count > 0)
            {
                var desktop = DesktopFiles.UserDesktop;
                FileOps.TransferInto(external, desktop, copy);
                foreach (var source in external)
                {
                    var target = Path.Combine(desktop, Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar)));
                    if (DesktopFiles.Exists(target))
                        toAssign.Add(target);
                }
            }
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
                // Klick auf freie Fläche (nicht auf die Scrollleiste) hebt die Auswahl auf
                if (FindParent<ScrollBar>(e.OriginalSource as DependencyObject) == null)
                    ItemsList.UnselectAll();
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

            var paths = ItemsList.SelectedItems.Cast<FenceItem>().Select(i => i.Path).ToArray();
            var data = new DataObject(DataFormats.FileDrop, paths);

            _isDraggingOut = true;
            try
            {
                DragDrop.DoDragDrop(ItemsList, data, DragDropEffects.Move | DragDropEffects.Copy | DragDropEffects.Link);

                // Auf den freien Desktop gezogen? -> aus dem Block nehmen und dort ablegen
                if (NativeMethods.GetCursorPos(out var cursor)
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
            }
            ScheduleRefresh();
        }

        private void ItemsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_deferSelection && _pressedItem != null)
            {
                ItemsList.SelectedItems.Clear();
                ItemsList.SelectedItems.Add(_pressedItem);
            }
            _deferSelection = false;
            _pressedItem = null;
        }

        private void ItemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;
            var item = ItemFromSource(e.OriginalSource);
            if (item != null)
            {
                Open(item);
                e.Handled = true;
            }
        }

        private void ItemsList_KeyDown(object sender, KeyEventArgs e)
        {
            var selected = SelectedItems();
            switch (e.Key)
            {
                case Key.Enter when selected.Count > 0:
                    foreach (var item in selected)
                        Open(item);
                    break;
                case Key.Delete when selected.Count > 0:
                    RecycleItems(selected);
                    break;
                case Key.F2 when selected.Count == 1:
                    RenameItem(selected[0]);
                    break;
                case Key.F5:
                    Refresh();
                    break;
                case Key.A when Keyboard.Modifiers == ModifierKeys.Control:
                    ItemsList.SelectAll();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        private List<FenceItem> SelectedItems() => ItemsList.SelectedItems.Cast<FenceItem>().ToList();

        private void Open(FenceItem item)
        {
            try
            {
                Process.Start(new ProcessStartInfo(item.Path)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(item.Path) ?? ""
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"„{item.DisplayName}“ konnte nicht geöffnet werden.\n\n{ex.Message}", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static void ShowInExplorer(FenceItem item)
        {
            try
            {
                Process.Start("explorer.exe", $"/select,\"{item.Path}\"");
            }
            catch (Exception ex)
            {
                Log.Error("Explorer konnte nicht geöffnet werden", ex);
            }
        }

        private void RenameItem(FenceItem item)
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
                MessageBox.Show($"Umbenennen nicht möglich.\n\n{ex.Message}", "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            ScheduleRefresh();
        }

        /// <summary>Nimmt Dateien aus dem Block; ihre Symbole erscheinen rechts neben dem Block auf dem Desktop.</summary>
        private void RemoveFromFence(IReadOnlyCollection<FenceItem> items)
        {
            NativeMethods.POINT? place = null;
            if (NativeMethods.GetWindowRect(_hwnd, out var rect))
                place = new NativeMethods.POINT { X = rect.Right + 16, Y = rect.Top };
            _app.Unassign(items.Select(i => i.Path).ToList(), place);
        }

        private void RecycleItems(IReadOnlyCollection<FenceItem> items)
        {
            FileOps.Recycle(items.Select(i => i.Path));
            ScheduleRefresh();
        }

        private void ShowProperties(FenceItem item) =>
            NativeMethods.SHObjectProperties(_hwnd, NativeMethods.SHOP_FILEPATH, item.Path, null);

        // =====================================================================
        //  Kontextmenüs
        // =====================================================================

        private void OnRightClick(object sender, MouseButtonEventArgs e)
        {
            if (FindParent<TextBox>(e.OriginalSource as DependencyObject) != null)
                return; // Umbenennen-Feld hat sein eigenes Menü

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
                ShowMenu(BuildFenceMenu());
            }
            e.Handled = true;
        }

        private void ShowMenu(ContextMenu menu)
        {
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        private ContextMenu BuildItemMenu()
        {
            var selected = SelectedItems();
            var first = selected[0];
            var menu = new ContextMenu();

            var open = MenuEntry("Öffnen", () => selected.ForEach(Open));
            open.FontWeight = FontWeights.Bold;
            menu.Items.Add(open);
            menu.Items.Add(MenuEntry("Im Explorer anzeigen", () => ShowInExplorer(first)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Aus Block entfernen (auf den Desktop legen)", () => RemoveFromFence(selected)));
            menu.Items.Add(MenuEntry("Umbenennen", () => RenameItem(first), selected.Count == 1, "F2"));
            menu.Items.Add(MenuEntry("In den Papierkorb", () => RecycleItems(selected), true, "Entf"));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Eigenschaften", () => ShowProperties(first), selected.Count == 1));
            return menu;
        }

        private ContextMenu BuildFenceMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(MenuEntry("Neuer Block…", _app.CreateFenceInteractive));
            menu.Items.Add(new Separator());

            var sort = new MenuItem { Header = "Sortieren nach" };
            sort.Items.Add(SortEntry("Name", SortMode.Name));
            sort.Items.Add(SortEntry("Typ", SortMode.Type));
            sort.Items.Add(SortEntry("Änderungsdatum", SortMode.Date));
            sort.Items.Add(SortEntry("Größe", SortMode.Size));
            sort.Items.Add(new Separator());
            sort.Items.Add(DirectionEntry("Aufsteigend", false));
            sort.Items.Add(DirectionEntry("Absteigend", true));
            menu.Items.Add(sort);

            menu.Items.Add(MenuEntry("Einstellungen und Design…", _app.OpenSettings));
            menu.Items.Add(MenuEntry("Block umbenennen", BeginRename));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Desktop-Ordner im Explorer öffnen", OpenFolder));
            menu.Items.Add(MenuEntry("Aktualisieren", Refresh, true, "F5"));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuEntry("Block entfernen…", () => _app.DeleteFence(this)));
            return menu;
        }

        private MenuItem SortEntry(string header, SortMode mode)
        {
            var entry = MenuEntry(header, () =>
            {
                Config.SortBy = mode;
                _app.SaveSettings();
                Refresh();
            });
            entry.IsCheckable = true;
            entry.IsChecked = Config.SortBy == mode;
            return entry;
        }

        private MenuItem DirectionEntry(string header, bool descending)
        {
            var entry = MenuEntry(header, () =>
            {
                Config.SortDescending = descending;
                _app.SaveSettings();
                Refresh();
            });
            entry.IsCheckable = true;
            entry.IsChecked = Config.SortDescending == descending;
            return entry;
        }

        private static MenuItem MenuEntry(string header, Action action, bool enabled = true, string? gesture = null)
        {
            var entry = new MenuItem { Header = header, IsEnabled = enabled, InputGestureText = gesture ?? "" };
            entry.Click += (_, _) => action();
            return entry;
        }

        private void OpenFolder()
        {
            try
            {
                Process.Start("explorer.exe", $"\"{DesktopFiles.UserDesktop}\"");
            }
            catch (Exception ex)
            {
                Log.Error("Explorer konnte nicht geöffnet werden", ex);
            }
        }

        // =====================================================================
        //  Hilfsfunktionen für den visuellen Baum
        // =====================================================================

        private static FenceItem? ItemFromSource(object source)
        {
            var container = FindParent<ListBoxItem>(source as DependencyObject);
            return container?.DataContext as FenceItem;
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
