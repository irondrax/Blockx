using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Zugriff auf die Ansicht des Windows-Desktops (die echten Desktop-Symbole) über die
    /// dokumentierte Shell-Schnittstelle IFolderView2. Damit werden die Symbole der Dateien,
    /// die in einem Block liegen, hinter den Block geschoben – die Dateien selbst bleiben
    /// unverändert im Desktop-Ordner.
    /// </summary>
    public static class DesktopFolderView
    {
        private const uint FWF_AUTOARRANGE = 0x00000001;
        private const uint FWF_SNAPTOGRID = 0x00000004;
        private const uint SVGIO_ALLVIEW = 0x00000002;
        private const uint SVSI_POSITIONITEM = 0x00000080;
        private const int SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const int CSIDL_DESKTOP = 0;

        private static readonly Guid CLSID_ShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid SID_STopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IID_IShellBrowser = new("000214E2-0000-0000-C000-000000000046");

        private static IFolderView2? _view;

        /// <summary>
        /// Warum Desktop-Symbole zuletzt nicht hinter die Blöcke gelegt werden konnten (null = alles gut).
        /// Für einen einmaligen Hinweis an den Nutzer.
        /// </summary>
        internal static string? LastProblem { get; private set; }

        /// <summary>Die Prüfung auf dem Bildschirm hat eine Abweichung gefunden (auf dem UI-Thread ausgelöst).</summary>
        internal static event Action? ScreenProblemFound;

        private static readonly HashSet<string> LoggedProblems = new();

        /// <summary>Jedes Problem nur einmal protokollieren – das Anordnen läuft sehr oft.</summary>
        private static void Problem(string message)
        {
            LastProblem = message;
            if (LoggedProblems.Add(message))
                Log.Error(message);
        }

        // ------------------------------------------------------------------
        //  COM-Schnittstellen (nur die benötigten Methoden, Reihenfolge = vtable)
        // ------------------------------------------------------------------

        [ComImport]
        [Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85")]
        [InterfaceType(ComInterfaceType.InterfaceIsDual)]
        private interface IShellWindows
        {
            [PreserveSig] int get_Count(out int count);
            [PreserveSig] int Item(object index, out IntPtr folder);
            [PreserveSig] int _NewEnum(out IntPtr ppunk);
            [PreserveSig] int Register(IntPtr pid, int hwnd, int swClass, out int cookie);
            [PreserveSig] int RegisterPending(int threadId, IntPtr loc, IntPtr locRoot, int swClass, out int cookie);
            [PreserveSig] int Revoke(int cookie);
            [PreserveSig] int OnNavigate(int cookie, IntPtr loc);
            [PreserveSig] int OnActivated(int cookie, short active);

            [PreserveSig]
            int FindWindowSW(ref object pvarLoc, ref object pvarLocRoot, int swClass, out int phwnd,
                int swfwOptions, [MarshalAs(UnmanagedType.IDispatch)] out object ppdispOut);
        }

        [ComImport]
        [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IComServiceProvider
        {
            [PreserveSig]
            int QueryService(ref Guid guidService, ref Guid riid, out IntPtr ppvObject);
        }

        [ComImport]
        [Guid("000214E2-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            // IOleWindow
            [PreserveSig] int GetWindow(out IntPtr phwnd);
            [PreserveSig] int ContextSensitiveHelp(int fEnterMode);
            // IShellBrowser
            [PreserveSig] int InsertMenusSB(IntPtr hmenuShared, IntPtr lpMenuWidths);
            [PreserveSig] int SetMenuSB(IntPtr hmenuShared, IntPtr holemenuRes, IntPtr hwndActiveObject);
            [PreserveSig] int RemoveMenusSB(IntPtr hmenuShared);
            [PreserveSig] int SetStatusTextSB(IntPtr pszStatusText);
            [PreserveSig] int EnableModelessSB(int fEnable);
            [PreserveSig] int TranslateAcceleratorSB(IntPtr pmsg, ushort wID);
            [PreserveSig] int BrowseObject(IntPtr pidl, uint wFlags);
            [PreserveSig] int GetViewStateStream(uint grfMode, out IntPtr ppStrm);
            [PreserveSig] int GetControlWindow(uint id, out IntPtr phwnd);
            [PreserveSig] int SendControlMsg(uint id, uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr pret);
            [PreserveSig] int QueryActiveShellView(out IntPtr ppshv);
        }

        [ComImport]
        [Guid("00000114-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOleWindow
        {
            [PreserveSig] int GetWindow(out IntPtr phwnd);
            [PreserveSig] int ContextSensitiveHelp([MarshalAs(UnmanagedType.Bool)] bool fEnterMode);
        }

        [ComImport]
        [Guid("1af3a467-214f-4298-908e-06b03e0b39f9")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFolderView2
        {
            // IFolderView
            [PreserveSig] int GetCurrentViewMode(out uint pViewMode);
            [PreserveSig] int SetCurrentViewMode(uint viewMode);
            [PreserveSig] int GetFolder(ref Guid riid, out IntPtr ppv);
            [PreserveSig] int Item(int iItemIndex, out IntPtr ppidl);
            [PreserveSig] int ItemCount(uint uFlags, out int pcItems);
            [PreserveSig] int Items(uint uFlags, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetSelectionMarkedItem(out int piItem);
            [PreserveSig] int GetFocusedItem(out int piItem);
            [PreserveSig] int GetItemPosition(IntPtr pidl, out NativeMethods.POINT ppt);
            [PreserveSig] int GetSpacing(out NativeMethods.POINT ppt);
            [PreserveSig] int GetDefaultSpacing(out NativeMethods.POINT ppt);
            [PreserveSig] int GetAutoArrange();
            [PreserveSig] int SelectItem(int iItem, uint dwFlags);

            [PreserveSig]
            int SelectAndPositionItems(uint cidl,
                [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl,
                [MarshalAs(UnmanagedType.LPArray)] NativeMethods.POINT[] apt,
                uint dwFlags);

            // IFolderView2
            [PreserveSig] int SetGroupBy(IntPtr key, int fAscending);
            [PreserveSig] int GetGroupBy(IntPtr pkey, IntPtr pfAscending);
            [PreserveSig] int SetViewProperty(IntPtr pidl, IntPtr propkey, IntPtr propvar);
            [PreserveSig] int GetViewProperty(IntPtr pidl, IntPtr propkey, IntPtr ppropvar);
            [PreserveSig] int SetTileViewProperties(IntPtr pidl, IntPtr pszPropList);
            [PreserveSig] int SetExtendedTileViewProperties(IntPtr pidl, IntPtr pszPropList);
            [PreserveSig] int SetText(int iType, IntPtr pwszText);
            [PreserveSig] int SetCurrentFolderFlags(uint dwMask, uint dwFlags);
            [PreserveSig] int GetCurrentFolderFlags(out uint pdwFlags);
        }

        // ------------------------------------------------------------------
        //  Öffentliche Funktionen
        // ------------------------------------------------------------------

        /// <summary>
        /// Schaltet „Symbole automatisch anordnen“ und „Am Raster ausrichten“ für den Desktop aus,
        /// sonst würde Windows die Symbole hinter den Blöcken wieder wegschieben.
        /// </summary>
        /// <returns>true, wenn etwas geändert werden musste.</returns>
        public static bool EnsureFreePositioning()
        {
            var view = GetView();
            if (view == null || view.GetCurrentFolderFlags(out uint flags) < 0)
                return false;
            if ((flags & (FWF_AUTOARRANGE | FWF_SNAPTOGRID)) == 0)
                return false;
            view.SetCurrentFolderFlags(FWF_AUTOARRANGE | FWF_SNAPTOGRID, 0);
            return true;
        }

        /// <summary>Ordnet alle Desktop-Symbole ordentlich an (wie „Symbole automatisch anordnen“).</summary>
        public static void ArrangeAllIcons()
        {
            var view = GetView();
            if (view == null)
                return;
            view.SetCurrentFolderFlags(FWF_AUTOARRANGE | FWF_SNAPTOGRID, FWF_AUTOARRANGE | FWF_SNAPTOGRID);
            // automatisch anordnen gleich wieder aus, die ordentliche Anordnung bleibt erhalten
            view.SetCurrentFolderFlags(FWF_AUTOARRANGE, 0);
        }

        /// <summary>Abstand zwischen zwei Desktop-Symbolen in Pixeln.</summary>
        internal static NativeMethods.POINT GetSpacing()
        {
            var view = GetView();
            if (view != null && view.GetSpacing(out var spacing) >= 0 && spacing.X > 0 && spacing.Y > 0)
                return spacing;
            return new NativeMethods.POINT { X = 76, Y = 100 };
        }

        /// <summary>
        /// Setzt Desktop-Symbole an Bildschirmpositionen (physische Pixel).
        /// </summary>
        /// <param name="centerOnPoint">true: das Symbol wird auf den Punkt zentriert, sonst ist der Punkt die linke obere Ecke.</param>
        /// <param name="reportMissing">
        /// Symbole melden, die in der Desktop-Ansicht fehlen. false, solange noch ein Versuch folgt –
        /// neue Dateien erscheinen dort oft erst nach ein paar Sekunden.
        /// </param>
        /// <param name="optional">
        /// Versteckte Dateien: Je nach Explorer-Einstellung zeigt der Desktop sie gar nicht. Sind sie da, werden sie
        /// gesetzt; fehlen sie, gelten sie als erledigt.
        /// </param>
        /// <returns>Anzahl der erledigten Symbole (gesetzt oder zu Recht nicht vorhanden).</returns>
        internal static int PositionItems(IReadOnlyList<(string Path, NativeMethods.POINT ScreenPoint)> placements, bool centerOnPoint,
            bool reportMissing = true, IReadOnlySet<string>? optional = null) =>
            PositionItems(placements, centerOnPoint, recheck: false, reportMissing, optional);

        /// <summary>Ein Symbol, das an einen Platz soll.</summary>
        private sealed record Placement(string Path, IntPtr Pidl, int ViewIndex, NativeMethods.POINT Screen, NativeMethods.POINT View)
        {
            public int ListIndex { get; set; } = -1;
        }

        private static int PositionItems(IReadOnlyList<(string Path, NativeMethods.POINT ScreenPoint)> placements, bool centerOnPoint, bool recheck,
            bool reportMissing, IReadOnlySet<string>? optional = null)
        {
            if (placements.Count == 0)
                return 0;

            var view = GetView();
            if (view == null)
                return 0;

            var listView = GetListView(view);
            if (listView == IntPtr.Zero)
            {
                Problem("Desktop-Symbolliste (SysListView32) nicht gefunden – die Symbole können nicht hinter die Blöcke gelegt werden.");
                return 0;
            }

            var spacing = GetSpacing();
            var allPidls = new List<(int Index, IntPtr Pidl)>();
            DesktopListView? list = null;
            try
            {
                // alle Elemente der Desktop-Ansicht einlesen: Pfad -> PIDL
                var byPath = new Dictionary<string, (int Index, IntPtr Pidl)>(StringComparer.OrdinalIgnoreCase);
                int itemCountResult = view.ItemCount(SVGIO_ALLVIEW, out int count);
                if (itemCountResult < 0)
                {
                    Problem($"Desktop-Ansicht liefert keine Symbole (Rückgabe 0x{itemCountResult:X8}).");
                    _view = null;
                    return 0;
                }
                for (int i = 0; i < count; i++)
                {
                    if (view.Item(i, out IntPtr pidl) < 0 || pidl == IntPtr.Zero)
                        continue;
                    allPidls.Add((i, pidl));
                    if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                        && !string.IsNullOrEmpty(path))
                        byPath[path] = (i, pidl);
                    else if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                             && ShellItems.IsVirtual(name))
                        byPath[name] = (i, pidl); // Papierkorb, Dieser PC … (kein Dateipfad)
                }

                // Wie Ansichts-, Listen- und Bildschirmkoordinaten zusammenhängen, wird gemessen (siehe Kalibrierung)
                if (_calibrationListView != IntPtr.Zero && listView != _calibrationListView)
                {
                    ResetCalibration(); // Explorer neu gestartet
                    _calibrationListView = IntPtr.Zero;
                }
                list = OpenList(listView);
                if (_offset == null && _listOffset == null && !_calibrating && DateTime.UtcNow >= _nextCalibration)
                    StartCalibration(view, listView, list, allPidls);

                var items = new List<Placement>();
                var missing = new List<string>();
                int absent = 0; // versteckte Dateien, die der Desktop nicht zeigt
                foreach (var (path, screenPoint) in placements)
                {
                    if (!byPath.TryGetValue(path, out var found))
                    {
                        if (optional?.Contains(path) == true)
                            absent++;
                        else
                            missing.Add(path);
                        continue;
                    }
                    var pt = screenPoint;
                    if (centerOnPoint)
                    {
                        pt.X -= spacing.X / 2;
                        pt.Y -= spacing.Y / 2;
                    }
                    items.Add(new Placement(path, found.Pidl, found.Index, pt, ToView(pt, listView)));
                    if (_calibrating)
                        _deferred[path] = pt;
                }

                if (_calibrating)
                {
                    // Noch nicht mit einer womöglich falschen Umrechnung schieben – nach der Messung
                    // werden die Symbole gesetzt (Ereignis Calibrated)
                    return items.Count + absent;
                }

                if (items.Count == 0)
                {
                    if (missing.Count > 0 && reportMissing)
                        Problem($"Desktop-Symbole nicht in der Desktop-Ansicht gefunden ({count} Symbole dort): {string.Join(", ", missing.Take(5))}");
                    return absent;
                }

                // 1. über die Desktop-Ansicht von Windows – so merkt sich Windows die Plätze auch
                var pidls = items.Select(p => p.Pidl).ToArray();
                var points = items.Select(p => p.View).ToArray();
                int hr = view.SelectAndPositionItems((uint)pidls.Length, pidls, points, SVSI_POSITIONITEM);
                var notMoved = NotAtTarget(view, items, spacing);
                if (notMoved.Count > 0)
                {
                    // Einzeln erneut versuchen – manche Windows-Versionen übernehmen nicht alle auf einmal
                    foreach (int i in notMoved)
                        view.SelectAndPositionItems(1, new[] { items[i].Pidl }, new[] { items[i].View }, SVSI_POSITIONITEM);
                    notMoved = NotAtTarget(view, items, spacing);
                }

                // 2. in der sichtbaren Symbolliste nachsehen und notfalls dort direkt setzen
                var failed = list != null ? FixInList(view, list, listView, items, notMoved, spacing, recheck) : notMoved;
                if (list != null && !recheck)
                    ScheduleRecheck(items);

                if (failed.Count == 0 && !_screenChecked)
                {
                    // Einmal je Sitzung nachsehen, ob das Symbol auch auf dem Bildschirm dort liegt
                    _screenChecked = true;
                    if (DisplayName(items[0].Pidl) is { } name)
                        CheckOnScreen(listView, name, items[0].ListIndex, list != null && items[0].ListIndex >= 0, items[0].Screen, spacing);
                }

                if (failed.Count > 0)
                    Problem($"{failed.Count} von {items.Count} Desktop-Symbolen ließen sich nicht verschieben (Rückgabe 0x{hr:X8}). {DpiInfo(listView)}");
                else if (missing.Count > 0 && reportMissing)
                    Problem($"Desktop-Symbole nicht in der Desktop-Ansicht gefunden ({count} Symbole dort): {string.Join(", ", missing.Take(5))}");
                else
                    LastProblem = null;
                return items.Count - failed.Count + absent;
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten nicht positioniert werden", ex);
                _view = null;
                return 0;
            }
            finally
            {
                list?.Dispose();
                foreach (var (_, pidl) in allPidls)
                    Marshal.FreeCoTaskMem(pidl);
            }
        }

        private static string? DisplayName(IntPtr pidl) =>
            NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_NORMALDISPLAY, out string name) >= 0 && !string.IsNullOrEmpty(name)
                ? name
                : null;

        /// <summary>Jede Meldung (nach Schlüssel) nur einmal je Sitzung protokollieren.</summary>
        private static void LogOnce(string key, string message)
        {
            if (LoggedProblems.Add("#" + key))
                Log.Error(message);
        }

        private static DesktopListView? OpenList(IntPtr listView)
        {
            try
            {
                var list = DesktopListView.Open(listView, out string? error);
                if (list == null)
                    LogOnce("list-open", $"Desktop-Symbolliste nicht direkt erreichbar: {error}. Blockx verlässt sich auf die Desktop-Ansicht.");
                return list;
            }
            catch (Exception ex)
            {
                LogOnce("list-open", "Desktop-Symbolliste nicht direkt erreichbar: " + ex.Message);
                return null;
            }
        }

        private static bool Near(NativeMethods.POINT a, NativeMethods.POINT b, NativeMethods.POINT spacing) =>
            Math.Abs(a.X - b.X) <= Math.Max(4, spacing.X / 4) && Math.Abs(a.Y - b.Y) <= Math.Max(4, spacing.Y / 4);

        /// <summary>
        /// Prüft in der sichtbaren Symbolliste, ob die Symbole wirklich am Ziel liegen, und setzt sie sonst
        /// dort direkt. Liefert die Indizes (in <paramref name="items"/>), die trotzdem nicht am Ziel liegen.
        /// </summary>
        private static List<int> FixInList(IFolderView2 view, DesktopListView list, IntPtr listView, List<Placement> items,
            List<int> notMovedInView, NativeMethods.POINT spacing, bool recheck)
        {
            var failed = new List<int>();
            int count = list.Count;
            var listOffset = _listOffset ?? WindowOffset(listView);
            int directlySet = 0;
            string? example = null;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                string? name = DisplayName(item.Pidl);
                item.ListIndex = ListIndexMap.Find(item.ViewIndex, name, count, list.GetText, list.AllNames);
                if (item.ListIndex < 0)
                {
                    // nicht sicher zuzuordnen -> nur das Ergebnis der Desktop-Ansicht zählt
                    if (notMovedInView.Contains(i))
                        failed.Add(i);
                    continue;
                }

                var target = new NativeMethods.POINT { X = item.Screen.X - listOffset.X, Y = item.Screen.Y - listOffset.Y };
                var before = list.GetPosition(item.ListIndex);
                if (before is { } b && Near(b, target, spacing))
                    continue;

                list.SetPosition(item.ListIndex, target);
                directlySet++;
                var after = list.GetPosition(item.ListIndex);
                bool ok = after is { } a && Near(a, target, spacing);
                if (!ok)
                    failed.Add(i);
                if (example == null || !ok)
                    example = Diagnose(view, list, listView, item, name, before, after, listOffset);
                if (!ok)
                    LogOnce("list-stuck", "Desktop-Symbol lässt sich auch in der Symbolliste nicht setzen: " + example);
            }

            if (directlySet > 0)
            {
                LogOnce(recheck ? "list-recheck" : "list-direct", recheck
                    ? $"Windows hat {directlySet} Desktop-Symbole kurz nach dem Setzen zurückgeschoben – Blockx hat sie erneut direkt gesetzt. Beispiel: {example}"
                    : $"{directlySet} Desktop-Symbole lagen nach dem Setzen über die Desktop-Ansicht nicht am Ziel und wurden direkt in der Symbolliste gesetzt. Beispiel: {example}");
            }
            return failed;
        }

        /// <summary>Alles, was zur Ursache einer Abweichung nötig ist – für das Fehlerprotokoll.</summary>
        private static string Diagnose(IFolderView2 view, DesktopListView list, IntPtr listView, Placement item, string? name,
            NativeMethods.POINT? before, NativeMethods.POINT? after, (int X, int Y) listOffset)
        {
            var viewOffset = _offset ?? WindowOffset(listView);
            string viewPos = view.GetItemPosition(item.Pidl, out var vp) >= 0 ? $"({vp.X + viewOffset.X}, {vp.Y + viewOffset.Y})" : "?";
            static string Screen(NativeMethods.POINT? p, (int X, int Y) o) => p is { } q ? $"({q.X + o.X}, {q.Y + o.Y})" : "?";
            int sameName = ListIndexMap.CountOf(list.AllNames(), name);
            return $"„{name}“: Ziel ({item.Screen.X}, {item.Screen.Y}) | Ansicht meldet {viewPos} | Symbolliste vorher {Screen(before, listOffset)}, " +
                   $"nachher {Screen(after, listOffset)} | gleichnamige Symbole: {sameName} | Index Liste {item.ListIndex}, Ansicht {item.ViewIndex} | {item.Path} {DpiInfo(listView)}";
        }

        private static System.Windows.Threading.DispatcherTimer? _recheckTimer;
        private static readonly Dictionary<string, NativeMethods.POINT> _recheck = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Kurz danach noch einmal nachsehen, ob Windows die Symbole zurückgeschoben hat.</summary>
        private static void ScheduleRecheck(List<Placement> items)
        {
            foreach (var item in items)
                _recheck[item.Path] = item.Screen;
            if (_recheckTimer == null)
            {
                _recheckTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                _recheckTimer.Tick += (_, _) =>
                {
                    _recheckTimer.Stop();
                    var again = _recheck.Select(kv => (kv.Key, kv.Value)).ToList();
                    _recheck.Clear();
                    PositionItems(again, centerOnPoint: false, recheck: true, reportMissing: false);
                };
            }
            _recheckTimer.Stop();
            _recheckTimer.Start();
        }

        private static bool _screenChecked;

        // ------------------------------------------------------------------
        //  Kalibrierung: Ansichts- und Listenkoordinaten -> Bildschirm
        // ------------------------------------------------------------------
        //  Die Desktop-Ansicht und die Symbolliste rechnen nicht immer im selben Nullpunkt wie das
        //  Fenster (z. B. mit einem Monitor links vom Hauptbildschirm). Deshalb misst Blockx einmal
        //  nach, wo Symbole wirklich auf dem Bildschirm liegen (UI Automation), und rechnet dann mit
        //  diesen Versätzen: Bildschirm = Ansicht + Versatz bzw. Liste + Listenversatz.

        private const int MaxCalibrationSamples = 12;
        private static readonly TimeSpan CalibrationRetry = TimeSpan.FromSeconds(30);

        private static (int X, int Y)? _offset;
        private static (int X, int Y)? _listOffset;
        private static bool _calibrating;
        private static DateTime _nextCalibration = DateTime.MinValue;
        private static int _calibrationGeneration;
        private static IntPtr _calibrationListView;

        /// <summary>Während der Messung angefragte Plätze (Pfad -> Bildschirmpunkt, linke obere Ecke).</summary>
        private static readonly Dictionary<string, NativeMethods.POINT> _deferred = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Die Umrechnung wurde (neu) gemessen – die Symbole sollten neu angeordnet werden (UI-Thread).</summary>
        internal static event Action? Calibrated;

        /// <summary>Bildschirme haben sich geändert: Umrechnung beim nächsten Anordnen neu messen.</summary>
        internal static void InvalidateCalibration() => ResetCalibration();

        private static void ResetCalibration()
        {
            _calibrationGeneration++;
            _offset = null;
            _listOffset = null;
            _calibrating = false;
            _nextCalibration = DateTime.MinValue;
            _screenChecked = false;
        }

        /// <summary>Bildschirmpunkt -> Koordinaten der Desktop-Ansicht.</summary>
        private static NativeMethods.POINT ToView(NativeMethods.POINT screen, IntPtr listView)
        {
            if (_offset is { } offset)
                return new NativeMethods.POINT { X = screen.X - offset.X, Y = screen.Y - offset.Y };
            NativeMethods.ScreenToClient(listView, ref screen); // Ersatz, solange nichts gemessen ist
            return screen;
        }

        /// <summary>Versatz, den das Fenster der Symbolliste meldet (Ersatz und Protokoll).</summary>
        private static (int X, int Y) WindowOffset(IntPtr listView)
        {
            var origin = new NativeMethods.POINT();
            NativeMethods.ScreenToClient(listView, ref origin);
            return (-origin.X, -origin.Y);
        }

        /// <summary>Ein Messpunkt: Name, Position in der Ansicht, Index und Position in der Symbolliste.</summary>
        private readonly record struct Probe(string Name, NativeMethods.POINT View, int ListIndex, NativeMethods.POINT? List);

        /// <summary>
        /// Liest Ansichts- und Listenpositionen einiger Symbole (UI-Thread) und misst im Hintergrund
        /// per UI Automation, wo sie auf dem Bildschirm liegen.
        /// </summary>
        private static void StartCalibration(IFolderView2 view, IntPtr listView, DesktopListView? list, List<(int Index, IntPtr Pidl)> pidls)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            _calibrationListView = listView;
            var byName = new Dictionary<string, (int Index, NativeMethods.POINT Pos)?>(StringComparer.Ordinal);
            foreach (var (index, pidl) in pidls)
            {
                if (DisplayName(pidl) is not { } name)
                    continue;
                if (byName.ContainsKey(name))
                    byName[name] = null; // gleichnamig -> nicht eindeutig zuzuordnen
                else
                    byName[name] = view.GetItemPosition(pidl, out var pos) >= 0 ? (index, pos) : null;
            }
            var candidates = byName.Where(kv => kv.Value != null)
                .Select(kv => (Name: kv.Key, kv.Value!.Value.Index, kv.Value!.Value.Pos))
                .OrderBy(c => c.Pos.Y).ThenBy(c => c.Pos.X)
                .ToList();
            if (candidates.Count == 0)
            {
                CalibrationFailed("keine Desktop-Symbole zum Messen", null);
                return;
            }
            // über den ganzen Desktop verteilt auswählen
            var probes = new List<Probe>();
            int take = Math.Min(MaxCalibrationSamples, candidates.Count);
            int listCount = list?.Count ?? 0;
            for (int i = 0; i < take; i++)
            {
                var (name, index, pos) = candidates[(int)((long)i * candidates.Count / take)];
                int listIndex = list == null ? -1 : ListIndexMap.Find(index, name, listCount, list.GetText, list.AllNames);
                probes.Add(new Probe(name, pos, listIndex, listIndex >= 0 ? list!.GetPosition(listIndex) : null));
            }

            _calibrating = true;
            int generation = _calibrationGeneration;
            var windowOffset = WindowOffset(listView);
            string dpi = DpiInfo(listView);

            Task.Run(() =>
            {
                (int X, int Y)? viewResult = null, listResult = null;
                string? error = null;
                try
                {
                    var screenByName = new Dictionary<string, System.Windows.Rect?>(StringComparer.Ordinal);
                    var cache = new CacheRequest();
                    cache.Add(AutomationElement.NameProperty);
                    cache.Add(AutomationElement.BoundingRectangleProperty);
                    AutomationElementCollection? children;
                    using (cache.Activate())
                        children = AutomationElement.FromHandle(listView)?.FindAll(TreeScope.Children, Condition.TrueCondition);
                    if (children != null)
                    {
                        foreach (AutomationElement child in children)
                        {
                            string childName = child.Cached.Name;
                            if (string.IsNullOrEmpty(childName))
                                continue;
                            screenByName[childName] = screenByName.ContainsKey(childName) ? null : child.Cached.BoundingRectangle;
                        }
                    }

                    var viewSamples = new List<ViewOffset.Sample>();
                    var listSamples = new List<ViewOffset.Sample>();
                    foreach (var probe in probes)
                    {
                        if (!screenByName.TryGetValue(probe.Name, out var rect) || rect is not { } r
                            || r.IsEmpty || double.IsInfinity(r.Left) || double.IsNaN(r.Left))
                            continue; // unbekannt, doppelt oder gerade ausgeblendet
                        int x = (int)Math.Round(r.Left), y = (int)Math.Round(r.Top);
                        viewSamples.Add(new ViewOffset.Sample(probe.View.X, probe.View.Y, x, y));
                        if (probe.List is { } lp)
                            listSamples.Add(new ViewOffset.Sample(lp.X, lp.Y, x, y));
                    }
                    viewResult = ViewOffset.FromSamples(viewSamples);
                    listResult = ViewOffset.FromSamples(listSamples);
                    if (viewResult == null && listResult == null)
                        error = viewSamples.Count == 0
                            ? "die Bedienungshilfe meldet keine Symbolpositionen (Desktop-Symbole ausgeblendet?)"
                            : $"die Messungen von {viewSamples.Count} Symbolen widersprechen sich";
                }
                catch (Exception ex)
                {
                    error = "Messung fehlgeschlagen: " + ex.Message;
                }
                dispatcher.BeginInvoke(() => FinishCalibration(generation, viewResult, listResult, error, windowOffset, dpi));
            });
        }

        private static void FinishCalibration(int generation, (int X, int Y)? viewResult, (int X, int Y)? listResult, string? error,
            (int X, int Y) windowOffset, string dpi)
        {
            if (generation != _calibrationGeneration)
                return; // inzwischen verworfen (Bildschirm geändert, Explorer neu gestartet)
            _calibrating = false;

            if (viewResult != null || listResult != null)
            {
                _offset = viewResult;
                _listOffset = listResult;
                static string Text((int X, int Y)? o) => o is { } v ? $"({v.X}, {v.Y})" : "nicht messbar";
                LogOnce("calibrated:" + Text(viewResult) + Text(listResult) + windowOffset,
                    $"Desktop-Koordinaten gemessen: Ansicht {Text(viewResult)}, Symbolliste {Text(listResult)}, " +
                    $"das Fenster meldet ({windowOffset.X}, {windowOffset.Y}). {dpi}");
            }
            else
            {
                CalibrationFailed(error ?? "unbekannt", dpi);
            }

            // Was während der Messung abgelegt wurde, jetzt an seinen Platz bringen
            if (_deferred.Count > 0)
            {
                var deferred = _deferred.Select(kv => (kv.Key, kv.Value)).ToList();
                _deferred.Clear();
                PositionItems(deferred, centerOnPoint: false, reportMissing: false); // danach ordnet Calibrated ohnehin neu an
            }
            Calibrated?.Invoke();
        }

        private static void CalibrationFailed(string reason, string? dpi)
        {
            _calibrating = false;
            _nextCalibration = DateTime.UtcNow + CalibrationRetry;
            LogOnce("calibration-failed:" + reason,
                $"Desktop-Koordinaten konnten nicht gemessen werden: {reason}. Blockx rechnet ersatzweise mit der Fensterposition. {dpi}");
        }

        /// <summary>
        /// Prüft über die Bedienungshilfe (UI Automation), wo das Symbol wirklich auf dem Bildschirm liegt –
        /// über seinen Platz in der Symbolliste, damit ein gleichnamiges Symbol nicht verwechselt wird.
        /// </summary>
        /// <param name="listVerified">Die Symbolliste selbst hat das Symbol am Ziel gemeldet.</param>
        private static void CheckOnScreen(IntPtr listView, string name, int listIndex, bool listVerified,
            NativeMethods.POINT target, NativeMethods.POINT spacing)
        {
            string dpi = DpiInfo(listView);
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            int generation = _calibrationGeneration;
            Task.Run(async () =>
            {
                await Task.Delay(700);
                try
                {
                    var cache = new CacheRequest();
                    cache.Add(AutomationElement.NameProperty);
                    cache.Add(AutomationElement.BoundingRectangleProperty);
                    AutomationElementCollection? children;
                    using (cache.Activate())
                        children = AutomationElement.FromHandle(listView)?.FindAll(TreeScope.Children, Condition.TrueCondition);
                    if (children == null)
                        return;

                    var same = new List<AutomationElement>();
                    foreach (AutomationElement child in children)
                        if (child.Cached.Name == name)
                            same.Add(child);
                    AutomationElement? item = listIndex >= 0 && listIndex < children.Count && children[listIndex].Cached.Name == name
                        ? children[listIndex]
                        : same.Count == 1 ? same[0] : null;
                    if (item == null)
                        return; // nicht sicher zuzuordnen

                    var rect = item.Cached.BoundingRectangle;
                    if (rect.IsEmpty || double.IsInfinity(rect.Left))
                        return; // Desktop-Symbole gerade ausgeblendet
                    if (Math.Abs(rect.Left - target.X) > spacing.X || Math.Abs(rect.Top - target.Y) > spacing.Y)
                    {
                        string others = string.Join(", ", same.Where(e => e != item).Select(e =>
                            $"({e.Cached.BoundingRectangle.Left:0}, {e.Cached.BoundingRectangle.Top:0})"));
                        string message = $"Desktop-Symbole landen nicht hinter den Blöcken: „{name}“ soll bei ({target.X}, {target.Y}) liegen, " +
                                         $"liegt aber bei ({rect.Left:0}, {rect.Top:0}). Gleichnamige Symbole: {same.Count}" +
                                         (others.Length > 0 ? $", die anderen bei {others}" : "") + $". Listenindex {listIndex}. {dpi}";
                        dispatcher?.BeginInvoke(() => ScreenMismatch(generation, message, listVerified));
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Prüfung der Desktop-Symbole fehlgeschlagen", ex);
                }
            });
        }

        private static void ScreenMismatch(int generation, string message, bool listVerified)
        {
            if (generation != _calibrationGeneration)
                return; // die Umrechnung wurde inzwischen neu gemessen
            if (listVerified)
            {
                // Die Symbolliste meldet das Symbol am Ziel, angezeigt wird es woanders:
                // ein anderes Programm hat sich in den Explorer eingehängt
                message += DesktopRivals.Current is { } rival
                    ? $" Die Symbolliste meldet das Symbol am Ziel – {rival.Name} ({rival.Evidence}) zeigt es aber an seinem eigenen Platz an."
                    : " Die Symbolliste meldet das Symbol am Ziel – ein anderes Programm (z. B. Stardock Fences) zeigt es aber an seinem eigenen Platz an.";
            }
            LastProblem = message;
            Log.Error(message);
            ScreenProblemFound?.Invoke();
        }

        /// <summary>DPI-Angaben der Desktop-Symbolliste – für das Fehlerprotokoll.</summary>
        private static string DpiInfo(IntPtr listView)
        {
            try
            {
                int awareness = NativeMethods.GetAwarenessFromDpiAwarenessContext(NativeMethods.GetWindowDpiAwarenessContext(listView));
                return $"(Desktop: DPI {NativeMethods.GetDpiForWindow(listView)}, DPI-Modus {awareness})";
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// Die Liste der Desktop-Symbole. Am sichersten über das Fenster der Desktop-Ansicht selbst,
        /// sonst über die Fensterhierarchie (Progman/WorkerW).
        /// </summary>
        private static IntPtr GetListView(IFolderView2 view)
        {
            try
            {
                if (view is IOleWindow window && window.GetWindow(out IntPtr defView) >= 0 && defView != IntPtr.Zero)
                {
                    var list = DesktopIcons.FindListView(defView);
                    if (list != IntPtr.Zero)
                        return list;
                }
            }
            catch
            {
                // weiter mit der Fenstersuche
            }
            return DesktopIcons.FindListView(DesktopIcons.FindDefView());
        }

        /// <summary>Indizes der Symbole, die laut Desktop-Ansicht nicht (ungefähr) an ihrem Ziel liegen.</summary>
        private static List<int> NotAtTarget(IFolderView2 view, List<Placement> items, NativeMethods.POINT spacing)
        {
            var result = new List<int>();
            for (int i = 0; i < items.Count; i++)
            {
                if (view.GetItemPosition(items[i].Pidl, out var pos) < 0)
                    continue; // unbekannt -> nicht als Fehler werten
                if (Math.Abs(pos.X - items[i].View.X) > spacing.X / 2 || Math.Abs(pos.Y - items[i].View.Y) > spacing.Y / 2)
                    result.Add(i);
            }
            return result;
        }

        /// <summary>
        /// Shell-Namen der Systemsymbole, die gerade auf dem Desktop liegen (Papierkorb …).
        /// null, wenn die Desktop-Ansicht nicht erreichbar ist.
        /// </summary>
        internal static HashSet<string>? VirtualItemNames()
        {
            var view = GetView();
            if (view == null)
                return null;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (view.ItemCount(SVGIO_ALLVIEW, out int count) < 0)
                    return null;
                for (int i = 0; i < count; i++)
                {
                    if (view.Item(i, out IntPtr pidl) < 0 || pidl == IntPtr.Zero)
                        continue;
                    try
                    {
                        if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                            && !string.IsNullOrEmpty(path))
                            continue;
                        if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                            && ShellItems.IsVirtual(name))
                            names.Add(name);
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pidl);
                    }
                }
                return names;
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten nicht gelesen werden", ex);
                _view = null;
                return null;
            }
        }

        /// <summary>Legt Desktop-Symbole in einem Raster ab, beginnend an der angegebenen Ecke.</summary>
        internal static void PlaceItemsInGrid(IReadOnlyList<string> paths, NativeMethods.POINT topLeft, int widthPx)
        {
            var spacing = GetSpacing();
            int columns = Math.Max(1, widthPx / Math.Max(1, spacing.X));
            var placements = new List<(string, NativeMethods.POINT)>();
            for (int i = 0; i < paths.Count; i++)
            {
                placements.Add((paths[i], new NativeMethods.POINT
                {
                    X = topLeft.X + (i % columns) * spacing.X,
                    Y = topLeft.Y + (i / columns) * spacing.Y
                }));
            }
            PositionItems(placements, centerOnPoint: false);
        }

        // ------------------------------------------------------------------
        //  Mitziehen, während ein Block verschoben wird
        // ------------------------------------------------------------------
        //  Beim Verschieben sollen die verdeckten Symbole dem Block sofort folgen, sonst liegen sie
        //  an der alten Stelle kurz frei. Die Symbole werden dafür einmal zu Beginn gesucht und dann
        //  bei jedem Schritt nur noch versetzt – ohne Nachprüfung, die folgt nach dem Loslassen.

        private sealed class LiveMove
        {
            public IntPtr ListView;
            public readonly List<IntPtr> Pidls = new();
            public readonly List<int> PathIndex = new();   // Index in der Pfadliste je PIDL
            public readonly List<int> ViewIndex = new();   // Index in der Desktop-Ansicht je PIDL
            public readonly List<string> Paths = new();
        }

        private static readonly Dictionary<object, LiveMove> _liveMoves = new();

        /// <summary>Sucht die Symbole eines Blocks einmal heraus, damit sie beim Verschieben schnell folgen.</summary>
        /// <returns>false, wenn das gerade nicht geht (z. B. während der Messung der Koordinaten).</returns>
        internal static bool BeginLiveMove(object owner, IReadOnlyList<string> paths)
        {
            EndLiveMove(owner);
            if (paths.Count == 0 || _calibrating)
                return false;
            var view = GetView();
            if (view == null)
                return false;
            var listView = GetListView(view);
            if (listView == IntPtr.Zero)
                return false;

            var wanted = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < paths.Count; i++)
                wanted.TryAdd(paths[i], i);

            var move = new LiveMove { ListView = listView };
            try
            {
                if (view.ItemCount(SVGIO_ALLVIEW, out int count) < 0)
                    return false;
                for (int i = 0; i < count && move.Pidls.Count < wanted.Count; i++)
                {
                    if (view.Item(i, out IntPtr pidl) < 0 || pidl == IntPtr.Zero)
                        continue;
                    string? key = null;
                    if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                        && !string.IsNullOrEmpty(path))
                        key = path;
                    else if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                             && ShellItems.IsVirtual(name))
                        key = name;

                    if (key != null && wanted.TryGetValue(key, out int index))
                    {
                        move.Pidls.Add(pidl);
                        move.PathIndex.Add(index);
                        move.ViewIndex.Add(i);
                        move.Paths.Add(key);
                    }
                    else
                    {
                        Marshal.FreeCoTaskMem(pidl);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Mitziehen der Desktop-Symbole konnte nicht vorbereitet werden", ex);
                foreach (var pidl in move.Pidls)
                    Marshal.FreeCoTaskMem(pidl);
                _view = null;
                return false;
            }

            if (move.Pidls.Count == 0)
                return false;
            _liveMoves[owner] = move;
            return true;
        }

        /// <summary>
        /// Setzt die Symbole des Blocks an neue Bildschirmplätze (linke obere Ecke).
        /// <paramref name="screenTopLefts"/> gehört Eintrag für Eintrag zur Pfadliste aus <see cref="BeginLiveMove"/>.
        /// </summary>
        internal static void LiveMoveTo(object owner, IReadOnlyList<(int X, int Y)> screenTopLefts)
        {
            if (!_liveMoves.TryGetValue(owner, out var move) || _calibrating)
                return;
            var view = GetView();
            if (view == null)
                return;
            try
            {
                var points = new NativeMethods.POINT[move.Pidls.Count];
                for (int k = 0; k < move.Pidls.Count; k++)
                {
                    var (x, y) = screenTopLefts[move.PathIndex[k]];
                    points[k] = ToView(new NativeMethods.POINT { X = x, Y = y }, move.ListView);
                    // eine ältere Nachprüfung darf die Symbole nicht an die alte Stelle zurückholen
                    _recheck.Remove(move.Paths[k]);
                }
                view.SelectAndPositionItems((uint)points.Length, move.Pidls.ToArray(), points, SVSI_POSITIONITEM);
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten nicht mitgezogen werden", ex);
                EndLiveMove(owner);
                _view = null;
            }
        }

        /// <summary>Der ganze virtuelle Bildschirm (alle Monitore) in physischen Pixeln.</summary>
        private static NativeMethods.RECT VirtualScreen()
        {
            int left = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
            int top = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
            return new NativeMethods.RECT
            {
                Left = left,
                Top = top,
                Right = left + NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN),
                Bottom = top + NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN)
            };
        }

        /// <summary>
        /// Nimmt die Symbole des Blocks für die Dauer der Bewegung aus dem sichtbaren Bereich: Sie liegen
        /// rechts neben dem letzten Monitor. So kann an der Stelle, die der Block verlässt, nichts aufblitzen.
        /// </summary>
        /// <returns>false, wenn Windows die Plätze nicht annimmt – dann bleibt nur das Mitziehen.</returns>
        internal static bool HideLiveMove(object owner)
        {
            if (!_liveMoves.TryGetValue(owner, out var move) || _calibrating)
                return false;
            var view = GetView();
            if (view == null)
                return false;

            DesktopListView? list = null;
            try
            {
                var screen = VirtualScreen();
                var spacing = GetSpacing();
                var slots = IconSlots.Offscreen(screen.Left, screen.Top, screen.Right, screen.Bottom, spacing.X, spacing.Y, move.Pidls.Count);
                var points = new NativeMethods.POINT[move.Pidls.Count];
                for (int k = 0; k < points.Length; k++)
                {
                    points[k] = ToView(new NativeMethods.POINT { X = slots[k].X, Y = slots[k].Y }, move.ListView);
                    _recheck.Remove(move.Paths[k]);
                    _deferred.Remove(move.Paths[k]);
                }
                view.SelectAndPositionItems((uint)points.Length, move.Pidls.ToArray(), points, SVSI_POSITIONITEM);

                // in der sichtbaren Symbolliste nachsehen, ob sie wirklich außerhalb liegen
                list = OpenList(move.ListView);
                if (list == null)
                {
                    PaintNow(move.ListView);
                    return true; // nicht prüfbar – die Desktop-Ansicht hat die Plätze angenommen
                }
                var listOffset = _listOffset ?? WindowOffset(move.ListView);
                int count = list.Count;
                for (int k = 0; k < move.Pidls.Count; k++)
                {
                    int index = ListIndexMap.Find(move.ViewIndex[k], DisplayName(move.Pidls[k]), count, list.GetText, list.AllNames);
                    if (index < 0)
                        continue;
                    var target = new NativeMethods.POINT { X = slots[k].X - listOffset.X, Y = slots[k].Y - listOffset.Y };
                    if (IsHidden(list.GetPosition(index), listOffset, screen))
                        continue;
                    list.SetPosition(index, target);
                    if (!IsHidden(list.GetPosition(index), listOffset, screen))
                    {
                        LogOnce("hide-refused", $"Windows lässt Desktop-Symbole nicht außerhalb des Bildschirms ablegen – sie folgen dem Block beim Verschieben stattdessen. ({move.Paths[k]})");
                        return false;
                    }
                }
                PaintNow(move.ListView);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten beim Verschieben nicht ausgeblendet werden", ex);
                _view = null;
                return false;
            }
            finally
            {
                list?.Dispose();
            }
        }

        /// <summary>
        /// Lässt den Explorer die Desktop-Symbole sofort neu zeichnen und wartet darauf. Sonst zeigt der
        /// Bildschirm die weggelegten Symbole noch, bis der Explorer von selbst dazu kommt – beim ersten
        /// Mal kann das einen Augenblick dauern, und der Block bewegt sich schon.
        /// </summary>
        private static void PaintNow(IntPtr listView)
        {
            // nur, wenn der Explorer antwortet – ein hängender Explorer darf Blockx nicht einfrieren
            if (NativeMethods.SendMessageTimeout(listView, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero,
                    NativeMethods.SMTO_ABORTIFHUNG, 200, out _) == IntPtr.Zero)
                return;
            NativeMethods.RedrawWindow(listView, IntPtr.Zero, IntPtr.Zero, NativeMethods.RDW_UPDATENOW | NativeMethods.RDW_ALLCHILDREN);
        }

        /// <summary>Liegt ein Symbol (Listenkoordinaten) ganz rechts außerhalb aller Monitore?</summary>
        private static bool IsHidden(NativeMethods.POINT? listPos, (int X, int Y) listOffset, NativeMethods.RECT screen) =>
            listPos is { } p && p.X + listOffset.X >= screen.Right;

        /// <summary>Verschieben beendet: gemerkte Symbole freigeben.</summary>
        internal static void EndLiveMove(object owner)
        {
            if (!_liveMoves.Remove(owner, out var move))
                return;
            foreach (var pidl in move.Pidls)
                Marshal.FreeCoTaskMem(pidl);
        }

        // ------------------------------------------------------------------
        //  Desktop-Ansicht holen
        // ------------------------------------------------------------------

        /// <summary>Läuft Blockx mit Administratorrechten?</summary>
        internal static bool IsElevated()
        {
            try
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                return new System.Security.Principal.WindowsPrincipal(identity)
                    .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private static IFolderView2? GetView()
        {
            if (_view != null)
            {
                // nach einem Explorer-Neustart ist die alte Verbindung tot
                if (_view.GetCurrentFolderFlags(out _) >= 0)
                    return _view;
                try
                {
                    Marshal.ReleaseComObject(_view);
                }
                catch
                {
                    // egal
                }
                _view = null;
            }

            try
            {
                var type = Type.GetTypeFromCLSID(CLSID_ShellWindows);
                if (type == null || Activator.CreateInstance(type) is not IShellWindows shellWindows)
                {
                    Problem("Desktop-Ansicht nicht erreichbar: ShellWindows nicht verfügbar.");
                    return null;
                }

                object loc = CSIDL_DESKTOP;
                object root = null!; // VT_EMPTY
                int found = shellWindows.FindWindowSW(ref loc, ref root, SWC_DESKTOP, out _, SWFO_NEEDDISPATCH, out object dispatch);
                if (found < 0 || dispatch is not IComServiceProvider serviceProvider)
                {
                    // Typisch, wenn Blockx als Administrator läuft: dann ist der normale Explorer nicht erreichbar
                    Problem(IsElevated()
                        ? "Desktop-Ansicht nicht erreichbar, weil Blockx als Administrator läuft."
                        : $"Desktop-Ansicht nicht erreichbar (Rückgabe 0x{found:X8}).");
                    return null;
                }

                Guid sid = SID_STopLevelBrowser;
                Guid iid = IID_IShellBrowser;
                if (serviceProvider.QueryService(ref sid, ref iid, out IntPtr browserPtr) < 0 || browserPtr == IntPtr.Zero)
                    return null;
                var browser = (IShellBrowser)Marshal.GetObjectForIUnknown(browserPtr);
                Marshal.Release(browserPtr);

                if (browser.QueryActiveShellView(out IntPtr viewPtr) < 0 || viewPtr == IntPtr.Zero)
                    return null;
                var viewObject = Marshal.GetObjectForIUnknown(viewPtr);
                Marshal.Release(viewPtr);

                _view = viewObject as IFolderView2;
                if (_view == null)
                    Problem("Desktop-Ansicht nicht erreichbar: keine IFolderView2.");
                return _view;
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Ansicht konnte nicht geöffnet werden", ex);
                return null;
            }
        }
    }
}
