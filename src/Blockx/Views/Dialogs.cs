using System;
using System.Linq;
using System.Windows;
using Blockx.Services;

namespace Blockx.Views
{
    /// <summary>
    /// Meldungen und Rückfragen im Blockx-Stil – Ersatz für MessageBox.Show mit denselben Parametern und Ergebnissen.
    /// Optional mit eigenen Knopftexten (statt „Ja“/„Nein“ bzw. „OK“).
    /// </summary>
    public static class Dialogs
    {
        /// <summary>Warnung mit „OK“.</summary>
        public static void Warn(string text, Window? owner = null) =>
            Show(owner, text, "Blockx", MessageBoxButton.OK, MessageBoxImage.Warning);

        /// <summary>Hinweis mit „OK“.</summary>
        public static void Info(string text, Window? owner = null) =>
            Show(owner, text, "Blockx", MessageBoxButton.OK, MessageBoxImage.Information);

        public static MessageBoxResult Show(Window? owner, string text, string caption, MessageBoxButton buttons,
            MessageBoxImage image, MessageBoxResult defaultResult = MessageBoxResult.None,
            string? yesText = null, string? noText = null)
        {
            try
            {
                var dialog = new MessageDialog(text, caption, buttons, image, defaultResult, yesText, noText);
                if (owner != null && owner.IsVisible)
                {
                    dialog.Owner = owner;
                    dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    dialog.ShowInTaskbar = false;
                }
                else
                {
                    // Ohne eigenes Fenster (Tray, Blöcke): nicht hinter anderen Programmen verschwinden
                    dialog.Topmost = true;
                }
                return dialog.ShowAndWait();
            }
            catch (Exception ex)
            {
                // Notfalls die Windows-Meldung – eine Rückfrage darf nie verloren gehen
                Log.Error("Dialog konnte nicht angezeigt werden", ex);
                return owner != null
                    ? MessageBox.Show(owner, text, caption, buttons, image, defaultResult)
                    : MessageBox.Show(text, caption, buttons, image, defaultResult);
            }
        }
    }
}
