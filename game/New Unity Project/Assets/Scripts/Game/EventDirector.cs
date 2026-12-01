using System;
using System.Collections.Generic;

namespace MP1.Game
{
    public enum RunEvent { None, QuietOrbit, MemoryEcho, MeteorShower, RescueBeacon, SupplyCache, Eclipse }
    /// <summary>R-004 S4 (D-080) power-ups.</summary>
    public enum PowerUp { ShieldCell, TimeBubble, RecallBeacon, ComboGuard, ChainSpark }

    /// <summary>
    /// R-004 S3 (D-079): decides which run event happens when. Pure and seeded, so a logged seed reproduces a run.
    /// Wave events (one in every wave after the first): Meteor Shower and Rescue Beacon start inside a wave, Eclipse is a choice at a
    /// wave boundary. Reactive events: Quiet Orbit (recovery after misses or after a shower), Memory Echo (missed words
    /// come back with a cue), Supply Cache (after a shower). Rules: nothing in the first wave, never the same wave
    /// event twice in a row when another is available, Shower and Beacon at most three times per run, Eclipse once and never in the last wave.
    /// </summary>
    public sealed class EventDirector
    {
        public const double QuietSeconds = 12, ShowerSeconds = 12, ShowerTelegraph = 2, QuietCooldown = 20;
        public const int RecentWindow = 6, QuietMisses = 2, EchoCueCount = 3;
        public const float BeaconSeconds = 15f, CacheSeconds = 12f;

        readonly Random rng;
        readonly int waveCount;
        readonly Dictionary<RunEvent, int> used = new Dictionary<RunEvent, int>();
        RunEvent lastWaveEvent = RunEvent.None;
        double lastQuietAt = double.NegativeInfinity;
        int echoWave = -1;

        public List<RunEvent> History { get; } = new List<RunEvent>();

        public EventDirector(int seed, int waveCount)
        {
            rng = new Random(seed * 13 + 5);
            this.waveCount = Math.Max(1, waveCount);
        }

        int Used(RunEvent e) => used.TryGetValue(e, out int n) ? n : 0;

        void Record(RunEvent e)
        {
            used[e] = Used(e) + 1;
            History.Add(e);
        }

        /// <summary>The event for a wave (0-based), chosen once when the wave starts. Weighted: Shower 3, Beacon 2, Eclipse 2; wave 0 has none.</summary>
        public RunEvent PlanWave(int wave) => PlanWave(wave, false);

        public RunEvent PlanWave(int wave, bool bossBoundary = false)
        {
            if (wave <= 0) return lastWaveEvent = RunEvent.None;
            var pool = new List<(RunEvent e, int w)>();
            if (lastWaveEvent != RunEvent.MeteorShower && Used(RunEvent.MeteorShower) < 3) pool.Add((RunEvent.MeteorShower, 3));
            if (lastWaveEvent != RunEvent.RescueBeacon && Used(RunEvent.RescueBeacon) < 3) pool.Add((RunEvent.RescueBeacon, 2));
            if (!bossBoundary && wave >= 2 && wave < waveCount - 1 && Used(RunEvent.Eclipse) == 0 && lastWaveEvent != RunEvent.Eclipse) pool.Add((RunEvent.Eclipse, 2));
            if (pool.Count == 0) pool.Add((lastWaveEvent == RunEvent.MeteorShower ? RunEvent.RescueBeacon : RunEvent.MeteorShower, 1));
            int total = 0;
            foreach (var p in pool) total += p.w;
            int roll = rng.Next(total);
            RunEvent pick = RunEvent.None;
            foreach (var p in pool) { if (roll < p.w) { pick = p.e; break; } roll -= p.w; }
            lastWaveEvent = pick;
            Record(pick);
            return pick;
        }

        /// <summary>Recovery when at least 2 of the last 6 answers were misses, at most once per 20 s of play.</summary>
        public bool WantsQuiet(IReadOnlyCollection<bool> recent, double now)
        {
            if (now - lastQuietAt < QuietCooldown || recent.Count < RecentWindow) return false;
            int misses = 0;
            foreach (bool ok in recent) if (!ok) misses++;
            if (misses < QuietMisses) return false;
            StartQuiet(now);
            return true;
        }

        /// <summary>Quiet Orbit forced by the controller (after a shower); also restarts the cooldown.</summary>
        public void StartQuiet(double now)
        {
            lastQuietAt = now;
            Record(RunEvent.QuietOrbit);
        }

        /// <summary>Memory Echo once per wave, when this wave has 2 or more misses and 2 or more missed words are waiting.</summary>
        public bool WantsMemoryEcho(int wave, int missesThisWave, int pendingEchoes)
        {
            if (wave == echoWave || missesThisWave < 2 || pendingEchoes < 2) return false;
            echoWave = wave;
            Record(RunEvent.MemoryEcho);
            return true;
        }

        public void RecordCache() => Record(RunEvent.SupplyCache);
    }
}
