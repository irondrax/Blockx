using System;
using System.Globalization;

namespace Blockx.Services
{
    /// <summary>
    /// Suche im Block: passt ein Dateiname zur Eingabe? Groß-/Kleinschreibung und Akzente zählen nicht
    /// (ü = u), mehrere Wörter müssen alle vorkommen – in beliebiger Reihenfolge.
    /// </summary>
    public static class ItemSearch
    {
        private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
        private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace
                                               | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

        /// <summary>Ist die Eingabe leer (nur Leerzeichen)? Dann wird nicht gefiltert.</summary>
        public static bool IsEmpty(string? query) => string.IsNullOrWhiteSpace(query);

        public static bool Matches(string? name, string? query)
        {
            if (IsEmpty(query))
                return true;
            if (string.IsNullOrEmpty(name))
                return false;
            foreach (var word in query!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Compare.IndexOf(name, word, Options) < 0)
                    return false;
            }
            return true;
        }
    }
}
