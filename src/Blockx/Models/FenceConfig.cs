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

    /// <summary>Darstellungsstil eines Blocks.</summary>
    public enum ViewMode
    {
        Icons,
        List,
        Details
    }

    /// <summary>Symbolgröße eines Blocks (Standard = wie im gemeinsamen Design).</summary>
    public enum IconSizeChoice
    {
        Default,
        Small,
        Medium,
        Large,
        ExtraLarge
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
        /// Ordner-Block (wie die „Folder Portals“ von Fences): zeigt den Inhalt dieses Ordners live an.
        /// null = normaler Block mit Desktop-Dateien.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PortalPath { get; set; }

        [JsonIgnore]
        public bool IsPortal => !string.IsNullOrWhiteSpace(PortalPath);

        /// <summary>
        /// Nur noch zum Übernehmen alter Daten: Blockx 1.0 hat Dateien in einen eigenen Ordner verschoben.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FolderPath { get; set; }

        /// <summary>
        /// Gespeicherte Position in echten Bildschirm-Pixeln (genau, auch bei mehreren Monitoren mit
        /// unterschiedlicher Skalierung). null = noch nicht gespeichert (ältere Versionen).
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public FencePlacement? Placement { get; set; }

        // Position in WPF-Einheiten – nur noch für neue Blöcke und ältere Einstellungen
        public double Left { get; set; } = 100;
        public double Top { get; set; } = 100;
        public double Width { get; set; } = 340;
        public double Height { get; set; } = 240;

        public SortMode SortBy { get; set; } = SortMode.Name;
        public bool SortDescending { get; set; }

        public ViewMode View { get; set; } = ViewMode.Icons;
        public IconSizeChoice IconSize { get; set; } = IconSizeChoice.Default;

        /// <summary>Spaltenköpfe in der Detailansicht anzeigen.</summary>
        public bool ShowDetailsHeader { get; set; } = true;

        /// <summary>Nur noch zum Übernehmen alter Daten (früher hatte jeder Block eine eigene Farbe).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Color { get; set; }

        /// <summary>Nur noch zum Übernehmen alter Daten.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Opacity { get; set; }
    }

    /// <summary>Position eines Blocks in physischen Pixeln samt dem Bildschirm, auf dem er lag.</summary>
    public sealed class FencePlacement
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>Skalierung des Bildschirms beim Speichern (96 = 100 %).</summary>
        public int Dpi { get; set; } = 96;

        /// <summary>Arbeitsbereich dieses Bildschirms beim Speichern – damit ein Block bei fehlendem Monitor an eine passende Stelle rückt.</summary>
        public int MonitorLeft { get; set; }
        public int MonitorTop { get; set; }
        public int MonitorRight { get; set; }
        public int MonitorBottom { get; set; }
    }
}
