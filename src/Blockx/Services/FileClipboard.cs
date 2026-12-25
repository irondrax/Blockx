using System;
using System.Collections.Generic;
using System.IO;

namespace Blockx.Services
{
    /// <summary>Regeln für „Ausschneiden“, „Kopieren“ und „Öffnen mit…“ im Menü einer Datei.</summary>
    internal static class FileClipboard
    {
        /// <summary>Zwischenablage-Format, an dem Windows Ausschneiden und Kopieren unterscheidet.</summary>
        public const string DropEffectFormat = "Preferred DropEffect";

        /// <summary>Inhalt dazu wie beim Explorer: 2 = verschieben, 5 = kopieren oder verknüpfen.</summary>
        public static byte[] DropEffect(bool cut) => new byte[] { cut ? (byte)2 : (byte)5, 0, 0, 0 };

        /// <summary>Ausgeschnitten (nur „verschieben“) oder kopiert? Ohne Angabe gilt kopiert.</summary>
        public static bool IsCut(byte[]? dropEffect) =>
            dropEffect is { Length: > 0 } && (dropEffect[0] & 2) != 0 && (dropEffect[0] & 1) == 0;

        /// <summary>Freier Name für eine Kopie im selben Ordner, wie im Explorer: „Bericht - Kopie.pdf“, „Bericht - Kopie (2).pdf“ …</summary>
        public static string CopyName(string fileName, bool isDirectory, Func<string, bool> exists)
        {
            string extension = isDirectory ? "" : Path.GetExtension(fileName);
            string name = fileName.Substring(0, fileName.Length - extension.Length);
            string candidate = $"{name} - Kopie{extension}";
            for (int i = 2; exists(candidate); i++)
                candidate = $"{name} - Kopie ({i}){extension}";
            return candidate;
        }

        /// <summary>
        /// Programme und Verknüpfungen: Windows bietet „Öffnen mit“ dort nicht an. Eine Auswahl „immer damit öffnen“
        /// würde sonst für alle Verknüpfungen gelten.
        /// </summary>
        private static readonly HashSet<string> NotOpenable = new(StringComparer.OrdinalIgnoreCase)
        {
            ".lnk", ".url", ".appref-ms", ".website", ".pif", ".exe", ".com", ".scr", ".msi", ".bat", ".cmd"
        };

        public static bool CanOpenWith(string extension) => !NotOpenable.Contains(extension);

        /// <summary>Verknüpfungen kann die Windows-Schnittstelle zum Teilen nicht öffnen („Zugriff verweigert“).</summary>
        public static bool CanShare(string extension) =>
            !extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
    }
}
