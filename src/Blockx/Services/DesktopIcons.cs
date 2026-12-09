using System;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>Blendet die normalen Windows-Desktop-Symbole aus und ein.</summary>
    public static class DesktopIcons
    {
        /// <summary>Sucht das Explorer-Fenster „SHELLDLL_DefView“, das die Desktop-Symbole enthält.</summary>
        public static IntPtr FindDefView()
        {
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            IntPtr defView = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
                return defView;

            // Neuere Windows-11-Versionen bzw. Live-Hintergründe: WorkerW als Kind von Progman
            for (IntPtr worker = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
                 worker != IntPtr.Zero;
                 worker = NativeMethods.FindWindowEx(progman, worker, "WorkerW", null))
            {
                defView = NativeMethods.FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero)
                    return defView;
            }

            // Wenn ein Hintergrund-Wechsel aktiv war, hängt die Ansicht unter einem WorkerW-Fenster.
            NativeMethods.EnumWindows((hwnd, _) =>
            {
                if (NativeMethods.GetClassName(hwnd) == "WorkerW")
                {
                    var dv = NativeMethods.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (dv != IntPtr.Zero)
                    {
                        defView = dv;
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return defView;
        }

        public static IntPtr FindListView(IntPtr defView) =>
            defView == IntPtr.Zero ? IntPtr.Zero : NativeMethods.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);

        /// <summary>Sind die Desktop-Symbole gerade sichtbar?</summary>
        public static bool AreVisible()
        {
            var listView = FindListView(FindDefView());
            return listView == IntPtr.Zero || NativeMethods.IsWindowVisible(listView);
        }

        public static void SetVisible(bool visible)
        {
            try
            {
                var defView = FindDefView();
                var listView = FindListView(defView);
                if (defView == IntPtr.Zero || listView == IntPtr.Zero)
                    return;
                if (NativeMethods.IsWindowVisible(listView) != visible)
                {
                    // gleicher Befehl wie Rechtsklick > Ansicht > „Desktopsymbole anzeigen“
                    NativeMethods.SendMessage(defView, NativeMethods.WM_COMMAND, new IntPtr(NativeMethods.DESKTOP_TOGGLE_ICONS), IntPtr.Zero);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Desktop-Symbole konnten nicht umgeschaltet werden", ex);
            }
        }
    }
}
