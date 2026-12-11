using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Blockx.Native;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>
    /// Deckt beim Verschieben eines Blocks dessen alte Stelle kurz mit dem passenden Ausschnitt des
    /// Hintergrundbilds ab. Der Explorer zeichnet die (schon weggeräumten) Desktop-Symbole manchmal erst
    /// einen Augenblick später neu – ohne Abdeckung blitzen sie dort kurz auf.
    /// Liegt wie die Blöcke über den Desktop-Symbolen, direkt unter dem bewegten Block; Klicks gehen hindurch.
    /// Das Fenster wird einmal angezeigt und danach nur noch umgesetzt: außer Gebrauch parkt es 1×1 Pixel
    /// außerhalb aller Bildschirme. Kein Show/Hide beim Verschieben – das würde die Ebenen durcheinanderbringen.
    /// </summary>
    internal sealed class DesktopCover : Window
    {
        private readonly Image _image = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
        private readonly DispatcherTimer _hideTimer = new();
        private IntPtr _hwnd;
        private bool _placing;
        private bool _inUse;
        private const int ParkPosition = -32000;

        public DesktopCover()
        {
            Title = "Blockx";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            UseLayoutRounding = true;
            Background = Brushes.Black;
            Content = _image;
            // bis zum ersten Einsatz weit außerhalb aller Bildschirme
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = ParkPosition;
            Top = ParkPosition;
            Width = 1;
            Height = 1;
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);

            _hideTimer.Tick += (_, _) =>
            {
                _hideTimer.Stop();
                Park();
            };
            SourceInitialized += (_, _) => Prepare();
        }

        public IntPtr Handle => _hwnd;

        private void Prepare()
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            long exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            exStyle = (exStyle | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT)
                      & ~NativeMethods.WS_EX_APPWINDOW;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

            AttachToDesktop();

            try
            {
                int on = 1;
                NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_EXCLUDED_FROM_PEEK, ref on, sizeof(int));
            }
            catch
            {
                // nicht wichtig
            }
        }

        /// <summary>Gibt es das Fenster noch? Mit dem Explorer (Progman) wird es zerstört.</summary>
        public bool IsAlive => _hwnd != IntPtr.Zero && NativeMethods.IsWindow(_hwnd);

        /// <summary>
        /// Wie die Blöcke: dem Desktop (Progman) zugeordnet – liegt damit über den Desktop-Symbolen.
        /// Nach einem Neustart des Explorers erneut aufrufen.
        /// </summary>
        public void AttachToDesktop()
        {
            if (_hwnd == IntPtr.Zero)
                return;
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, progman);
        }

        /// <summary>Einmal beim Start: Fenster anlegen und geparkt anzeigen.</summary>
        public void Initialize()
        {
            if (_hwnd != IntPtr.Zero)
                return;
            Show();
            Park();
        }

        /// <summary>
        /// Zeigt den Ausschnitt an dieser Stelle (physische Pixel) direkt unter dem Fenster <paramref name="below"/>
        /// und blendet ihn spätestens nach <paramref name="maxDuration"/> aus.
        /// </summary>
        public bool ShowAt(NativeMethods.RECT rect, IntPtr below, BitmapSource image, TimeSpan maxDuration)
        {
            if (_placing || below == IntPtr.Zero || !IsAlive)
                return false;
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0)
                return false;
            bool placed = false;
            _placing = true;
            try
            {
                _image.Source = image;
                _inUse = true;
                // Zweimal, falls Windows beim Wechsel auf einen Bildschirm mit anderer Skalierung die Größe anpasst
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!NativeMethods.SetWindowPos(_hwnd, below, rect.Left, rect.Top, width, height, NativeMethods.SWP_NOACTIVATE))
                        break;
                    placed = true;
                    if (NativeMethods.GetWindowRect(_hwnd, out var actual)
                        && actual.Left == rect.Left && actual.Top == rect.Top && actual.Right == rect.Right && actual.Bottom == rect.Bottom)
                        break;
                }
            }
            finally
            {
                _placing = false;
            }
            HideAfter(placed ? maxDuration : TimeSpan.Zero);
            return placed;
        }

        /// <summary>Blendet die Abdeckung nach dieser Zeit aus (setzt eine laufende Frist neu).</summary>
        public void HideAfter(TimeSpan delay)
        {
            if (!_inUse)
                return;
            _hideTimer.Stop();
            _hideTimer.Interval = delay;
            _hideTimer.Start();
        }

        /// <summary>Außer Gebrauch: 1×1 Pixel außerhalb aller Bildschirme, Ebene unverändert.</summary>
        private void Park()
        {
            if (_hwnd == IntPtr.Zero || _placing)
                return;
            _placing = true;
            try
            {
                NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, ParkPosition, ParkPosition, 1, 1,
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                _image.Source = null;
                _inUse = false;
            }
            finally
            {
                _placing = false;
            }
        }
    }
}
