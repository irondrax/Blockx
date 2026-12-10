using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>Titelleiste eines Blocks: wie in den Einstellungen, immer an oder aus.</summary>
    public enum TitleBarMode
    {
        Default,
        Show,
        Hide
    }

    /// <summary>Privatmodus eines Blocks: wie in den Einstellungen, immer an oder aus.</summary>
    public enum PrivacySetting
    {
        Default,
        On,
        Off
    }

    /// <summary>
    /// Ein Tab eines Blocks. Jeder Tab hat seinen eigenen Inhalt – Desktop-Dateien oder einen Ordner –
    /// und seine eigene Sortierung und Ansicht. Ein Block hat mindestens einen Tab.
    /// </summary>
    public sealed class FenceTab
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Neuer Tab";

        /// <summary>
        /// Desktop-Dateien und -Ordner (vollständige Pfade), die in diesem Tab angezeigt werden.
        /// Die Dateien bleiben unverändert im Desktop-Ordner liegen.
        /// </summary>
        public List<string> Items { get; set; } = new();

        /// <summary>
        /// Ordner-Tab (wie die „Folder Portals“ von Fences): zeigt den Inhalt dieses Ordners live an.
        /// null = Desktop-Dateien.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PortalPath { get; set; }

        [JsonIgnore]
        public bool IsPortal => !string.IsNullOrWhiteSpace(PortalPath);

        public SortMode SortBy { get; set; } = SortMode.Name;
        public bool SortDescending { get; set; }

        public ViewMode View { get; set; } = ViewMode.Icons;
        public IconSizeChoice IconSize { get; set; } = IconSizeChoice.Default;

        /// <summary>Spaltenköpfe in der Detailansicht anzeigen.</summary>
        public bool ShowDetailsHeader { get; set; } = true;

        /// <summary>
        /// Symbole frei anordnen (Ansicht „Symbole“): Jedes Element behält seinen Platz im Raster,
        /// statt nach der Sortierung nachzurücken.
        /// </summary>
        public bool FreeArrange { get; set; }

        private Dictionary<string, GridCell> _positions = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Plätze bei freier Anordnung: vollständiger Pfad → Rasterzelle.</summary>
        public Dictionary<string, GridCell> Positions
        {
            get => _positions;
            set
            {
                // Pfade ohne Rücksicht auf Groß-/Kleinschreibung (auch nach dem Laden aus JSON)
                _positions = new Dictionary<string, GridCell>(StringComparer.OrdinalIgnoreCase);
                if (value != null)
                {
                    foreach (var (path, cell) in value)
                    {
                        if (cell != null)
                            _positions[path] = cell;
                    }
                }
            }
        }
    }

    /// <summary>Platz eines Symbols im Raster eines frei angeordneten Blocks (Spalte, Zeile ab 0).</summary>
    public sealed class GridCell
    {
        public int Col { get; set; }
        public int Row { get; set; }

        public GridCell() { }

        public GridCell(int col, int row)
        {
            Col = col;
            Row = row;
        }
    }

    /// <summary>Gespeicherter Zustand eines Blocks (Fenster mit seinen Tabs).</summary>
    public sealed class FenceConfig
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public List<FenceTab> Tabs { get; set; } = new();

        /// <summary>Titelleiste dieses Blocks (Default = wie in den Einstellungen).</summary>
        public TitleBarMode TitleBar { get; set; } = TitleBarMode.Default;

        /// <summary>Privatmodus dieses Blocks (Default = wie in den Einstellungen).</summary>
        public PrivacySetting Privacy { get; set; } = PrivacySetting.Default;

        /// <summary>Index des gerade gezeigten Tabs.</summary>
        public int ActiveTab { get; set; }

        /// <summary>Der gerade gezeigte Tab.</summary>
        [JsonIgnore]
        public FenceTab Tab
        {
            get
            {
                EnsureTabs();
                return Tabs[ActiveTab];
            }
        }

        /// <summary>Name für Meldungen: die Namen aller Tabs.</summary>
        [JsonIgnore]
        public string DisplayName => string.Join(", ", Tabs.Select(t => $"„{t.Name}“"));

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

        /// <summary>
        /// Übernimmt Einstellungen älterer Versionen (ein Block = ein Inhalt) als ersten Tab
        /// und sorgt dafür, dass es immer mindestens einen Tab gibt.
        /// </summary>
        public void EnsureTabs()
        {
            if (Tabs.Count == 0)
            {
                Tabs.Add(new FenceTab
                {
                    Name = string.IsNullOrWhiteSpace(Name) ? "Blockx" : Name!,
                    Items = Items ?? new List<string>(),
                    PortalPath = PortalPath,
                    SortBy = SortBy ?? SortMode.Name,
                    SortDescending = SortDescending ?? false,
                    View = View ?? ViewMode.Icons,
                    IconSize = IconSize ?? IconSizeChoice.Default,
                    ShowDetailsHeader = ShowDetailsHeader ?? true
                });
            }
            Name = null;
            Items = null;
            PortalPath = null;
            SortBy = null;
            SortDescending = null;
            View = null;
            IconSize = null;
            ShowDetailsHeader = null;
            ActiveTab = Math.Clamp(ActiveTab, 0, Tabs.Count - 1);
        }

        // ---------- Nur noch zum Übernehmen alter Daten (vor den Tabs) ----------

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Name { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? Items { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PortalPath { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SortMode? SortBy { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SortDescending { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ViewMode? View { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IconSizeChoice? IconSize { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? ShowDetailsHeader { get; set; }

        /// <summary>Blockx 1.0 hat Dateien in einen eigenen Ordner verschoben.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FolderPath { get; set; }

        /// <summary>Früher hatte jeder Block eine eigene Farbe.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Color { get; set; }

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
