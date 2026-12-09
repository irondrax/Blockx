using System;
using System.Collections.Generic;

namespace Blockx.Services
{
    /// <summary>
    /// Ermittelt den Versatz zwischen den Koordinaten der Desktop-Ansicht und dem Bildschirm
    /// (Bildschirm = Ansicht + Versatz) aus gemessenen Symbolen. Bei mehreren Monitoren liegt
    /// der Nullpunkt der Desktop-Ansicht nicht immer dort, wo Windows ihn für das Fenster meldet.
    /// </summary>
    public static class ViewOffset
    {
        /// <summary>So weit (Pixel) dürfen zwei Messungen voneinander abweichen und gelten trotzdem als gleich.</summary>
        public const int Tolerance = 6;

        /// <summary>Ein gemessenes Symbol: Position in der Desktop-Ansicht und tatsächlich auf dem Bildschirm.</summary>
        public readonly record struct Sample(int ViewX, int ViewY, int ScreenX, int ScreenY);

        /// <summary>
        /// Der Versatz, den die Mehrheit der Messungen bestätigt, oder null, wenn es keine Messungen gibt
        /// oder sie sich widersprechen (dann ist es keine reine Verschiebung, z. B. eine Skalierung).
        /// </summary>
        public static (int X, int Y)? FromSamples(IReadOnlyList<Sample> samples)
        {
            if (samples == null || samples.Count == 0)
                return null;

            int bestIndex = -1, bestSupport = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                int support = 0;
                for (int j = 0; j < samples.Count; j++)
                    if (Same(samples[i], samples[j]))
                        support++;
                if (support > bestSupport)
                {
                    bestSupport = support;
                    bestIndex = i;
                }
            }

            // klare Mehrheit nötig; ein einzelnes gleichnamiges oder verrutschtes Symbol stört nicht
            if (bestSupport * 2 <= samples.Count)
                return null;

            long sumX = 0, sumY = 0;
            foreach (var s in samples)
            {
                if (!Same(samples[bestIndex], s))
                    continue;
                sumX += s.ScreenX - s.ViewX;
                sumY += s.ScreenY - s.ViewY;
            }
            return ((int)Math.Round((double)sumX / bestSupport), (int)Math.Round((double)sumY / bestSupport));
        }

        private static bool Same(Sample a, Sample b)
        {
            return Math.Abs((a.ScreenX - a.ViewX) - (b.ScreenX - b.ViewX)) <= Tolerance
                   && Math.Abs((a.ScreenY - a.ViewY) - (b.ScreenY - b.ViewY)) <= Tolerance;
        }
    }
}
