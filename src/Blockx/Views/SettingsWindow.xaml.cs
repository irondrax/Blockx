using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blockx.Models;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>
    /// Einstellungsfenster: Design (für alle Blöcke, mit Live-Vorschau) und allgemeine Einstellungen.
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private static readonly string[] PaletteColors =
        {
            "#1E1E1E", "#000000", "#3B3A39", "#605E5C", "#FFFFFF",
            "#0078D4", "#2B579A", "#00B7C3", "#107C10", "#498205",
            "#5C2D91", "#8764B8", "#C239B3", "#E3008C", "#D13438",
            "#CA5010", "#FFB900", "#986F0B", "#8E562E", "#4A5459"
        };

        private readonly App _app;
        private FenceAppearance _current;
        private bool _ready;
        private bool _updateBusy;
        private bool _closeWithoutAsking;
        private readonly CancellationTokenSource _closing = new();

        public SettingsWindow(App app)
        {
            _app = app;
            _current = app.Appearance.Clone();
            InitializeComponent();

            foreach (var hex in PaletteColors)
            {
                var button = new Button
                {
                    Width = 28,
                    Height = 28,
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)),
                    ToolTip = hex,
                    Cursor = Cursors.Hand
                };
                button.Click += (_, _) => HexBox.Text = hex;
                Palette.Children.Add(button);
            }

            VersionText.Text = $"Version {Updater.CurrentVersion.ToString(3)}";

            LoadGeneral();
            // Blöcke/Tabs können sich geändert haben, während das Fenster offen war
            Activated += (_, _) =>
            {
                RefreshNewItemsTarget();
                RefreshRules();
            };
            LoadDesign(_current);

            // Nicht gespeicherte Vorschau verwerfen, wenn das Fenster geschlossen wird
            Closed += (_, _) =>
            {
                _closing.Cancel();
                _app.ApplyAppearanceToAll();
            };
            Closing += (_, e) =>
            {
                if (_updateBusy && Dialogs.Show(this, "Das Update wird gerade heruntergeladen. Abbrechen?", "Blockx",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                // Geändert, aber weder „OK“ noch „Übernehmen“ geklickt -> nachfragen
                if (_closeWithoutAsking || _app.IsShuttingDown || !HasUnsavedChanges())
                    return;
                var answer = Dialogs.Show(this,
                    "Du hast Einstellungen geändert, aber noch nicht übernommen.\n\nSollen die Änderungen übernommen werden?",
                    "Blockx – Einstellungen", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Yes);
                if (answer == MessageBoxResult.Yes)
                    Apply();
                else if (answer != MessageBoxResult.No)
                    e.Cancel = true; // Abbrechen: Fenster bleibt offen
            };

            ShowUpdateState();
        }

        // =====================================================================
        //  Laden
        // =====================================================================

        private void LoadDesign(FenceAppearance appearance)
        {
            _ready = false;
            var a = appearance.Normalized();
            OpacitySlider.Value = Math.Round(a.Opacity * 100);
            BlurSlider.Value = Math.Round(a.Blur * 100);
            TitleSlider.Value = Math.Round(a.TitleBarOpacity * 100);
            TitleBarBox.IsChecked = a.ShowTitleBar;
            AdaptColorBox.IsChecked = a.AdaptColorToWallpaper;
            CornerSlider.Value = a.CornerRadius;
            BorderSlider.Value = Math.Round(a.BorderOpacity * 100);
            IconSlider.Value = a.IconSize;
            FontSlider.Value = a.FontSize;
            HexBox.Text = a.Color;
            _ready = true;
            UpdateFromControls();
        }

        /// <summary>Gespeicherter Autostart-Zustand (null = wird noch abgefragt).</summary>
        private bool? _autostartSaved;

        /// <summary>Fragt die Aufgabenplanung im Hintergrund – das Fenster wartet nicht darauf.</summary>
        private async void LoadAutostart()
        {
            if (_autostartSaved is bool known)
            {
                AutostartBox.IsChecked = known;
                return;
            }
            AutostartBox.IsEnabled = false;
            bool enabled;
            try
            {
                enabled = await Task.Run(() => Autostart.IsEnabled);
            }
            catch (Exception ex)
            {
                Log.Error("Autostart-Zustand konnte nicht gelesen werden", ex);
                enabled = false;
            }
            _autostartSaved = enabled;
            AutostartBox.IsChecked = enabled;
            AutostartBox.IsEnabled = true;
        }

        private void LoadGeneral()
        {
            LoadAutostart();
            DoubleClickBox.IsChecked = _app.Settings.HideOnDesktopDoubleClick;
            SnapBox.IsChecked = _app.Settings.SnapBlocks;
            SnapSizeBox.IsChecked = _app.Settings.SnapSizeToItems;
            PrivacyBox.IsChecked = _app.Settings.PrivacyMode;
            GapSlider.Value = Math.Clamp(_app.Settings.SnapGap, 0, 40);
            UpdateSnapControls();
            ArrangeCombo.SelectedIndex = (int)_app.Settings.ArrangeIconsOnExit;
            AutoUpdateBox.IsChecked = _app.Settings.CheckForUpdates;
            LoadNewItemsTargets();
            LoadRules();
        }

        /// <summary>Füllt die Auswahl für neue Desktop-Dateien: „Nicht einsortieren“ und alle normalen Blöcke/Tabs.</summary>
        private void LoadNewItemsTargets()
        {
            _newItemsLoaded = true;
            NewItemsCombo.Items.Clear();
            NewItemsCombo.Items.Add(new ComboBoxItem { Content = "Nicht einsortieren", Tag = null });
            string? current = _app.NewItemsTab?.Id;
            foreach (var (tab, name) in _app.NewItemsTargets())
            {
                var item = new ComboBoxItem { Content = name, Tag = tab.Id };
                NewItemsCombo.Items.Add(item);
                if (tab.Id == current)
                    NewItemsCombo.SelectedItem = item;
            }
            if (NewItemsCombo.SelectedItem == null)
                NewItemsCombo.SelectedIndex = 0;
            _newItemsLoadedId = SelectedNewItemsTabId;
        }

        private bool _newItemsLoaded;
        private string? _newItemsLoadedId;

        private string? SelectedNewItemsTabId => (NewItemsCombo.SelectedItem as ComboBoxItem)?.Tag as string;

        /// <summary>
        /// Das Ziel wurde über das Kontextmenü eines Blocks geändert oder Blöcke sind dazugekommen:
        /// Auswahl nachziehen – außer der Nutzer hat sie hier gerade selbst geändert.
        /// </summary>
        public void RefreshNewItemsTarget()
        {
            if (_newItemsLoaded && SelectedNewItemsTabId == _newItemsLoadedId)
                LoadNewItemsTargets();
        }

        // ---------------------------------------------------------------------
        //  Regeln nach Dateityp
        // ---------------------------------------------------------------------

        private readonly List<(string Category, ComboBox Target, TextBox? Extensions)> _ruleRows = new();
        private string? _rulesLoaded;

        private static string RulesJson(IEnumerable<TypeRule> rules) => JsonSerializer.Serialize(FileTypes.Normalize(rules));

        /// <summary>Die gespeicherten Regeln, soweit ihr Ziel-Tab noch existiert.</summary>
        private List<TypeRule> SavedRules()
        {
            var ids = _app.NewItemsTargets().Select(t => t.Tab.Id).ToHashSet();
            return FileTypes.Normalize(_app.Settings.TypeRules.Where(r => ids.Contains(r.TabId)));
        }

        /// <summary>Die Regeln, wie sie gerade im Fenster eingestellt sind.</summary>
        private List<TypeRule> ReadRules()
        {
            var rules = new List<TypeRule>();
            foreach (var (category, target, extensions) in _ruleRows)
            {
                if ((target.SelectedItem as ComboBoxItem)?.Tag is string tabId)
                    rules.Add(new TypeRule { Category = category, TabId = tabId, Extensions = extensions?.Text });
            }
            return FileTypes.Normalize(rules);
        }

        private void BuildRuleRows()
        {
            foreach (var (key, name) in FileTypes.Categories)
            {
                TextBox? extensions = null;
                FrameworkElement label;
                if (key == FileTypes.Custom)
                {
                    extensions = new TextBox
                    {
                        Padding = new Thickness(4, 3, 4, 3),
                        VerticalContentAlignment = VerticalAlignment.Center,
                        ToolTip = "Dateiendungen, getrennt durch Semikolon, z. B. .stl; .blend; .gcode"
                    };
                    var panel = new StackPanel();
                    panel.Children.Add(new TextBlock { Text = "Eigene Endungen (z. B. .stl; .blend):", Margin = new Thickness(0, 0, 0, 4) });
                    panel.Children.Add(extensions);
                    label = panel;
                }
                else
                {
                    label = new TextBlock { Text = name + ":", VerticalAlignment = VerticalAlignment.Center };
                }

                var target = new ComboBox { MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
                int row = RulesGrid.RowDefinitions.Count;
                RulesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                label.Margin = new Thickness(0, row == 0 ? 0 : 8, 12, 0);
                target.Margin = new Thickness(0, row == 0 ? 0 : 8, 0, 0);
                Grid.SetRow(label, row);
                Grid.SetRow(target, row);
                Grid.SetColumn(target, 1);
                RulesGrid.Children.Add(label);
                RulesGrid.Children.Add(target);
                _ruleRows.Add((key, target, extensions));
            }
        }

        /// <summary>Füllt die Regeln mit den gespeicherten Werten und den aktuellen Blöcken.</summary>
        private void LoadRules()
        {
            if (_ruleRows.Count == 0)
                BuildRuleRows();

            var saved = SavedRules();
            var targets = _app.NewItemsTargets().ToList();
            foreach (var (category, target, extensions) in _ruleRows)
            {
                var rule = saved.FirstOrDefault(r => r.Category == category);
                target.Items.Clear();
                target.Items.Add(new ComboBoxItem { Content = "Nicht einsortieren", Tag = null });
                foreach (var (tab, name) in targets)
                {
                    var item = new ComboBoxItem { Content = name, Tag = tab.Id };
                    target.Items.Add(item);
                    if (tab.Id == rule?.TabId)
                        target.SelectedItem = item;
                }
                if (target.SelectedItem == null)
                    target.SelectedIndex = 0;
                if (extensions != null)
                    extensions.Text = rule?.Extensions ?? "";
            }
            _rulesLoaded = RulesJson(ReadRules());
        }

        /// <summary>
        /// Regeln wurden über das Block-Menü geändert oder Blöcke sind dazugekommen: nachziehen –
        /// außer der Nutzer hat hier gerade selbst etwas geändert.
        /// </summary>
        public void RefreshRules()
        {
            if (_rulesLoaded != null && RulesJson(ReadRules()) == _rulesLoaded)
                LoadRules();
        }

        // =====================================================================
        //  Änderungen (Live-Vorschau)
        // =====================================================================

        private void AnyValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateFromControls();

        private void HexBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateFromControls();

        private void UpdateFromControls()
        {
            if (!_ready)
                return;

            if (FenceAppearance.TryParseColor(HexBox.Text) is Color color)
                _current.Color = FenceAppearance.ToHex(color);
            Swatch.Background = new SolidColorBrush(FenceAppearance.TryParseColor(_current.Color) ?? Colors.Black);

            _current.Opacity = OpacitySlider.Value / 100.0;
            _current.Blur = BlurSlider.Value / 100.0;
            _current.TitleBarOpacity = TitleSlider.Value / 100.0;
            _current.ShowTitleBar = TitleBarBox.IsChecked == true;
            _current.AdaptColorToWallpaper = AdaptColorBox.IsChecked == true;
            Palette.IsEnabled = !_current.AdaptColorToWallpaper;
            HexRow.IsEnabled = !_current.AdaptColorToWallpaper;
            Palette.Opacity = HexRow.Opacity = _current.AdaptColorToWallpaper ? 0.45 : 1;
            _current.CornerRadius = CornerSlider.Value;
            _current.BorderOpacity = BorderSlider.Value / 100.0;
            _current.IconSize = IconSlider.Value;
            _current.FontSize = FontSlider.Value;

            OpacityValue.Text = $"{OpacitySlider.Value:0} %";
            BlurValue.Text = BlurSlider.Value < 0.5 ? "aus" : $"{BlurSlider.Value:0} %";
            TitleValue.Text = $"{TitleSlider.Value:0} %";
            CornerValue.Text = $"{CornerSlider.Value:0} px";
            BorderValue.Text = BorderSlider.Value < 0.5 ? "aus" : $"{BorderSlider.Value:0} %";
            IconValue.Text = $"{IconSlider.Value:0} px";
            FontValue.Text = $"{FontSlider.Value:0} pt";

            _app.PreviewAppearance(_current);
        }

        private void TitleBarBox_Click(object sender, RoutedEventArgs e) => UpdateFromControls();

        private void AdaptColorBox_Click(object sender, RoutedEventArgs e) => UpdateFromControls();

        private void SnapBox_Click(object sender, RoutedEventArgs e) => UpdateSnapControls();

        private void GapSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSnapControls();

        private void UpdateSnapControls()
        {
            if (GapValue == null || SnapBox == null)
                return; // noch beim Aufbau des Fensters
            GapValue.Text = $"{GapSlider.Value:0} px";
            GapSlider.IsEnabled = SnapBox.IsChecked == true;
        }

        private void ResetDesign_Click(object sender, RoutedEventArgs e)
        {
            _current = new FenceAppearance();
            LoadDesign(_current);
        }

        // =====================================================================
        //  Speichern / Schließen
        // =====================================================================

        private void Apply()
        {
            var settings = _app.Settings;
            settings.Appearance = _current.Normalized();
            settings.HideOnDesktopDoubleClick = DoubleClickBox.IsChecked == true;
            _app.UpdateDesktopHook();
            settings.SnapBlocks = SnapBox.IsChecked == true;
            settings.SnapSizeToItems = SnapSizeBox.IsChecked == true;
            settings.SnapGap = GapSlider.Value;
            _app.SetPrivacyMode(PrivacyBox.IsChecked == true);
            settings.ArrangeIconsOnExit = ArrangeCombo.SelectedIndex switch
            {
                1 => ArrangeOnExit.Always,
                2 => ArrangeOnExit.Never,
                _ => ArrangeOnExit.Ask
            };

            settings.CheckForUpdates = AutoUpdateBox.IsChecked == true;

            var newItemsId = SelectedNewItemsTabId;
            _app.SetNewItemsTarget(_app.NewItemsTargets().Select(t => t.Tab).FirstOrDefault(t => t.Id == newItemsId));
            LoadNewItemsTargets();
            _app.SetTypeRules(ReadRules());
            LoadRules();

            bool autostart = AutostartBox.IsChecked == true;
            if (_autostartSaved is bool saved && saved != autostart)
            {
                _autostartSaved = autostart;
                Task.Run(() => Autostart.SetEnabled(autostart));
            }

            _app.SaveSettings();
            _app.ApplyAppearanceToAll();
        }

        /// <summary>Unterscheiden sich die Eingaben von den gespeicherten Einstellungen?</summary>
        private bool HasUnsavedChanges()
        {
            var settings = _app.Settings;
            string Json(FenceAppearance a) => JsonSerializer.Serialize(a.Normalized(), SettingsStore.Options);
            if (Json(_current) != Json(_app.Appearance))
                return true;

            var arrange = ArrangeCombo.SelectedIndex switch
            {
                1 => ArrangeOnExit.Always,
                2 => ArrangeOnExit.Never,
                _ => ArrangeOnExit.Ask
            };
            return settings.HideOnDesktopDoubleClick != (DoubleClickBox.IsChecked == true)
                || settings.SnapBlocks != (SnapBox.IsChecked == true)
                || settings.SnapSizeToItems != (SnapSizeBox.IsChecked == true)
                || Math.Abs(settings.SnapGap - GapSlider.Value) > 0.01
                || settings.PrivacyMode != (PrivacyBox.IsChecked == true)
                || settings.ArrangeIconsOnExit != arrange
                || settings.CheckForUpdates != (AutoUpdateBox.IsChecked == true)
                || _app.NewItemsTab?.Id != SelectedNewItemsTabId
                || RulesJson(ReadRules()) != RulesJson(SavedRules())
                || (_autostartSaved is bool saved && saved != (AutostartBox.IsChecked == true));
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Apply();
            Close();
        }

        /// <summary>„Abbrechen“ verwirft ausdrücklich – ohne Rückfrage.</summary>
        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            _closeWithoutAsking = true;
            Close();
        }

        private void Apply_Click(object sender, RoutedEventArgs e) => Apply();

        // =====================================================================
        //  Navigation und Sonstiges
        // =====================================================================

        private void Navigation_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DesignPage == null)
                return; // noch während InitializeComponent
            var page = (SettingsPage)Math.Max(0, Navigation.SelectedIndex);
            DesignPage.Visibility = page == SettingsPage.Design ? Visibility.Visible : Visibility.Collapsed;
            GeneralPage.Visibility = page == SettingsPage.General ? Visibility.Visible : Visibility.Collapsed;
            LayoutsPage.Visibility = page == SettingsPage.Layouts ? Visibility.Visible : Visibility.Collapsed;
            if (page == SettingsPage.Layouts)
                RefreshSnapshots();
            UpdatesPage.Visibility = page == SettingsPage.Updates ? Visibility.Visible : Visibility.Collapsed;
            InfoPage.Visibility = page == SettingsPage.Info ? Visibility.Visible : Visibility.Collapsed;
        }

        public void ShowPage(SettingsPage page) => Navigation.SelectedIndex = (int)page;

        // =====================================================================
        //  Layouts (Snapshots)
        // =====================================================================

        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        private void RefreshSnapshots()
        {
            SnapshotList.Children.Clear();
            List<LayoutSnapshot> snapshots;
            try
            {
                snapshots = _app.Snapshots.List();
            }
            catch (Exception ex)
            {
                Log.Error("Snapshots konnten nicht gelesen werden", ex);
                snapshots = new List<LayoutSnapshot>();
            }

            NoSnapshotsText.Visibility = snapshots.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SnapshotSummaryText.Text = snapshots.Count == 0
                ? "Noch kein Snapshot gespeichert."
                : $"{snapshots.Count} Snapshots gespeichert – der letzte vom {snapshots[0].Created.ToString("d. MMMM, HH:mm", German)} Uhr.";

            var monitors = Monitors.GetAll();
            foreach (var snapshot in snapshots)
                SnapshotList.Children.Add(BuildSnapshotCard(snapshot, monitors));
        }

        private Border BuildSnapshotCard(LayoutSnapshot snapshot, List<MonitorInfo> monitors)
        {
            var title = new TextBlock
            {
                Text = snapshot.Created.ToString("dddd, d. MMMM yyyy · HH:mm", German) + " Uhr",
                FontWeight = FontWeights.SemiBold
            };
            string details = $"{snapshot.Fences.Count} {(snapshot.Fences.Count == 1 ? "Block" : "Blöcke")} · " +
                             $"{snapshot.TabCount} {(snapshot.TabCount == 1 ? "Tab" : "Tabs")} · " +
                             $"{snapshot.FileCount} {(snapshot.FileCount == 1 ? "Datei" : "Dateien")}";
            if (snapshot.FolderTabCount > 0)
                details += $" · {snapshot.FolderTabCount} Ordner";
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(title);
            info.Children.Add(new TextBlock { Text = snapshot.KindText, Foreground = (Brush)FindResource("Accent"), FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
            info.Children.Add(new TextBlock { Text = details, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 2, 0, 0) });

            var preview = BuildPreview(snapshot, monitors);
            DockPanel.SetDock(preview, Dock.Left);
            var content = new DockPanel();
            content.Children.Add(preview);
            content.Children.Add(info);

            var card = new Border
            {
                Style = (Style)FindResource("Card"),
                Padding = new Thickness(10),
                Cursor = Cursors.Hand,
                Child = content,
                ToolTip = "Klicken, um dieses Layout wiederherzustellen"
            };
            card.MouseEnter += (_, _) => card.Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF7, 0xFC));
            card.MouseLeave += (_, _) => card.ClearValue(Border.BackgroundProperty);
            card.MouseLeftButtonUp += (_, _) => RestoreSnapshot(snapshot);

            var menu = new ContextMenu();
            var restore = new MenuItem { Header = "Wiederherstellen", FontWeight = FontWeights.Bold };
            restore.Click += (_, _) => RestoreSnapshot(snapshot);
            var delete = new MenuItem { Header = "Löschen" };
            delete.Click += (_, _) =>
            {
                _app.Snapshots.Delete(snapshot);
                RefreshSnapshots();
            };
            menu.Items.Add(restore);
            menu.Items.Add(delete);
            MenuIcons.Apply(menu);
            card.ContextMenu = menu;
            return card;
        }

        /// <summary>Kleine Vorschau: Bildschirme hellgrau, Blöcke in Akzentfarbe.</summary>
        private FrameworkElement BuildPreview(LayoutSnapshot snapshot, List<MonitorInfo> monitors)
        {
            const double width = 128, height = 72;
            var canvas = new Canvas { Width = width, Height = height, ClipToBounds = true };
            var frame = new Border
            {
                Width = width + 2,
                Height = height + 2,
                Margin = new Thickness(0, 0, 14, 0),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD6, 0xD6, 0xD6)),
                Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B)),
                CornerRadius = new CornerRadius(4),
                Child = canvas
            };

            // Fläche: alle Bildschirme und alle Blöcke zusammen
            var rects = snapshot.Fences.Where(f => f.Placement != null)
                .Select(f => new Rect(f.Placement!.X, f.Placement.Y, Math.Max(1, f.Placement.Width), Math.Max(1, f.Placement.Height)))
                .ToList();
            var screens = monitors.Select(m => new Rect(m.Bounds.Left, m.Bounds.Top,
                m.Bounds.Right - m.Bounds.Left, m.Bounds.Bottom - m.Bounds.Top)).ToList();
            var all = screens.Concat(rects).ToList();
            if (all.Count == 0)
                return frame;

            var area = all[0];
            foreach (var r in all.Skip(1))
                area.Union(r);
            double scale = Math.Min(width / area.Width, height / area.Height);
            double offsetX = (width - area.Width * scale) / 2;
            double offsetY = (height - area.Height * scale) / 2;

            void Add(Rect r, Brush fill, double radius)
            {
                var shape = new System.Windows.Shapes.Rectangle
                {
                    Width = Math.Max(2, r.Width * scale),
                    Height = Math.Max(2, r.Height * scale),
                    Fill = fill,
                    RadiusX = radius,
                    RadiusY = radius
                };
                Canvas.SetLeft(shape, offsetX + (r.X - area.X) * scale);
                Canvas.SetTop(shape, offsetY + (r.Y - area.Y) * scale);
                canvas.Children.Add(shape);
            }

            var screenBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0x4A, 0x4A));
            foreach (var screen in screens)
                Add(screen, screenBrush, 1);
            var blockBrush = new SolidColorBrush(Color.FromArgb(0xE0, 0x4C, 0xA8, 0xF5));
            foreach (var r in rects)
                Add(r, blockBrush, 1.5);
            return frame;
        }

        private void RestoreSnapshot(LayoutSnapshot snapshot)
        {
            var when = snapshot.Created.ToString("dddd, d. MMMM yyyy, HH:mm", German);
            var answer = Dialogs.Show(this,
                $"Layout vom {when} Uhr wiederherstellen?\n\n" +
                "Blöcke, Positionen, Tabs und die Zuordnung der Dateien werden wie damals eingerichtet. " +
                "Dateien werden dabei weder verschoben noch gelöscht.\n\n" +
                "Das aktuelle Layout wird vorher als Snapshot gesichert.",
                "Blockx", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes, "Wiederherstellen", "Abbrechen");
            if (answer != MessageBoxResult.Yes)
                return;

            try
            {
                _app.RestoreSnapshot(snapshot);
            }
            catch (Exception ex)
            {
                Log.Error("Layout konnte nicht wiederhergestellt werden", ex);
                Dialogs.Show(this, $"Das Layout konnte nicht wiederhergestellt werden.\n\n{ex.Message}", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshSnapshots();
        }

        private void CreateSnapshot_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _app.CreateManualSnapshot();
            }
            catch (Exception ex)
            {
                Log.Error("Snapshot konnte nicht erstellt werden", ex);
                Dialogs.Show(this, $"Der Snapshot konnte nicht gespeichert werden.\n\n{ex.Message}", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshSnapshots();
        }

        // =====================================================================
        //  Updates
        // =====================================================================

        private void ShowUpdateState()
        {
            InstalledVersionText.Text = $"Installiert: Blockx {Updater.CurrentVersion.ToString(3)}";

            var update = _app.AvailableUpdate;
            if (update != null)
            {
                UpdateStatusText.Text = "Eine neue Version ist verfügbar.";
                UpdateTitleText.Text = $"Blockx {update.Version.ToString(3)}";
                UpdateNotesBox.Text = string.IsNullOrWhiteSpace(update.Notes) ? "Keine Beschreibung vorhanden." : update.Notes.Trim();
                UpdateCard.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateCard.Visibility = Visibility.Collapsed;
                UpdateStatusText.Text = _app.Settings.LastUpdateCheck is DateTime last
                    ? $"Zuletzt gesucht: {last:g}"
                    : "Es wurde noch nicht nach Updates gesucht.";
            }
        }

        /// <summary>Startet die Suche (z. B. aus dem Tray-Menü „Nach Updates suchen…“).</summary>
        public void StartUpdateCheck() => _ = CheckForUpdatesAsync();

        private void CheckUpdate_Click(object sender, RoutedEventArgs e) => _ = CheckForUpdatesAsync();

        private async Task CheckForUpdatesAsync()
        {
            if (_updateBusy)
                return;
            _updateBusy = true;
            CheckUpdateButton.IsEnabled = false;
            UpdateStatusText.Text = "Suche nach Updates …";
            try
            {
                var update = await _app.CheckForUpdatesAsync();
                ShowUpdateState();
                if (update == null)
                    UpdateStatusText.Text = $"Blockx ist auf dem neuesten Stand. (Gesucht: {DateTime.Now:g})";
            }
            catch (HttpRequestException ex)
            {
                UpdateStatusText.Text = $"GitHub ist nicht erreichbar. Besteht eine Internetverbindung? ({ex.Message})";
            }
            catch (Exception ex)
            {
                Log.Error("Update-Suche fehlgeschlagen", ex);
                UpdateStatusText.Text = $"Die Suche ist fehlgeschlagen: {ex.Message}";
            }
            finally
            {
                _updateBusy = false;
                CheckUpdateButton.IsEnabled = true;
            }
        }

        private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            var update = _app.AvailableUpdate;
            if (update == null || _updateBusy)
                return;

            if (!Updater.CanUpdateInPlace)
            {
                Dialogs.Show(this,
                    "Automatische Updates funktionieren nur mit der fertigen Blockx.exe.\nDie neue Version kannst du auf GitHub herunterladen.",
                    "Blockx", MessageBoxButton.OK, MessageBoxImage.Information);
                OpenUrl(update.PageUrl);
                return;
            }

            _updateBusy = true;
            InstallUpdateButton.IsEnabled = false;
            CheckUpdateButton.IsEnabled = false;
            UpdateProgress.Value = 0;
            UpdateProgress.Visibility = Visibility.Visible;
            UpdateStatusText.Text = $"Lade Blockx {update.Version.ToString(3)} herunter …";

            try
            {
                var progress = new Progress<double>(p =>
                {
                    UpdateProgress.Value = p;
                    UpdateStatusText.Text = $"Lade Blockx {update.Version.ToString(3)} herunter … {p:P0}";
                });
                await Updater.DownloadAndReplaceAsync(update, progress, _closing.Token);

                UpdateStatusText.Text = "Update installiert – Blockx startet neu …";
                Apply(); // Einstellungen nicht verlieren
                _updateBusy = false;
                _app.RestartAfterUpdate();
            }
            catch (OperationCanceledException)
            {
                // Fenster wurde während des Downloads geschlossen
            }
            catch (UnauthorizedAccessException)
            {
                ShowUpdateError("Blockx darf seine eigene Datei nicht ersetzen (der Programmordner ist schreibgeschützt).\n" +
                                "Lade die neue Version bitte auf GitHub herunter.", update);
            }
            catch (Exception ex)
            {
                Log.Error("Update fehlgeschlagen", ex);
                ShowUpdateError($"Das Update ist fehlgeschlagen:\n{ex.Message}\n\nDie bisherige Version bleibt unverändert.", update);
            }
            finally
            {
                _updateBusy = false;
                if (IsLoaded)
                {
                    InstallUpdateButton.IsEnabled = true;
                    CheckUpdateButton.IsEnabled = true;
                    UpdateProgress.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void ShowUpdateError(string message, UpdateInfo update)
        {
            UpdateStatusText.Text = "Das Update konnte nicht installiert werden.";
            if (Dialogs.Show(this, message + "\n\nRelease-Seite auf GitHub öffnen?", "Blockx",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                OpenUrl(update.PageUrl);
        }

        private void OpenReleasePage_Click(object sender, RoutedEventArgs e) =>
            OpenUrl(_app.AvailableUpdate?.PageUrl ?? Updater.ReleasesPage);

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("Link konnte nicht geöffnet werden", ex);
            }
        }

        private void ArrangeNow_Click(object sender, RoutedEventArgs e) => _app.ArrangeLooseIcons();

        /// <summary>Regeln wie eingestellt übernehmen und auf alle Desktop-Dateien anwenden.</summary>
        private void ApplyRulesNow_Click(object sender, RoutedEventArgs e)
        {
            _app.SetTypeRules(ReadRules());
            LoadRules();
            _app.SortDesktopByRules();
        }

        private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                Process.Start("explorer.exe", $"\"{SettingsStore.DataDirectory}\"")?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("Einstellungsordner konnte nicht geöffnet werden", ex);
            }
        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            var file = Path.Combine(SettingsStore.DataDirectory, "error.log");
            if (!File.Exists(file))
            {
                Dialogs.Show(this, "Es wurden bisher keine Fehler protokolliert.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("Fehlerprotokoll konnte nicht geöffnet werden", ex);
            }
        }
    }
}
