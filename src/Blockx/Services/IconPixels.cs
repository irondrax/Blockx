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

        /// <summary>So weit innen (Pixel) muss hinter dem Rahmen alles leer sein.</summary>
        private const int FrameGapFrom = 3, FrameGapTo = 5;

        /// <summary>
        /// Hat Windows ein kleines Symbol in einen Rahmen gesetzt? Fehlt einem Symbol die große Fassung, liefert Windows
        /// es klein in der Mitte, mit einer dünnen, durchscheinenden Linie ringsum am Bildrand.
        /// Erkannt wird nur genau das: gleichmäßige schwache Linie am Rand und dahinter ringsum nichts.
        /// </summary>
        public static bool HasShellFrame(byte[] pixels, int width, int height)
        {
            if (width != height || width < 32 || pixels.Length < width * height * 4)
                return false;

            int A(int side, int along, int depth)
            {
                int last = width - 1;
                var (x, y) = side switch
                {
                    0 => (along, depth),
                    1 => (along, last - depth),
                    2 => (depth, along),
                    _ => (last - depth, along)
                };
                return pixels[(y * width + x) * 4 + 3];
            }

            int min = 255, max = 0;
            for (int side = 0; side < 4; side++)
            {
                for (int i = FrameGapFrom; i < width - FrameGapFrom; i++) // ohne die Ecken (abgerundet)
                {
                    int line = Math.Max(A(side, i, 0), A(side, i, 1));
                    min = Math.Min(min, line);
                    max = Math.Max(max, line);
                    for (int depth = FrameGapFrom; depth <= FrameGapTo; depth++)
                    {
                        if (i >= depth && i < width - depth && A(side, i, depth) > 8)
                            return false;
                    }
                }
            }
            return min >= 5 && max <= 160 && max - min <= 32;
        }

        /// <summary>Löscht den Rahmen am Bildrand (nur sinnvoll nach <see cref="HasShellFrame"/>).</summary>
        public static void EraseShellFrame(byte[] pixels, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (Math.Min(Math.Min(x, y), Math.Min(width - 1 - x, height - 1 - y)) < FrameGapFrom)
                        Array.Clear(pixels, (y * width + x) * 4, 4);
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
