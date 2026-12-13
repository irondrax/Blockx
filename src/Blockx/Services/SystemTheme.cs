using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Blockx.Native;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>
    /// Hell/dunkel und Akzentfarbe wie in Windows: lädt die passenden Farben (Themes/Light.xaml bzw. Dark.xaml) in die
    /// Anwendung und folgt Änderungen in den Windows-Einstellungen, während Blockx läuft.
    /// Fenster und Stile nutzen die Farben per DynamicResource (Schlüssel siehe Themes/Light.xaml).
    /// </summary>
    public static class SystemTheme
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        private const string DwmKey = @"Software\Microsoft\Windows\DWM";
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        private static ResourceDictionary? _colors;
        private static Dispatcher? _dispatcher;
        private static DispatcherTimer? _debounce;

        /// <summary>Apps im dunklen Modus (Windows-Einstellungen → Personalisierung → Farben)?</summary>
        public static bool IsDark { get; private set; }

        /// <summary>Akzentfarbe, wie Windows sie für Flächen auf hellem bzw. dunklem Grund nimmt.</summary>
        public static Color Accent { get; private set; } = ToColor(AccentPalette.DefaultOnLight);

        /// <summary>Grundton der Akzentfarbe (für Markierungen in den Blöcken, unabhängig von hell/dunkel).</summary>
        public static Color AccentBase { get; private set; } = ToColor(AccentPalette.DefaultBase);

        /// <summary>Hell/dunkel oder die Akzentfarbe hat sich geändert (auf dem UI-Thread).</summary>
        public static event Action? Changed;

        /// <summary>Lädt Stile und Farben und beobachtet die Windows-Einstellungen.</summary>
        public static void Initialize(Application app)
        {
            _dispatcher = app.Dispatcher;
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/Themes/Controls.xaml", UriKind.Absolute)
            });
            Apply(app);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        public static void Shutdown() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
                return;
            // Windows meldet eine Umstellung oft mehrfach hintereinander -> einmal gesammelt anwenden
            _dispatcher?.BeginInvoke(() =>
            {
                _debounce ??= new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (_, _) =>
                {
                    _debounce!.Stop();
                    if (Application.Current is { } app)
                        Apply(app);
                }, _dispatcher);
                _debounce.Stop();
                _debounce.Start();
            });
        }

        private static void Apply(Application app)
        {
            bool dark = ReadIsDark();
            var (onLight, onDark, accentBase) = ReadAccent();
            var accent = ToColor(dark ? onDark : onLight);
            bool changed = _colors == null || dark != IsDark || accent != Accent || ToColor(accentBase) != AccentBase;
            IsDark = dark;
            Accent = accent;
            AccentBase = ToColor(accentBase);
            if (!changed)
                return;

            var colors = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Absolute)
            };
            colors["AccentBrush"] = Frozen(new SolidColorBrush(accent));
            colors["AccentText"] = Frozen(new SolidColorBrush(ToColor(AccentPalette.TextOn(dark ? onDark : onLight))));
            colors["AccentSubtle"] = Frozen(new SolidColorBrush(Color.FromArgb(0x33, accent.R, accent.G, accent.B)));

            var merged = app.Resources.MergedDictionaries;
            if (_colors != null)
                merged.Remove(_colors);
            merged.Add(_colors = colors);

            foreach (var window in app.Windows.OfType<Window>())
                UpdateTitleBar(window);
            Changed?.Invoke();
        }

        /// <summary>Dunkle Titelleiste im dunklen Modus – jetzt und bei jedem Wechsel.</summary>
        public static void Track(Window window)
        {
            window.SourceInitialized += (_, _) => UpdateTitleBar(window);
        }

        private static void UpdateTitleBar(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero || window.WindowStyle == WindowStyle.None)
                    return;
                int value = IsDark ? 1 : 0;
                NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
            }
            catch
            {
                // ältere Windows-Versionen: helle Titelleiste
            }
        }

        private static bool ReadIsDark()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
                return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
            catch
            {
                return false;
            }
        }

        private static (uint OnLight, uint OnDark, uint Base) ReadAccent()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AccentKey))
                {
                    if (AccentPalette.FromPalette(key?.GetValue("AccentPalette") as byte[]) is { } palette)
                        return palette;
                }
                using (var key = Registry.CurrentUser.OpenSubKey(DwmKey))
                {
                    if (key?.GetValue("AccentColor") is int abgr)
                    {
                        uint color = AccentPalette.FromAbgr(abgr);
                        return (color, color, color);
                    }
                }
            }
            catch
            {
                // Standardfarben
            }
            return (AccentPalette.DefaultOnLight, AccentPalette.DefaultOnDark, AccentPalette.DefaultBase);
        }

        public static Color ToColor(uint argb) =>
            Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
