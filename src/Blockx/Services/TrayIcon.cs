using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Blockx.Models;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Symbol im Infobereich der Taskleiste mit dem Blockx-Menü – direkt über die Windows-API
    /// (Shell_NotifyIcon, natives Menü), ohne WinForms. Das hält die exe kleiner und den Start schneller.
    /// </summary>
    public sealed class TrayIcon : IDisposable
    {
        private const int CallbackMessage = 0x8000 + 1; // WM_APP + 1
        private const int IconId = 1;

        private readonly App _app;
        private readonly HwndSource _window;
        private readonly int _taskbarCreated;
        private readonly IntPtr _icon;
        private readonly DispatcherTimer _retryTimer;
        private int _retries;
        private bool _added;
        private Action? _balloonAction;
        private bool _disposed;

        public TrayIcon(App app)
        {
            _app = app;
            _icon = LoadIcon();
            _taskbarCreated = RegisterWindowMessage("TaskbarCreated");

            // Verstecktes, normales Fenster (kein Message-only-Fenster): nur so kommt „TaskbarCreated“ an
            _window = new HwndSource(new HwndSourceParameters("Blockx Tray")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ExtendedWindowStyle = NativeMethods.WS_EX_TOOLWINDOW
            });
            _window.AddHook(WndProc);

            // Direkt nach der Anmeldung ist die Taskleiste evtl. noch nicht bereit -> eine Weile nachfassen
            _retryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _retryTimer.Tick += (_, _) =>
            {
                if (_added || ++_retries > 60)
                    _retryTimer.Stop();
                else
                    AddIcon();
            };
            AddIcon();
        }

        private void AddIcon()
        {
            var data = NewData(NIF_MESSAGE | NIF_ICON | NIF_TIP);
            _added = Shell_NotifyIcon(NIM_ADD, ref data);
            if (!_added)
            {
                // Schon vorhanden (z. B. nach einem schnellen Explorer-Neustart)? Dann nur aktualisieren
                _added = Shell_NotifyIcon(NIM_MODIFY, ref data);
            }
            if (!_added && !_retryTimer.IsEnabled)
                _retryTimer.Start();
        }

        private NOTIFYICONDATA NewData(int flags) => new()
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _window.Handle,
            uID = IconId,
            uFlags = flags,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
            szTip = "Blockx",
            szInfo = "",
            szInfoTitle = ""
        };

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == _taskbarCreated && _taskbarCreated != 0)
            {
                // Explorer wurde neu gestartet: Symbol neu anmelden
                _added = false;
                AddIcon();
                return IntPtr.Zero;
            }
            if (msg != CallbackMessage)
                return IntPtr.Zero;

            handled = true;
            switch ((int)(lParam.ToInt64() & 0xFFFF))
            {
                case WM_LBUTTONUP:
                    _app.Dispatcher.BeginInvoke(_app.ToggleAll);
                    break;
                case WM_RBUTTONUP:
                    ShowMenu();
                    break;
                case NIN_BALLOONUSERCLICK:
                    var action = _balloonAction;
                    _balloonAction = null;
                    if (action != null)
                        _app.Dispatcher.BeginInvoke(action);
                    break;
                case NIN_BALLOONTIMEOUT:
                case NIN_BALLOONHIDE:
                    _balloonAction = null;
                    break;
            }
            return IntPtr.Zero;
        }

        // =====================================================================
        //  Menü (natives Windows-Menü, sieht aus wie bei anderen Programmen im Infobereich)
        // =====================================================================

        private void ShowMenu()
        {
            var entries = new List<(string? Text, Action? Action, bool Checked)>
            {
                ("Einstellungen…", () => _app.OpenSettings(), false),
                (null, null, false),
                ("Neuer Block…", _app.CreateBlockInteractive, false),
                ("Neuer Ordner-Block…", _app.CreatePortalInteractive, false),
                ("Neuer Widget-Block…", _app.CreateWidgetInteractive, false),
                (_app.IsHidden ? "Alle Blöcke einblenden" : "Alle Blöcke ausblenden", _app.ToggleAll, false),
                ("Privatmodus", () => _app.SetPrivacyMode(!_app.Settings.PrivacyMode), _app.Settings.PrivacyMode),
                ("Desktop-Symbole ordentlich anordnen", _app.ArrangeLooseIcons, false),
                ("Desktop jetzt nach Regeln einsortieren…", _app.SortDesktopByRules, false),
                (null, null, false),
                ("Nach Updates suchen…", () => _app.OpenSettings(SettingsPage.Updates, checkForUpdates: true), false),
                ("Beenden", _app.ExitApp, false)
            };

            // Widgets einzeln aus- und einblenden – nur, wenn es den Block gibt
            foreach (var widget in _app.Settings.Blocks.Where(f => f.IsWidget))
            {
                bool shown = !widget.Hidden && !_app.IsHidden;
                int privacy = entries.FindIndex(e => e.Text == "Privatmodus");
                string name = widget.Tab.Widget == WidgetKinds.Power ? "Energie-Widget"
                    : $"Notiz „{widget.Tab.Name.Replace("&", "&&")}“"; // & wäre im Menü eine Tastenmarke
                entries.Insert(privacy, (name, () => _app.SetWidgetVisible(widget, !shown), shown));
            }

            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero)
                return;
            try
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var (text, _, isChecked) = entries[i];
                    if (text == null)
                        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                    else
                        AppendMenu(menu, MF_STRING | (isChecked ? MF_CHECKED : 0), (UIntPtr)(uint)(i + 1), text);
                }
                SetMenuDefaultItem(menu, 1, 0); // „Einstellungen…“ fett

                NativeMethods.GetCursorPos(out var cursor);
                // Ohne Vordergrund schließt sich das Menü beim Klick daneben nicht
                SetForegroundWindow(_window.Handle);
                int command = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_WORKAREA,
                    cursor.X, cursor.Y, _window.Handle, IntPtr.Zero);
                PostMessage(_window.Handle, 0 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero);

                if (command > 0 && command <= entries.Count && entries[command - 1].Action is { } action)
                    _app.Dispatcher.BeginInvoke(action);
            }
            catch (Exception ex)
            {
                Log.Error("Tray-Menü fehlgeschlagen", ex);
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        // =====================================================================
        //  Benachrichtigung
        // =====================================================================

        /// <summary>Zeigt eine Windows-Benachrichtigung am Tray-Symbol.</summary>
        /// <param name="onClick">Wird ausgeführt, wenn die Benachrichtigung angeklickt wird.</param>
        public void ShowNotification(string title, string text, Action? onClick = null)
        {
            if (_disposed)
                return;
            _balloonAction = onClick;
            var data = NewData(NIF_INFO);
            data.szInfoTitle = Truncate(title, 63);
            data.szInfo = Truncate(text, 255);
            data.dwInfoFlags = NIIF_INFO;
            if (!Shell_NotifyIcon(NIM_MODIFY, ref data))
                _balloonAction = null;
        }

        private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

        // =====================================================================
        //  Symbol
        // =====================================================================

        /// <summary>Programmsymbol aus Assets\Blockx.ico – in passender Größe, damit es auch bei hoher Skalierung scharf ist.</summary>
        private static IntPtr LoadIcon()
        {
            int size = Math.Max(16, NativeMethods.GetSystemMetrics(SM_CXSMICON));
            try
            {
                var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Blockx.ico"));
                if (resource != null)
                {
                    using var stream = resource.Stream;
                    var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    // Kleinstes Bild, das mindestens so groß ist – sonst das größte
                    var frame = decoder.Frames.Where(f => f.PixelWidth >= size).OrderBy(f => f.PixelWidth).FirstOrDefault()
                                ?? decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
                    BitmapSource image = frame;
                    if (frame.PixelWidth != size)
                        image = new TransformedBitmap(frame, new ScaleTransform((double)size / frame.PixelWidth, (double)size / frame.PixelHeight));
                    var icon = CreateHIcon(image);
                    if (icon != IntPtr.Zero)
                        return icon;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Programmsymbol konnte nicht geladen werden", ex);
            }
            return CreateHIcon(DrawFallbackIcon(size));
        }

        /// <summary>Rückfallebene: zeichnet das Programmsymbol (vier abgerundete Blöcke) zur Laufzeit.</summary>
        private static BitmapSource DrawFallbackIcon(int size)
        {
            var colors = new[]
            {
                Color.FromRgb(0, 120, 212),
                Color.FromRgb(0, 178, 148),
                Color.FromRgb(255, 185, 0),
                Color.FromRgb(232, 17, 35)
            };
            double scale = size / 32.0;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                for (int i = 0; i < 4; i++)
                {
                    double x = (2 + (i % 2) * 15) * scale;
                    double y = (2 + (i / 2) * 15) * scale;
                    dc.DrawRoundedRectangle(new SolidColorBrush(colors[i]), null,
                        new Rect(x, y, 13 * scale, 13 * scale), 4 * scale, 4 * scale);
                }
            }
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            return bitmap;
        }

        /// <summary>Macht aus einem Bild ein Windows-Symbol (32 Bit mit Alphakanal).</summary>
        private static IntPtr CreateHIcon(BitmapSource image)
        {
            var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int width = bgra.PixelWidth, height = bgra.PixelHeight;
            var pixels = new byte[width * height * 4];
            bgra.CopyPixels(pixels, width * 4, 0);

            var header = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // von oben nach unten
                biPlanes = 1,
                biBitCount = 32
            };
            IntPtr color = CreateDIBSection(IntPtr.Zero, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (color == IntPtr.Zero)
                return IntPtr.Zero;
            // Maske komplett 0: die Transparenz steckt im Alphakanal
            var maskBits = new byte[((width + 15) / 16) * 2 * height];
            IntPtr mask = CreateBitmap(width, height, 1, 1, maskBits);
            try
            {
                Marshal.Copy(pixels, 0, bits, pixels.Length);
                var info = new ICONINFO { fIcon = true, hbmMask = mask, hbmColor = color };
                return CreateIconIndirect(ref info);
            }
            finally
            {
                NativeMethods.DeleteObject(color);
                if (mask != IntPtr.Zero)
                    NativeMethods.DeleteObject(mask);
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _retryTimer.Stop();
            var data = NewData(0);
            Shell_NotifyIcon(NIM_DELETE, ref data);
            _window.RemoveHook(WndProc);
            _window.Dispose();
            if (_icon != IntPtr.Zero)
                DestroyIcon(_icon);
        }

        // =====================================================================
        //  Windows-API
        // =====================================================================

        private const int NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
        private const int NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_INFO = 0x10;
        private const int NIIF_INFO = 0x1;
        private const int NIN_BALLOONHIDE = 0x403, NIN_BALLOONTIMEOUT = 0x404, NIN_BALLOONUSERCLICK = 0x405;
        private const int WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205;
        private const int SM_CXSMICON = 49;
        private const uint MF_STRING = 0x0, MF_CHECKED = 0x8, MF_SEPARATOR = 0x800;
        private const uint TPM_RIGHTBUTTON = 0x2, TPM_BOTTOMALIGN = 0x20, TPM_RETURNCMD = 0x100, TPM_WORKAREA = 0x10000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            [MarshalAs(UnmanagedType.Bool)] public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Shell_NotifyIcon(int message, ref NOTIFYICONDATA data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string name);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string? text);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr parameters);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr CreateIconIndirect(ref ICONINFO info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER header, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, byte[] bits);
    }
}
