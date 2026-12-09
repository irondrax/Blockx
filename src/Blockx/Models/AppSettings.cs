using System.Collections.Generic;

namespace Blockx.Models
{
    public sealed class AppSettings
    {
        public List<FenceConfig> Fences { get; set; } = new();

        /// <summary>Doppelklick auf eine freie Stelle des Desktops blendet alle Blöcke aus/ein.</summary>
        public bool HideOnDesktopDoubleClick { get; set; } = true;

        /// <summary>
        /// Merkt sich, dass Blockx die Desktop-Symbole versteckt hat – damit sie nach einem
        /// Absturz beim nächsten Start wieder eingeblendet werden.
        /// </summary>
        public bool DesktopIconsHiddenByBlockx { get; set; }
    }
}
