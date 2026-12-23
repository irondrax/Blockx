using System;
using System.IO;
using System.Linq;

namespace Blockx.Services
{
    /// <summary>
    /// Der Name, den ein Block anzeigt: Verknüpfungen immer ohne Endung (wie auf dem Desktop),
    /// alle anderen Dateien nur bei eingeschalteter Option.
    /// </summary>
    internal static class ItemName
    {
        private static readonly string[] AlwaysHidden = { ".lnk", ".url", ".pif", ".appref-ms" };

        public static string Display(string fileName, bool isDirectory, bool hideExtensions)
        {
            if (isDirectory)
                return fileName;
            string extension = Path.GetExtension(fileName);
            if (!hideExtensions && !AlwaysHidden.Contains(extension, StringComparer.OrdinalIgnoreCase))
                return fileName;
            // „.gitignore“ hat keine Endung im Sinne von Windows und bleibt ganz
            string withoutExtension = Path.GetFileNameWithoutExtension(fileName);
            return extension.Length > 1 && withoutExtension.Length > 0 ? withoutExtension : fileName;
        }
    }
}
