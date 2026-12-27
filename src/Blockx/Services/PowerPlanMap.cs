using System;
using System.Collections.Generic;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>Ein in Windows vorhandener Energieplan.</summary>
    public sealed record PowerPlan(Guid Id, string Name);

    /// <summary>
    /// Ordnet den vier Stufen des Energie-Widgets die Energiepläne dieses PCs zu:
    /// eigene Wahl, sonst nach dem Namen, sonst die Standardpläne von Windows.
    /// </summary>
    public static class PowerPlanMap
    {
        public const string Absent = "absent";
        public const string Minimum = "min";
        public const string Balanced = "balanced";
        public const string Maximum = "max";

        /// <summary>Eine Stufe: Schlüssel, Beschriftung, Standardplan von Windows (leer, wenn es keinen gibt) und Namen, an denen ein Plan zu erkennen ist.</summary>
        public sealed record Level(string Key, string Title, Guid Standard, string[] Names);

        public static readonly IReadOnlyList<Level> Levels = new[]
        {
            // Niemand am Rechner – dafür hat Windows keinen eigenen Plan
            new Level(Absent, "Absent", Guid.Empty, new[] { "Absent", "Abwesend", "Away" }),
            new Level(Minimum, "Minimum", new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"),
                new[] { "Minimum", "Energiesparmodus", "Power saver" }),
            new Level(Balanced, "Ausbalanciert", new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"),
                new[] { "Ausbalanciert", "Balanced" }),
            new Level(Maximum, "Maximum", new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"),
                new[] { "Maximum", "Höchstleistung", "High performance", "Ultimative Leistung", "Ultimate Performance" })
        };

        /// <summary>Der Plan je Stufe. Stufen ohne passenden Plan fehlen im Ergebnis.</summary>
        public static Dictionary<string, PowerPlan> Resolve(IReadOnlyList<PowerPlan> plans, IReadOnlyDictionary<string, Guid>? chosen)
        {
            var result = new Dictionary<string, PowerPlan>();

            // Eigene Wahl zuerst – ein inzwischen gelöschter Plan zählt nicht
            foreach (var level in Levels)
            {
                if (chosen != null && chosen.TryGetValue(level.Key, out var id) && plans.FirstOrDefault(p => p.Id == id) is { } plan)
                    result[level.Key] = plan;
            }

            // Automatisch nur Pläne, die noch keine Stufe hat: sonst wären zwei Stufen zugleich aktiv
            foreach (var level in Levels.Where(l => !result.ContainsKey(l.Key)))
            {
                var free = plans.Where(p => result.Values.All(used => used.Id != p.Id)).ToList();
                var match = ByName(free, level.Names[0])
                            ?? free.FirstOrDefault(p => p.Id == level.Standard)
                            ?? level.Names.Skip(1).Select(name => ByName(free, name)).FirstOrDefault(p => p != null);
                if (match != null)
                    result[level.Key] = match;
            }
            return result;
        }

        private static PowerPlan? ByName(IEnumerable<PowerPlan> plans, string name) =>
            plans.FirstOrDefault(p => string.Equals(p.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Text der Laufzeit: „2 Tage 3 Std 14 Min“, führende Nullen entfallen.</summary>
    public static class UptimeText
    {
        public static string Format(TimeSpan uptime)
        {
            var text = $"{uptime.Minutes} Min";
            if (uptime.TotalHours >= 1)
                text = $"{uptime.Hours} Std {text}";
            if (uptime.TotalDays >= 1)
                text = $"{uptime.Days} {(uptime.Days == 1 ? "Tag" : "Tage")} {text}";
            return text;
        }
    }
}
