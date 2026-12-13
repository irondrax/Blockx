using System;

namespace Blockx.Services
{
    /// <summary>
    /// Liest die Windows-Akzentfarben (ohne WPF, damit es sich testen lässt). Farben als 0xAARRGGBB.
    /// </summary>
    internal static class AccentPalette
    {
        /// <summary>Windows-11-Standardblau: Akzent für helle Oberflächen (dunkler) und für dunkle (heller).</summary>
        public const uint DefaultOnLight = 0xFF005FB8;
        public const uint DefaultOnDark = 0xFF60CDFF;
        public const uint DefaultBase = 0xFF0078D4;

        /// <summary>
        /// „AccentPalette“ (Explorer\Accent): 8 Farben zu je 4 Byte (R, G, B, A) – hell 3, hell 2, hell 1, Basis,
        /// dunkel 1, dunkel 2, dunkel 3, …. Windows 11 nutzt auf hellem Grund „dunkel 1“, auf dunklem „hell 2“.
        /// </summary>
        public static (uint OnLight, uint OnDark, uint Base)? FromPalette(byte[]? palette)
        {
            if (palette == null || palette.Length < 32)
                return null;
            uint At(int index)
            {
                int i = index * 4;
                return 0xFF000000u | ((uint)palette[i] << 16) | ((uint)palette[i + 1] << 8) | palette[i + 2];
            }
            return (At(4), At(1), At(3));
        }

        /// <summary>„AccentColor“ (DWM) ist als 0xAABBGGRR gespeichert.</summary>
        public static uint FromAbgr(int value)
        {
            uint v = unchecked((uint)value);
            uint r = v & 0xFF, g = (v >> 8) & 0xFF, b = (v >> 16) & 0xFF;
            return 0xFF000000u | (r << 16) | (g << 8) | b;
        }

        /// <summary>Text auf einer Akzentfläche: schwarz auf hellen, weiß auf dunklen Farben.</summary>
        public static uint TextOn(uint argb)
        {
            double r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
            double luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            return luminance > 150 ? 0xFF000000 : 0xFFFFFFFF;
        }
    }
}
