using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Öffnet das Teilen-Fenster von Windows (mit „Link zu Windows“, Apps und Geräten). Dafür wird derselbe Befehl
    /// aufgerufen, den der Explorer in seinem Rechtsklick-Menü benutzt. Die offizielle Schnittstelle bräuchte eine
    /// 24 MB große Zusatzbibliothek.
    /// </summary>
    internal static class ShellShare
    {
        private const string ShareVerb = "Windows.ModernShare";
        private const uint FirstId = 1, LastId = 0x7FFF;
        private const uint GCS_VERBW = 4;
        private const int CMIC_MASK_UNICODE = 0x4000, CMIC_MASK_PTINVOKE = 0x20000000;
        private const int MaxVerbChars = 260;

        /// <summary>Das Teilen-Fenster holt die Dateien erst später ab – bis zum nächsten Teilen nicht freigeben.</summary>
        private static IContextMenu? _current;

        /// <summary>Zeigt das Teilen-Fenster (UI-Thread). Liefert null oder den Grund, warum es nicht geht.</summary>
        public static string? Show(IReadOnlyList<string> paths, IntPtr owner)
        {
            var pidls = new List<IntPtr>();
            IntPtr menu = IntPtr.Zero;
            try
            {
                foreach (var path in paths)
                {
                    int parsed = NativeMethods.SHParseDisplayName(path, IntPtr.Zero, out IntPtr pidl, 0, out _);
                    if (parsed < 0 || pidl == IntPtr.Zero)
                        return $"Datei nicht gefunden: {path}";
                    pidls.Add(pidl);
                }
                Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromIDLists((uint)pidls.Count, pidls.ToArray(), out var items));
                var handler = BHID_SFUIObject;
                var iid = typeof(IContextMenu).GUID;
                Marshal.ThrowExceptionForHR(items.BindToHandler(IntPtr.Zero, ref handler, ref iid, out var bound));
                var context = (IContextMenu)bound;

                menu = CreatePopupMenu();
                Marshal.ThrowExceptionForHR(context.QueryContextMenu(menu, 0, FirstId, LastId, 0));

                var found = new List<string>();
                int id = FindVerb(context, menu, found);
                if (id < 0)
                {
                    Log.Info($"Teilen: Windows bietet „{ShareVerb}“ nicht an. Vorhandene Befehle: {string.Join(", ", found)}");
                    return "Windows bietet das Teilen für diese Auswahl nicht an.";
                }

                NativeMethods.GetCursorPos(out var cursor);
                var invoke = new CMINVOKECOMMANDINFOEX
                {
                    cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                    fMask = CMIC_MASK_UNICODE | CMIC_MASK_PTINVOKE,
                    hwnd = owner,
                    lpVerb = (IntPtr)id,
                    lpVerbW = (IntPtr)id,
                    nShow = NativeMethods.SW_SHOWNORMAL,
                    ptInvoke = cursor
                };
                Marshal.ThrowExceptionForHR(context.InvokeCommand(ref invoke));
                _current = context;
                return null;
            }
            catch (Exception ex)
            {
                Log.Error("Teilen fehlgeschlagen", ex);
                return ex.Message;
            }
            finally
            {
                if (menu != IntPtr.Zero)
                    DestroyMenu(menu);
                foreach (var pidl in pidls)
                    NativeMethods.ILFree(pidl);
            }
        }

        /// <summary>Nummer des Teilen-Befehls im Menü (ab 0), oder -1. Alle gefundenen Namen kommen in die Liste.</summary>
        private static int FindVerb(IContextMenu context, IntPtr menu, List<string> found)
        {
            IntPtr buffer = Marshal.AllocCoTaskMem(MaxVerbChars * 2);
            try
            {
                int count = GetMenuItemCount(menu);
                for (int i = 0; i < count; i++)
                {
                    uint id = GetMenuItemID(menu, i);
                    if (id < FirstId || id > LastId)
                        continue; // Trennlinie oder Untermenü
                    Marshal.WriteInt16(buffer, 0);
                    if (context.GetCommandString((UIntPtr)(id - FirstId), GCS_VERBW, IntPtr.Zero, buffer, MaxVerbChars) < 0)
                        continue;
                    var verb = Marshal.PtrToStringUni(buffer) ?? "";
                    if (string.Equals(verb, ShareVerb, StringComparison.OrdinalIgnoreCase))
                        return (int)(id - FirstId);
                    if (verb.Length > 0)
                        found.Add(verb);
                }
                return -1;
            }
            finally
            {
                Marshal.FreeCoTaskMem(buffer);
            }
        }

        private static readonly Guid BHID_SFUIObject = new("3981e225-f559-11d3-8e3a-00c04f6837d5");

        [ComImport]
        [Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray
        {
            // nur die erste Methode wird gebraucht
            [PreserveSig]
            int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport]
        [Guid("000214e4-0000-0000-c000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IContextMenu
        {
            [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
            [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
            [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CMINVOKECOMMANDINFOEX
        {
            public int cbSize;
            public int fMask;
            public IntPtr hwnd;
            public IntPtr lpVerb;
            public IntPtr lpParameters;
            public IntPtr lpDirectory;
            public int nShow;
            public uint dwHotKey;
            public IntPtr hIcon;
            public IntPtr lpTitle;
            public IntPtr lpVerbW;
            public IntPtr lpParametersW;
            public IntPtr lpDirectoryW;
            public IntPtr lpTitleW;
            public NativeMethods.POINT ptInvoke;
        }

        [DllImport("shell32.dll")]
        private static extern int SHCreateShellItemArrayFromIDLists(uint cidl, IntPtr[] rgpidl, out IShellItemArray ppsiItemArray);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        private static extern int GetMenuItemCount(IntPtr menu);

        [DllImport("user32.dll")]
        private static extern uint GetMenuItemID(IntPtr menu, int position);
    }
}
