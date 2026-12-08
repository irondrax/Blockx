using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Blockx.Views
{
    /// <summary>Farbe und Transparenz eines Blocks mit Live-Vorschau.</summary>
    public partial class AppearanceDialog : Window
    {
        private static readonly string[] PaletteColors =
        {
            "#1E1E1E", "#000000", "#3B3A39", "#605E5C", "#FFFFFF",
            "#0078D4", "#2B579A", "#00B7C3", "#107C10", "#498205",
            "#5C2D91", "#8764B8", "#C239B3", "#E3008C", "#D13438",
            "#CA5010", "#FFB900", "#986F0B", "#8E562E", "#4A5459"
        };

        private readonly Action<string, double> _preview;
        private readonly bool _ready;

        public string SelectedColor { get; private set; }
        public double SelectedOpacity { get; private set; }

        public AppearanceDialog(string color, double opacity, Action<string, double> preview)
        {
            _preview = preview;
            SelectedColor = color;
            SelectedOpacity = opacity;

            InitializeComponent();

            foreach (var hex in PaletteColors)
            {
                var button = new Button
                {
                    Width = 28,
                    Height = 28,
                    Margin = new Thickness(0, 0, 4, 4),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    BorderBrush = Brushes.Gray,
                    ToolTip = hex,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                button.Click += (_, _) => HexBox.Text = hex;
                Palette.Children.Add(button);
            }

            HexBox.Text = color;
            OpacitySlider.Value = Math.Round(opacity * 100);
            _ready = true;
            UpdatePreview();
        }

        public static Color? TryParseColor(string text)
        {
            try
            {
                var t = text.Trim();
                if (!t.StartsWith('#'))
                    t = "#" + t;
                return (Color)ColorConverter.ConvertFromString(t);
            }
            catch
            {
                return null;
            }
        }

        private void HexBox_TextChanged(object sender, TextChangedEventArgs e) => UpdatePreview();

        private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdatePreview();

        private void UpdatePreview()
        {
            if (!_ready)
                return;

            OpacityText.Text = $"{OpacitySlider.Value:0} %";
            var color = TryParseColor(HexBox.Text);
            if (color is Color c)
            {
                Swatch.Background = new SolidColorBrush(c);
                SelectedColor = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            }
            SelectedOpacity = OpacitySlider.Value / 100.0;
            _preview(SelectedColor, SelectedOpacity);
        }

        private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
