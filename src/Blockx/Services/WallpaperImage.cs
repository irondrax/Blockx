using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Blockx.Native;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>
    /// Ein verkleinertes Bild des gesamten Desktop-Hintergrunds (alle Bildschirme).
    /// Die Blöcke zeichnen daraus den Ausschnitt hinter sich – unscharf für den Glaseffekt.
    /// Dadurch sind auch die verdeckten Desktop-Symbole hinter einem Block nie zu sehen.
    /// </summary>
    public sealed class WallpaperImage : IDisposable
    {
        /// <summary>Verkleinerungsfaktor (1/4 der echten Auflösung reicht, die Unschärfe verdeckt den Rest).</summary>
        public const double Scale = 0.25;

        private readonly Dispatcher _dispatcher;
        private readonly DispatcherTimer _reloadTimer;

        public WallpaperImage(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _reloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            _reloadTimer.Tick += (_, _) =>
            {
                _reloadTimer.Stop();
                Reload();
            };

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Reload();
        }

        /// <summary>Das Bild (eingefroren, darf von allen Fenstern genutzt werden).</summary>
        public BitmapSource? Image { get; private set; }

        private BitmapSource? _vibrant;

        /// <summary>
        /// Das Bild mit kräftigeren Farben (für den Liquid-Glass-Stil). Wird erst bei Bedarf und
        /// einmal je Bildwechsel aus den zwischengespeicherten Pixeln erzeugt.
        /// </summary>
        public BitmapSource? VibrantImage
        {
            get
            {
                if (_vibrant != null)
                    return _vibrant;
                var pixels = _pixels;
                if (pixels == null || _pixelWidth <= 0 || _pixelHeight <= 0)
                    return Image;
                var vibrant = BitmapSource.Create(_pixelWidth, _pixelHeight, 96, 96, PixelFormats.Pbgra32, null,
                    Vibrance.Apply(pixels), _pixelWidth * 4);
                vibrant.Freeze();
                return _vibrant = vibrant;
            }
        }

        private byte[]? _pixels;
        private int _pixelWidth;
        private int _pixelHeight;

        /// <summary>Linke obere Ecke des virtuellen Desktops in physischen Pixeln.</summary>
        internal NativeMethods.POINT Origin { get; private set; }

        /// <summary>Wird ausgelöst, wenn sich das Hintergrundbild oder die Bildschirme geändert haben.</summary>
        public event Action? Changed;

        /// <summary>Rechnet ein Bildschirmrechteck (physische Pixel) in Bildkoordinaten um.</summary>
        public Rect ToImageRect(double left, double top, double width, double height) =>
            new((left - Origin.X) * Scale, (top - Origin.Y) * Scale, Math.Max(1, width * Scale), Math.Max(1, height * Scale));

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop || e.Category == UserPreferenceCategory.General)
                _dispatcher.BeginInvoke(ScheduleReload);
        }

        private void OnDisplaySettingsChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(() =>
        {
            _forceReload = true; // Bildschirme geändert: immer neu zeichnen
            ScheduleReload();
        });

        private bool _forceReload;
        private string? _signature;

        public void ScheduleReload()
        {
            _reloadTimer.Stop();
            _reloadTimer.Start();
        }

        // =====================================================================
        //  Bild zusammensetzen
        // =====================================================================

        private void Reload()
        {
            bool force = _forceReload;
            _forceReload = false;
            try
            {
                // Windows meldet „Allgemein“ bei vielen Einstellungen (Farben, Design …):
                // nur neu laden, wenn sich am Hintergrund selbst etwas geändert hat
                if (!Render(force))
                    return;
            }
            catch (Exception ex)
            {
                Log.Error("Hintergrundbild konnte nicht gelesen werden", ex);
            }
            Changed?.Invoke();
        }

        /// <returns>false, wenn das Bild unverändert geblieben ist.</returns>
        private bool Render(bool force)
        {
            var monitors = new List<(NativeMethods.RECT Rect, string? Path)>();
            var position = WallpaperPosition.Fill;
            var background = Colors.Black;

            IDesktopWallpaper? wallpaper = null;
            try
            {
                wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                if (wallpaper.GetPosition(out var pos) >= 0)
                    position = pos;
                if (wallpaper.GetBackgroundColor(out uint colorRef) >= 0)
                    background = Color.FromRgb((byte)(colorRef & 0xFF), (byte)((colorRef >> 8) & 0xFF), (byte)((colorRef >> 16) & 0xFF));

                if (wallpaper.GetMonitorDevicePathCount(out uint count) >= 0)
                {
                    for (uint i = 0; i < count; i++)
                    {
                        if (wallpaper.GetMonitorDevicePathAt(i, out string id) < 0 || string.IsNullOrEmpty(id))
                            continue;
                        if (wallpaper.GetMonitorRECT(id, out var rect) < 0 || rect.Right <= rect.Left)
                            continue;
                        wallpaper.GetWallpaper(id, out string? path);
                        monitors.Add((rect, path));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Hintergrund (IDesktopWallpaper) nicht verfügbar", ex);
            }
            finally
            {
                if (wallpaper != null)
                    Marshal.ReleaseComObject(wallpaper);
            }

            if (monitors.Count == 0)
            {
                // Notlösung: gesamter virtueller Bildschirm, ein Bild
                var rect = new NativeMethods.RECT
                {
                    Left = (int)SystemParameters.VirtualScreenLeft,
                    Top = (int)SystemParameters.VirtualScreenTop,
                    Right = (int)(SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth),
                    Bottom = (int)(SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
                };
                monitors.Add((rect, null));
            }

            string signature = Signature(position, background, monitors);
            if (!force && Image != null && signature == _signature)
                return false;
            _signature = null; // erst nach erfolgreichem Zeichnen setzen

            // Gesamtfläche aller Bildschirme
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            foreach (var (r, _) in monitors)
            {
                left = Math.Min(left, r.Left);
                top = Math.Min(top, r.Top);
                right = Math.Max(right, r.Right);
                bottom = Math.Max(bottom, r.Bottom);
            }
            Origin = new NativeMethods.POINT { X = left, Y = top };

            int width = Math.Max(1, (int)Math.Ceiling((right - left) * Scale));
            int height = Math.Max(1, (int)Math.Ceiling((bottom - top) * Scale));

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, height));

                if (position == WallpaperPosition.Span)
                {
                    var path = FirstExisting(monitors);
                    var image = LoadImage(path, width);
                    if (image != null)
                        DrawImage(dc, image.Value, new Rect(0, 0, width, height), WallpaperPosition.Fill);
                }
                else
                {
                    foreach (var (r, path) in monitors)
                    {
                        var area = new Rect((r.Left - left) * Scale, (r.Top - top) * Scale, (r.Right - r.Left) * Scale, (r.Bottom - r.Top) * Scale);
                        var image = LoadImage(ResolvePath(path), (int)Math.Ceiling(area.Width));
                        if (image == null)
                            continue;
                        dc.PushClip(new RectangleGeometry(area));
                        DrawImage(dc, image.Value, area, position);
                        dc.Pop();
                    }
                }
            }

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();

            // Pixel für die Farbanpassung der Blöcke einmal auslesen (Viertelgröße, ca. 1 MB)
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            _pixels = pixels;
            _pixelWidth = width;
            _pixelHeight = height;

            _vibrant = null;
            Image = bitmap;
            _signature = signature;
            return true;
        }

        /// <summary>Alles, wovon das Bild abhängt: Lage, Farbe, Bildschirme, Bilddateien samt Änderungszeit.</summary>
        private static string Signature(WallpaperPosition position, Color background,
            List<(NativeMethods.RECT Rect, string? Path)> monitors)
        {
            var text = new System.Text.StringBuilder();
            text.Append((int)position).Append('|').Append(background.ToString());
            foreach (var (r, path) in monitors)
            {
                text.Append('|').Append(r.Left).Append(',').Append(r.Top).Append(',').Append(r.Right).Append(',').Append(r.Bottom);
                var resolved = ResolvePath(path);
                text.Append('|').Append(resolved);
                if (resolved != null)
                {
                    try
                    {
                        var info = new FileInfo(resolved);
                        text.Append('|').Append(info.LastWriteTimeUtc.Ticks).Append(',').Append(info.Length);
                    }
                    catch
                    {
                        text.Append("|?");
                    }
                }
            }
            return text.ToString();
        }

        /// <summary>
        /// Durchschnittsfarbe des Hintergrundbilds in einem Bildschirmbereich (physische Pixel).
        /// null, solange kein Bild geladen ist oder der Bereich außerhalb liegt.
        /// </summary>
        internal Color? AverageColor(NativeMethods.RECT rect)
        {
            var pixels = _pixels;
            int w = _pixelWidth, h = _pixelHeight;
            if (pixels == null || w <= 0 || h <= 0)
                return null;

            int x0 = Math.Clamp((int)((rect.Left - Origin.X) * Scale), 0, w);
            int x1 = Math.Clamp((int)Math.Ceiling((rect.Right - Origin.X) * Scale), 0, w);
            int y0 = Math.Clamp((int)((rect.Top - Origin.Y) * Scale), 0, h);
            int y1 = Math.Clamp((int)Math.Ceiling((rect.Bottom - Origin.Y) * Scale), 0, h);
            if (x1 <= x0 || y1 <= y0)
                return null;

            // höchstens einige tausend Stichproben – schnell genug für jede Mausbewegung
            int step = Math.Max(1, (int)Math.Sqrt((x1 - x0) * (double)(y1 - y0) / 4000.0));
            long r = 0, g = 0, b = 0, n = 0;
            for (int y = y0; y < y1; y += step)
            {
                int row = y * w * 4;
                for (int x = x0; x < x1; x += step)
                {
                    int i = row + x * 4; // Pbgra32: Blau, Grün, Rot, Alpha
                    b += pixels[i];
                    g += pixels[i + 1];
                    r += pixels[i + 2];
                    n++;
                }
            }
            return n == 0 ? null : Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }

        private static string? FirstExisting(List<(NativeMethods.RECT Rect, string? Path)> monitors)
        {
            foreach (var (_, path) in monitors)
            {
                var resolved = ResolvePath(path);
                if (resolved != null)
                    return resolved;
            }
            return ResolvePath(null);
        }

        /// <summary>Pfad des Bildes; bei Spotlight/Diashow ggf. die von Windows zwischengespeicherte Kopie.</summary>
        private static string? ResolvePath(string? path)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return path;
            var transcoded = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return File.Exists(transcoded) ? transcoded : null;
        }

        /// <summary>Lädt ein Bild verkleinert; liefert auch die Originalgröße (für „Zentriert“).</summary>
        private static (BitmapSource Bitmap, double OriginalWidth, double OriginalHeight)? LoadImage(string? path, int targetWidth)
        {
            if (path == null)
                return null;
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                double originalWidth = frame.PixelWidth;
                double originalHeight = frame.PixelHeight;

                stream.Position = 0;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                // doppelte Zielbreite als Reserve für „Füllen“ (Bild wird beschnitten)
                image.DecodePixelWidth = (int)Math.Min(originalWidth, Math.Max(64, targetWidth * 2));
                image.EndInit();
                image.Freeze();
                return (image, originalWidth, originalHeight);
            }
            catch (Exception ex)
            {
                Log.Error($"Hintergrundbild konnte nicht geladen werden: {path}", ex);
                return null;
            }
        }

        private static void DrawImage(DrawingContext dc, (BitmapSource Bitmap, double OriginalWidth, double OriginalHeight) image,
            Rect area, WallpaperPosition position)
        {
            double iw = image.OriginalWidth * Scale;
            double ih = image.OriginalHeight * Scale;
            if (iw <= 0 || ih <= 0)
                return;

            switch (position)
            {
                case WallpaperPosition.Stretch:
                    dc.DrawImage(image.Bitmap, area);
                    break;

                case WallpaperPosition.Fit:
                {
                    double s = Math.Min(area.Width / iw, area.Height / ih);
                    dc.DrawImage(image.Bitmap, Centered(area, iw * s, ih * s));
                    break;
                }

                case WallpaperPosition.Center:
                    dc.DrawImage(image.Bitmap, Centered(area, iw, ih));
                    break;

                case WallpaperPosition.Tile:
                {
                    var brush = new ImageBrush(image.Bitmap)
                    {
                        TileMode = TileMode.Tile,
                        Viewport = new Rect(area.X, area.Y, iw, ih),
                        ViewportUnits = BrushMappingMode.Absolute
                    };
                    dc.DrawRectangle(brush, null, area);
                    break;
                }

                default: // Füllen
                {
                    double s = Math.Max(area.Width / iw, area.Height / ih);
                    dc.DrawImage(image.Bitmap, Centered(area, iw * s, ih * s));
                    break;
                }
            }
        }

        private static Rect Centered(Rect area, double w, double h) =>
            new(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);

        public void Dispose()
        {
            _reloadTimer.Stop();
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        }

        // =====================================================================
        //  IDesktopWallpaper (dokumentierte Windows-Schnittstelle)
        // =====================================================================

        private enum WallpaperPosition
        {
            Center = 0,
            Tile = 1,
            Stretch = 2,
            Fit = 3,
            Fill = 4,
            Span = 5
        }

        [ComImport]
        [Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
        private class DesktopWallpaperClass
        {
        }

        [ComImport]
        [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            [PreserveSig]
            int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

            [PreserveSig]
            int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] out string? wallpaper);

            [PreserveSig]
            int GetMonitorDevicePathAt(uint monitorIndex, [MarshalAs(UnmanagedType.LPWStr)] out string monitorId);

            [PreserveSig]
            int GetMonitorDevicePathCount(out uint count);

            [PreserveSig]
            int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId, out NativeMethods.RECT displayRect);

            [PreserveSig]
            int SetBackgroundColor(uint color);

            [PreserveSig]
            int GetBackgroundColor(out uint color);

            [PreserveSig]
            int SetPosition(WallpaperPosition position);

            [PreserveSig]
            int GetPosition(out WallpaperPosition position);
        }
    }
}
