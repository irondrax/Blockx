using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Blockx.Models
{
    /// <summary>Was beim Beenden mit den Desktop-Symbolen passiert, die hinter Blöcken liegen.</summary>
    public enum ArrangeOnExit
    {
        Ask,
        Always,
        Never
    }

    public sealed class AppSettings
    {
        public List<BlockConfig> Blocks { get; set; } = new();

        /// <summary>Name dieser Liste bis Version 1.9: wird nur noch gelesen, nie geschrieben.</summary>
        [JsonPropertyName("Fences"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<BlockConfig>? BlocksBefore110
        {
            get => null;
            set
            {
                if (value == null || Blocks.Count > 0)
                    return;
                Blocks = value;
                FromOldFormat = true;
            }
        }

        /// <summary>Die Blöcke kamen aus einer Datei von Version 1.9 oder älter.</summary>
        [JsonIgnore]
        public bool FromOldFormat { get; private set; }

        /// <summary>Aussehen aller Blöcke. null = noch nicht gesetzt (ältere Version).</summary>
        public BlockAppearance? Appearance { get; set; }

        public ArrangeOnExit ArrangeIconsOnExit { get; set; } = ArrangeOnExit.Ask;

        /// <summary>Regelmäßig bei GitHub nach neuen Versionen fragen.</summary>
        public bool CheckForUpdates { get; set; } = true;

        /// <summary>Zeitpunkt der letzten Update-Suche.</summary>
        public DateTime? LastUpdateCheck { get; set; }

        /// <summary>Für diese Version wurde schon eine Benachrichtigung gezeigt (nicht jedes Mal erneut).</summary>
        public string? NotifiedUpdateVersion { get; set; }

        /// <summary>Doppelklick auf eine freie Stelle des Desktops blendet alle Blöcke aus/ein.</summary>
        public bool HideOnDesktopDoubleClick { get; set; } = true;

        /// <summary>Dateiendungen in den Blöcken nicht anzeigen (Ordner ohnehin nicht). Früher nur für Programme.</summary>
        [JsonPropertyName("HideProgramExtensions")]
        public bool HideFileExtensions { get; set; }

        /// <summary>
        /// Neue Dateien auf dem Desktop landen automatisch in diesem Tab (Id von <see cref="BlockTab"/>).
        /// null = nicht einsortieren.
        /// </summary>
        public string? NewItemsTabId { get; set; }

        /// <summary>
        /// Regeln nach Dateityp für neue Desktop-Dateien (Bilder → Block „Bilder“ …). Was keiner Regel
        /// entspricht, landet in <see cref="NewItemsTabId"/>.
        /// </summary>
        public List<TypeRule> TypeRules { get; set; } = new();

        /// <summary>Privatmodus: Dateien in Blöcken erscheinen als Platzhalter, bis die Maus über dem Block ist.</summary>
        public bool PrivacyMode { get; set; }

        /// <summary>
        /// Kein Block lässt sich verschieben. Die Sperren einzelner Blöcke (<see cref="BlockConfig.Locked"/>)
        /// bleiben davon unberührt und gelten wieder, sobald das hier aus ist.
        /// </summary>
        public bool LockAllBlocks { get; set; }

        /// <summary>Blöcke rasten beim Verschieben magnetisch an anderen Blöcken und am Bildschirmrand ein.</summary>
        public bool SnapBlocks { get; set; } = true;

        /// <summary>Abstand, der beim Einrasten zwischen den Blöcken bleibt (in WPF-Einheiten, 0 – 40).</summary>
        public double SnapGap { get; set; } = 12;

        /// <summary>Beim Ziehen am Rand rastet die Größe an ganzen Symbolspalten und -zeilen ein.</summary>
        public bool SnapSizeToItems { get; set; } = true;

        /// <summary>
        /// Merkt sich, dass Blockx die Desktop-Symbole versteckt hat – damit sie nach einem
        /// Absturz beim nächsten Start wieder eingeblendet werden.
        /// </summary>
        public bool DesktopIconsHiddenByBlockx { get; set; }
    }
}
