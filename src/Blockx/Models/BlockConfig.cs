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
        Size,

        /// <summary>Eigene Reihenfolge – per Ziehen im Block festgelegt (<see cref="BlockTab.CustomOrder"/>).</summary>
        Custom,

        /// <summary>Erstellungsdatum.</summary>
        Created,

        /// <summary>Dateierweiterung.</summary>
        Extension
    }

    /// <summary>Spalte der Detailansicht (die Reihenfolge hier ist auch die Reihenfolge im Block).</summary>
    public enum DetailColumn
    {
        Name,
        Modified,
        Type,
        Size,
        Created,
        Extension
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
    public sealed class BlockTab
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Neuer Tab";

        /// <summary>
        /// Desktop-Dateien und -Ordner (vollständige Pfade), die in diesem Tab angezeigt werden.
        /// Die Dateien bleiben unverändert im Desktop-Ordner liegen.
        /// </summary>
        public List<string> Items { get; set; } = new();

        /// <summary>
        /// Ordner-Tab: zeigt den Inhalt dieses Ordners live an.
        /// null = Desktop-Dateien.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PortalPath { get; set; }

        [JsonIgnore]
        public bool IsPortal => !string.IsNullOrWhiteSpace(PortalPath);

        /// <summary>
        /// Widget-Block: welches Widget er zeigt (siehe <see cref="WidgetKinds"/>), null = kein Widget.
        /// Bewusst ein Text und keine Aufzählung: Ein unbekanntes Widget macht die Einstellungen nicht unlesbar.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Widget { get; set; }

        [JsonIgnore]
        public bool IsWidget => !string.IsNullOrWhiteSpace(Widget);

        /// <summary>Nimmt dieser Tab Desktop-Dateien auf? Ordner-Tabs und Widgets tun das nicht.</summary>
        [JsonIgnore]
        public bool HoldsDesktopFiles => !IsPortal && !IsWidget;

        /// <summary>Energie-Widget: von Hand gewählter Energieplan je Stufe (was fehlt, ordnet Blockx selbst zu).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, Guid>? PowerPlans { get; set; }

        public SortMode SortBy { get; set; } = SortMode.Name;
        public bool SortDescending { get; set; }

        public ViewMode View { get; set; } = ViewMode.Icons;
        public IconSizeChoice IconSize { get; set; } = IconSizeChoice.Default;

        /// <summary>Spaltenköpfe in der Detailansicht anzeigen.</summary>
        public bool ShowDetailsHeader { get; set; } = true;

        /// <summary>
        /// Eigene Reihenfolge (vollständige Pfade) für <see cref="SortMode.Custom"/>. Was hier nicht steht,
        /// kommt ans Ende.
        /// </summary>
        public List<string> CustomOrder { get; set; } = new();

        /// <summary>Spaltenbreiten der Detailansicht, die von Hand geändert wurden (sonst Standardbreite).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<DetailColumn, double>? ColumnWidths { get; set; }

        /// <summary>Angezeigte Spalten der Detailansicht (null = Standard: Name, Änderungsdatum, Typ, Größe).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<DetailColumn>? VisibleColumns { get; set; }

        /// <summary>Standardspalten der Detailansicht.</summary>
        public static readonly IReadOnlyList<DetailColumn> DefaultColumns =
            new[] { DetailColumn.Name, DetailColumn.Modified, DetailColumn.Type, DetailColumn.Size };

        /// <summary>
        /// Die angezeigten Spalten in der gespeicherten Reihenfolge (per Ziehen am Spaltenkopf änderbar) –
        /// Name immer dabei (fehlt er, vorne), keine doppelt, unbekannte Werte verworfen.
        /// </summary>
        public List<DetailColumn> EffectiveColumns()
        {
            var result = (VisibleColumns ?? DefaultColumns).Where(Enum.IsDefined).Distinct().ToList();
            if (!result.Contains(DetailColumn.Name))
                result.Insert(0, DetailColumn.Name);
            return result;
        }

        /// <summary>Die gewählten Spalten in der Standardreihenfolge (für „Reihenfolge zurücksetzen“).</summary>
        public List<DetailColumn> DefaultOrderOf(IEnumerable<DetailColumn> columns)
        {
            var chosen = new HashSet<DetailColumn>(columns);
            return Enum.GetValues<DetailColumn>().Where(chosen.Contains).ToList();
        }

        /// <summary>Speichert die Spalten (null, wenn es genau die Standardspalten in Standardreihenfolge sind).</summary>
        public void SetColumns(List<DetailColumn> columns) =>
            VisibleColumns = columns.SequenceEqual(DefaultColumns) ? null : columns;
    }

    /// <summary>Die Widgets, die ein Widget-Block zeigen kann.</summary>
    public static class WidgetKinds
    {
        public const string Power = "power";

        /// <summary>Notizen: Der Text liegt in einer eigenen Datei, benannt nach der Id des Tabs.</summary>
        public const string Note = "note";
    }

    /// <summary>Gespeicherter Zustand eines Blocks (Fenster mit seinen Tabs).</summary>
    public sealed class BlockConfig
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public List<BlockTab> Tabs { get; set; } = new();

        /// <summary>Titelleiste dieses Blocks (Default = wie in den Einstellungen).</summary>
        public TitleBarMode TitleBar { get; set; } = TitleBarMode.Default;

        /// <summary>Privatmodus dieses Blocks (Default = wie in den Einstellungen).</summary>
        public PrivacySetting Privacy { get; set; } = PrivacySetting.Default;

        /// <summary>Einzeln ausgeblendet (nur Widget-Blöcke): es gibt kein Fenster, Position und Größe bleiben gespeichert.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Hidden { get; set; }

        /// <summary>Position gesperrt: Der Block lässt sich nicht mit der Maus verschieben (die Größe bleibt änderbar).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Locked { get; set; }

        /// <summary>Widget-Block? Er hat immer genau einen Tab.</summary>
        [JsonIgnore]
        public bool IsWidget => Tabs.Count == 1 && Tabs[0].IsWidget;

        /// <summary>Index des gerade gezeigten Tabs.</summary>
        public int ActiveTab { get; set; }

        /// <summary>Der gerade gezeigte Tab.</summary>
        [JsonIgnore]
        public BlockTab Tab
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
        public BlockPlacement? Placement { get; set; }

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
                Tabs.Add(new BlockTab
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
    public sealed class BlockPlacement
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
