using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Blockx.Models;
using Blockx.Native;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>Eine Datei oder ein Ordner, der in einem Block angezeigt wird.</summary>
    public sealed class BlockItem : INotifyPropertyChanged
    {
        /// <summary>Dateiendungen in den Blöcken ausblenden (Einstellung).</summary>
        public static bool HideFileExtensions { get; set; }

        private static readonly Dictionary<string, string> TypeNames = new(StringComparer.OrdinalIgnoreCase);

        private ImageSource? _icon;
        private bool _isCut;

        private BlockItem(string path, string fileName, bool isDirectory, long size, DateTime modified, DateTime created = default)
        {
            Path = path;
            FileName = fileName;
            IsDirectory = isDirectory;
            Size = size;
            Modified = modified;
            Created = created;
            Extension = isDirectory ? "" : System.IO.Path.GetExtension(fileName).ToLowerInvariant();
            DisplayName = ItemName.Display(fileName, isDirectory, HideFileExtensions);
            _isCut = ClipboardFiles.IsCut(path);
        }

        public string Path { get; }
        public string FileName { get; }
        public string DisplayName { get; }
        public bool IsDirectory { get; }
        public long Size { get; }
        public DateTime Modified { get; }
        /// <summary>Erstellungsdatum (bei Systemsymbolen leer).</summary>
        public DateTime Created { get; }
        public string Extension { get; }

        /// <summary>Systemsymbol des Desktops (Papierkorb, Dieser PC …) – keine Datei.</summary>
        public bool IsVirtual { get; private init; }

        /// <summary>Dateityp wie im Explorer, z. B. „Textdokument“ (für die Detailansicht).</summary>
        public string TypeName => IsVirtual ? "Systemordner" : IsDirectory ? "Dateiordner" : GetTypeName(Extension);

        public string SizeText => IsDirectory ? "" : FormatSize(Size);

        public string ModifiedText => IsVirtual ? "" : Modified.ToString("g");

        public string CreatedText => IsVirtual || Created == default ? "" : Created.ToString("g");

        /// <summary>Endung ohne Punkt, z. B. „PDF“ (bei Ordnern leer).</summary>
        public string ExtensionText => Extension.Length > 1 ? Extension.TrimStart('.').ToUpperInvariant() : "";

        public string ToolTip =>
            IsVirtual
                ? FileName
                : IsDirectory
                ? $"{FileName}\nOrdner\nGeändert: {Modified:g}"
                : $"{FileName}\nGröße: {FormatSize(Size)}\nGeändert: {Modified:g}";

        public ImageSource? Icon
        {
            get => _icon;
            set
            {
                if (!ReferenceEquals(_icon, value))
                {
                    _icon = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>Ausgeschnitten und noch nicht eingefügt: Das Symbol ist blass wie im Explorer.</summary>
        public bool IsCut
        {
            get => _isCut;
            set
            {
                if (_isCut != value)
                {
                    _isCut = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Systemsymbol des Desktops. Als Änderungszeit dient eine Zustandsmarke: beim Papierkorb leer/voll,
        /// damit Symbol und Liste neu geladen werden, sobald er gefüllt oder geleert wird.
        /// </summary>
        public static BlockItem FromShellItem(string path)
        {
            var stamp = ShellItems.IsRecycleBin(path) && ShellItems.RecycleBinIsEmpty() == false
                ? new DateTime(2)
                : new DateTime(1);
            return new BlockItem(path, ShellItems.DisplayName(path), isDirectory: true, 0, stamp) { IsVirtual = true };
        }

        public static BlockItem From(FileSystemInfo info)
        {
            bool isDir = info is DirectoryInfo;
            long size = info is FileInfo fi ? fi.Length : 0;
            return new BlockItem(info.FullName, info.Name, isDir, size, info.LastWriteTime, info.CreationTime);
        }

        /// <summary>Zeigen beide Listen dieselben Einträge in derselben Reihenfolge und mit denselben Angaben?</summary>
        public static bool SameContent(IReadOnlyList<BlockItem> current, IReadOnlyList<BlockItem> next)
        {
            if (current.Count != next.Count)
                return false;
            for (int i = 0; i < current.Count; i++)
            {
                BlockItem a = current[i], b = next[i];
                if (!string.Equals(a.Path, b.Path, StringComparison.Ordinal)
                    || !string.Equals(a.DisplayName, b.DisplayName, StringComparison.Ordinal)
                    || a.IsDirectory != b.IsDirectory
                    || a.Size != b.Size
                    || a.Modified != b.Modified)
                    return false;
            }
            return true;
        }

        /// <summary>Sortiert wie der Explorer: Ordner zuerst, dann nach gewähltem Kriterium.</summary>
        public static List<BlockItem> Sort(IEnumerable<BlockItem> items, SortMode mode, bool descending)
        {
            var list = items.ToList();
            list.Sort((a, b) =>
            {
                if (a.IsDirectory != b.IsDirectory)
                    return a.IsDirectory ? -1 : 1;

                int result = mode switch
                {
                    SortMode.Type => string.Compare(a.Extension, b.Extension, StringComparison.OrdinalIgnoreCase),
                    SortMode.Date => a.Modified.CompareTo(b.Modified),
                    SortMode.Size => a.Size.CompareTo(b.Size),
                    SortMode.Created => a.Created.CompareTo(b.Created),
                    SortMode.Extension => string.Compare(a.Extension, b.Extension, StringComparison.OrdinalIgnoreCase),
                    _ => 0
                };
                if (result == 0)
                    result = CompareNames(a.DisplayName, b.DisplayName);
                return descending ? -result : result;
            });
            return list;
        }

        /// <summary>„Natürliche“ Sortierung wie im Explorer (Datei2 vor Datei10).</summary>
        private static int CompareNames(string a, string b)
        {
            try
            {
                return NativeMethods.StrCmpLogicalW(a, b);
            }
            catch
            {
                return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
            }
        }

        /// <summary>Name eines Dateityps wie im Explorer, z. B. „Textdokument“ für „.txt“.</summary>
        internal static string GetTypeName(string extension)
        {
            if (TypeNames.TryGetValue(extension, out var cached))
                return cached;

            string name = "";
            try
            {
                // Nur über die Endung – greift nicht auf die Datei selbst zu
                var info = new NativeMethods.SHFILEINFO();
                var probe = "datei" + extension;
                if (NativeMethods.SHGetFileInfo(probe, NativeMethods.FILE_ATTRIBUTE_NORMAL, ref info,
                        (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
                        NativeMethods.SHGFI_TYPENAME | NativeMethods.SHGFI_USEFILEATTRIBUTES) != IntPtr.Zero)
                    name = info.szTypeName ?? "";
            }
            catch
            {
                // ignorieren – Ersatzname unten
            }
            if (string.IsNullOrWhiteSpace(name))
                name = extension.Length > 1 ? $"{extension.TrimStart('.').ToUpperInvariant()}-Datei" : "Datei";

            TypeNames[extension] = name;
            return name;
        }

        private static string FormatSize(long bytes)
        {
            string[] units = { "Bytes", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return unit == 0 ? $"{bytes} Bytes" : $"{value:0.#} {units[unit]}";
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
