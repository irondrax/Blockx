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
    /// Liegt wie die Blöcke über den Desktop-Symbolen, aber unter allen Blöcken; Klicks gehen hindurch.
    /// </summary>
    internal sealed class DesktopCover : Window
    {
        private readonly Image _image = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
        private readonly DispatcherTimer _hideTimer = new();
        private IntPtr _hwnd;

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
            Left = -32000;
            Top = -32000;
            Width = 1;
            Height = 1;
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);

            _hideTimer.Tick += (_, _) =>
            {
                _hideTimer.Stop();
                Hide();
                _image.Source = null;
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

            // Wie die Blöcke: dem Desktop (Progman) zugeordnet – liegt damit über den Desktop-Symbolen
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, progman);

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

        /// <summary>Zeigt den Ausschnitt an dieser Stelle (physische Pixel) und blendet ihn spätestens nach <paramref name="maxDuration"/> aus.</summary>
        public void ShowAt(NativeMethods.RECT rect, BitmapSource image, TimeSpan maxDuration)
        {
            _image.Source = image;
            if (!IsVisible)
                Show();
            Place(rect);
            HideAfter(maxDuration);
        }

        /// <summary>Ganz unten einordnen – unter allen Blöcken, über den Desktop-Symbolen.</summary>
        public void KeepAtBottom()
        {
            if (_hwnd != IntPtr.Zero && IsVisible)
                NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        /// <summary>Blendet die Abdeckung nach dieser Zeit aus (setzt eine laufende Frist neu).</summary>
        public void HideAfter(TimeSpan delay)
        {
            if (!IsVisible)
                return;
            _hideTimer.Stop();
            _hideTimer.Interval = delay;
            _hideTimer.Start();
        }

        private void Place(NativeMethods.RECT rect)
        {
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            // Zweimal, falls Windows beim Wechsel auf einen Bildschirm mit anderer Skalierung die Größe anpasst
            for (int attempt = 0; attempt < 2; attempt++)
            {
                NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_BOTTOM, rect.Left, rect.Top, width, height,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                if (NativeMethods.GetWindowRect(_hwnd, out var actual)
                    && actual.Left == rect.Left && actual.Top == rect.Top && actual.Right == rect.Right && actual.Bottom == rect.Bottom)
                    break;
            }
        }
    }
}
