using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Blockx.Native;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>
    /// Systemsymbole des Desktops (Papierkorb, Dieser PC, Netzwerk …). Sie sind keine Dateien,
    /// sondern Shell-Objekte; Blockx merkt sie sich mit ihrem Shell-Namen, z. B.
    /// „::{645FF040-5081-101B-9F08-00AA002F954E}“ für den Papierkorb.
    /// </summary>
    internal static class ShellItems
    {
        public const string RecycleBin = "::{645FF040-5081-101B-9F08-00AA002F954E}";

        /// <summary>Format, in dem Windows beim Ziehen Shell-Objekte übergibt (auch solche ohne Dateipfad).</summary>
        public const string ShellIdListFormat = "Shell IDList Array";

        private const string ThisPc = "{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
        private const string UserFiles = "{59031A47-3F72-44A7-89C5-5595FE6B30EE}";
        private const string Network = "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";
        private const string ControlPanel = "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}";
        private const string ControlPanelCategory = "{26EE0668-A00A-44D7-9371-BEB064C98683}";
        private const string ControlPanelAll = "{21EC2020-3AEA-1069-A2DD-08002B30309D}";

        private static readonly Regex DesktopChildName = new(@"^::\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\}$", RegexOptions.Compiled);
        private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsVirtual(string path) => path.StartsWith("::{", StringComparison.Ordinal);

        public static bool IsRecycleBin(string path) => string.Equals(path, RecycleBin, StringComparison.OrdinalIgnoreCase);

        /// <summary>Ein Systemsymbol, das direkt auf dem Desktop liegen kann („::{GUID}“)?</summary>
        public static bool IsDesktopChildName(string name) => DesktopChildName.IsMatch(name);

        /// <summary>
        /// Zeigt Windows das Systemsymbol auf dem Desktop an (Einstellungen → Desktopsymbole)?
        /// Bewusst ohne die Desktop-Ansicht abzufragen – die ist z. B. kurz nach der Anmeldung noch leer.
        /// </summary>
        public static bool IsShownOnDesktop(string path)
        {
            if (!IsVirtual(path))
                return false;
            string guid = path.Substring(2).ToUpperInvariant();
            string key = guid is ControlPanelCategory or ControlPanelAll ? ControlPanel : guid;
            try
            {
                using var hidden = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel");
                if (hidden?.GetValue(key) is int value)
                    return value == 0;
            }
            catch
            {
                // Registry nicht lesbar -> Standard unten
            }
            // Standard von Windows: nur der Papierkorb ist sichtbar
            return key is not (ThisPc or UserFiles or Network or ControlPanel);
        }

        /// <summary>
        /// Womit Blockx ein Desktop-Symbol bezeichnet: der Dateipfad, bei Systemsymbolen (Papierkorb, Dieser PC …)
        /// der Shell-Name. null = keins von beiden.
        /// </summary>
        public static string? KeyOf(IntPtr pidl)
        {
            if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                && !string.IsNullOrEmpty(path))
                return path;
            return NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                   && IsVirtual(name) ? name : null;
        }

        /// <summary>Name, wie ihn der Desktop zeigt (z. B. „Papierkorb“).</summary>
        public static string DisplayName(string path)
        {
            if (Names.TryGetValue(path, out var cached))
                return cached;
            string name = IsRecycleBin(path) ? "Papierkorb" : "Systemordner";
            IntPtr pidl = IntPtr.Zero;
            try
            {
                if (NativeMethods.SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out _) >= 0 && pidl != IntPtr.Zero
                    && NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SIGDN_NORMALDISPLAY, out string shown) >= 0
                    && !string.IsNullOrWhiteSpace(shown))
                    name = shown;
            }
            catch (Exception ex)
            {
                Log.Error($"Name des Systemsymbols nicht lesbar: {path}", ex);
            }
            finally
            {
                if (pidl != IntPtr.Zero)
                    NativeMethods.ILFree(pidl);
            }
            return Names[path] = name;
        }

        /// <summary>Ist der Papierkorb leer? null, wenn Windows es nicht verrät.</summary>
        public static bool? RecycleBinIsEmpty()
        {
            try
            {
                var info = new NativeMethods.SHQUERYRBINFO { cbSize = Marshal.SizeOf<NativeMethods.SHQUERYRBINFO>() };
                if (NativeMethods.SHQueryRecycleBin(null, ref info) < 0)
                    return null;
                return info.i64NumItems == 0;
            }
            catch
            {
                return null;
            }
        }

        public static void EmptyRecycleBin(IntPtr owner)
        {
            try
            {
                // Windows fragt selbst nach und zeigt den Fortschritt
                NativeMethods.SHEmptyRecycleBin(owner, null, 0);
            }
            catch (Exception ex)
            {
                Log.Error("Papierkorb konnte nicht geleert werden", ex);
            }
        }

        /// <summary>Öffnet das Systemsymbol (verb = null) oder zeigt seine Eigenschaften (verb = „properties“).</summary>
        public static bool Invoke(string path, string? verb, IntPtr owner)
        {
            IntPtr pidl = IntPtr.Zero;
            try
            {
                if (NativeMethods.SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out _) < 0 || pidl == IntPtr.Zero)
                    return false;
                var info = new NativeMethods.SHELLEXECUTEINFO
                {
                    cbSize = Marshal.SizeOf<NativeMethods.SHELLEXECUTEINFO>(),
                    fMask = verb == null ? NativeMethods.SEE_MASK_IDLIST : NativeMethods.SEE_MASK_INVOKEIDLIST,
                    hwnd = owner,
                    lpVerb = verb,
                    lpIDList = pidl,
                    nShow = NativeMethods.SW_SHOWNORMAL
                };
                return NativeMethods.ShellExecuteEx(ref info);
            }
            catch (Exception ex)
            {
                Log.Error($"Systemsymbol konnte nicht geöffnet werden: {path}", ex);
                return false;
            }
            finally
            {
                if (pidl != IntPtr.Zero)
                    NativeMethods.ILFree(pidl);
            }
        }

        // ------------------------------------------------------------------
        //  Gezogene Shell-Objekte („Shell IDList Array“) lesen
        // ------------------------------------------------------------------

        /// <summary>
        /// Pfade der gezogenen Elemente: Dateien mit ihrem Pfad, Systemsymbole des Desktops mit ihrem
        /// Shell-Namen. null, wenn kein „Shell IDList Array“ dabei ist.
        /// </summary>
        public static List<string>? PathsFromShellIdList(System.Windows.IDataObject data)
        {
            if (!data.GetDataPresent(ShellIdListFormat) || data.GetData(ShellIdListFormat) is not MemoryStream stream)
                return null;
            var bytes = stream.ToArray();
            if (Cida.Parse(bytes) is not var (parent, children))
                return null;

            var paths = new List<string>();
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                IntPtr start = handle.AddrOfPinnedObject();
                foreach (var child in children)
                {
                    IntPtr full = NativeMethods.ILCombine(start + parent, start + child);
                    if (full == IntPtr.Zero)
                        continue;
                    try
                    {
                        if (NativeMethods.SHGetNameFromIDList(full, NativeMethods.SIGDN_FILESYSPATH, out string path) >= 0
                            && !string.IsNullOrEmpty(path))
                            paths.Add(path);
                        else if (NativeMethods.SHGetNameFromIDList(full, NativeMethods.SIGDN_DESKTOPABSOLUTEPARSING, out string name) >= 0
                                 && IsDesktopChildName(name))
                            paths.Add(name);
                    }
                    finally
                    {
                        NativeMethods.ILFree(full);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Gezogene Elemente konnten nicht gelesen werden", ex);
            }
            finally
            {
                handle.Free();
            }
            return paths;
        }
    }
}
