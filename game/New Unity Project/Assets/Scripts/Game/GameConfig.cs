using System;
using MP1.Content;

namespace MP1.Game
{
    public enum Difficulty { Easy, Normal, Hard, Expert }
    /// <summary>GAMEPLAY spec §2 text hint rows. Image hints are not used in gameplay (owner, D-043); images stay in the Library.</summary>
    public enum HintMode { NoHint, TextOnly }
    public enum AnswerMode { FullWord, FillInTheBlank }
    /// <summary>Hybrid = G-006 behaviour (auto acquire + Tab). Auto = no Tab. Manual = Tab only, no auto acquire.</summary>
    public enum TargetingMode { Hybrid, Auto, Manual }

    /// <summary>
    /// The single source of Meteor Defense settings: player choices (difficulty, hint, answer, targeting) plus the
    /// numeric tuning they imply. Numbers are the PROVISIONAL columns of GAMEPLAY_MECHANICS_SPEC_v0.1 §5 (D-037/D-038),
    /// not approved balance. G-008 adds waves, combo and score multipliers (D-046/D-047, PROPOSED).
    /// </summary>
    [Serializable]
    public class GameConfig
    {
        public Difficulty Difficulty = Difficulty.Normal;
        public HintMode Hint = HintMode.TextOnly;
        public AnswerMode Answer = AnswerMode.FullWord;
        /// <summary>R10 Expert custom: the clue is the word in the other language (show JA type EN, show EN type JA) instead of the Vietnamese meaning.</summary>
        public bool CrossClue;
        public string ClueFor(LearningItem item) => CrossClue && !string.IsNullOrEmpty(item?.CrossText) ? item.CrossText : item?.Meaning;
        public TargetingMode Targeting = TargetingMode.Hybrid;

        public int StartingHp = 4;
        public float BaseFallSeconds = 13f;      // spawn to defense line for terms up to LengthAllowanceUnits
        public int LengthAllowanceUnits = 8;
        public float SecondsPerExtraUnit = 0.6f;
        public float MaxExtraSeconds = 8f;
        public float MinSpawnInterval = 5f;
        public float FirstSpawnDelay = 1.5f;
        public int MaxConcurrent = 3;
        public float HiddenRatio = 0.5f;         // Fill-in-the-Blank only
        public float ScoreMultiplier = 1.5f;     // difficulty multiplier, spec §5
        public int SessionSpawns = 30;           // spec: 3 waves x 10 spawn events; R-004 presets: Easy 3 waves, others 5 (D-074)
        public int ItemsPerWave = 10;
        public int PointsPerCorrect = 100;       // base points before difficulty and combo multipliers
        public int WaveCount = 3;
        public float WavePauseSeconds = 3f;
        public float WaveFallSpeedup = 1.1f;     // each wave falls 10% faster than the previous one
        public float WaveSpawnFactor = 0.95f;    // each wave's minimum spawn interval is 5% shorter
        public const float FirstWaveFallFactor = 0.85f, FirstWaveSpawnFactor = 0.85f;
        public bool FasterFirstWave;
        public int EchoSpacing = 4;              // R-004 S1 (D-076): a missed word comes back after at least this many other spawns
        // R-004 S2 (D-078): chance that a spawn is Shielded or a Splitter, and the first 0-based wave each may appear in.
        public float ShieldChance, SplitChance;
        public int ShieldFromWave = 1, SplitFromWave = 2;
        public const float FragmentSpeedFactor = 0.8f;
        public const float FinalWaveSpawnFactor = 0.8f, FinalWaveKindBoost = 1.5f;
        public const int FinalWaveCapBonus = 1;
        /// <summary>R-004 S3 (D-079): run events (shower, beacon, eclipse, quiet orbit, memory echo, supply cache). Off in plain configs.</summary>
        public bool Events;
        public bool Adaptive;
        public bool Bosses;
        public float BossSeconds = 75f;
        public const float JapaneseBossFactor = 1.3f;
        public bool DevInvincible;               // dev flag -g006Invincible (D-077): breaches cost no HP, for bot captures only
        public float SpeechStaleSeconds = 1.5f;  // a waiting pronunciation older than this is dropped (D-048)
        public const int PartialMinEligibleItems = 5;
        public int MinEligibleItems = 10;        // spec: no Start below ten distinct eligible items
        // PartialMinEligibleItems: an early partial Excel-import pack is playable from five ready words (D-063).

        /// <summary>Choices carried between Library, Configuration, gameplay and Replay (no persistence beyond the app run).</summary>
        public static GameConfig Selected = new GameConfig();

        /// <summary>Spec §5 table. Player modes are kept; only the difficulty numbers change.</summary>
        public GameConfig WithDifficulty(Difficulty d)
        {
            var c = Clone();
            c.Difficulty = d;
            c.Adaptive = d != Difficulty.Easy;
            c.FasterFirstWave = d != Difficulty.Easy;
            switch (d)
            {
                case Difficulty.Easy: c.Set(5, 18f, 7f, 2, 0.25f, 1f, 3); break;
                // D-087 (owner, 2026-11-30): Normal a little harder, Hard less crowded (cap 3), the old Hard became Expert.
                case Difficulty.Normal: c.Set(4, 12f, 4.6f, 3, 0.55f, 1.5f, 5); break;
                case Difficulty.Hard: c.Set(3, 11f, 4.3f, 3, 0.65f, 1.75f, 5); break;
                case Difficulty.Expert: c.Set(3, 10f, 4f, 4, 0.75f, 2.5f, 5); break;
            }
            switch (d)
            {
                case Difficulty.Easy: c.Events = true; c.Bosses = true; c.BossSeconds = 90f; c.ShieldChance = 0.15f; c.SplitChance = 0.1f; break;
                case Difficulty.Normal: c.Events = true; c.Bosses = true; c.BossSeconds = 72f; c.ShieldChance = 0.22f; c.SplitChance = 0.17f; break;
                case Difficulty.Hard: c.Events = true; c.Bosses = true; c.BossSeconds = 68f; c.ShieldChance = 0.23f; c.SplitChance = 0.18f; break;
                case Difficulty.Expert: c.Events = true; c.Bosses = true; c.BossSeconds = 65f; c.ShieldChance = 0.25f; c.SplitChance = 0.2f; break;
            }
            return c;
        }

        /// <summary>S2 meteor kind for one spawn from a uniform roll in [0,1): 0 Drifter, 1 Shielded, 2 Splitter.</summary>
        public int KindFor(int wave, double roll)
        {
            if (roll < ShieldChance) return wave >= ShieldFromWave ? 1 : 0;
            if (roll < ShieldChance + SplitChance) return wave >= SplitFromWave ? 2 : 0;
            return 0;
        }

        void Set(int hp, float fall, float spawn, int max, float hidden, float mult, int waves)
        {
            StartingHp = hp; BaseFallSeconds = fall; MinSpawnInterval = spawn; MaxConcurrent = max; HiddenRatio = hidden; ScoreMultiplier = mult;
            WaveCount = waves; SessionSpawns = waves * ItemsPerWave;
        }

        /// <summary>Fall time grows for long terms so they stay answerable (spec §5).</summary>
        public float FallSeconds(string term)
        {
            int units = string.IsNullOrEmpty(term) ? 0 : new System.Globalization.StringInfo(term).LengthInTextElements;
            float extra = Math.Min(Math.Max(0, units - LengthAllowanceUnits) * SecondsPerExtraUnit, MaxExtraSeconds);
            return BaseFallSeconds + extra;
        }

        /// <summary>Wave modifier after the long-word allowance: non-Easy presets start 15% faster, later waves scale from base.</summary>
        public float FallSeconds(string term, int wave) => FallSeconds(term) / (float)Math.Pow(WaveFallSpeedup, Math.Max(0, wave)) * (wave == 0 && FasterFirstWave ? FirstWaveFallFactor : 1f);

        public float SpawnInterval(int wave) => MinSpawnInterval * (float)Math.Pow(WaveSpawnFactor, Math.Max(0, wave)) * (wave == 0 && FasterFirstWave ? FirstWaveSpawnFactor : 1f);

        /// <summary>D-075 combo tiers: 5, 10 and 20 consecutive correct answers start tiers 1-3.</summary>
        public static readonly int[] ComboTierStarts = { 0, 5, 10, 20 };
        static readonly decimal[] ComboTierBonus = { 1m, 1.1m, 1.25m, 1.5m };

        public static int ComboTier(int combo)
        {
            int t = 0;
            while (t + 1 < ComboTierStarts.Length && combo >= ComboTierStarts[t + 1]) t++;
            return t;
        }

        /// <summary>D-075: a miss drops one tier (to the start of the tier below) instead of resetting the combo to 0.</summary>
        public static int DropComboTier(int combo) => ComboTierStarts[Math.Max(0, ComboTier(combo) - 1)];

        /// <summary>round(base x difficulty x tier bonus of the combo before this answer), rounded once, half away from zero.</summary>
        public int PointsFor(int comboBefore) =>
            (int)Math.Round((decimal)PointsPerCorrect * (decimal)ScoreMultiplier * ComboTierBonus[ComboTier(Math.Max(0, comboBefore))], MidpointRounding.AwayFromZero);

        public bool ShowsFirstUnit => Hint == HintMode.TextOnly;

        public GameConfig Clone() => (GameConfig)MemberwiseClone();
    }
}
