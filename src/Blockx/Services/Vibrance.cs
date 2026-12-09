using System;

namespace Blockx.Services
{
    /// <summary>Kräftigere Farben für den Liquid-Glass-Stil: Sättigung und Helligkeit eines Pbgra32-Bildes anheben.</summary>
    internal static class Vibrance
    {
        public const double Saturation = 1.4;
        public const double Brightness = 1.06;

        /// <summary>
        /// Rechnet <paramref name="source"/> (Pbgra32: Blau, Grün, Rot, Alpha – vormultipliziert) in ein neues Array um.
        /// Alpha bleibt gleich, Farbwerte bleiben zwischen 0 und Alpha.
        /// </summary>
        public static byte[] Apply(byte[] source, double saturation = Saturation, double brightness = Brightness)
        {
            var result = new byte[source.Length];
            for (int i = 0; i + 3 < source.Length; i += 4)
            {
                double b = source[i], g = source[i + 1], r = source[i + 2];
                byte a = source[i + 3];
                double gray = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                result[i] = Clamp((gray + (b - gray) * saturation) * brightness, a);
                result[i + 1] = Clamp((gray + (g - gray) * saturation) * brightness, a);
                result[i + 2] = Clamp((gray + (r - gray) * saturation) * brightness, a);
                result[i + 3] = a;
            }
            return result;
        }

        private static byte Clamp(double value, byte max) => (byte)Math.Clamp(Math.Round(value), 0, max);
    }
}
