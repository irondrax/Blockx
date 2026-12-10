namespace Blockx.Models
{
    /// <summary>Regel: neue Desktop-Dateien eines Dateityps kommen in einen bestimmten Tab.</summary>
    public sealed class TypeRule
    {
        /// <summary>Dateityp-Gruppe (siehe <see cref="Blockx.Services.FileTypes"/>), z. B. „Bilder“ oder „Eigene“.</summary>
        public string Category { get; set; } = "";

        /// <summary>Nur bei „Eigene“: Endungen, getrennt durch Semikolon, Komma oder Leerzeichen (z. B. „.pdf; .docx“).</summary>
        public string? Extensions { get; set; }

        /// <summary>Ziel-Tab (Id von <see cref="FenceTab"/>).</summary>
        public string TabId { get; set; } = "";
    }
}
