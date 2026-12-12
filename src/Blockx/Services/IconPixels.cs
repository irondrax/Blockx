using System;

namespace Blockx.Services
{
    /// <summary>
    /// Bearbeitet die Pixel eines Symbols (32 bit, Reihenfolge B, G, R, A, ohne Lücken am Zeilenende) – ohne WPF,
    /// damit es sich testen lässt.
    /// </summary>
    internal static class IconPixels
    {
        /// <summary>Hat irgendein Pixel einen Alphawert? (Manche Symbole haben gar keinen Alphakanal.)</summary>
        public static bool HasAlpha(byte[] pixels)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                if (pixels[i] != 0)
                    return true;
            return false;
        }

        /// <summary>Macht alle Pixel deckend.</summary>
        public static void MakeOpaque(byte[] pixels)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
        }

        /// <summary>
        /// WPF erwartet vormultiplizierte Farben (Farbe ≤ Alpha). Liefert Windows die Farben unvormultipliziert
        /// (erkennbar an einer Farbe größer als ihr Alpha), werden sie umgerechnet – sonst wirken halbtransparente
        /// Ränder zu hell und hart. Rückgabe: ob umgerechnet wurde.
        /// </summary>
        public static bool EnsurePremultiplied(byte[] pixels)
        {
            bool straight = false;
            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                byte a = pixels[i + 3];
                if (pixels[i] > a || pixels[i + 1] > a || pixels[i + 2] > a)
                {
                    straight = true;
                    break;
                }
            }
            if (!straight)
                return false;
            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                int a = pixels[i + 3];
                pixels[i] = (byte)((pixels[i] * a + 127) / 255);
                pixels[i + 1] = (byte)((pixels[i + 1] * a + 127) / 255);
                pixels[i + 2] = (byte)((pixels[i + 2] * a + 127) / 255);
            }
            return true;
        }

        /// <summary>
        /// Verkleinert ein (vormultipliziertes) Bild so, dass es in <paramref name="target"/> × <paramref name="target"/>
        /// passt – jedes Zielpixel ist der Mittelwert der Pixel, die es abdeckt (glatte Ränder). Kleinere Bilder
        /// bleiben unverändert.
        /// </summary>
        public static byte[] Downscale(byte[] pixels, int width, int height, int target, out int newWidth, out int newHeight)
        {
            newWidth = width;
            newHeight = height;
            if (target <= 0 || (width <= target && height <= target))
                return pixels;

            double scale = Math.Min((double)target / width, (double)target / height);
            newWidth = Math.Max(1, (int)Math.Round(width * scale));
            newHeight = Math.Max(1, (int)Math.Round(height * scale));

            var result = new byte[newWidth * newHeight * 4];
            int stride = width * 4;
            for (int y = 0; y < newHeight; y++)
            {
                int y0 = y * height / newHeight;
                int y1 = Math.Max(y0 + 1, (y + 1) * height / newHeight);
                for (int x = 0; x < newWidth; x++)
                {
                    int x0 = x * width / newWidth;
                    int x1 = Math.Max(x0 + 1, (x + 1) * width / newWidth);
                    long b = 0, g = 0, r = 0, a = 0;
                    for (int sy = y0; sy < y1; sy++)
                    {
                        int row = sy * stride;
                        for (int sx = x0; sx < x1; sx++)
                        {
                            int i = row + sx * 4;
                            b += pixels[i];
                            g += pixels[i + 1];
                            r += pixels[i + 2];
                            a += pixels[i + 3];
                        }
                    }
                    int count = (y1 - y0) * (x1 - x0);
                    int o = (y * newWidth + x) * 4;
                    result[o] = (byte)((b + count / 2) / count);
                    result[o + 1] = (byte)((g + count / 2) / count);
                    result[o + 2] = (byte)((r + count / 2) / count);
                    result[o + 3] = (byte)((a + count / 2) / count);
                }
            }
            return result;
        }
    }
}
