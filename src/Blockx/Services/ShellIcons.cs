using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Liefert das gleiche Symbol bzw. Vorschaubild wie der Explorer
    /// (über IShellItemImageFactory), inklusive Transparenz.
    /// </summary>
    public static class ShellIcons
    {
        // Ordner-Blöcke können viele Dateien zeigen -> Speicher begrenzen (je Symbol ca. 16 KB, höchstens ca. 24 MB)
        private const int MaxCacheEntries = 1500;
        private const int RequestSize = 64; // Pixel; wird mit 40 DIP angezeigt -> scharf bis 150 % Skalierung
        /// <summary>Bis zu dieser Größe liefert Windows Symbole ohne große Fassung ohne Rahmen.</summary>
        private const int SmallRequestSize = 48;

        /// <summary>
        /// Systemsymbole (Papierkorb, Dieser PC …) verkleinert Windows grob aus dem 256-Pixel-Bild (kantige Ränder) –
        /// deshalb groß holen und selbst sauber verkleinern.
        /// </summary>
        private const int VirtualRequestSize = 256;

        /// <summary>Symbol je Pfad samt Änderungszeit. Image = null: Laden ist fehlgeschlagen (nicht ständig neu versuchen).</summary>
        private static readonly BoundedCache<(DateTime Stamp, ImageSource? Image)> Cache = new(MaxCacheEntries);

        [ComImport]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(NativeMethods.SIZE size, int flags, out IntPtr phbm);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        private const int SIIGBF_RESIZETOFIT = 0x00;

        public static ImageSource? Get(string path, DateTime lastWrite)
        {
            bool known = Cache.TryGet(path, out var cached);
            if (known && cached.Stamp == lastWrite)
                return cached.Image;

            // Fehler nur beim ersten Mal protokollieren – nicht bei jeder Aktualisierung erneut
            bool failedBefore = known && cached.Image == null;
            var image = Load(path, logErrors: !failedBefore);
            Cache.Set(path, (lastWrite, image));
            return image;
        }

        /// <summary>Das Symbol, wenn es schon geladen ist (sofort, ohne Windows zu fragen) – sonst false.</summary>
        public static bool TryGetLoaded(string path, DateTime lastWrite, out ImageSource? image)
        {
            bool loaded = Cache.TryGet(path, out var cached) && cached.Stamp == lastWrite;
            image = loaded ? cached.Image : null;
            return loaded;
        }

        public static void Forget(string path) => Cache.Remove(path);

        /// <summary>Anzahl der gespeicherten Symbole (für das Speicher-Protokoll).</summary>
        public static int CachedCount => Cache.Count;

        private static ImageSource? Load(string path, bool logErrors)
        {
            IShellItemImageFactory? factory = null;
            try
            {
                SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
                return LoadImage(factory, ShellItems.IsVirtual(path) ? VirtualRequestSize : RequestSize);
            }
            catch (Exception ex)
            {
                if (logErrors)
                    Log.Error($"Symbol konnte nicht geladen werden: {path}", ex);
                return null;
            }
            finally
            {
                if (factory != null)
                    Marshal.ReleaseComObject(factory);
            }
        }

        /// <summary>
        /// Holt das Symbol in dieser Größe. Kleine Symbole ohne große Fassung setzt Windows in einen Rahmen –
        /// dann wird stattdessen die kleine Fassung genommen, die Windows ohne Rahmen liefert.
        /// </summary>
        private static BitmapSource? LoadImage(IShellItemImageFactory factory, int request)
        {
            IntPtr hbm = GetBitmap(factory, request);
            if (hbm == IntPtr.Zero)
                return null;
            try
            {
                if (ReadPixels(hbm) is not var (pixels, width, height))
                {
                    var fallback = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    fallback.Freeze();
                    return fallback;
                }
                if (request == RequestSize && IconPixels.HasShellFrame(pixels, width, height))
                {
                    if (ReadSmall(factory) is var (small, smallWidth, smallHeight))
                        (pixels, width, height) = (small, smallWidth, smallHeight);
                    else
                        IconPixels.EraseShellFrame(pixels, width, height);
                }

                // ggf. sauber auf die Anzeigegröße verkleinern
                pixels = IconPixels.Downscale(pixels, width, height, RequestSize, out width, out height);
                var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
                bmp.Freeze();
                return bmp;
            }
            finally
            {
                NativeMethods.DeleteObject(hbm);
            }
        }

        /// <summary>Die kleine Fassung des Symbols – null, wenn es sie nicht oder auch nur mit Rahmen gibt.</summary>
        private static (byte[] Pixels, int Width, int Height)? ReadSmall(IShellItemImageFactory factory)
        {
            IntPtr hbm = GetBitmap(factory, SmallRequestSize);
            if (hbm == IntPtr.Zero)
                return null;
            try
            {
                return ReadPixels(hbm) is var (pixels, width, height) && !IconPixels.HasShellFrame(pixels, width, height)
                    ? (pixels, width, height)
                    : null;
            }
            finally
            {
                NativeMethods.DeleteObject(hbm);
            }
        }

        private static IntPtr GetBitmap(IShellItemImageFactory factory, int request)
        {
            var size = new NativeMethods.SIZE { cx = request, cy = request };
            return factory.GetImage(size, SIIGBF_RESIZETOFIT, out var hbm) == 0 ? hbm : IntPtr.Zero;
        }

        /// <summary>
        /// Liest ein 32-bit-HBITMAP mit Alphakanal als vormultiplizierte Pixel (B, G, R, A, von oben nach unten);
        /// null bei anderen Formaten. (Imaging.CreateBitmapSourceFromHBitmap verliert die Transparenz.)
        /// </summary>
        private static (byte[] Pixels, int Width, int Height)? ReadPixels(IntPtr hbm)
        {
            int read = NativeMethods.GetObject(hbm, Marshal.SizeOf<NativeMethods.DIBSECTION>(), out var ds);
            var bm = ds.dsBm;
            int width = bm.bmWidth;
            int height = bm.bmHeight;
            int stride = width * 4; // 32 bit: Zeilen immer lückenlos
            if (read <= 0 || bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32 || width <= 0 || height <= 0 || bm.bmWidthBytes != stride)
                return null;

            var pixels = new byte[stride * height];
            Marshal.Copy(bm.bmBits, pixels, 0, pixels.Length);

            // Bottom-up-DIB (positive Höhe im Header) -> Zeilen umdrehen
            if (read >= Marshal.SizeOf<NativeMethods.DIBSECTION>() && ds.dsBmih.biHeight > 0)
            {
                var flipped = new byte[pixels.Length];
                for (int y = 0; y < height; y++)
                    Buffer.BlockCopy(pixels, y * stride, flipped, (height - 1 - y) * stride, stride);
                pixels = flipped;
            }

            // Manche Symbole haben gar keinen Alphakanal -> dann deckend anzeigen
            if (!IconPixels.HasAlpha(pixels))
                IconPixels.MakeOpaque(pixels);
            else
                IconPixels.EnsurePremultiplied(pixels);
            return (pixels, width, height);
        }
    }
}
