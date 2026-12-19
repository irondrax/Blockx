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

        public static void Forget(string path) => Cache.Remove(path);

        /// <summary>Anzahl der gespeicherten Symbole (für das Speicher-Protokoll).</summary>
        public static int CachedCount => Cache.Count;

        private static ImageSource? Load(string path, bool logErrors)
        {
            IShellItemImageFactory? factory = null;
            IntPtr hbm = IntPtr.Zero;
            try
            {
                SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
                int request = ShellItems.IsVirtual(path) ? VirtualRequestSize : RequestSize;
                var size = new NativeMethods.SIZE { cx = request, cy = request };
                if (factory.GetImage(size, SIIGBF_RESIZETOFIT, out hbm) != 0 || hbm == IntPtr.Zero)
                    return null;
                return FromHBitmap(hbm);
            }
            catch (Exception ex)
            {
                if (logErrors)
                    Log.Error($"Symbol konnte nicht geladen werden: {path}", ex);
                return null;
            }
            finally
            {
                if (hbm != IntPtr.Zero)
                    NativeMethods.DeleteObject(hbm);
                if (factory != null)
                    Marshal.ReleaseComObject(factory);
            }
        }

        /// <summary>
        /// Wandelt ein 32-bit-HBITMAP mit Alphakanal in ein WPF-Bild um.
        /// (Imaging.CreateBitmapSourceFromHBitmap verliert die Transparenz.)
        /// </summary>
        private static BitmapSource FromHBitmap(IntPtr hbm)
        {
            int read = NativeMethods.GetObject(hbm, Marshal.SizeOf<NativeMethods.DIBSECTION>(), out var ds);
            var bm = ds.dsBm;

            if (read > 0 && bm.bmBits != IntPtr.Zero && bm.bmBitsPixel == 32 && bm.bmWidth > 0 && bm.bmHeight > 0)
            {
                int width = bm.bmWidth;
                int height = bm.bmHeight;
                int stride = bm.bmWidthBytes;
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

                // Lückenlose Zeilen (32 bit: immer so), dann ggf. sauber auf die Anzeigegröße verkleinern
                if (stride == width * 4)
                {
                    pixels = IconPixels.Downscale(pixels, width, height, RequestSize, out width, out height);
                    stride = width * 4;
                }

                var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
                bmp.Freeze();
                return bmp;
            }

            var fallback = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            fallback.Freeze();
            return fallback;
        }
    }
}
