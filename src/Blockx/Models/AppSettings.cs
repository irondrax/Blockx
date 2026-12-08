using System;
using System.Collections.Generic;
using System.IO;

namespace Blockx.Models
{
    public sealed class AppSettings
    {
        public List<FenceConfig> Fences { get; set; } = new();

        /// <summary>Hauptordner, unter dem für jeden Block ein Unterordner angelegt wird.</summary>
        public string FencesRoot { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Blockx");

        /// <summary>Doppelklick auf eine freie Stelle des Desktops blendet alle Blöcke aus/ein.</summary>
        public bool HideOnDesktopDoubleClick { get; set; } = true;

        /// <summary>Beim Ausblenden auch die normalen Desktop-Symbole verstecken.</summary>
        public bool HideDesktopIconsToo { get; set; } = true;

        /// <summary>
        /// Merkt sich, dass Blockx die Desktop-Symbole versteckt hat – damit sie nach einem
        /// Absturz beim nächsten Start wieder eingeblendet werden.
        /// </summary>
        public bool DesktopIconsHiddenByBlockx { get; set; }
    }
}
