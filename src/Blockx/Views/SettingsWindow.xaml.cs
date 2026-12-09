using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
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

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = version == null ? "" : $"Version {version.Major}.{version.Minor}.{version.Build}";

            LoadGeneral();
            LoadDesign(_current);

            // Nicht gespeicherte Vorschau verwerfen, wenn das Fenster geschlossen wird
            Closed += (_, _) => _app.ApplyAppearanceToAll();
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
            ArrangeCombo.SelectedIndex = (int)_app.Settings.ArrangeIconsOnExit;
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
            settings.ArrangeIconsOnExit = ArrangeCombo.SelectedIndex switch
            {
                1 => ArrangeOnExit.Always,
                2 => ArrangeOnExit.Never,
                _ => ArrangeOnExit.Ask
            };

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
            int index = Navigation.SelectedIndex;
            DesignPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            GeneralPage.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
            InfoPage.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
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
