using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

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

        /// <summary>
        /// Desktop-Dateien und -Ordner (vollständige Pfade), die in diesem Block angezeigt werden.
        /// Die Dateien bleiben unverändert im Desktop-Ordner liegen.
        /// </summary>
        public List<string> Items { get; set; } = new();

        /// <summary>
        /// Nur noch zum Übernehmen alter Daten: Blockx 1.0 hat Dateien in einen eigenen Ordner verschoben.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FolderPath { get; set; }

        public double Left { get; set; } = 100;
        public double Top { get; set; } = 100;
        public double Width { get; set; } = 340;
        public double Height { get; set; } = 240;

        public SortMode SortBy { get; set; } = SortMode.Name;
        public bool SortDescending { get; set; }

        /// <summary>Nur noch zum Übernehmen alter Daten (früher hatte jeder Block eine eigene Farbe).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Color { get; set; }

        /// <summary>Nur noch zum Übernehmen alter Daten.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Opacity { get; set; }
    }
}
