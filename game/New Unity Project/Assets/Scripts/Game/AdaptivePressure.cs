using System;
using System.Collections.Generic;

namespace MP1.Game
{
    /// <summary>Adjusts future meteor pressure from the last thirty seconds of answers.</summary>
    public sealed class AdaptivePressure
    {
        public const double Min = 0.8, Max = 1.25;
        readonly double fastSeconds;
        readonly List<(double at, bool correct, double seconds)> recent = new List<(double, bool, double)>();
        double nextCheck = 30;

        public double Factor { get; private set; } = 1.0;
        public double MinFactorSeen { get; private set; } = 1.0;
        public double MaxFactorSeen { get; private set; } = 1.0;
        public int Steps { get; private set; }

        public AdaptivePressure(double fastSeconds) { this.fastSeconds = fastSeconds; }

        public void Record(double now, bool correct, double responseSeconds)
        {
            recent.Add((now, correct, responseSeconds));
            Trim(now);
        }

        void Trim(double now) => recent.RemoveAll(e => now - e.at > 30);

        /// <summary>Returns true when the current window needs relief.</summary>
        /// <param name="combo">Owner (2026-12-01): a long combo also raises the pressure slowly: +0.05 from combo 10, +0.10 from combo 20.</param>
        public bool Tick(double now, int combo = 0)
        {
            if (now < nextCheck) return false;
            nextCheck = (Math.Floor(now / 30) + 1) * 30;
            Trim(now);
            int correct = 0, misses20 = 0;
            var times = new List<double>();
            foreach (var e in recent)
            {
                if (e.correct) { correct++; times.Add(e.seconds); }
                else if (now - e.at <= 20) misses20++;
            }
            bool relief = recent.Count > 0 && (correct / (double)recent.Count < 0.80 || misses20 >= 3);
            double next = Factor;
            if (relief) next = Math.Max(Min, Factor - 0.10);
            else
            {
                double up = combo >= 20 ? 0.10 : combo >= 10 ? 0.05 : 0;
                if (recent.Count >= 5 && correct / (double)recent.Count > 0.92 && Median(times) < fastSeconds) up = Math.Max(up, 0.05);
                if (up > 0) next = Math.Min(Max, Factor + up);
            }
            if (next != Factor)
            {
                Factor = Math.Round(next, 2);
                MinFactorSeen = Math.Min(MinFactorSeen, Factor);
                MaxFactorSeen = Math.Max(MaxFactorSeen, Factor);
                Steps++;
            }
            return relief;
        }

        public static double Median(IList<double> values) => Percentile(values, 0.5);

        public static double Percentile(IList<double> values, double p)
        {
            if (values == null || values.Count == 0) return 0;
            var sorted = new List<double>(values);
            sorted.Sort();
            double index = Math.Max(0, Math.Min(1, p)) * (sorted.Count - 1);
            int low = (int)index;
            return sorted[low] + (sorted[Math.Min(low + 1, sorted.Count - 1)] - sorted[low]) * (index - low);
        }
    }
}
