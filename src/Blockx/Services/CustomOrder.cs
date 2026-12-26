using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>
    /// Eigene Reihenfolge eines Blocks: Liste vollständiger Pfade. Groß-/Kleinschreibung zählt nicht.
    /// </summary>
    public static class CustomOrder
    {
        /// <summary>Liegt die Maus auf der mittleren Hälfte eines Elements (also darauf statt davor oder dahinter)?</summary>
        public static bool IsOnto(double position, double length) => position >= length * 0.25 && position <= length * 0.75;

        private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

        /// <summary>
        /// Elemente in der gespeicherten Reihenfolge. Was dort (noch) nicht steht – z. B. neue Dateien –,
        /// kommt ans Ende, in der Reihenfolge der Eingabe.
        /// </summary>
        public static List<T> Apply<T>(IReadOnlyList<T> items, Func<T, string> pathOf, IReadOnlyList<string> order)
        {
            var rank = new Dictionary<string, int>(Paths);
            for (int i = 0; i < order.Count; i++)
                rank.TryAdd(order[i], i);
            return items
                .Select((item, index) => (item, index, rank: rank.TryGetValue(pathOf(item), out var r) ? r : int.MaxValue))
                .OrderBy(x => x.rank)
                .ThenBy(x => x.index)
                .Select(x => x.item)
                .ToList();
        }

        /// <summary>
        /// Legt die bewegten Elemente an die Einfügestelle. <paramref name="insertIndex"/> zählt in
        /// <paramref name="shown"/> vor dem Herausnehmen (0 = ganz vorne, Count = ans Ende).
        /// Bewegte Elemente behalten untereinander ihre Reihenfolge.
        /// </summary>
        public static List<string> Move(IReadOnlyList<string> shown, IEnumerable<string> moving, int insertIndex)
        {
            var set = new HashSet<string>(moving, Paths);
            insertIndex = Math.Clamp(insertIndex, 0, shown.Count);
            var moved = shown.Where(set.Contains).ToList();
            int before = shown.Take(insertIndex).Count(set.Contains);
            var result = shown.Where(p => !set.Contains(p)).ToList();
            result.InsertRange(insertIndex - before, moved);
            return result;
        }

        /// <summary>
        /// Fügt neu abgelegte Elemente an der Einfügestelle ein (Zählung wie bei <see cref="Move"/>).
        /// Stehen sie schon in der Liste, werden sie dorthin verschoben statt verdoppelt.
        /// </summary>
        public static List<string> Insert(IReadOnlyList<string> shown, IReadOnlyList<string> added, int insertIndex)
        {
            var set = new HashSet<string>(added, Paths);
            insertIndex = Math.Clamp(insertIndex, 0, shown.Count);
            int before = shown.Take(insertIndex).Count(set.Contains);
            var result = shown.Where(p => !set.Contains(p)).ToList();
            result.InsertRange(insertIndex - before, added.Distinct(Paths));
            return result;
        }
    }
}
