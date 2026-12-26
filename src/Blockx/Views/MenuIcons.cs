using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Blockx.Views
{
    /// <summary>
    /// Symbole vor den Hauptbefehlen der Kontextmenüs (wie im Windows-11-Explorer). Zugeordnet über den Text des
    /// Eintrags, damit die Menüs selbst unverändert bleiben. Untereinträge mit Häkchen bleiben ohne Symbol.
    /// </summary>
    internal static class MenuIcons
    {
        private static readonly Dictionary<string, string> Glyphs = new()
        {
            ["Suchen…"] = "",
            ["Automatisch einsortieren"] = "",
            ["Öffnen"] = "",
            ["In neuem Fenster öffnen"] = "",
            ["Im Explorer anzeigen"] = "",
            ["Als Ordner-Block anzeigen"] = "",
            ["Papierkorb leeren"] = "",
            ["Umbenennen"] = "",
            ["Öffnen mit…"] = "\uE7AC",
            ["Teilen…"] = "\uE72D",
            ["Ausschneiden"] = "\uE8C6",
            ["Neu"] = "\uE710",
            ["Einfügen"] = "\uE77F",
            ["Kopieren"] = "\uE8C8",
            ["Eigenschaften"] = "",
            ["Neuer Block…"] = "",
            ["Neuer Ordner-Block…"] = "",
            ["Neuer Widget-Block…"] = "\uECA5",
            ["Energiepläne"] = "\uE945",
            ["Energieoptionen öffnen"] = "\uE7E8",
            ["Widget ausblenden"] = "\uED1A",
            ["Widget-Block entfernen…"] = "\uE74D",
            ["Ansicht"] = "",
            ["Symbolgröße"] = "",
            ["Tabs"] = "",
            ["Sortieren nach"] = "",
            ["Privatmodus"] = "",
            ["Neue Desktop-Dateien hierher einsortieren"] = "",
            ["Dateitypen hierher einsortieren"] = "",
            ["Einstellungen und Design…"] = "",
            ["Block umbenennen"] = "",
            ["Tab umbenennen"] = "",
            ["Zurück"] = "",
            ["Ordner im Explorer öffnen"] = "",
            ["Desktop-Ordner im Explorer öffnen"] = "",
            ["Aktualisieren"] = "",
            ["Block entfernen…"] = "",
            ["Ordner-Block entfernen…"] = "",
            ["Neuer Tab…"] = "",
            ["Neuer Ordner-Tab…"] = "",
            ["Tab entfernen…"] = "",
            ["Wiederherstellen"] = "",
            ["Löschen"] = ""
        };

        /// <summary>Setzt die Symbole für alle Einträge des Menüs und seiner Untermenüs.</summary>
        public static void Apply(ItemsControl menu)
        {
            foreach (var item in menu.Items)
            {
                if (item is not MenuItem entry)
                    continue;
                if (entry.Icon == null && !entry.IsCheckable && entry.Header is string header
                    && Glyphs.TryGetValue(header, out var glyph))
                    entry.Icon = Glyph(glyph);
                if (entry.HasItems)
                    Apply(entry);
            }
        }

        /// <summary>Ein Symbol aus der Windows-Symbolschrift (Segoe Fluent Icons bzw. MDL2 Assets).</summary>
        public static TextBlock Glyph(string glyph)
        {
            var text = new TextBlock
            {
                Text = glyph,
                FontSize = 15,
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            return text;
        }
    }
}
