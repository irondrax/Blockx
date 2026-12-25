using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

namespace Blockx.Services
{
    /// <summary>
    /// Datei-Operationen über die Windows-Shell. Dadurch erscheinen die gewohnten
    /// Windows-Dialoge (Fortschritt, „Datei ersetzen?“, Papierkorb).
    /// </summary>
    public static class FileOps
    {
        /// <summary>
        /// Name, den ein Eintrag im Zielordner bekommt. Aus dem Papierkorb gezogene Dateien heißen intern
        /// $R…; sie bekommen ihren ursprünglichen Namen zurück.
        /// </summary>
        public static string TargetName(string source)
        {
            var trimmed = source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (RecycleBinEntry.IsRecycledItem(trimmed) && RecycleBinEntry.OriginalName(trimmed) is { } original)
                return original;
            return Path.GetFileName(trimmed);
        }

        /// <summary>Verschiebt (oder kopiert) Dateien/Ordner in den Zielordner.</summary>
        /// <returns>
        /// Die Zielpfade, die wirklich übertragen wurden – nicht die, bei denen der Nutzer „nicht ersetzen“
        /// gewählt hat (dort liegt weiterhin die alte, gleichnamige Datei).
        /// </returns>
        /// <param name="duplicate">Beim Kopieren in denselben Ordner eine Datei „… - Kopie“ anlegen (Einfügen).</param>
        public static List<string> TransferInto(IEnumerable<string> sources, string targetFolder, bool copy, bool duplicate = false)
        {
            Directory.CreateDirectory(targetFolder);
            var done = new List<string>();

            foreach (var raw in sources)
            {
                var source = raw.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.IsNullOrEmpty(source))
                    continue;

                // nichts tun, wenn die Datei schon in diesem Ordner liegt
                bool sameFolder = IsSamePath(Path.GetDirectoryName(source), targetFolder);
                if (sameFolder && !(copy && duplicate))
                    continue;

                // einen Ordner nicht in sich selbst verschieben
                if (Directory.Exists(source) && IsSubPathOf(targetFolder, source))
                    continue;

                bool fromRecycleBin = RecycleBinEntry.IsRecycledItem(source);
                var name = TargetName(source);
                if (sameFolder)
                    name = FileClipboard.CopyName(name, Directory.Exists(source), n => Path.Exists(Path.Combine(targetFolder, n)));
                var destination = Path.Combine(targetFolder, name);
                bool existedBefore = File.Exists(destination) || Directory.Exists(destination);
                var sourceStamp = Stamp(source);
                try
                {
                    if (Directory.Exists(source))
                    {
                        if (copy)
                            FileSystem.CopyDirectory(source, destination, UIOption.AllDialogs, UICancelOption.ThrowException);
                        else
                            FileSystem.MoveDirectory(source, destination, UIOption.AllDialogs, UICancelOption.ThrowException);
                    }
                    else if (File.Exists(source))
                    {
                        if (copy)
                            FileSystem.CopyFile(source, destination, UIOption.AllDialogs, UICancelOption.ThrowException);
                        else
                            FileSystem.MoveFile(source, destination, UIOption.AllDialogs, UICancelOption.ThrowException);
                    }
                    else
                    {
                        continue;
                    }
                    // wiederhergestellt: Eintrag im Papierkorb vollständig entfernen
                    if (fromRecycleBin && !copy && !File.Exists(source) && !Directory.Exists(source))
                        RecycleBinEntry.DeleteInfo(source);
                    if (WasTransferred(source, destination, copy, existedBefore, sourceStamp))
                        done.Add(destination);
                }
                catch (OperationCanceledException)
                {
                    break; // Nutzer hat abgebrochen
                }
                catch (Exception ex)
                {
                    Log.Error($"Übertragen fehlgeschlagen: {source} -> {destination}", ex);
                }
            }
            return done;
        }

        /// <summary>Größe und Änderungszeit einer Datei (null bei Ordnern oder wenn sie fehlt).</summary>
        internal static (long Length, DateTime Modified)? Stamp(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists ? (info.Length, info.LastWriteTimeUtc) : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Liegt nach dem Übertragen wirklich die Quelle am Ziel? Gab es dort vorher schon etwas Gleichnamiges,
        /// hat der Nutzer vielleicht „nicht ersetzen“ gewählt: Verschoben ist dann die Quelle noch da, kopiert
        /// unterscheiden sich Größe oder Änderungszeit (Kopieren übernimmt beides).
        /// </summary>
        internal static bool WasTransferred(string source, string destination, bool copy, bool existedBefore,
            (long Length, DateTime Modified)? sourceStamp)
        {
            if (!File.Exists(destination) && !Directory.Exists(destination))
                return false;
            if (!existedBefore)
                return true;
            if (!copy)
                return !File.Exists(source) && !Directory.Exists(source);
            // kopiert: Ordner lassen sich nicht sicher vergleichen -> als übertragen werten (Windows hat zusammengeführt)
            return sourceStamp == null || Stamp(destination) == sourceStamp;
        }

        /// <summary>Verschiebt Dateien/Ordner in den Papierkorb.</summary>
        public static void Recycle(IEnumerable<string> paths)
        {
            foreach (var path in paths)
            {
                try
                {
                    if (Directory.Exists(path))
                        FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    else if (File.Exists(path))
                        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log.Error($"Löschen fehlgeschlagen: {path}", ex);
                }
            }
        }

        /// <summary>Benennt eine Datei oder einen Ordner um (nur der Name, nicht der Pfad).</summary>
        public static void Rename(string path, string newName)
        {
            if (Directory.Exists(path))
                FileSystem.RenameDirectory(path, newName);
            else
                FileSystem.RenameFile(path, newName);
        }

        public static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
            return string.IsNullOrWhiteSpace(cleaned) ? "Block" : cleaned;
        }

        public static bool IsSamePath(string? a, string? b)
        {
            if (a == null || b == null)
                return false;
            return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSubPathOf(string path, string parent)
        {
            var p = Normalize(path) + Path.DirectorySeparatorChar;
            var root = Normalize(parent) + Path.DirectorySeparatorChar;
            return p.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalize(string path)
        {
            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }
    }
}
