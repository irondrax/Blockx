using System;
using System.Collections.Generic;
using System.Linq;
using Blockx.Models;

namespace Blockx.Services
{
    /// <summary>
    /// Dateityp-Gruppen für die Regeln „neue Dateien nach Typ einsortieren“.
    /// </summary>
    public static class FileTypes
    {
        public const string Images = "Bilder";
        public const string Documents = "Dokumente";
        public const string Videos = "Videos";
        public const string Music = "Musik";
        public const string Archives = "Archive";
        public const string Programs = "Programme";
        public const string Folders = "Ordner";
        public const string Custom = "Eigene";

        /// <summary>Alle Gruppen in Anzeigereihenfolge (Schlüssel, Anzeigename).</summary>
        public static readonly IReadOnlyList<(string Key, string Name)> Categories = new[]
        {
            (Images, "Bilder"),
            (Documents, "Dokumente"),
            (Videos, "Videos"),
            (Music, "Musik"),
            (Archives, "Archive"),
            (Programs, "Programme & Verknüpfungen"),
            (Folders, "Ordner"),
            (Custom, "Eigene Endungen")
        };

        private static readonly Dictionary<string, string> ByExtension = Build(
            (Images, "jpg jpeg jfif png gif bmp webp heic heif avif tif tiff svg ico raw dng cr2 cr3 nef arw orf psd xcf"),
            (Documents, "pdf doc docx docm odt rtf txt md xls xlsx xlsm ods csv ppt pptx odp pages numbers key epub xps oxps one"),
            (Videos, "mp4 m4v mkv avi mov wmv webm mpg mpeg flv 3gp ts mts m2ts"),
            (Music, "mp3 wav flac aac m4a ogg oga opus wma aiff aif mid midi"),
            (Archives, "zip rar 7z tar gz tgz bz2 xz zst iso img cab"),
            (Programs, "exe msi msix msixbundle appx appxbundle lnk url appref-ms bat cmd ps1"));

        private static Dictionary<string, string> Build(params (string Category, string Extensions)[] groups)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (category, extensions) in groups)
                foreach (var ext in extensions.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    map["." + ext] = category;
            return map;
        }

        public static string DisplayName(string key) =>
            Categories.FirstOrDefault(c => c.Key == key).Name ?? key;

        /// <summary>Endung eines Pfads mit Punkt, klein geschrieben („“ ohne Endung). Trennt / und \ gleichermaßen.</summary>
        public static string ExtensionOf(string path)
        {
            var trimmed = path.TrimEnd('\\', '/');
            var name = trimmed.Substring(trimmed.LastIndexOfAny(new[] { '\\', '/' }) + 1);
            int dot = name.LastIndexOf('.');
            return dot <= 0 ? "" : name.Substring(dot).ToLowerInvariant();
        }

        /// <summary>Gruppe einer Datei oder eines Ordners (null = keine bekannte Gruppe).</summary>
        public static string? CategoryOf(string path, bool isDirectory)
        {
            if (isDirectory)
                return Folders;
            return ByExtension.TryGetValue(ExtensionOf(path), out var category) ? category : null;
        }

        private static readonly HashSet<string> DownloadExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".crdownload", ".part", ".partial", ".download", ".opdownload", ".!ut", ".tmp"
        };

        /// <summary>
        /// Noch laufender Download (Chrome/Edge „.crdownload“, Firefox „.part“ …): Den richtigen Typ
        /// gibt es erst nach dem Umbenennen.
        /// </summary>
        public static bool IsUnfinishedDownload(string path) => DownloadExtensions.Contains(ExtensionOf(path));

        /// <summary>„pdf; .DOCX, txt“ → {.pdf, .docx, .txt}.</summary>
        public static HashSet<string> ParseExtensions(string? text)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(text))
                return result;
            foreach (var raw in text.Split(new[] { ';', ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var ext = raw.Trim().TrimStart('*').Trim();
                if (ext.Length == 0 || ext == ".")
                    continue;
                if (!ext.StartsWith('.'))
                    ext = "." + ext;
                result.Add(ext.ToLowerInvariant());
            }
            return result;
        }

        /// <summary>
        /// Die passende Regel: eigene Endungen haben Vorrang vor den Gruppen (sie sind genauer).
        /// Ordner passen nur zur Gruppe „Ordner“.
        /// </summary>
        public static TypeRule? Match(string path, bool isDirectory, IEnumerable<TypeRule> rules)
        {
            var list = rules as IList<TypeRule> ?? rules.ToList();
            if (!isDirectory)
            {
                var ext = ExtensionOf(path);
                if (ext.Length > 0)
                {
                    foreach (var rule in list)
                        if (rule.Category == Custom && ParseExtensions(rule.Extensions).Contains(ext))
                            return rule;
                }
            }
            var category = CategoryOf(path, isDirectory);
            return category == null ? null : list.FirstOrDefault(r => r.Category == category);
        }

        /// <summary>
        /// Was „Desktop jetzt nach Regeln einsortieren“ tun würde: je Element mit passender Regel der Ziel-Tab,
        /// sofern es nicht schon dort liegt. Regeln mit ungültigem Ziel (gelöscht, Ordner-Block) zählen nicht.
        /// </summary>
        /// <param name="items">Desktop-Elemente samt dem Tab, in dem sie gerade liegen (null = lose).</param>
        public static List<(string Path, string TabId)> PlanResort(
            IEnumerable<(string Path, bool IsDirectory, string? CurrentTabId)> items,
            IReadOnlyList<TypeRule> rules,
            ISet<string> validTabIds)
        {
            var usable = rules.Where(r => validTabIds.Contains(r.TabId)).ToList();
            var plan = new List<(string Path, string TabId)>();
            if (usable.Count == 0)
                return plan;
            foreach (var (path, isDirectory, current) in items)
            {
                var rule = Match(path, isDirectory, usable);
                if (rule != null && rule.TabId != current)
                    plan.Add((path, rule.TabId));
            }
            return plan;
        }

        /// <summary>
        /// Räumt Regeln auf: ohne Ziel oder ohne Endungen fallen weg, je Gruppe gilt nur eine Regel,
        /// Reihenfolge wie in <see cref="Categories"/>, Endungen einheitlich geschrieben.
        /// </summary>
        public static List<TypeRule> Normalize(IEnumerable<TypeRule> rules)
        {
            var result = new List<TypeRule>();
            var seen = new HashSet<string>();
            foreach (var rule in rules.Reverse()) // die zuletzt gesetzte Regel je Gruppe gewinnt
            {
                if (string.IsNullOrEmpty(rule.TabId) || Categories.All(c => c.Key != rule.Category))
                    continue;
                if (rule.Category == Custom)
                {
                    var extensions = ParseExtensions(rule.Extensions);
                    if (extensions.Count == 0)
                        continue;
                    result.Add(new TypeRule { Category = Custom, Extensions = string.Join("; ", extensions.OrderBy(e => e)), TabId = rule.TabId });
                }
                else if (seen.Add(rule.Category))
                {
                    result.Add(new TypeRule { Category = rule.Category, TabId = rule.TabId });
                }
            }
            return result
                .OrderBy(r => Categories.ToList().FindIndex(c => c.Key == r.Category))
                .ThenBy(r => r.Extensions, StringComparer.Ordinal)
                .ToList();
        }
    }
}
