using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Blockx.Services
{
    /// <summary>
    /// Dateien in der Zwischenablage, im selben Format wie beim Explorer. Merkt sich außerdem, was in Blockx
    /// ausgeschnitten wurde: Diese Symbole sind blass, bis eingefügt oder etwas anderes kopiert wird.
    /// </summary>
    internal static class ClipboardFiles
    {
        private static readonly HashSet<string> CutPaths = new(StringComparer.OrdinalIgnoreCase);
        private static HwndSource? _listener;
        private static uint _ownSequence;

        /// <summary>Welche Dateien als ausgeschnitten gelten, hat sich geändert (UI-Thread).</summary>
        public static event Action? CutChanged;

        public static bool AnyCut => CutPaths.Count > 0;

        public static bool IsCut(string path) => CutPaths.Contains(path);

        /// <summary>Legt Dateien in die Zwischenablage. Wirft, wenn ein anderes Programm sie gerade blockiert.</summary>
        public static void Put(string[] paths, bool cut)
        {
            var data = new DataObject();
            data.SetData(DataFormats.FileDrop, paths);
            data.SetData(FileClipboard.DropEffectFormat, new MemoryStream(FileClipboard.DropEffect(cut)));
            Clipboard.SetDataObject(data, copy: true); // bleibt auch nach dem Beenden von Blockx erhalten
            _ownSequence = GetClipboardSequenceNumber();
            if (cut)
                Listen();
            SetCut(cut ? paths : Array.Empty<string>());
        }

        /// <summary>Liegen Dateien in der Zwischenablage? Im Zweifel ja, dann meldet sich das Einfügen selbst.</summary>
        public static bool HasFiles()
        {
            try
            {
                return Clipboard.ContainsFileDropList();
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>Dateien in der Zwischenablage (leer, wenn etwas anderes darin liegt).</summary>
        public static string[] Read(out bool cut, out uint sequence)
        {
            cut = false;
            sequence = GetClipboardSequenceNumber();
            var data = Clipboard.GetDataObject();
            if (data == null || !data.GetDataPresent(DataFormats.FileDrop)
                || data.GetData(DataFormats.FileDrop) is not string[] files)
                return Array.Empty<string>();
            if (data.GetDataPresent(FileClipboard.DropEffectFormat)
                && data.GetData(FileClipboard.DropEffectFormat) is MemoryStream effect)
                cut = FileClipboard.IsCut(effect.ToArray());
            return files;
        }

        /// <summary>Leert die Zwischenablage – aber nur, wenn seit <paramref name="sequence"/> nichts Neues hineinkam.</summary>
        public static void Clear(uint sequence)
        {
            if (GetClipboardSequenceNumber() != sequence)
                return;
            try
            {
                Clipboard.Clear();
            }
            catch (Exception ex)
            {
                Log.Error("Zwischenablage konnte nicht geleert werden", ex);
            }
            SetCut(Array.Empty<string>());
        }

        /// <summary>Esc: Ausschneiden zurücknehmen.</summary>
        public static void CancelCut()
        {
            Clear(_ownSequence);
            SetCut(Array.Empty<string>());
        }

        private static void SetCut(IReadOnlyCollection<string> paths)
        {
            if (paths.Count == 0 && CutPaths.Count == 0)
                return;
            CutPaths.Clear();
            CutPaths.UnionWith(paths);
            CutChanged?.Invoke();
        }

        /// <summary>Ab dem ersten Ausschneiden: Windows meldet jede Änderung der Zwischenablage.</summary>
        private static void Listen()
        {
            if (_listener != null)
                return;
            var source = new HwndSource(new HwndSourceParameters("Blockx Zwischenablage") { ParentWindow = new IntPtr(-3) }); // HWND_MESSAGE
            source.AddHook(WndProc);
            if (!AddClipboardFormatListener(source.Handle))
                Log.Error($"Zwischenablage kann nicht beobachtet werden (Fehler {Marshal.GetLastWin32Error()})");
            _listener = source;
        }

        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_CLIPBOARDUPDATE && GetClipboardSequenceNumber() != _ownSequence)
                SetCut(Array.Empty<string>());
            return IntPtr.Zero;
        }

        private const int WM_CLIPBOARDUPDATE = 0x031D;

        [DllImport("user32.dll")]
        private static extern uint GetClipboardSequenceNumber();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AddClipboardFormatListener(IntPtr hwnd);
    }
}
