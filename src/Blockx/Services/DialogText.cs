using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>Aufbau der Blockx-Dialoge (ohne WPF, damit es sich testen lässt).</summary>
    internal static class DialogText
    {
        /// <summary>Ergebnis wie MessageBoxResult (gleiche Zahlen).</summary>
        public const int None = 0, Ok = 1, Cancel = 2, Yes = 6, No = 7;

        /// <summary>Knopf-Kombination wie MessageBoxButton (gleiche Zahlen).</summary>
        public const int OkOnly = 0, OkCancel = 1, YesNoCancel = 3, YesNo = 4;

        /// <summary>
        /// Teilt eine Meldung in Überschrift und Text: Der erste Absatz (bis zur Leerzeile, sonst bis zum ersten
        /// Zeilenumbruch) wird zur Überschrift, wenn er kurz ist. Sonst gibt es keine Überschrift.
        /// </summary>
        public static (string? Heading, string Body) Split(string text)
        {
            text = text.Replace("\r\n", "\n").Trim();
            int cut = text.IndexOf("\n\n", System.StringComparison.Ordinal);
            int skip = 2;
            if (cut < 0)
            {
                cut = text.IndexOf('\n');
                skip = 1;
            }
            if (cut <= 0 || cut > 120)
                return (null, text);
            return (text[..cut].Trim(), text[(cut + skip)..].Trim());
        }

        /// <summary>
        /// Die Knöpfe von links nach rechts mit Ergebnis. Der Standardknopf (Enter, Akzentfarbe) ist
        /// <paramref name="defaultResult"/>, sonst der erste; Esc wählt Abbrechen, sonst Nein, sonst OK.
        /// </summary>
        public static List<(string Label, int Result, bool IsDefault, bool IsCancel)> Buttons(
            int buttons, int defaultResult = None, string? yesText = null, string? noText = null)
        {
            var list = new List<(string Label, int Result)>();
            switch (buttons)
            {
                case OkCancel:
                    list.Add((yesText ?? "OK", Ok));
                    list.Add(("Abbrechen", Cancel));
                    break;
                case YesNoCancel:
                    list.Add((yesText ?? "Ja", Yes));
                    list.Add((noText ?? "Nein", No));
                    list.Add(("Abbrechen", Cancel));
                    break;
                case YesNo:
                    list.Add((yesText ?? "Ja", Yes));
                    list.Add((noText ?? "Nein", No));
                    break;
                default:
                    list.Add((yesText ?? "OK", Ok));
                    break;
            }

            int def = list.Exists(b => b.Result == defaultResult) ? defaultResult : list[0].Result;
            int cancel = CancelResult(buttons);
            var result = new List<(string, int, bool, bool)>();
            foreach (var (label, value) in list)
                result.Add((label, value, value == def, value == cancel));
            return result;
        }

        /// <summary>Ergebnis bei Esc oder Schließen des Fensters.</summary>
        public static int CancelResult(int buttons) => buttons switch
        {
            OkCancel or YesNoCancel => Cancel,
            YesNo => No,
            _ => Ok
        };
    }
}
