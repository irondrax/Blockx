using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Erkennt einen Doppelklick auf eine <b>freie</b> Stelle des Desktops
    /// (nicht auf ein Symbol, nicht auf ein anderes Fenster).
    /// Der Maus-Hook läuft auf einem eigenen Thread, damit die Maus nie hängt.
    /// </summary>
    public sealed class DesktopHook : IDisposable
    {
        /// <summary>Wird auf einem Hintergrund-Thread ausgelöst.</summary>
        public event Action? DesktopDoubleClick;

        private readonly Thread _thread;
        private NativeMethods.LowLevelMouseProc? _proc; // Referenz halten, sonst sammelt der GC den Delegate ein
        private IntPtr _hook;
        private uint _threadId;
        private readonly ManualResetEventSlim _ready = new(false);
        private volatile bool _disposed;

        private uint _lastClickTime;
        private NativeMethods.POINT _lastClickPoint;
        private int _checking;

        public DesktopHook()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Blockx Desktop-Hook" };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        private void Run()
        {
            _threadId = NativeMethods.GetCurrentThreadId();
            // Nachrichtenwarteschlange anlegen, damit Dispose das Beenden sicher zustellen kann
            NativeMethods.PeekMessage(out _, IntPtr.Zero, 0, 0, NativeMethods.PM_NOREMOVE);
            _ready.Set();
            if (_disposed)
                return;

            _proc = HookCallback;
            _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, NativeMethods.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
            {
                Log.Error($"Maus-Hook konnte nicht installiert werden (Fehler {Marshal.GetLastWin32Error()})");
                return;
            }

            // Nachrichtenschleife – nötig, damit Windows den Hook aufrufen kann
            while (NativeMethods.GetMessage(out _, IntPtr.Zero, 0, 0) > 0)
            {
            }

            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam.ToInt32() == NativeMethods.WM_LBUTTONDOWN)
            {
                try
                {
                    var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                    if (IsDoubleClick(info))
                    {
                        _lastClickTime = 0;
                        if (IsDesktopWindow(NativeMethods.WindowFromPoint(info.pt)))
                            CheckFreeSpotAsync(info.pt);
                    }
                    else
                    {
                        _lastClickTime = info.time;
                        _lastClickPoint = info.pt;
                    }
                }
                catch
                {
                    // im Hook nie werfen
                }
            }
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        private bool IsDoubleClick(NativeMethods.MSLLHOOKSTRUCT info)
        {
            if (_lastClickTime == 0)
                return false;
            uint elapsed = unchecked(info.time - _lastClickTime);
            int maxDx = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDOUBLECLK) / 2;
            int maxDy = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDOUBLECLK) / 2;
            return elapsed <= NativeMethods.GetDoubleClickTime()
                   && Math.Abs(info.pt.X - _lastClickPoint.X) <= maxDx
                   && Math.Abs(info.pt.Y - _lastClickPoint.Y) <= maxDy;
        }

        /// <summary>Gehört das Fenster unter der Maus zum Desktop (und nicht z. B. zu einem Explorer-Fenster)?</summary>
        internal static bool IsDesktopWindow(IntPtr hwnd)
        {
            static bool IsDesktopRoot(string cls) => cls is "Progman" or "WorkerW";

            var cls = NativeMethods.GetClassName(hwnd);
            switch (cls)
            {
                case "Progman":
                case "WorkerW":
                    return true;
                case "SHELLDLL_DefView":
                    return IsDesktopRoot(NativeMethods.GetClassName(NativeMethods.GetParent(hwnd)));
                case "SysListView32":
                    var defView = NativeMethods.GetParent(hwnd);
                    return NativeMethods.GetClassName(defView) == "SHELLDLL_DefView"
                           && IsDesktopRoot(NativeMethods.GetClassName(NativeMethods.GetParent(defView)));
                default:
                    return false;
            }
        }

        /// <summary>Prüft per UI Automation, dass kein Desktop-Symbol getroffen wurde.</summary>
        private void CheckFreeSpotAsync(NativeMethods.POINT pt)
        {
            if (Interlocked.Exchange(ref _checking, 1) == 1)
                return;

            Task.Run(() =>
            {
                try
                {
                    var element = AutomationElement.FromPoint(new System.Windows.Point(pt.X, pt.Y));
                    var walker = TreeWalker.ControlViewWalker;
                    for (int i = 0; element != null && i < 4; i++)
                    {
                        if (element.Current.ControlType == ControlType.ListItem)
                            return; // Doppelklick auf ein Symbol -> normal öffnen lassen
                        element = walker.GetParent(element);
                    }
                    DesktopDoubleClick?.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Error("Prüfung des Desktop-Doppelklicks fehlgeschlagen", ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _checking, 0);
                }
            });
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            DesktopDoubleClick = null;
            // Der Thread legt seine Warteschlange sofort beim Start an
            if (_ready.Wait(TimeSpan.FromSeconds(2)))
                NativeMethods.PostThreadMessage(_threadId, NativeMethods.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
