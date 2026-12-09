using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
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
            LoadDesign(_current);

            // Nicht gespeicherte Vorschau verwerfen, wenn das Fenster geschlossen wird
            Closed += (_, _) =>
            {
                _closing.Cancel();
                _app.ApplyAppearanceToAll();
            };
            Closing += (_, e) =>
            {
                if (_updateBusy && MessageBox.Show(this, "Das Update wird gerade heruntergeladen. Abbrechen?", "Blockx",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    e.Cancel = true;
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
            CornerSlider.Value = a.CornerRadius;
            BorderSlider.Value = Math.Round(a.BorderOpacity * 100);
            IconSlider.Value = a.IconSize;
            FontSlider.Value = a.FontSize;
            HexBox.Text = a.Color;
            _ready = true;
            UpdateFromControls();
        }

        private void LoadGeneral()
        {
            AutostartBox.IsChecked = Autostart.IsEnabled;
            DoubleClickBox.IsChecked = _app.Settings.HideOnDesktopDoubleClick;
            SnapBox.IsChecked = _app.Settings.SnapBlocks;
            GapSlider.Value = Math.Clamp(_app.Settings.SnapGap, 0, 40);
            UpdateSnapControls();
            ArrangeCombo.SelectedIndex = (int)_app.Settings.ArrangeIconsOnExit;
            AutoUpdateBox.IsChecked = _app.Settings.CheckForUpdates;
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
            settings.SnapBlocks = SnapBox.IsChecked == true;
            settings.SnapGap = GapSlider.Value;
            settings.ArrangeIconsOnExit = ArrangeCombo.SelectedIndex switch
            {
                1 => ArrangeOnExit.Always,
                2 => ArrangeOnExit.Never,
                _ => ArrangeOnExit.Ask
            };

            settings.CheckForUpdates = AutoUpdateBox.IsChecked == true;

            bool autostart = AutostartBox.IsChecked == true;
            if (Autostart.IsEnabled != autostart)
                Autostart.SetEnabled(autostart);

            _app.SaveSettings();
            _app.ApplyAppearanceToAll();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Apply();
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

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
            UpdatesPage.Visibility = page == SettingsPage.Updates ? Visibility.Visible : Visibility.Collapsed;
            InfoPage.Visibility = page == SettingsPage.Info ? Visibility.Visible : Visibility.Collapsed;
        }

        public void ShowPage(SettingsPage page) => Navigation.SelectedIndex = (int)page;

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
                MessageBox.Show(this,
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
            if (MessageBox.Show(this, message + "\n\nRelease-Seite auf GitHub öffnen?", "Blockx",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                OpenUrl(update.PageUrl);
        }

        private void OpenReleasePage_Click(object sender, RoutedEventArgs e) =>
            OpenUrl(_app.AvailableUpdate?.PageUrl ?? Updater.ReleasesPage);

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error("Link konnte nicht geöffnet werden", ex);
            }
        }

        private void ArrangeNow_Click(object sender, RoutedEventArgs e) => _app.ArrangeLooseIcons();

        private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                Process.Start("explorer.exe", $"\"{SettingsStore.DataDirectory}\"");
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
                MessageBox.Show(this, "Es wurden bisher keine Fehler protokolliert.", "Blockx",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error("Fehlerprotokoll konnte nicht geöffnet werden", ex);
            }
        }
    }
}
