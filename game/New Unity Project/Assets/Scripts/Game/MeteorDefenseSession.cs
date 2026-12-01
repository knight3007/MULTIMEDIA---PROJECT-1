using System.Collections.Generic;

namespace MP1.Game
{
    public enum SessionState { Ready, Playing, Paused, Victory, GameOver, Abandoned }
    public enum MeteorState { Active, Destroyed, Breached, Aborted }

    public sealed class PowerSlots
    {
        readonly int[] counts = new int[5];
        public const int MaxStored = 2;
        public int Stored(PowerUp p) => p >= PowerUp.TimeBubble && p <= PowerUp.ChainSpark ? counts[(int)p] : 0;
        public bool Store(PowerUp p)
        {
            if (p < PowerUp.TimeBubble || p > PowerUp.ChainSpark || Stored(p) >= MaxStored) return false;
            counts[(int)p]++;
            return true;
        }
        public bool Spend(PowerUp p)
        {
            if (Stored(p) == 0) return false;
            counts[(int)p]--;
            return true;
        }
    }

    /// <summary>Per-item outcome across the whole session (an item can appear in several waves).</summary>
    public sealed class ItemRecord
    {
        public int Correct, Missed, WrongEnter, Typos;
        /// <summary>Review subset (spec §6 + owner O3): missed, wrong Enter or at least one wrong character.</summary>
        public bool Weak => Missed > 0 || WrongEnter > 0 || Typos > 0;
    }

    /// <summary>
    /// Pure session rules (GAMEPLAY spec §4-6): one terminal outcome per meteor, one score per correct answer,
    /// one HP per breach in call order, HP never negative, Game Over aborts the rest, Victory after all spawn events
    /// resolve with HP left. Every method is a no-op outside Playing, so late input after the end changes nothing.
    /// G-008 (D-046/D-047/D-049): waves of ItemsPerWave spawns, the next wave only after the previous one resolves;
    /// combo and difficulty-multiplied points only when a meteor is destroyed; character hits and typos are statistics.
    /// </summary>
    public class MeteorDefenseSession
    {
        readonly GameConfig config;
        readonly Dictionary<int, MeteorState> meteors = new Dictionary<int, MeteorState>();
        readonly Dictionary<int, string> itemOf = new Dictionary<int, string>();
        public readonly Dictionary<string, int> WrongAttemptsByItem = new Dictionary<string, int>();
        public readonly List<string> MissedItems = new List<string>();
        public readonly Dictionary<string, ItemRecord> Items = new Dictionary<string, ItemRecord>();
        readonly HashSet<string> seen = new HashSet<string>();
        int nextId;
        // R-004 S2 (D-078): shield word per meteor, splitter and fragment (bonus) meteors, live meteor count.
        readonly Dictionary<int, string> shieldOf = new Dictionary<int, string>();
        readonly HashSet<int> splitters = new HashSet<int>(), bonus = new HashSet<int>(), pods = new HashSet<int>();
        int activeCount, bonusResolved;

        public SessionState State { get; private set; } = SessionState.Ready;
        public int Hp { get; private set; }
        public int Score { get; private set; }
        public int Correct { get; private set; }
        public int WrongAttempts { get; private set; }
        public int Missed { get; private set; }
        public int Spawned { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int LastPoints { get; private set; }
        public int HitUnits { get; private set; }
        public int Typos { get; private set; }
        public double ActiveSeconds { get; private set; }
        public int ShieldBreaks { get; private set; }
        public int Fragments { get; private set; }
        // R-004 S3 (D-079) event modifiers, set by the controller while an event runs.
        /// <summary>Eclipse Dark Side: points are multiplied by this (1 = normal).</summary>
        public double ScoreFactor = 1.0;
        /// <summary>Quiet Orbit: a miss does not drop the combo tier.</summary>
        public bool ProtectCombo;
        public int BonusPoints { get; private set; }
        public int Heals { get; private set; }
        public int PodsRescued { get; private set; }
        // R-004 S4 (D-080) power-up state kept by the session: charges and assisted answers.
        public const int MaxShieldCells = 2, AssistedPercent = 75;
        public int ShieldCells { get; private set; }
        public int ShieldBlocks { get; private set; }
        public int ComboGuards { get; private set; }
        public int AssistedCorrect { get; private set; }
        public bool HoldVictory;
        public int BossesDefeated { get; private set; }
        readonly HashSet<int> assisted = new HashSet<int>();
        readonly HashSet<int> bossMisses = new HashSet<int>();
        /// <summary>Meteors on screen (main and fragments).</summary>
        public int ActiveCount => activeCount;
        /// <summary>Resolved main meteors only, for the progress display (fragments are extra).</summary>
        public int MainResolved => Resolved - bonusResolved;
        int PerWave => System.Math.Max(1, config.ItemsPerWave);
        /// <summary>Waves started so far (1-based for display); 0 before the first spawn.</summary>
        public int WavesStarted => (Spawned + PerWave - 1) / PerWave;
        public int WaveCount => (config.SessionSpawns + PerWave - 1) / PerWave;
        /// <summary>0-based wave of the next spawn; drives fall and spawn scaling.</summary>
        public int NextWave => Spawned / PerWave;
        /// <summary>True between waves: the last wave's spawns are all resolved and another wave remains.</summary>
        public bool AtWaveBoundary => State == SessionState.Playing && Spawned > 0 && Spawned < config.SessionSpawns && Spawned % PerWave == 0 && activeCount == 0;
        /// <summary>Spec §6 word accuracy: correct / (correct + missed); null when nothing resolved. Aborted are excluded.</summary>
        public double? WordAccuracy => Resolved == 0 ? (double?)null : (double)Correct / Resolved;
        /// <summary>Character-level accuracy, shown separately: hit units / (hit units + typo events).</summary>
        /// <summary>Distinct items that actually spawned (encountered), answered correctly, and needing review.</summary>
        public int UniqueSeen => seen.Count;
        public int UniqueCorrect { get { int n = 0; foreach (var r in Items.Values) if (r.Correct > 0) n++; return n; } }
        public int ReviewCount { get { int n = 0; foreach (var r in Items.Values) if (r.Weak) n++; return n; } }
        /// <summary>Share of the usable vocabulary encountered this session; below 1 when the pack is larger than the session.</summary>
        public static double? Coverage(int seenCount, int usable) => usable <= 0 ? (double?)null : (double)seenCount / usable;
        public double? TypingAccuracy => HitUnits + Typos == 0 ? (double?)null : (double)HitUnits / (HitUnits + Typos);
        public int Resolved => Correct + Missed;
        public int SessionSpawns => config.SessionSpawns;
        public GameConfig Config => config;
        public bool IsOver => State == SessionState.Victory || State == SessionState.GameOver || State == SessionState.Abandoned;

        public MeteorDefenseSession(GameConfig config)
        {
            this.config = config;
            Hp = config.StartingHp;
        }

        public void Start() { if (State == SessionState.Ready) State = SessionState.Playing; }
        public void Pause() { if (State == SessionState.Playing) State = SessionState.Paused; }
        public void Resume() { if (State == SessionState.Paused) State = SessionState.Playing; }
        public void Abandon() { if (State == SessionState.Playing || State == SessionState.Paused) { State = SessionState.Abandoned; AbortActive(); } }

        /// <summary>A new wave may not spawn while the previous wave still has active meteors (spec §5).</summary>
        public bool CanSpawn => State == SessionState.Playing && Spawned < config.SessionSpawns && !(Spawned > 0 && Spawned % PerWave == 0 && activeCount > 0);

        /// <summary>Session duration: only time spent Playing counts (no Pause, no results).</summary>
        public void Tick(double seconds) { if (State == SessionState.Playing && seconds > 0) ActiveSeconds += seconds; }

        ItemRecord Rec(string item) => Items.TryGetValue(item, out var r) ? r : Items[item] = new ItemRecord();

        /// <summary>Correct character units dealt to an active meteor: statistics only, never score or combo.</summary>
        public void RegisterHits(int id, int units) { if (State == SessionState.Playing && StateOf(id) == MeteorState.Active && units > 0) HitUnits += units; }

        /// <summary>Wrong character (TypingCombat error): counted per item; no HP, score or combo change (owner O1).</summary>
        public bool RegisterTypo(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active) return false;
            Typos++;
            Rec(CurrentItem(id)).Typos++;
            return true;
        }

        /// <summary>Registers a new active meteor for an item; returns its id, or -1 if spawning is not allowed.</summary>
        public int Spawn(string itemId)
        {
            if (!CanSpawn || itemId == null) return -1;
            int id = nextId++;
            meteors[id] = MeteorState.Active;
            itemOf[id] = itemId;
            seen.Add(itemId);
            Spawned++;
            activeCount++;
            return id;
        }

        /// <summary>S2 Splitter fragment: an extra meteor outside the session's spawn count. Its breach costs no HP.</summary>
        public int SpawnFragment(string itemId)
        {
            if (State != SessionState.Playing || itemId == null) return -1;
            int id = nextId++;
            meteors[id] = MeteorState.Active;
            itemOf[id] = itemId;
            seen.Add(itemId);
            bonus.Add(id);
            Fragments++;
            activeCount++;
            return id;
        }

        /// <summary>S3 Rescue Beacon / Supply Cache pod: an extra target that crosses the screen and can only escape, never breach.</summary>
        public int SpawnPod(string itemId)
        {
            int id = SpawnFragment(itemId);
            if (id < 0) return -1;
            Fragments--;
            pods.Add(id);
            return id;
        }

        public bool IsPod(int id) => pods.Contains(id);

        /// <summary>A pod left the screen unanswered: no miss, no HP, no combo change.</summary>
        public bool RegisterEscape(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active || !pods.Contains(id)) return false;
            meteors[id] = MeteorState.Aborted;
            shieldOf.Remove(id);
            Left(id);
            CheckVictory();
            return true;
        }

        /// <summary>Event reward: +1 HP up to the starting value. False when HP is already full.</summary>
        public bool Heal()
        {
            if (State != SessionState.Playing || Hp >= config.StartingHp) return false;
            Hp++;
            Heals++;
            return true;
        }

        /// <summary>Event reward points (shower cleared, full HP on a rescue). No combo change.</summary>
        public void AddBonus(int points)
        {
            if (State != SessionState.Playing || points <= 0) return;
            Score += points;
            BonusPoints += points;
        }

        public void CountRescue() => PodsRescued++;

        /// <summary>Shield Cell: the next breach of a main meteor costs no HP (the word still counts as missed). At most 2.</summary>
        public bool GrantShieldCell() { if (ShieldCells >= MaxShieldCells) return false; ShieldCells++; return true; }
        /// <summary>Combo Guard: the next miss does not drop the combo tier. One at a time.</summary>
        public bool GrantComboGuard() { if (ComboGuards > 0) return false; ComboGuards = 1; return true; }
        /// <summary>Recall Beacon: this meteor shows a cue, so a correct answer scores 75% and is counted as assisted.</summary>
        public void MarkAssisted(int id) { if (StateOf(id) == MeteorState.Active) assisted.Add(id); }
        public bool IsAssisted(int id) => assisted.Contains(id);

        /// <summary>Chain Spark: removes a shield without crediting the shield word (the player did not type it).</summary>
        public bool StripShield(int id) => State == SessionState.Playing && StateOf(id) == MeteorState.Active && shieldOf.Remove(id);

        /// <summary>A miss: Quiet Orbit keeps the combo for free; otherwise a Combo Guard is used up; otherwise one tier drops.</summary>
        void MissCombo()
        {
            if (ProtectCombo || Combo == 0) return;
            if (ComboGuards > 0) { ComboGuards--; return; }
            Combo = GameConfig.DropComboTier(Combo);
        }

        int Points() => (int)System.Math.Round(config.PointsFor(Combo) * ScoreFactor, System.MidpointRounding.AwayFromZero);

        /// <summary>S2 Shielded: the shield word must be answered before the core word.</summary>
        public void SetShield(int id, string shieldItem)
        {
            if (StateOf(id) != MeteorState.Active || shieldItem == null || (bonus.Contains(id) && !pods.Contains(id))) return;
            shieldOf[id] = shieldItem;
            seen.Add(shieldItem);
        }

        public void MarkSplitter(int id) { if (StateOf(id) == MeteorState.Active && !bonus.Contains(id)) splitters.Add(id); }
        public bool IsShielded(int id) => shieldOf.ContainsKey(id);
        public bool IsSplitter(int id) => splitters.Contains(id);
        public bool IsFragment(int id) => bonus.Contains(id);
        /// <summary>The word the player must type now: the shield word while it stands, else the meteor's own word.</summary>
        public string CurrentItem(int id) => shieldOf.TryGetValue(id, out var s) ? s : ItemOf(id);

        /// <summary>Correct shield word: half points, combo unchanged, the word counts as recalled. False if no shield.</summary>
        public bool BreakShield(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active || !shieldOf.TryGetValue(id, out var shield)) return false;
            shieldOf.Remove(id);
            ShieldBreaks++;
            LastPoints = (Points() + 1) / 2;
            Score += LastPoints;
            Rec(shield).Correct++;
            return true;
        }

        /// <summary>Victory check after the controller has added a splitter's fragments.</summary>
        public void Settle() { if (State == SessionState.Playing) CheckVictory(); }
        public void ReleaseVictory() { HoldVictory = false; Settle(); }
        public void CountBoss() => BossesDefeated++;

        /// <summary>A boss pass escaped: record its word as missed without an HP cost.</summary>
        public void RegisterBossMiss(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Aborted || !pods.Contains(id) || !bossMisses.Add(id)) return;
            Missed++;
            MissedItems.Add(itemOf[id]);
            Rec(itemOf[id]).Missed++;
            MissCombo();
        }

        /// <summary>The Leviathan body struck the defense line. True only when HP was lost.</summary>
        public bool BossHit()
        {
            if (State != SessionState.Playing) return false;
            if (ShieldCells > 0) { ShieldCells--; ShieldBlocks++; return false; }
            if (config.DevInvincible) return false;
            Hp = System.Math.Max(0, Hp - 1);
            MissCombo();
            if (Hp == 0) { State = SessionState.GameOver; AbortActive(); }
            return true;
        }

        public MeteorState? StateOf(int id) => meteors.TryGetValue(id, out var s) ? s : (MeteorState?)null;
        public string ItemOf(int id) => itemOf.TryGetValue(id, out var s) ? s : null;

        /// <summary>Correct answer: destroys the meteor and scores exactly once. False if not active or not playing.</summary>
        public bool ResolveCorrect(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active || IsShielded(id)) return false;
            meteors[id] = MeteorState.Destroyed;
            Correct++;
            Left(id);
            LastPoints = Points();
            if (assisted.Contains(id)) { LastPoints = LastPoints * AssistedPercent / 100; AssistedCorrect++; }
            Score += LastPoints;
            Combo++;
            if (Combo > MaxCombo) MaxCombo = Combo;
            Rec(itemOf[id]).Correct++;
            if (!splitters.Contains(id)) CheckVictory();   // a splitter waits for its fragments (Settle)
            return true;
        }

        /// <summary>Wrong Enter: counted, no HP loss, meteor stays active.</summary>
        public bool RegisterWrong(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active) return false;
            WrongAttempts++;
            string item = CurrentItem(id);
            WrongAttemptsByItem[item] = WrongAttemptsByItem.TryGetValue(item, out int n) ? n + 1 : 1;
            Rec(item).WrongEnter++;
            MissCombo();
            return true;
        }

        /// <summary>Meteor reached the defense line: one missed item and one HP, once.</summary>
        public bool RegisterBreach(int id)
        {
            if (State != SessionState.Playing || StateOf(id) != MeteorState.Active || pods.Contains(id)) return false;
            meteors[id] = MeteorState.Breached;
            Missed++;
            Left(id);
            shieldOf.Remove(id);
            MissedItems.Add(itemOf[id]);
            Rec(itemOf[id]).Missed++;
            MissCombo();
            bool blocked = !bonus.Contains(id) && ShieldCells > 0;
            if (blocked) { ShieldCells--; ShieldBlocks++; }
            if (!config.DevInvincible && !bonus.Contains(id) && !blocked) Hp = System.Math.Max(0, Hp - 1);   // fragments cost combo, not HP
            if (Hp == 0)
            {
                State = SessionState.GameOver;
                AbortActive();
                return true;
            }
            CheckVictory();
            return true;
        }

        void CheckVictory()
        {
            if (!HoldVictory && Spawned >= config.SessionSpawns && activeCount == 0 && Hp > 0) State = SessionState.Victory;
        }

        void Left(int id)
        {
            activeCount--;
            if (bonus.Contains(id)) bonusResolved++;
        }

        void AbortActive()
        {
            var ids = new List<int>(meteors.Keys);
            foreach (var id in ids) if (meteors[id] == MeteorState.Active) meteors[id] = MeteorState.Aborted;
            activeCount = 0;
        }
    }
}
