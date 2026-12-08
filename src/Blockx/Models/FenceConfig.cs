using System;

namespace Blockx.Models
{
    /// <summary>Wonach die Elemente eines Blocks sortiert werden.</summary>
    public enum SortMode
    {
        Name,
        Type,
        Date,
        Size
    }

    /// <summary>Gespeicherter Zustand eines einzelnen Blocks.</summary>
    public sealed class FenceConfig
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Neuer Block";

        /// <summary>Echter Ordner, in dem die Dateien des Blocks liegen.</summary>
        public string FolderPath { get; set; } = "";

        public double Left { get; set; } = 100;
        public double Top { get; set; } = 100;
        public double Width { get; set; } = 340;
        public double Height { get; set; } = 240;

        public SortMode SortBy { get; set; } = SortMode.Name;
        public bool SortDescending { get; set; }

        /// <summary>Hintergrundfarbe als Hex (#RRGGBB).</summary>
        public string Color { get; set; } = "#1E1E1E";

        /// <summary>Deckkraft des Hintergrunds (0.05 – 1.0). Symbole und Text bleiben voll sichtbar.</summary>
        public double Opacity { get; set; } = 0.55;
    }
}
