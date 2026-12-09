using System;
using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>
    /// Aufbau des Zieh-Formats „Shell IDList Array“ (CIDA): Anzahl, Offset der Eltern-PIDL,
    /// dann je Element ein Offset – alles relativ zum Anfang der Daten.
    /// </summary>
    internal static class Cida
    {
        /// <returns>Offsets von Eltern- und Element-PIDLs; null, wenn die Daten nicht dazu passen.</returns>
        public static (int Parent, List<int> Children)? Parse(byte[] data)
        {
            if (data.Length < 8)
                return null;
            int count = BitConverter.ToInt32(data, 0);
            if (count <= 0 || count > 100_000 || 4L + (count + 1L) * 4 > data.Length)
                return null;

            int parent = BitConverter.ToInt32(data, 4);
            if (parent < 0 || parent >= data.Length)
                return null;
            var children = new List<int>(count);
            for (int i = 1; i <= count; i++)
            {
                int offset = BitConverter.ToInt32(data, 4 + i * 4);
                if (offset < 0 || offset >= data.Length)
                    return null;
                children.Add(offset);
            }
            return (parent, children);
        }
    }
}
