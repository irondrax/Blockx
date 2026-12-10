using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>
    /// Rasterrechnung für frei angeordnete Blöcke. Plätze sind (Spalte, Zeile) ab 0; die Zahl der
    /// Spalten ergibt sich aus der Blockbreite.
    /// </summary>
    public static class FreeLayout
    {
        /// <summary>
        /// Wo jedes Element angezeigt wird. Gewünschte Plätze gelten, solange sie in die Spalten passen und
        /// frei sind (bei Doppelbelegung gewinnt das erste). Alle übrigen Elemente – ohne Platz, zu weit rechts
        /// für den gerade schmaleren Block oder doppelt – kommen der Reihe nach in die ersten freien Plätze.
        /// </summary>
        public static List<(int Col, int Row)> Arrange(IReadOnlyList<(int Col, int Row)?> wanted, int columns)
        {
            columns = Math.Max(1, columns);
            var result = new (int Col, int Row)[wanted.Count];
            var taken = new HashSet<(int, int)>();
            var rest = new List<int>();
            for (int i = 0; i < wanted.Count; i++)
            {
                if (wanted[i] is { } cell && cell.Col >= 0 && cell.Row >= 0 && cell.Col < columns && taken.Add(cell))
                    result[i] = cell;
                else
                    rest.Add(i);
            }

            int next = 0;
            foreach (int i in rest)
            {
                while (taken.Contains((next % columns, next / columns)))
                    next++;
                result[i] = (next % columns, next / columns);
                taken.Add(result[i]);
            }
            return result.ToList();
        }

        /// <summary>
        /// Verschiebt Elemente um (dCol, dRow). Die Form der Gruppe bleibt erhalten, soweit Platz ist;
        /// ein belegter Zielplatz weicht auf den nächsten freien aus. Liefert die neuen Plätze der bewegten Elemente.
        /// </summary>
        /// <param name="occupied">Plätze der Elemente, die liegen bleiben.</param>
        /// <param name="moving">Aktuelle Plätze der bewegten Elemente.</param>
        public static List<(int Col, int Row)> Move(
            IEnumerable<(int Col, int Row)> occupied,
            IReadOnlyList<(int Col, int Row)> moving,
            int dCol, int dRow, int columns)
        {
            columns = Math.Max(1, columns);
            var taken = new HashSet<(int, int)>(occupied);

            // Gruppe als Ganzes im Raster halten (nicht über den linken/oberen/rechten Rand hinaus)
            if (moving.Count > 0)
            {
                int minCol = moving.Min(c => c.Col) + dCol;
                int maxCol = moving.Max(c => c.Col) + dCol;
                int minRow = moving.Min(c => c.Row) + dRow;
                if (minCol < 0)
                    dCol -= minCol;
                else if (maxCol > columns - 1)
                    dCol -= Math.Min(maxCol - (columns - 1), minCol);
                if (minRow < 0)
                    dRow -= minRow;
            }

            var result = new (int Col, int Row)[moving.Count];
            // Reihenfolge wie gelesen (Zeile, dann Spalte) – so verteilen sich Ausweichplätze vorhersehbar
            foreach (int i in Enumerable.Range(0, moving.Count).OrderBy(i => moving[i].Row).ThenBy(i => moving[i].Col))
            {
                var want = (Col: Math.Clamp(moving[i].Col + dCol, 0, columns - 1), Row: Math.Max(0, moving[i].Row + dRow));
                result[i] = taken.Contains(want) ? NearestFree(taken, want, columns) : want;
                taken.Add(result[i]);
            }
            return result.ToList();
        }

        /// <summary>Plätze für neu hinzukommende Elemente, ab einem Wunschplatz (z. B. wo sie abgelegt wurden).</summary>
        public static List<(int Col, int Row)> PlaceNear(IEnumerable<(int Col, int Row)> occupied, (int Col, int Row) start, int count, int columns)
        {
            columns = Math.Max(1, columns);
            var taken = new HashSet<(int, int)>(occupied);
            var result = new List<(int Col, int Row)>(count);
            var want = (Col: Math.Clamp(start.Col, 0, columns - 1), Row: Math.Max(0, start.Row));
            for (int i = 0; i < count; i++)
            {
                var cell = taken.Contains(want) ? NearestFree(taken, want, columns) : want;
                result.Add(cell);
                taken.Add(cell);
                // das nächste rechts daneben, am Rand in die nächste Zeile
                want = cell.Col + 1 < columns ? (cell.Col + 1, cell.Row) : (0, cell.Row + 1);
            }
            return result;
        }

        /// <summary>Der freie Platz mit dem kleinsten Abstand; bei Gleichstand der weiter oben/links.</summary>
        private static (int Col, int Row) NearestFree(HashSet<(int, int)> taken, (int Col, int Row) want, int columns)
        {
            for (int radius = 1; ; radius++)
            {
                (int Col, int Row)? best = null;
                double bestDistance = double.MaxValue;
                for (int row = want.Row - radius; row <= want.Row + radius; row++)
                {
                    if (row < 0)
                        continue;
                    for (int col = want.Col - radius; col <= want.Col + radius; col++)
                    {
                        if (col < 0 || col >= columns || taken.Contains((col, row)))
                            continue;
                        if (Math.Max(Math.Abs(col - want.Col), Math.Abs(row - want.Row)) != radius)
                            continue; // nur der Ring dieses Radius
                        double distance = Math.Pow(col - want.Col, 2) + Math.Pow(row - want.Row, 2);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            best = (col, row);
                        }
                    }
                }
                if (best is { } found)
                    return found;
            }
        }
    }
}
