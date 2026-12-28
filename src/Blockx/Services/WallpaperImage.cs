using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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
            // Erst nach dem ersten Anzeigen der Blöcke laden – das Dekodieren soll den Start nicht aufhalten.
            // Danach meldet Changed das Bild, die Blöcke zeichnen dann ihren Glaseffekt.
            dispatcher.BeginInvoke(DispatcherPriority.Background, Reload);
        }

        /// <summary>Das Bild (eingefroren, darf von allen Fenstern genutzt werden).</summary>
        public BitmapSource? Image { get; private set; }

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

        private const int MaxLoadRetries = 3;
        private int _loadRetries;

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
            var scene = new Scene(position, background, monitors, left, top, right, bottom, signature);

            int width = Math.Max(1, (int)Math.Ceiling((right - left) * Scale));
            int height = Math.Max(1, (int)Math.Ceiling((bottom - top) * Scale));

            // Viertelgroße Bilder je Bildschirm (bei „Span“ eins für alle)
            var images = new List<LoadedImage?>();
            bool failed = false;
            if (position == WallpaperPosition.Span)
            {
                var path = FirstExisting(monitors);
                images.Add(LoadImage(path, width));
                failed = path != null && images[0] == null;
            }
            else
            {
                // Zeigen mehrere Bildschirme dasselbe Bild in derselben Größe, reicht es einmal im Speicher
                var loaded = new Dictionary<(string?, int), LoadedImage?>();
                foreach (var (r, original) in monitors)
                {
                    var path = ResolvePath(original);
                    var key = (path, (int)Math.Ceiling((r.Right - r.Left) * Scale));
                    if (!loaded.TryGetValue(key, out var image))
                        loaded[key] = image = LoadImage(path, key.Item2);
                    images.Add(image);
                    failed |= path != null && image == null;
                }
            }

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                Compose(dc, Scale, scene, images);

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();

            Image = bitmap;
            _signature = signature;
            if (!failed)
            {
                _loadRetries = 0;
            }
            else if (_loadRetries < MaxLoadRetries)
            {
                // Windows schreibt das Bild vielleicht gerade noch – gleich noch einmal versuchen
                _loadRetries++;
                _signature = null;
                ScheduleReload();
            }
            _scene = scene;
            _quarterLoaded = images.Select(i => i != null).ToList(); // die Bilder selbst braucht danach niemand mehr
            PrepareFullResolution(scene);
            return true;
        }

        // =====================================================================
        //  Ausschnitt in voller Auflösung (Abdeckung beim Verschieben eines Blocks)
        // =====================================================================

        private sealed record Scene(WallpaperPosition Position, Color Background,
            List<(NativeMethods.RECT Rect, string? Path)> Monitors, int Left, int Top, int Right, int Bottom, string Signature);

        private Scene? _scene;
        private List<bool>? _quarterLoaded;
        private List<LoadedImage?>? _fullImages;
        private string? _fullSignature;

        /// <summary>Lädt die Bilder in Bildschirmgröße im Hintergrund vor (eingefroren, für alle Threads).</summary>
        private void PrepareFullResolution(Scene scene)
        {
            Task.Run(() =>
            {
                var images = new List<LoadedImage?>();
                if (scene.Position == WallpaperPosition.Span)
                {
                    images.Add(LoadImageFor(FirstExisting(scene.Monitors), scene.Right - scene.Left, scene.Bottom - scene.Top));
                }
                else
                {
                    var loaded = new Dictionary<(string?, int, int), LoadedImage?>();
                    foreach (var (r, path) in scene.Monitors)
                    {
                        var key = (ResolvePath(path), r.Right - r.Left, r.Bottom - r.Top);
                        if (!loaded.TryGetValue(key, out var image))
                            loaded[key] = image = LoadImageFor(key.Item1, key.Item2, key.Item3);
                        images.Add(image);
                    }
                }
                _dispatcher.BeginInvoke(() =>
                {
                    if (_scene?.Signature != scene.Signature)
                        return; // inzwischen anderer Hintergrund
                    _fullImages = images;
                    _fullSignature = scene.Signature;
                });
            });
        }

        /// <summary>
        /// Der Hintergrund eines Bildschirmbereichs (physische Pixel) in voller Auflösung – genau so, wie
        /// der Desktop ihn ohne Symbole zeigt. null, solange die Bilder noch nicht geladen sind oder eines
        /// fehlt (lieber keine Abdeckung als eine falsche).
        /// </summary>
        internal BitmapSource? RenderRegion(NativeMethods.RECT region)
        {
            var scene = _scene;
            var full = _fullImages;
            var quarter = _quarterLoaded;
            if (scene == null || full == null || quarter == null || _fullSignature != scene.Signature)
                return null;
            int width = region.Right - region.Left;
            int height = region.Bottom - region.Top;
            if (width <= 0 || height <= 0 || (long)width * height > 40_000_000)
                return null;
            for (int i = 0; i < full.Count && i < quarter.Count; i++)
            {
                if (quarter[i] && full[i] == null)
                    return null; // Bild in voller Größe nicht lesbar
            }

            try
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.PushTransform(new TranslateTransform(scene.Left - region.Left, scene.Top - region.Top));
                    Compose(dc, 1.0, scene, full);
                    dc.Pop();
                }
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();
                return bitmap;
            }
            catch (Exception ex)
            {
                Log.Error("Ausschnitt des Hintergrundbilds konnte nicht gezeichnet werden", ex);
                return null;
            }
        }

        /// <summary>Setzt den Hintergrund aller Bildschirme zusammen – im Maßstab <paramref name="scale"/>, Ursprung = linke obere Ecke.</summary>
        private static void Compose(DrawingContext dc, double scale, Scene scene, IReadOnlyList<LoadedImage?> images)
        {
            double width = (scene.Right - scene.Left) * scale;
            double height = (scene.Bottom - scene.Top) * scale;
            dc.DrawRectangle(new SolidColorBrush(scene.Background), null, new Rect(0, 0, width, height));

            if (scene.Position == WallpaperPosition.Span)
            {
                if (images.Count > 0 && images[0] is { } image)
                    DrawImage(dc, image, new Rect(0, 0, width, height), WallpaperPosition.Fill, scale);
                return;
            }
            for (int i = 0; i < scene.Monitors.Count && i < images.Count; i++)
            {
                if (images[i] is not { } image)
                    continue;
                var r = scene.Monitors[i].Rect;
                var area = new Rect((r.Left - scene.Left) * scale, (r.Top - scene.Top) * scale, (r.Right - r.Left) * scale, (r.Bottom - r.Top) * scale);
                dc.PushClip(new RectangleGeometry(area));
                DrawImage(dc, image, area, scene.Position, scale);
                dc.Pop();
            }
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
            var source = Image;
            if (source == null)
                return null;
            int w = source.PixelWidth, h = source.PixelHeight;
            if (w <= 0 || h <= 0)
                return null;

            int x0 = Math.Clamp((int)((rect.Left - Origin.X) * Scale), 0, w);
            int x1 = Math.Clamp((int)Math.Ceiling((rect.Right - Origin.X) * Scale), 0, w);
            int y0 = Math.Clamp((int)((rect.Top - Origin.Y) * Scale), 0, h);
            int y1 = Math.Clamp((int)Math.Ceiling((rect.Bottom - Origin.Y) * Scale), 0, h);
            if (x1 <= x0 || y1 <= y0)
                return null;

            // nur der Ausschnitt wird gelesen (nicht das ganze Bild dauerhaft im Speicher gehalten)
            int areaW = x1 - x0, areaH = y1 - y0;
            // Puffer wiederverwenden: beim Verschieben eines Blocks läuft das mehrmals pro Sekunde
            var pixels = ArrayPool<byte>.Shared.Rent(areaW * areaH * 4);
            try
            {
                source.CopyPixels(new Int32Rect(x0, y0, areaW, areaH), pixels, areaW * 4, 0);

                // höchstens einige tausend Stichproben – schnell genug für jede Mausbewegung
                int step = Math.Max(1, (int)Math.Sqrt(areaW * (double)areaH / 4000.0));
                long r = 0, g = 0, b = 0, n = 0;
                for (int y = 0; y < areaH; y += step)
                {
                    int row = y * areaW * 4;
                    for (int x = 0; x < areaW; x += step)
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
            finally
            {
                ArrayPool<byte>.Shared.Return(pixels);
            }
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
        private readonly record struct LoadedImage(BitmapSource Bitmap, double OriginalWidth, double OriginalHeight);

        /// <summary>Lädt ein Bild so groß, dass es eine Fläche dieser Größe auch beim „Füllen“ scharf bedeckt.</summary>
        private static LoadedImage? LoadImageFor(string? path, int areaWidth, int areaHeight)
        {
            if (path == null)
                return null;
            try
            {
                double originalWidth, originalHeight;
                using (var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var frame = BitmapDecoder.Create(probe, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                    originalWidth = frame.PixelWidth;
                    originalHeight = frame.PixelHeight;
                }
                if (originalWidth <= 0 || originalHeight <= 0)
                    return null;
                double needed = Math.Max(areaWidth / originalWidth, areaHeight / originalHeight);
                int decodeWidth = (int)Math.Min(originalWidth, Math.Max(64, Math.Ceiling(originalWidth * needed)));
                var loaded = LoadImage(path, decodeWidth, reserve: 1);
                return loaded;
            }
            catch (Exception ex)
            {
                Log.Error($"Hintergrundbild konnte nicht in voller Größe geladen werden: {path}", ex);
                return null;
            }
        }

        private static LoadedImage? LoadImage(string? path, int targetWidth) => LoadImage(path, targetWidth, reserve: 2);

        private static LoadedImage? LoadImage(string? path, int targetWidth, double reserve)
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
                // Reserve für „Füllen“ (Bild wird beschnitten): beim Viertelbild die doppelte Zielbreite
                image.DecodePixelWidth = (int)Math.Min(originalWidth, Math.Max(64, targetWidth * reserve));
                image.EndInit();
                image.Freeze();
                return new LoadedImage(image, originalWidth, originalHeight);
            }
            catch (Exception ex)
            {
                Log.Error($"Hintergrundbild konnte nicht geladen werden: {path}", ex);
                return null;
            }
        }

        private static void DrawImage(DrawingContext dc, LoadedImage image, Rect area, WallpaperPosition position, double scale)
        {
            double iw = image.OriginalWidth * scale;
            double ih = image.OriginalHeight * scale;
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
