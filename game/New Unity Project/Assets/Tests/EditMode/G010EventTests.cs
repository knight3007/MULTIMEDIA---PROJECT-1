using System.Collections.Generic;
using System.Linq;
using MP1.Game;
using NUnit.Framework;

namespace MP1.Tests
{
    /// <summary>R-004 S3 (D-079): event director rules and the session's event hooks.</summary>
    public class G010EventTests
    {
        static List<RunEvent> Plan(int seed, int waves) { var d = new EventDirector(seed, waves); return Enumerable.Range(0, waves).Select(d.PlanWave).ToList(); }

        [Test]
        public void SameSeedSamePlan()
        {
            for (int seed = 0; seed < 20; seed++) CollectionAssert.AreEqual(Plan(seed, 5), Plan(seed, 5));
        }

        [Test]
        public void WaveEventRulesHoldForManySeeds()
        {
            var seen = new HashSet<RunEvent>();
            for (int seed = 0; seed < 400; seed++)
            {
                var p = Plan(seed, 5);
                Assert.AreEqual(RunEvent.None, p[0], "nothing in the first wave");
                for (int w = 1; w < p.Count; w++) { Assert.AreNotEqual(RunEvent.None, p[w]); Assert.AreNotEqual(p[w - 1], p[w], $"seed {seed}: no repeat"); }
                Assert.AreEqual(4, p.Count(e => e != RunEvent.None));
                Assert.LessOrEqual(p.Count(e => e == RunEvent.MeteorShower), 3);
                Assert.LessOrEqual(p.Count(e => e == RunEvent.RescueBeacon), 3);
                Assert.LessOrEqual(p.Count(e => e == RunEvent.Eclipse), 1);
                Assert.AreNotEqual(RunEvent.Eclipse, p[4], "never an Eclipse before the last wave");
                Assert.AreNotEqual(RunEvent.Eclipse, p[1]);
                foreach (var e in p) seen.Add(e);
            }
            CollectionAssert.IsSubsetOf(new[] { RunEvent.MeteorShower, RunEvent.RescueBeacon, RunEvent.Eclipse, RunEvent.None }, seen);
            for (int seed = 0; seed < 400; seed++) Assert.AreNotEqual(RunEvent.Eclipse, Plan(seed, 3)[2], "3-wave run: never in the last wave");
        }

        [Test]
        public void QuietNeedsTwoMissesInSixAndHasACooldown()
        {
            var d = new EventDirector(1, 5);
            var recent = new Queue<bool>(new[] { true, true, true, true, false });
            Assert.IsFalse(d.WantsQuiet(recent, 30), "needs a full window");
            recent.Enqueue(true);
            Assert.IsFalse(d.WantsQuiet(recent, 30), "one miss is not enough");
            recent.Dequeue(); recent.Enqueue(false);
            Assert.IsTrue(d.WantsQuiet(recent, 30));
            Assert.IsFalse(d.WantsQuiet(recent, 45), "20 s cooldown");
            Assert.IsTrue(d.WantsQuiet(recent, 51));
        }

        [Test]
        public void MemoryEchoOncePerWave()
        {
            var d = new EventDirector(1, 5);
            Assert.IsFalse(d.WantsMemoryEcho(1, 1, 3));
            Assert.IsFalse(d.WantsMemoryEcho(1, 2, 1), "needs two waiting words");
            Assert.IsTrue(d.WantsMemoryEcho(1, 2, 2));
            Assert.IsFalse(d.WantsMemoryEcho(1, 3, 3), "once per wave");
            Assert.IsTrue(d.WantsMemoryEcho(2, 2, 2));
        }

        static MeteorDefenseSession Playing(int hp = 3, int spawns = 5)
        {
            var s = new MeteorDefenseSession(new GameConfig { StartingHp = hp, SessionSpawns = spawns, ScoreMultiplier = 1f });
            s.Start();
            return s;
        }

        [Test]
        public void DarkSideScalesPointsAndQuietProtectsCombo()
        {
            var s = Playing();
            s.ScoreFactor = 1.5;
            s.ResolveCorrect(s.Spawn("a"));
            Assert.AreEqual(150, s.Score);
            for (int i = 0; i < 5; i++) s.ResolveCorrect(s.Spawn("b" + i));
            int combo = s.Combo;
            s.ProtectCombo = true;
            s.RegisterBreach(s.Spawn("x"));
            Assert.AreEqual(combo, s.Combo, "Quiet Orbit: a miss keeps the combo");
        }

        [Test]
        public void PodsEscapeWithoutPenaltyAndRewardHp()
        {
            var s = Playing(hp: 3, spawns: 2);
            s.RegisterBreach(s.Spawn("a"));
            Assert.AreEqual(2, s.Hp);
            int pod = s.SpawnPod("p");
            s.SetShield(pod, "q");
            Assert.IsTrue(s.IsShielded(pod), "a beacon carries two words");
            Assert.IsFalse(s.RegisterBreach(pod), "pods never breach");
            Assert.IsTrue(s.RegisterEscape(pod));
            Assert.AreEqual((2, 1, 0), (s.Hp, s.Missed, s.ActiveCount), "escape: no miss, no HP");
            Assert.IsTrue(s.Heal());
            Assert.IsFalse(s.Heal(), "never above the starting HP");
            Assert.AreEqual((3, 1), (s.Hp, s.Heals));
            s.AddBonus(200);
            Assert.AreEqual((200, 200), (s.Score, s.BonusPoints));
            Assert.AreEqual(0, s.Fragments, "pods are not fragments");
        }

        [Test]
        public void PodKeepsVictoryWaiting()
        {
            var s = Playing(spawns: 1);
            int a = s.Spawn("a");
            int pod = s.SpawnPod("p");
            s.ResolveCorrect(a);
            Assert.AreEqual(SessionState.Playing, s.State);
            s.ResolveCorrect(pod);
            Assert.AreEqual(SessionState.Victory, s.State);
            Assert.AreEqual(1, s.MainResolved);
        }

        [Test]
        public void PlainConfigsHaveNoEvents()
        {
            Assert.IsFalse(new GameConfig().Events);
            foreach (Difficulty d in System.Enum.GetValues(typeof(Difficulty))) Assert.IsTrue(new GameConfig().WithDifficulty(d).Events);
        }

        [Test]
        public void FasterFirstWaveOnlyInNonEasyPresets()
        {
            var plain = new GameConfig();
            Assert.IsFalse(plain.FasterFirstWave);
            foreach (Difficulty d in System.Enum.GetValues(typeof(Difficulty)))
            {
                var c = plain.WithDifficulty(d);
                Assert.AreEqual(d != Difficulty.Easy, c.FasterFirstWave);
                float factor = d == Difficulty.Easy ? 1f : 0.85f;
                Assert.AreEqual(c.FallSeconds("planet") * factor, c.FallSeconds("planet", 0), 0.001f);
                Assert.AreEqual(c.MinSpawnInterval * factor, c.SpawnInterval(0), 0.001f);
                Assert.AreEqual(c.FallSeconds("planet") / c.WaveFallSpeedup, c.FallSeconds("planet", 1), 0.001f);
                Assert.AreEqual(c.MinSpawnInterval * c.WaveSpawnFactor, c.SpawnInterval(1), 0.001f);
            }
        }
    }
}
