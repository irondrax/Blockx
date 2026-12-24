using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>Ruhezustand, Neustart und Herunterfahren. Nicht gespeicherte Arbeit in anderen Programmen wird nicht verworfen.</summary>
    public static class PowerActions
    {
        /// <summary>Ist der Ruhezustand in Windows eingeschaltet? Sonst bleibt nur „Energie sparen“.</summary>
        public static bool CanHibernate()
        {
            try
            {
                return NativeMethods.IsPwrHibernateAllowed();
            }
            catch (Exception ex)
            {
                Log.Error("Ruhezustand konnte nicht abgefragt werden", ex);
                return true;
            }
        }

        /// <summary>Ruhezustand bzw. Energie sparen. Der Aufruf kehrt erst nach dem Aufwachen zurück – daher im Hintergrund.</summary>
        public static Task SleepAsync(bool hibernate) => Task.Run(() =>
        {
            if (!NativeMethods.SetSuspendState(hibernate, false, false))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        });

        public static Task RestartAsync() => ShutdownAsync("/r /t 0");

        public static Task ShutDownAsync() => ShutdownAsync("/s /t 0");

        private static Task ShutdownAsync(string arguments) => Task.Run(() =>
        {
            using var process = Process.Start(new ProcessStartInfo(SystemTool("shutdown.exe"), arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process != null && process.WaitForExit(10000) && process.ExitCode != 0)
                throw new Win32Exception(process.ExitCode);
        });

        /// <summary>Öffnet die Energieoptionen der Systemsteuerung.</summary>
        public static void OpenOptions() =>
            Process.Start(new ProcessStartInfo(SystemTool("control.exe"), "/name Microsoft.PowerOptions") { UseShellExecute = false })?.Dispose();

        private static string SystemTool(string name) => Path.Combine(Environment.SystemDirectory, name);
    }
}
