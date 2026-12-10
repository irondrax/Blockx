using System;
using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>
    /// Ordnet Symbole der Desktop-Ansicht (IFolderView2) den Einträgen der sichtbaren Symbolliste zu.
    /// Normalerweise haben beide denselben Index; sonst hilft nur ein eindeutiger Name.
    /// </summary>
    public static class ListIndexMap
    {
        /// <summary>
        /// Index in der Symbolliste für das Symbol mit Ansichtsindex <paramref name="viewIndex"/> und
        /// Anzeigenamen <paramref name="name"/>, oder -1, wenn es sich nicht sicher zuordnen lässt.
        /// </summary>
        /// <param name="listName">liefert den Namen eines Listeneintrags (null = unbekannt)</param>
        /// <param name="allListNames">alle Namen der Liste – nur abgefragt, wenn der Index nicht passt</param>
        public static int Find(int viewIndex, string? name, int listCount, Func<int, string?> listName,
            Func<IReadOnlyList<string?>> allListNames)
        {
            if (string.IsNullOrEmpty(name))
                return -1;
            if (viewIndex >= 0 && viewIndex < listCount && listName(viewIndex) == name)
                return viewIndex;

            var names = allListNames();
            int found = -1;
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] != name)
                    continue;
                if (found >= 0)
                    return -1; // gleichnamig -> nicht eindeutig
                found = i;
            }
            return found;
        }

        /// <summary>Wie viele Einträge der Liste diesen Namen tragen.</summary>
        public static int CountOf(IReadOnlyList<string?> names, string? name)
        {
            int count = 0;
            foreach (var n in names)
                if (n == name)
                    count++;
            return count;
        }
    }
}
