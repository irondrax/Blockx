using System.Collections.Generic;

namespace Blockx.Models
{
    /// <summary>Was beim Beenden mit den Desktop-Symbolen passiert, die hinter Blöcken liegen.</summary>
    public enum ArrangeOnExit
    {
        Ask,
        Always,
        Never
    }

    public sealed class AppSettings
    {
        public List<FenceConfig> Fences { get; set; } = new();

        /// <summary>Aussehen aller Blöcke. null = noch nicht gesetzt (ältere Version).</summary>
        public FenceAppearance? Appearance { get; set; }

        public ArrangeOnExit ArrangeIconsOnExit { get; set; } = ArrangeOnExit.Ask;

        /// <summary>Doppelklick auf eine freie Stelle des Desktops blendet alle Blöcke aus/ein.</summary>
        public bool HideOnDesktopDoubleClick { get; set; } = true;

        /// <summary>
        /// Merkt sich, dass Blockx die Desktop-Symbole versteckt hat – damit sie nach einem
        /// Absturz beim nächsten Start wieder eingeblendet werden.
        /// </summary>
        public bool DesktopIconsHiddenByBlockx { get; set; }
    }
}
