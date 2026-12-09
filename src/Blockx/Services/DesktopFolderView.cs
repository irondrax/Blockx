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
        /// <returns>Anzahl der Symbole, die gefunden und gesetzt wurden.</returns>
        internal static int PositionItems(IReadOnlyList<(string Path, NativeMethods.POINT ScreenPoint)> placements, bool centerOnPoint)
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
            var allPidls = new List<IntPtr>();
            try
            {
                // alle Elemente der Desktop-Ansicht einlesen: Pfad -> PIDL
                var byPath = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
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
                    allPidls.Add(pidl);
                    if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                        && !string.IsNullOrEmpty(path))
                        byPath[path] = pidl;
                    else if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                             && ShellItems.IsVirtual(name))
                        byPath[name] = pidl; // Papierkorb, Dieser PC … (kein Dateipfad)
                }

                // Wie Ansichts- und Bildschirmkoordinaten zusammenhängen, wird gemessen (siehe Kalibrierung)
                if (_calibrationListView != IntPtr.Zero && listView != _calibrationListView)
                {
                    ResetCalibration(keepBudget: false); // Explorer neu gestartet
                    _calibrationListView = IntPtr.Zero;
                }
                if (_offset == null && !_calibrating && DateTime.UtcNow >= _nextCalibration)
                    StartCalibration(view, listView, allPidls);

                var pidls = new List<IntPtr>();
                var points = new List<NativeMethods.POINT>();
                var screenPoints = new List<NativeMethods.POINT>();
                var missing = new List<string>();
                foreach (var (path, screenPoint) in placements)
                {
                    if (!byPath.TryGetValue(path, out var pidl))
                    {
                        missing.Add(path);
                        continue;
                    }
                    var pt = screenPoint;
                    if (centerOnPoint)
                    {
                        pt.X -= spacing.X / 2;
                        pt.Y -= spacing.Y / 2;
                    }
                    screenPoints.Add(pt);
                    pidls.Add(pidl);
                    points.Add(ToView(pt, listView));
                    if (_calibrating)
                        _deferred[path] = pt;
                }

                if (_calibrating)
                {
                    // Noch nicht mit einer womöglich falschen Umrechnung schieben – nach der Messung
                    // werden die Symbole gesetzt (Ereignis Calibrated)
                    return pidls.Count;
                }

                if (pidls.Count == 0)
                {
                    if (missing.Count > 0)
                        Problem($"Desktop-Symbole nicht in der Desktop-Ansicht gefunden ({count} Symbole dort): {string.Join(", ", missing.Take(5))}");
                    return 0;
                }

                int hr = view.SelectAndPositionItems((uint)pidls.Count, pidls.ToArray(), points.ToArray(), SVSI_POSITIONITEM);
                var notMoved = NotAtTarget(view, pidls, points, spacing);
                if (notMoved.Count > 0)
                {
                    // Einzeln erneut versuchen – manche Windows-Versionen übernehmen nicht alle auf einmal
                    foreach (int i in notMoved)
                        view.SelectAndPositionItems(1, new[] { pidls[i] }, new[] { points[i] }, SVSI_POSITIONITEM);
                    notMoved = NotAtTarget(view, pidls, points, spacing);
                }

                if (notMoved.Count == 0 && !_screenChecked)
                {
                    // Einmal je Sitzung nachsehen, ob das Symbol auch auf dem Bildschirm dort liegt
                    _screenChecked = true;
                    if (NativeMethods.SHGetNameFromIDList(pidls[0], NativeMethods.SIGDN_NORMALDISPLAY, out string name) >= 0)
                        CheckOnScreen(listView, name, screenPoints[0], spacing);
                }

                if (notMoved.Count > 0)
                    Problem($"{notMoved.Count} von {pidls.Count} Desktop-Symbolen ließen sich nicht verschieben (Rückgabe 0x{hr:X8}). {DpiInfo(listView)}");
                else if (missing.Count > 0)
                    Problem($"Desktop-Symbole nicht in der Desktop-Ansicht gefunden ({count} Symbole dort): {string.Join(", ", missing.Take(5))}");
                else
                    LastProblem = null;
                return pidls.Count - notMoved.Count;
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten nicht positioniert werden", ex);
                _view = null;
                return 0;
            }
            finally
            {
                foreach (var pidl in allPidls)
                    Marshal.FreeCoTaskMem(pidl);
            }
        }

        private static bool _screenChecked;

        // ------------------------------------------------------------------
        //  Kalibrierung: Ansichtskoordinaten -> Bildschirm
        // ------------------------------------------------------------------
        //  Die Desktop-Ansicht rechnet nicht immer im selben Nullpunkt wie das Fenster der
        //  Symbolliste (z. B. mit einem Monitor links vom Hauptbildschirm). Deshalb misst Blockx
        //  einmal nach, wo Symbole wirklich auf dem Bildschirm liegen (UI Automation), und rechnet
        //  dann mit diesem Versatz: Bildschirm = Ansicht + Versatz.

        private const int MaxCalibrationSamples = 12;
        private static readonly TimeSpan CalibrationRetry = TimeSpan.FromSeconds(30);

        private static (int X, int Y)? _offset;
        private static bool _calibrating;
        private static DateTime _nextCalibration = DateTime.MinValue;
        private static int _calibrationGeneration;
        private static IntPtr _calibrationListView;
        private static int _recalibrations;
        private const int MaxRecalibrations = 2;

        /// <summary>Während der Messung angefragte Plätze (Pfad -> Bildschirmpunkt, linke obere Ecke).</summary>
        private static readonly Dictionary<string, NativeMethods.POINT> _deferred = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Die Umrechnung wurde (neu) gemessen – die Symbole sollten neu angeordnet werden (UI-Thread).</summary>
        internal static event Action? Calibrated;

        /// <summary>Bildschirme haben sich geändert: Umrechnung beim nächsten Anordnen neu messen.</summary>
        internal static void InvalidateCalibration() => ResetCalibration(keepBudget: false);

        private static void ResetCalibration(bool keepBudget)
        {
            _calibrationGeneration++;
            _offset = null;
            _calibrating = false;
            _nextCalibration = DateTime.MinValue;
            _screenChecked = false;
            if (!keepBudget)
                _recalibrations = 0;
        }

        /// <summary>Bildschirmpunkt -> Koordinaten der Desktop-Ansicht.</summary>
        private static NativeMethods.POINT ToView(NativeMethods.POINT screen, IntPtr listView)
        {
            if (_offset is { } offset)
                return new NativeMethods.POINT { X = screen.X - offset.X, Y = screen.Y - offset.Y };
            NativeMethods.ScreenToClient(listView, ref screen); // Ersatz, solange nichts gemessen ist
            return screen;
        }

        /// <summary>Versatz, den das Fenster der Symbolliste meldet (nur fürs Protokoll).</summary>
        private static (int X, int Y) WindowOffset(IntPtr listView)
        {
            var origin = new NativeMethods.POINT();
            NativeMethods.ScreenToClient(listView, ref origin);
            return (-origin.X, -origin.Y);
        }

        /// <summary>
        /// Liest Ansichtspositionen einiger Symbole mit eindeutigem Namen (UI-Thread) und misst im
        /// Hintergrund per UI Automation, wo sie auf dem Bildschirm liegen.
        /// </summary>
        private static void StartCalibration(IFolderView2 view, IntPtr listView, List<IntPtr> pidls)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            _calibrationListView = listView;
            var byName = new Dictionary<string, NativeMethods.POINT?>(StringComparer.Ordinal);
            foreach (var pidl in pidls)
            {
                if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_NORMALDISPLAY, out string name) < 0
                    || string.IsNullOrEmpty(name))
                    continue;
                if (byName.ContainsKey(name))
                    byName[name] = null; // gleichnamig -> nicht eindeutig zuzuordnen
                else
                    byName[name] = view.GetItemPosition(pidl, out var pos) >= 0 ? pos : null;
            }
            var candidates = byName.Where(kv => kv.Value != null)
                .Select(kv => (Name: kv.Key, Pos: kv.Value!.Value))
                .OrderBy(c => c.Pos.Y).ThenBy(c => c.Pos.X)
                .ToList();
            if (candidates.Count == 0)
            {
                CalibrationFailed("keine Desktop-Symbole zum Messen", null);
                return;
            }
            // über den ganzen Desktop verteilt auswählen
            var picked = new List<(string Name, NativeMethods.POINT Pos)>();
            int take = Math.Min(MaxCalibrationSamples, candidates.Count);
            for (int i = 0; i < take; i++)
                picked.Add(candidates[(int)((long)i * candidates.Count / take)]);

            _calibrating = true;
            int generation = _calibrationGeneration;
            var windowOffset = WindowOffset(listView);
            string dpi = DpiInfo(listView);

            Task.Run(() =>
            {
                (int X, int Y)? result = null;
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

                    var samples = new List<ViewOffset.Sample>();
                    foreach (var (name, pos) in picked)
                    {
                        if (!screenByName.TryGetValue(name, out var rect) || rect is not { } r
                            || r.IsEmpty || double.IsInfinity(r.Left) || double.IsNaN(r.Left))
                            continue; // unbekannt, doppelt oder gerade ausgeblendet
                        samples.Add(new ViewOffset.Sample(pos.X, pos.Y, (int)Math.Round(r.Left), (int)Math.Round(r.Top)));
                    }
                    result = ViewOffset.FromSamples(samples);
                    if (result == null)
                        error = samples.Count == 0
                            ? "die Bedienungshilfe meldet keine Symbolpositionen (Desktop-Symbole ausgeblendet?)"
                            : $"die Messungen von {samples.Count} Symbolen widersprechen sich";
                }
                catch (Exception ex)
                {
                    error = "Messung fehlgeschlagen: " + ex.Message;
                }
                dispatcher.BeginInvoke(() => FinishCalibration(generation, result, error, windowOffset, dpi));
            });
        }

        private static void FinishCalibration(int generation, (int X, int Y)? result, string? error,
            (int X, int Y) windowOffset, string dpi)
        {
            if (generation != _calibrationGeneration)
                return; // inzwischen verworfen (Bildschirm geändert, Explorer neu gestartet)
            _calibrating = false;

            if (result is { } offset)
            {
                _offset = offset;
                if (Math.Abs(offset.X - windowOffset.X) > ViewOffset.Tolerance || Math.Abs(offset.Y - windowOffset.Y) > ViewOffset.Tolerance)
                {
                    string message = $"Desktop-Koordinaten gemessen: Versatz ({offset.X}, {offset.Y}), das Fenster meldet ({windowOffset.X}, {windowOffset.Y}). " +
                                     $"Blockx rechnet mit dem gemessenen Wert. {dpi}";
                    if (LoggedProblems.Add(message))
                        Log.Error(message);
                }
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
                PositionItems(deferred, centerOnPoint: false);
            }
            Calibrated?.Invoke();
        }

        private static void CalibrationFailed(string reason, string? dpi)
        {
            _calibrating = false;
            _nextCalibration = DateTime.UtcNow + CalibrationRetry;
            string message = $"Desktop-Koordinaten konnten nicht gemessen werden: {reason}. Blockx rechnet ersatzweise mit der Fensterposition. {dpi}";
            if (LoggedProblems.Add(message))
                Log.Error(message);
        }

        /// <summary>
        /// Prüft über die Bedienungshilfe (UI Automation), wo das Symbol wirklich auf dem Bildschirm liegt.
        /// Weicht das ab, wird neu gemessen; hilft auch das nicht, wird es protokolliert und gemeldet.
        /// </summary>
        private static void CheckOnScreen(IntPtr listView, string name, NativeMethods.POINT target, NativeMethods.POINT spacing)
        {
            string dpi = DpiInfo(listView);
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            int generation = _calibrationGeneration;
            Task.Run(async () =>
            {
                await Task.Delay(700);
                try
                {
                    var list = AutomationElement.FromHandle(listView);
                    var item = list?.FindFirst(TreeScope.Children,
                        new PropertyCondition(AutomationElement.NameProperty, name));
                    if (item == null)
                        return;
                    var rect = item.Current.BoundingRectangle;
                    if (rect.IsEmpty || double.IsInfinity(rect.Left))
                        return; // Desktop-Symbole gerade ausgeblendet
                    if (Math.Abs(rect.Left - target.X) > spacing.X || Math.Abs(rect.Top - target.Y) > spacing.Y)
                    {
                        string message = $"Desktop-Symbole landen nicht hinter den Blöcken: „{name}“ soll bei ({target.X}, {target.Y}) liegen, " +
                                         $"liegt aber bei ({rect.Left:0}, {rect.Top:0}). {dpi}";
                        dispatcher?.BeginInvoke(() => ScreenMismatch(generation, message));
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Prüfung der Desktop-Symbole fehlgeschlagen", ex);
                }
            });
        }

        private static void ScreenMismatch(int generation, string message)
        {
            if (generation != _calibrationGeneration)
                return; // die Umrechnung wurde inzwischen ohnehin neu gemessen
            if (_recalibrations < MaxRecalibrations)
            {
                // neu messen und anschließend noch einmal prüfen
                _recalibrations++;
                Log.Error(message + " Blockx misst die Desktop-Koordinaten neu.");
                ResetCalibration(keepBudget: true);
                Calibrated?.Invoke();
                return;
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

        /// <summary>Indizes der Symbole, die nicht (ungefähr) an ihrem Ziel liegen.</summary>
        private static List<int> NotAtTarget(IFolderView2 view, List<IntPtr> pidls, List<NativeMethods.POINT> points,
            NativeMethods.POINT spacing)
        {
            var result = new List<int>();
            for (int i = 0; i < pidls.Count; i++)
            {
                if (view.GetItemPosition(pidls[i], out var pos) < 0)
                    continue; // unbekannt -> nicht als Fehler werten
                if (Math.Abs(pos.X - points[i].X) > spacing.X / 2 || Math.Abs(pos.Y - points[i].Y) > spacing.Y / 2)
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
