using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace Blockx.Services
{
    /// <summary>Ein Eintrag im Menü „Neu“: leere Datei, fester Inhalt oder Kopie einer Vorlage.</summary>
    internal sealed record NewFileType(string Extension, byte[] Content, string? Template = null);

    /// <summary>
    /// „Neu“ im Block-Menü: dieselben Dateitypen wie im Explorer. Windows legt sie in der Registrierung unter
    /// „ShellNew“ ab und führt eine fertige Liste der Endungen – so muss nicht alles durchsucht werden.
    /// </summary>
    internal static class NewFiles
    {
        private const string ListKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew";
        private static readonly NewFileType TextFile = new(".txt", Array.Empty<byte>());

        /// <summary>Die Dateitypen dieses PCs. Ein Textdokument ist immer dabei.</summary>
        public static List<NewFileType> Types()
        {
            var result = new List<NewFileType>();
            try
            {
                using var list = Registry.CurrentUser.OpenSubKey(ListKey);
                var extensions = (list?.GetValue("Classes") as string[] ?? Array.Empty<string>())
                    .Where(c => c.StartsWith('.')).Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var extension in extensions)
                {
                    try
                    {
                        if (Find(extension) is { } type)
                            result.Add(type);
                    }
                    catch (Exception ex)
                    {
                        // z. B. fehlende Leserechte: nur diesen einen Dateityp auslassen
                        Log.Error($"Dateityp für „Neu“ konnte nicht gelesen werden: {extension}", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Dateitypen für „Neu“ konnten nicht gelesen werden", ex);
            }
            if (!result.Any(t => t.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)))
                result.Add(TextFile);
            return result;
        }

        /// <summary>Sucht „ShellNew“ wie Windows: direkt bei der Endung oder beim Programm, das sie öffnet.</summary>
        private static NewFileType? Find(string extension)
        {
            using var root = Registry.ClassesRoot.OpenSubKey(extension);
            if (root == null)
                return null;
            var places = new List<string> { "ShellNew" };
            if (root.GetValue(null) is string program && program.Length > 0)
                places.Add(program + @"\ShellNew");
            places.AddRange(root.GetSubKeyNames().Select(n => n + @"\ShellNew"));
            foreach (var place in places)
            {
                using var key = root.OpenSubKey(place);
                if (key != null && Read(extension, key) is { } type)
                    return type;
            }
            return null;
        }

        private static NewFileType? Read(string extension, RegistryKey key)
        {
            if (key.GetValue("FileName") is string file && file.Length > 0)
                return FindTemplate(file) is { } template ? new NewFileType(extension, Array.Empty<byte>(), template) : null;
            if (key.GetValue("Command") != null)
                return null; // startet einen Assistenten (z. B. für Verknüpfungen), keine Datei
            return key.GetValue("Data") switch
            {
                byte[] data => new NewFileType(extension, data),
                string text => new NewFileType(extension, Encoding.Latin1.GetBytes(text)),
                _ => key.GetValue("NullFile") != null ? new NewFileType(extension, Array.Empty<byte>()) : null
            };
        }

        private static string? FindTemplate(string file)
        {
            file = Environment.ExpandEnvironmentVariables(file);
            if (Path.IsPathRooted(file))
                return File.Exists(file) ? file : null;
            return new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.Templates),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonTemplates),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ShellNew")
                }
                .Select(folder => Path.Combine(folder, file)).FirstOrDefault(File.Exists);
        }

        /// <summary>Freier Name: „Neues Textdokument.txt“, „Neues Textdokument (2).txt“ …</summary>
        public static string FreeName(string name, string extension, Func<string, bool> exists)
        {
            string candidate = name + extension;
            for (int i = 2; exists(candidate); i++)
                candidate = $"{name} ({i}){extension}";
            return candidate;
        }

        /// <summary>
        /// Der eingegebene Name. Endet er weder auf die Endung des Dateityps noch auf eine bekannte andere,
        /// kommt die des Dateityps dazu – „Rechnung 27.12“ hat zum Beispiel keine.
        /// </summary>
        public static string WithExtension(string name, string extension, Func<string, bool> isKnown)
        {
            name = name.Trim().TrimEnd('.');
            var own = Path.GetExtension(name);
            return own.Length > 0 && (own.Equals(extension, StringComparison.OrdinalIgnoreCase) || isKnown(own)) ? name : name + extension;
        }

        /// <summary>Kennt Windows diese Dateiendung?</summary>
        public static bool IsKnownExtension(string extension)
        {
            try
            {
                using var key = Registry.ClassesRoot.OpenSubKey(extension);
                return key != null;
            }
            catch (Exception)
            {
                return true; // vorhanden, aber nicht lesbar
            }
        }

        /// <summary>Legt die Datei bzw. den Ordner an (type = null). Überschreibt nie etwas.</summary>
        public static void Create(string path, NewFileType? type)
        {
            if (File.Exists(path) || Directory.Exists(path))
                throw new IOException($"„{Path.GetFileName(path)}“ gibt es hier schon.");
            if (type == null)
            {
                Directory.CreateDirectory(path);
            }
            else if (type.Template != null)
            {
                File.Copy(type.Template, path, overwrite: false);
                File.SetAttributes(path, FileAttributes.Normal); // Vorlagen sind mitunter schreibgeschützt
                File.SetLastWriteTime(path, DateTime.Now);
            }
            else
            {
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                stream.Write(type.Content);
            }
        }
    }
}
