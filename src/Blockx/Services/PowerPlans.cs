using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Blockx.Native;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>Liest und wechselt die Energiepläne von Windows.</summary>
    public static class PowerPlans
    {
        /// <summary>Alle vorhandenen Energiepläne mit ihrem Anzeigenamen.</summary>
        public static List<PowerPlan> List()
        {
            var plans = new List<PowerPlan>();
            var buffer = new byte[16];
            for (uint index = 0; index < 100; index++)
            {
                uint size = (uint)buffer.Length;
                if (NativeMethods.PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NativeMethods.ACCESS_SCHEME, index, buffer, ref size) != 0)
                    break; // keine weiteren Pläne
                var id = new Guid(buffer);
                plans.Add(new PowerPlan(id, ReadName(id)));
            }
            return plans;
        }

        private static string ReadName(Guid id)
        {
            var buffer = new byte[2048];
            uint size = (uint)buffer.Length;
            if (NativeMethods.PowerReadFriendlyName(IntPtr.Zero, ref id, IntPtr.Zero, IntPtr.Zero, buffer, ref size) != 0)
                return id.ToString();
            return Encoding.Unicode.GetString(buffer, 0, (int)Math.Min(size, (uint)buffer.Length)).TrimEnd('\0');
        }

        /// <summary>Der gerade aktive Plan (null, wenn Windows ihn nicht nennt).</summary>
        public static Guid? Active()
        {
            if (NativeMethods.PowerGetActiveScheme(IntPtr.Zero, out var pointer) != 0 || pointer == IntPtr.Zero)
                return null;
            try
            {
                return Marshal.PtrToStructure<Guid>(pointer);
            }
            finally
            {
                NativeMethods.LocalFree(pointer);
            }
        }

        public static void Activate(Guid id)
        {
            uint error = NativeMethods.PowerSetActiveScheme(IntPtr.Zero, ref id);
            if (error != 0)
                throw new Win32Exception((int)error);
        }
    }

    /// <summary>
    /// Meldet, wenn der Energieplan gewechselt wird – auch von Windows oder einem anderen Programm. Überwacht dafür
    /// den Registry-Schlüssel mit dem aktiven Plan, statt regelmäßig nachzusehen. Die Meldung kommt aus einem Hintergrund-Thread.
    /// </summary>
    public sealed class PowerPlanWatcher : IDisposable
    {
        private readonly object _lock = new();
        private readonly Action _changed;
        private readonly RegistryKey _key;
        private readonly AutoResetEvent _event = new(false);
        private readonly RegisteredWaitHandle _wait;
        private bool _disposed;

        public PowerPlanWatcher(Action changed)
        {
            _changed = changed;
            _key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes")
                   ?? throw new InvalidOperationException("Der Registry-Schlüssel der Energiepläne fehlt.");
            int error = Arm();
            if (error != 0)
            {
                _key.Dispose();
                _event.Dispose();
                throw new Win32Exception(error);
            }
            _wait = ThreadPool.RegisterWaitForSingleObject(_event, (_, _) => OnSignal(), null, Timeout.Infinite, executeOnlyOnce: false);
        }

        /// <summary>Windows meldet nur die nächste Änderung – danach muss neu angemeldet werden.</summary>
        private int Arm() => NativeMethods.RegNotifyChangeKeyValue(_key.Handle, false,
            NativeMethods.REG_NOTIFY_CHANGE_LAST_SET | NativeMethods.REG_NOTIFY_THREAD_AGNOSTIC, _event.SafeWaitHandle, true);

        private void OnSignal()
        {
            lock (_lock)
            {
                if (_disposed)
                    return;
                int error = Arm();
                if (error != 0)
                    Log.Error("Energieplan wird nicht mehr überwacht", new Win32Exception(error));
            }
            _changed();
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed)
                    return;
                _disposed = true;
                _wait.Unregister(null);
                _key.Dispose();
                _event.Dispose();
            }
        }
    }
}
