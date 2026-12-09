using System;
using System.Collections.Generic;
using System.Linq;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>Ein angeschlossener Bildschirm (alle Angaben in physischen Pixeln).</summary>
    internal readonly record struct MonitorInfo(IntPtr Handle, NativeMethods.RECT Bounds, NativeMethods.RECT WorkArea, int Dpi, bool IsPrimary);

    /// <summary>Hilfsfunktionen rund um die angeschlossenen Bildschirme.</summary>
    internal static class Monitors
    {
        public static List<MonitorInfo> GetAll()
        {
            var list = new List<MonitorInfo>();
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
            {
                var info = Get(handle);
                if (info != null)
                    list.Add(info.Value);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// <summary>Kennzeichen der aktuellen Bildschirm-Anordnung – ändert sich, wenn ein Monitor kommt oder geht.</summary>
        public static string Signature() =>
            string.Join(";", GetAll()
                .Select(m => $"{m.Bounds.Left},{m.Bounds.Top},{m.Bounds.Right},{m.Bounds.Bottom},{m.WorkArea.Bottom},{m.WorkArea.Right},{m.Dpi}")
                .OrderBy(s => s, StringComparer.Ordinal));

        /// <summary>Der Bildschirm, auf dem das Rechteck (größtenteils) liegt, sonst der nächstgelegene.</summary>
        public static MonitorInfo? Nearest(NativeMethods.RECT rect)
        {
            var handle = NativeMethods.MonitorFromRect(ref rect, NativeMethods.MONITOR_DEFAULTTONEAREST);
            return handle == IntPtr.Zero ? null : Get(handle);
        }

        /// <summary>Wie viel (0–1) der Fläche gerade auf irgendeinem Bildschirm sichtbar ist.</summary>
        public static double VisibleFraction(NativeMethods.RECT rect, IReadOnlyList<MonitorInfo> monitors)
        {
            long total = (long)Math.Max(0, rect.Right - rect.Left) * Math.Max(0, rect.Bottom - rect.Top);
            if (total == 0)
                return 0;
            long visible = 0;
            foreach (var m in monitors)
            {
                long w = Math.Min(rect.Right, m.Bounds.Right) - Math.Max(rect.Left, m.Bounds.Left);
                long h = Math.Min(rect.Bottom, m.Bounds.Bottom) - Math.Max(rect.Top, m.Bounds.Top);
                if (w > 0 && h > 0)
                    visible += w * h; // Bildschirme überlappen sich nicht
            }
            return Math.Min(1.0, (double)visible / total);
        }

        private static MonitorInfo? Get(IntPtr handle)
        {
            var info = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfo(handle, ref info))
                return null;

            int dpi = 96;
            try
            {
                if (NativeMethods.GetDpiForMonitor(handle, NativeMethods.MDT_EFFECTIVE_DPI, out uint x, out _) == 0 && x > 0)
                    dpi = (int)x;
            }
            catch
            {
                // ältere Systeme ohne shcore – 96 DPI annehmen
            }
            return new MonitorInfo(handle, info.rcMonitor, info.rcWork, dpi, (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0);
        }
    }
}
