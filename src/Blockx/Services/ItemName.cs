using System.IO;

namespace Blockx.Services
{
    /// <summary>Der Name, den ein Block anzeigt: bei eingeschalteter Option ohne Dateiendung.</summary>
    internal static class ItemName
    {
        public static string Display(string fileName, bool isDirectory, bool hideExtensions)
        {
            if (isDirectory || !hideExtensions)
                return fileName;
            // „.gitignore“ hat keine Endung im Sinne von Windows und bleibt ganz
            string extension = Path.GetExtension(fileName);
            string withoutExtension = Path.GetFileNameWithoutExtension(fileName);
            return extension.Length > 1 && withoutExtension.Length > 0 ? withoutExtension : fileName;
        }
    }
}
