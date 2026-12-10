using System;
using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>
    /// Plätze für die echten Desktop-Symbole hinter einem Block: ein Raster im Abstand der
    /// Desktop-Symbole, mittig im Block. Neuere Windows-Versionen lassen keine übereinanderliegenden
    /// Desktop-Symbole zu und schieben gestapelte Symbole auf freie Plätze neben den Block –
    /// deshalb bekommt jedes Symbol einen eigenen Platz.
    /// </summary>
    internal static class IconSlots
    {
        /// <summary>Linke obere Ecken (physische Pixel) für <paramref name="count"/> Symbole.</summary>
        /// <remarks>Passen nicht alle hinein, teilen sich die übrigen die Plätze reihum.</remarks>
        public static List<(int X, int Y)> Behind(int left, int top, int right, int bottom, int spacingX, int spacingY, int count)
        {
            var result = new List<(int X, int Y)>(Math.Max(0, count));
            if (count <= 0)
                return result;
            spacingX = Math.Max(1, spacingX);
            spacingY = Math.Max(1, spacingY);
            int width = Math.Max(0, right - left);
            int height = Math.Max(0, bottom - top);

            int columns = Math.Max(1, width / spacingX);
            int rows = Math.Max(1, height / spacingY);
            int slots = columns * rows;

            // Raster mittig in den Block legen
            int originX = left + (width - columns * spacingX) / 2;
            int originY = top + (height - rows * spacingY) / 2;

            for (int i = 0; i < count; i++)
            {
                int slot = i % slots;
                result.Add((originX + slot % columns * spacingX, originY + slot / columns * spacingY));
            }
            return result;
        }

        /// <summary>
        /// Plätze rechts außerhalb des virtuellen Bildschirms (dort ist kein Monitor): Symbole liegen dort
        /// unsichtbar, solange ein Block bewegt wird. Jedes Symbol bekommt einen eigenen Platz.
        /// </summary>
        public static List<(int X, int Y)> Offscreen(int virtualLeft, int virtualTop, int virtualRight, int virtualBottom,
            int spacingX, int spacingY, int count)
        {
            var result = new List<(int X, int Y)>(Math.Max(0, count));
            if (count <= 0)
                return result;
            spacingX = Math.Max(1, spacingX);
            spacingY = Math.Max(1, spacingY);
            int rows = Math.Max(1, Math.Max(0, virtualBottom - virtualTop) / spacingY);
            int originX = virtualRight + 2 * spacingX;   // deutlich neben dem letzten Monitor
            for (int i = 0; i < count; i++)
                result.Add((originX + i / rows * spacingX, virtualTop + i % rows * spacingY));
            return result;
        }
    }
}
