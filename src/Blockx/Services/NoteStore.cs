using System.IO;
using System.Linq;
using System.Text;

namespace Blockx.Services
{
    /// <summary>
    /// Text der Notiz-Widgets: je Notiz eine Textdatei. Bewusst nicht in den Einstellungen – sonst würde das
    /// Wiederherstellen eines älteren Layouts die aktuelle Notiz mit altem Text überschreiben.
    /// </summary>
    internal sealed class NoteStore
    {
        private readonly string _folder;

        public NoteStore(string folder) => _folder = folder;

        public string PathOf(string id) => Path.Combine(_folder, string.Concat(id.Where(char.IsLetterOrDigit)) + ".txt");

        /// <summary>Der gespeicherte Text (leer, wenn es noch keinen gibt). Wirft, wenn die Datei gesperrt ist.</summary>
        public string Load(string id)
        {
            var path = PathOf(id);
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "";
        }

        /// <summary>Speichert so, dass nach einem Absturz oder Stromausfall der alte oder der neue Text da ist, nie ein halber.</summary>
        public void Save(string id, string text)
        {
            Directory.CreateDirectory(_folder);
            var path = PathOf(id);
            var tmp = path + ".tmp";
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(new UTF8Encoding(false).GetBytes(text));
                stream.Flush(flushToDisk: true);
            }
            File.Move(tmp, path, overwrite: true);
        }
    }
}
