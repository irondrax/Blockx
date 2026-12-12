using System;
using System.Globalization;

namespace Blockx.Services
{
    /// <summary>Textbausteine der Startzeile im Protokoll (ohne WPF, damit sie sich testen lassen).</summary>
    internal static class StartupFigures
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Was in „Laden: Windows/.NET“ steckt: eigene Rechenzeit und gelesene Daten bis zum Start von Blockx.</summary>
        public static string LoadDetail(TimeSpan cpu, long readBytes, long reads)
        {
            double mb = Math.Max(0, readBytes) / (1024.0 * 1024.0);
            string amount = mb >= 10 ? mb.ToString("0", Invariant) : mb.ToString("0.0", Invariant);
            return string.Format(Invariant, "davon gerechnet {0:0.0} s, gelesen {1} MB in {2} {3}",
                Math.Max(0, cpu.TotalSeconds), amount, Math.Max(0, reads), reads == 1 ? "Zugriff" : "Zugriffen");
        }

        /// <summary>
        /// Auslastung aller Kerne zwischen zwei Messungen in Prozent (0–100). <paramref name="totalDelta"/> ist
        /// Kernel- plus Benutzerzeit aller Kerne (enthält die Leerlaufzeit), <paramref name="idleDelta"/> die Leerlaufzeit.
        /// </summary>
        public static int SystemLoad(long idleDelta, long totalDelta)
        {
            if (totalDelta <= 0)
                return 0;
            double busy = (double)(totalDelta - idleDelta) / totalDelta;
            return (int)Math.Round(Math.Clamp(busy, 0, 1) * 100);
        }

        /// <summary>
        /// Hinweis, ob die WPF-Systemdateien beim Start neu entpackt wurden (.NET legt sie bei der Einzeldatei-exe in
        /// %TEMP%\.net ab). Leer, wenn sie neben der exe liegen.
        /// </summary>
        public static string ExtractionNote(DateTime fileCreated, DateTime processStart, bool besideExe)
        {
            if (besideExe)
                return "";
            // etwas Spielraum: Dateisystemzeiten sind nicht ganz genau
            return fileCreated >= processStart.AddSeconds(-2)
                ? "WPF-Dateien neu entpackt"
                : string.Format(Invariant, "WPF-Dateien aus dem Zwischenspeicher (entpackt am {0:dd.MM. HH:mm})", fileCreated);
        }
    }
}
