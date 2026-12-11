using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>
    /// Rasterrechnung zum Einrasten der Blockgröße an den Symbolen: Beim Ziehen am Rand soll der Block
    /// immer ganze Spalten und Zeilen zeigen. Alle Werte in WPF-Einheiten.
    /// </summary>
    internal sealed class ItemGrid
    {
        /// <summary>Alles außerhalb der Symbolfläche (Rahmen, Titelzeile, Innenabstand, Spaltenköpfe).</summary>
        public double ChromeWidth { get; init; }
        public double ChromeHeight { get; init; }

        /// <summary>Breite der senkrechten Scrollleiste, wenn sie erscheint.</summary>
        public double ScrollBarWidth { get; init; }

        /// <summary>Breite einer Symbolspalte; 0 = Zeilen strecken sich (Liste/Details), die Breite rastet nicht ein.</summary>
        public double CellWidth { get; init; }

        /// <summary>Höhe jedes Elements (mit Außenabstand) in Anzeigereihenfolge.</summary>
        public IReadOnlyList<double> ItemHeights { get; init; } = Array.Empty<double>();

        /// <summary>
        /// Mindestgröße des Fensters. Sie ist bewusst klein (90 × 60), damit ein Block mit wenigen Symbolen
        /// auf eine einzige Spalte bzw. Zeile einrasten kann.
        /// </summary>
        public double MinWidth { get; init; }
        public double MinHeight { get; init; }

        private const double Tolerance = 0.5;

        public bool IsEmpty => ItemHeights.Count == 0;

        /// <summary>Wie viele Spalten passen in diese Breite der Symbolfläche?</summary>
        public int ColumnsFor(double contentWidth) =>
            CellWidth <= 0 ? 1 : Math.Max(1, (int)Math.Floor((contentWidth + Tolerance) / CellWidth));

        /// <summary>Zeilenhöhen bei dieser Spaltenzahl – eine Zeile ist so hoch wie ihr höchstes Element.</summary>
        public List<double> RowHeights(int columns)
        {
            columns = Math.Max(1, columns);
            var rows = new List<double>();
            for (int i = 0; i < ItemHeights.Count; i += columns)
                rows.Add(ItemHeights.Skip(i).Take(columns).Max());
            return rows;
        }

        public double ContentHeight(int columns) => RowHeights(columns).Sum();

        /// <summary>Spaltenzahl für eine Fenstergröße – mit Scrollleiste, falls der Inhalt nicht ganz hineinpasst.</summary>
        private int ColumnsForWindow(double windowWidth, double windowHeight, out bool scrolls)
        {
            int columns = ColumnsFor(windowWidth - ChromeWidth);
            scrolls = ContentHeight(columns) > windowHeight - ChromeHeight + Tolerance;
            if (scrolls && CellWidth > 0)
                columns = ColumnsFor(windowWidth - ChromeWidth - ScrollBarWidth);
            return columns;
        }

        /// <summary>Fensterbreite, bei der ganze Spalten genau hineinpassen (nächstgelegene Spaltenzahl).</summary>
        public double SnapWidth(double windowWidth, double windowHeight)
        {
            if (CellWidth <= 0 || IsEmpty)
                return windowWidth;

            int columns = Math.Max(1, (int)Math.Round((windowWidth - ChromeWidth) / CellWidth));
            bool scrolls = ContentHeight(columns) > windowHeight - ChromeHeight + Tolerance;
            if (scrolls)
                columns = Math.Max(1, (int)Math.Round((windowWidth - ChromeWidth - ScrollBarWidth) / CellWidth));

            double width = ChromeWidth + columns * CellWidth + (scrolls ? ScrollBarWidth : 0);
            while (width < MinWidth - Tolerance)
                width += CellWidth;
            return width;
        }

        /// <summary>
        /// Fensterhöhe, bei der die Symbolfläche an einer Zeilengrenze endet. Hinter dem letzten Element geht es
        /// mit leeren Zeilen weiter – so lässt sich ein Block auch mit Platz für weitere Dateien aufziehen.
        /// </summary>
        public double SnapHeight(double windowWidth, double windowHeight)
        {
            if (IsEmpty)
                return windowHeight;

            int columns = ColumnsForWindow(windowWidth, windowHeight, out _);
            var rows = RowHeights(columns);
            double spareRow = rows.Max();
            double target = windowHeight - ChromeHeight;
            double minContent = MinHeight - ChromeHeight - Tolerance;

            double best = double.NaN;
            double boundary = 0;
            for (int i = 0; ; i++)
            {
                boundary += i < rows.Count ? rows[i] : spareRow;
                if (boundary >= minContent
                    && (double.IsNaN(best) || Math.Abs(boundary - target) < Math.Abs(best - target)))
                    best = boundary;
                if (boundary > target + spareRow && !double.IsNaN(best))
                    break;
            }
            return ChromeHeight + best;
        }
    }
}
