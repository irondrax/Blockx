using System;
using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>Regeln für „Ausschneiden“, „Kopieren“ und „Öffnen mit…“ im Menü einer Datei.</summary>
    internal static class FileClipboard
    {
        /// <summary>Zwischenablage-Format, an dem Windows Ausschneiden und Kopieren unterscheidet.</summary>
        public const string DropEffectFormat = "Preferred DropEffect";

        /// <summary>Inhalt dazu wie beim Explorer: 2 = verschieben, 5 = kopieren oder verknüpfen.</summary>
        public static byte[] DropEffect(bool cut) => new byte[] { cut ? (byte)2 : (byte)5, 0, 0, 0 };

        /// <summary>
        /// Programme und Verknüpfungen: Windows bietet „Öffnen mit“ dort nicht an. Eine Auswahl „immer damit öffnen“
        /// würde sonst für alle Verknüpfungen gelten.
        /// </summary>
        private static readonly HashSet<string> NotOpenable = new(StringComparer.OrdinalIgnoreCase)
        {
            ".lnk", ".url", ".appref-ms", ".website", ".pif", ".exe", ".com", ".scr", ".msi", ".bat", ".cmd"
        };

        public static bool CanOpenWith(string extension) => !NotOpenable.Contains(extension);
    }
}
