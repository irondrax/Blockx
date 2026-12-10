using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Blockx.Services
{
    /// <summary>
    /// Dateien im Papierkorb liegen unter einem internen Namen ($R…). Den ursprünglichen Pfad
    /// verrät die zugehörige Info-Datei ($I… im selben Ordner). Damit bekommt eine Datei, die aus
    /// dem Papierkorb in einen Block gezogen wird, wieder ihren richtigen Namen.
    /// </summary>
    public static class RecycleBinEntry
    {
        private static readonly Regex InternalName = new(@"^\$R[0-9A-Z]{6}(\..*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly char[] Separators = { '\\', '/' };

        private static string Trim(string path) => path.TrimEnd(Separators);

        private static string NameOf(string path)
        {
            var trimmed = Trim(path);
            return trimmed.Substring(trimmed.LastIndexOfAny(Separators) + 1);
        }

        private static string ParentOf(string path)
        {
            var trimmed = Trim(path);
            int cut = trimmed.LastIndexOfAny(Separators);
            return cut < 0 ? "" : trimmed.Substring(0, cut);
        }

        /// <summary>Sieht der Dateiname wie ein interner Papierkorb-Name aus ($R + 6 Zeichen + Endung)?</summary>
        public static bool HasInternalName(string path) => InternalName.IsMatch(NameOf(path));

        /// <summary>Liegt der Pfad direkt im Papierkorb (nicht in einem gelöschten Ordner)?</summary>
        public static bool IsRecycledItem(string path) =>
            HasInternalName(path) && string.Equals(NameOf(ParentOf(ParentOf(path))), "$Recycle.Bin", StringComparison.OrdinalIgnoreCase);

        /// <summary>Pfad der Info-Datei zu einem $R…-Eintrag.</summary>
        public static string InfoPath(string recycledPath)
        {
            var trimmed = Trim(recycledPath);
            int cut = trimmed.LastIndexOfAny(Separators);
            return trimmed.Substring(0, cut + 1) + "$I" + trimmed.Substring(cut + 3);
        }

        /// <summary>
        /// Ursprünglicher Pfad aus dem Inhalt einer $I-Datei. Version 1 (Vista–8.1): Pfad fest mit 260 Zeichen
        /// ab Byte 24; Version 2 (Windows 10/11): Länge in Zeichen ab Byte 24, Pfad ab Byte 28.
        /// </summary>
        public static string? ParseOriginalPath(byte[] data)
        {
            if (data == null || data.Length < 28)
                return null;
            long version = BitConverter.ToInt64(data, 0);
            int start, chars;
            if (version == 1)
            {
                start = 24;
                chars = Math.Min(260, (data.Length - start) / 2);
            }
            else if (version == 2)
            {
                start = 28;
                chars = BitConverter.ToInt32(data, 24);
                if (chars <= 0 || chars > 32767 || start + chars * 2 > data.Length)
                    return null;
            }
            else
            {
                return null;
            }
            var text = Encoding.Unicode.GetString(data, start, chars * 2);
            int end = text.IndexOf('\0');
            if (end >= 0)
                text = text.Substring(0, end);
            return text.Length > 0 ? text : null;
        }

        /// <summary>Ursprünglicher Dateiname eines Papierkorb-Eintrags, oder null.</summary>
        public static string? OriginalName(string recycledPath)
        {
            try
            {
                var info = InfoPath(recycledPath);
                if (!File.Exists(info))
                    return null;
                var original = ParseOriginalPath(File.ReadAllBytes(info));
                var name = original == null ? null : NameOf(original);
                return string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? null : name;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Nach dem Wiederherstellen: die Info-Datei entfernen, damit der Papierkorb sauber bleibt.</summary>
        public static void DeleteInfo(string recycledPath)
        {
            try
            {
                var info = InfoPath(recycledPath);
                if (File.Exists(info))
                    File.Delete(info);
            }
            catch
            {
                // der Papierkorb räumt verwaiste Einträge selbst auf
            }
        }
    }
}
