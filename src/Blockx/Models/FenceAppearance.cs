using System;
using System.Windows.Media;

namespace Blockx.Models
{
    /// <summary>Gemeinsames Aussehen aller Blöcke.</summary>
    public sealed class FenceAppearance
    {
        /// <summary>Hintergrundfarbe als Hex (#RRGGBB).</summary>
        public string Color { get; set; } = "#1E1E1E";

        /// <summary>Jeder Block nimmt die Farbe des Hintergrundbilds hinter ihm an (statt <see cref="Color"/>).</summary>
        public bool AdaptColorToWallpaper { get; set; }

        /// <summary>Stil „Liquid Glass“: klares Glas mit Lichtkanten und Lichtbrechung am Rand.</summary>
        public bool LiquidGlass { get; set; }

        /// <summary>Deckkraft der Farbschicht (0 – 1).</summary>
        public double Opacity { get; set; } = 0.45;

        /// <summary>Stärke des Glaseffekts (0 = aus, 1 = maximal).</summary>
        public double Blur { get; set; } = 0.5;

        /// <summary>Titelleiste anzeigen (Blöcke mit mehreren Tabs zeigen sie immer – dort sitzen die Reiter).</summary>
        public bool ShowTitleBar { get; set; } = true;

        /// <summary>Abdunklung der Titelleiste (0 – 1).</summary>
        public double TitleBarOpacity { get; set; } = 0.2;

        /// <summary>Abrundung der Ecken in Pixeln (0 – 20).</summary>
        public double CornerRadius { get; set; } = 8;

        /// <summary>Sichtbarkeit des Rahmens (0 – 1).</summary>
        public double BorderOpacity { get; set; } = 0.25;

        /// <summary>Größe der Datei-Symbole in Pixeln (24 – 72).</summary>
        public double IconSize { get; set; } = 40;

        /// <summary>Schriftgröße der Beschriftungen (9 – 18).</summary>
        public double FontSize { get; set; } = 12;

        /// <summary>Maximaler Unschärfe-Radius in Pixeln bei Blur = 1.</summary>
        public const double MaxBlurRadius = 40;

        public FenceAppearance Clone() => (FenceAppearance)MemberwiseClone();

        /// <summary>Hält alle Werte in ihren erlaubten Bereichen.</summary>
        public FenceAppearance Normalized()
        {
            var a = Clone();
            a.Color = TryParseColor(a.Color) is Color c ? ToHex(c) : "#1E1E1E";
            a.Opacity = Math.Clamp(a.Opacity, 0, 1);
            a.Blur = Math.Clamp(a.Blur, 0, 1);
            a.TitleBarOpacity = Math.Clamp(a.TitleBarOpacity, 0, 1);
            a.CornerRadius = Math.Clamp(a.CornerRadius, 0, 20);
            a.BorderOpacity = Math.Clamp(a.BorderOpacity, 0, 1);
            a.IconSize = Math.Clamp(a.IconSize, 24, 72);
            a.FontSize = Math.Clamp(a.FontSize, 9, 18);
            return a;
        }

        public static Color? TryParseColor(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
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

        public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }
}
