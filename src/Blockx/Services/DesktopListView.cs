using System;
using System.Collections.Generic;
using System.Text;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Direkter Zugriff auf die sichtbare Liste der Desktop-Symbole (SysListView32 im Explorer).
    /// Die Liste ist das, was tatsächlich auf dem Bildschirm zu sehen ist. Weil sie in einem anderen
    /// Prozess liegt, werden die Daten über einen kleinen Puffer im Explorer ausgetauscht.
    /// </summary>
    internal sealed class DesktopListView : IDisposable
    {
        private const int BufferSize = 4096;
        private const int LvItemSize = 88;     // LVITEMW, 64 Bit
        private const int PointOffset = 96;
        private const int TextOffset = 128;
        private const int MaxTextChars = (BufferSize - TextOffset) / 2 - 1;
        private const uint TimeoutMs = 1000;

        private readonly IntPtr _listView;
        private readonly IntPtr _process;
        private readonly IntPtr _buffer;
        private List<string?>? _allNames;
        /// <summary>Der Explorer hat nicht rechtzeitig geantwortet – ab dann nichts mehr fragen.</summary>
        private bool _unresponsive;

        private DesktopListView(IntPtr listView, IntPtr process, IntPtr buffer)
        {
            _listView = listView;
            _process = process;
            _buffer = buffer;
        }

        /// <summary>Öffnet die Symbolliste, oder null mit Grund in <paramref name="error"/>.</summary>
        internal static DesktopListView? Open(IntPtr listView, out string? error)
        {
            error = null;
            if (!Environment.Is64BitProcess)
            {
                error = "Blockx läuft nicht als 64-Bit-Programm";
                return null;
            }
            NativeMethods.GetWindowThreadProcessId(listView, out uint pid);
            if (pid == 0)
            {
                error = "Prozess der Symbolliste unbekannt";
                return null;
            }
            var process = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_VM_WRITE, false, pid);
            if (process == IntPtr.Zero)
            {
                error = $"Explorer-Prozess nicht zugänglich (Fehler {System.Runtime.InteropServices.Marshal.GetLastWin32Error()})";
                return null;
            }
            var buffer = NativeMethods.VirtualAllocEx(process, IntPtr.Zero, (UIntPtr)BufferSize,
                NativeMethods.MEM_COMMIT | NativeMethods.MEM_RESERVE, NativeMethods.PAGE_READWRITE);
            if (buffer == IntPtr.Zero)
            {
                error = $"kein Speicher im Explorer-Prozess (Fehler {System.Runtime.InteropServices.Marshal.GetLastWin32Error()})";
                NativeMethods.CloseHandle(process);
                return null;
            }
            return new DesktopListView(listView, process, buffer);
        }

        public void Dispose()
        {
            // Nach einer Zeitüberschreitung bearbeitet der Explorer die Anfrage womöglich noch und schreibt in den
            // Puffer. Ihn dann freizugeben, könnte den Explorer abstürzen lassen – lieber 4 KB dort liegen lassen.
            if (!_unresponsive)
                NativeMethods.VirtualFreeEx(_process, _buffer, UIntPtr.Zero, NativeMethods.MEM_RELEASE);
            NativeMethods.CloseHandle(_process);
        }

        private bool Send(int msg, IntPtr wParam, IntPtr lParam, out IntPtr result)
        {
            result = IntPtr.Zero;
            // Sonst würde jedes weitere Symbol Blockx erneut bis zu einer Sekunde aufhalten
            if (_unresponsive)
                return false;
            if (NativeMethods.SendMessageTimeout(_listView, msg, wParam, lParam, NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out result) != IntPtr.Zero)
                return true;
            _unresponsive = true;
            return false;
        }

        private bool Write(int offset, byte[] data) =>
            NativeMethods.WriteProcessMemory(_process, _buffer + offset, data, (UIntPtr)data.Length, out _);

        private byte[]? Read(int offset, int length)
        {
            var data = new byte[length];
            return NativeMethods.ReadProcessMemory(_process, _buffer + offset, data, (UIntPtr)length, out _) ? data : null;
        }

        internal int Count => Send(NativeMethods.LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, out var count) ? (int)count : 0;

        /// <summary>Beschriftung eines Eintrags (wie auf dem Desktop angezeigt).</summary>
        internal string? GetText(int index)
        {
            var item = new byte[LvItemSize];
            // iSubItem = 0, pszText -> Puffer + TextOffset, cchTextMax
            BitConverter.GetBytes((long)(_buffer + TextOffset)).CopyTo(item, 24);
            BitConverter.GetBytes(MaxTextChars).CopyTo(item, 32);
            if (!Write(0, item) || !Send(NativeMethods.LVM_GETITEMTEXTW, (IntPtr)index, _buffer, out var length))
                return null;
            int chars = Math.Clamp((int)length, 0, MaxTextChars);
            var text = Read(TextOffset, chars * 2);
            return text == null ? null : Encoding.Unicode.GetString(text);
        }

        /// <summary>Alle Beschriftungen (einmal gelesen, danach gemerkt).</summary>
        internal IReadOnlyList<string?> AllNames()
        {
            if (_allNames == null)
            {
                int count = Count;
                _allNames = new List<string?>(count);
                for (int i = 0; i < count; i++)
                    _allNames.Add(GetText(i));
            }
            return _allNames;
        }

        /// <summary>Position eines Eintrags in Listenkoordinaten.</summary>
        internal NativeMethods.POINT? GetPosition(int index)
        {
            if (!Send(NativeMethods.LVM_GETITEMPOSITION, (IntPtr)index, _buffer + PointOffset, out var ok) || ok == IntPtr.Zero)
                return null;
            var data = Read(PointOffset, 8);
            if (data == null)
                return null;
            return new NativeMethods.POINT { X = BitConverter.ToInt32(data, 0), Y = BitConverter.ToInt32(data, 4) };
        }

        /// <summary>Setzt einen Eintrag direkt in der Liste an eine Position (Listenkoordinaten).</summary>
        internal bool SetPosition(int index, NativeMethods.POINT pt)
        {
            var data = new byte[8];
            BitConverter.GetBytes(pt.X).CopyTo(data, 0);
            BitConverter.GetBytes(pt.Y).CopyTo(data, 4);
            return Write(PointOffset, data) && Send(NativeMethods.LVM_SETITEMPOSITION32, (IntPtr)index, _buffer + PointOffset, out _);
        }
    }
}
