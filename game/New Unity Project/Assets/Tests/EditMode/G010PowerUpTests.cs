using MP1.Game;
using NUnit.Framework;

namespace MP1.Tests
{
    /// <summary>R-004 S4 (D-080): power-up state kept by the session.</summary>
    public class G010PowerUpTests
    {
        [Test]
        public void StoredPowersCapAtTwoAndSpendOnce()
        {
            var slots = new PowerSlots();
            Assert.IsFalse(slots.Store(PowerUp.ShieldCell));
            Assert.IsFalse(slots.Spend(PowerUp.TimeBubble));
            foreach (PowerUp p in new[] { PowerUp.TimeBubble, PowerUp.RecallBeacon, PowerUp.ComboGuard, PowerUp.ChainSpark })
            {
                Assert.IsTrue(slots.Store(p));
                Assert.IsTrue(slots.Store(p));
                Assert.IsFalse(slots.Store(p));
                Assert.AreEqual(2, slots.Stored(p));
                Assert.IsTrue(slots.Spend(p));
                Assert.AreEqual(1, slots.Stored(p));
                Assert.IsTrue(slots.Spend(p));
                Assert.IsFalse(slots.Spend(p));
            }
        }

        static MeteorDefenseSession Playing(int hp = 3, int spawns = 20)
        {
            var s = new MeteorDefenseSession(new GameConfig { StartingHp = hp, SessionSpawns = spawns, ScoreMultiplier = 1f });
            s.Start();
            return s;
        }

        static void Streak(MeteorDefenseSession s, int n) { for (int i = 0; i < n; i++) s.ResolveCorrect(s.Spawn("w" + s.Spawned)); }

        [Test]
        public void ShieldCellBlocksHpButTheWordIsStillMissed()
        {
            var s = Playing();
            Assert.IsTrue(s.GrantShieldCell());
            Assert.IsTrue(s.GrantShieldCell());
            Assert.IsFalse(s.GrantShieldCell(), "at most two");
            s.RegisterBreach(s.Spawn("a"));
            Assert.AreEqual((3, 1, 1, 1), (s.Hp, s.ShieldCells, s.ShieldBlocks, s.Missed));
            s.RegisterBreach(s.Spawn("b"));
            s.RegisterBreach(s.Spawn("c"));
            Assert.AreEqual((2, 0, 2), (s.Hp, s.ShieldCells, s.ShieldBlocks));
        }

        [Test]
        public void ShieldCellIsNotSpentOnFragments()
        {
            var s = Playing();
            s.GrantShieldCell();
            s.RegisterBreach(s.SpawnFragment("f"));
            Assert.AreEqual((3, 1, 0), (s.Hp, s.ShieldCells, s.ShieldBlocks), "fragments never cost HP, so no cell is used");
        }

        [Test]
        public void ComboGuardSavesOneMissOnly()
        {
            var s = Playing();
            Assert.IsTrue(s.GrantComboGuard());
            Assert.IsFalse(s.GrantComboGuard(), "one at a time");
            s.RegisterWrong(s.Spawn("x"));
            Assert.AreEqual(1, s.ComboGuards, "not used while the combo is 0");
            Streak(s, 6);
            s.RegisterWrong(s.Spawn("y"));
            Assert.AreEqual((6, 0), (s.Combo, s.ComboGuards), "guard used, combo kept");
            s.RegisterBreach(s.Spawn("z"));
            Assert.AreEqual(0, s.Combo, "next miss drops a tier again (tier 1 -> 0)");
        }

        [Test]
        public void QuietOrbitDoesNotSpendTheGuard()
        {
            var s = Playing();
            s.GrantComboGuard();
            Streak(s, 6);
            s.ProtectCombo = true;
            s.RegisterBreach(s.Spawn("a"));
            Assert.AreEqual((6, 1), (s.Combo, s.ComboGuards));
        }

        [Test]
        public void AssistedAnswerScoresSeventyFivePercent()
        {
            var s = Playing();
            int a = s.Spawn("a");
            s.MarkAssisted(a);
            s.ResolveCorrect(a);
            Assert.AreEqual((75, 1), (s.Score, s.AssistedCorrect));
            s.ResolveCorrect(s.Spawn("b"));
            Assert.AreEqual(175, s.Score);
        }

        [Test]
        public void StripShieldDoesNotCreditTheShieldWord()
        {
            var s = Playing();
            int m = s.Spawn("core");
            s.SetShield(m, "shield");
            Assert.IsTrue(s.StripShield(m));
            Assert.IsFalse(s.StripShield(m));
            Assert.AreEqual((0, 0), (s.Score, s.ShieldBreaks));
            Assert.IsFalse(s.Items.ContainsKey("shield") && s.Items["shield"].Correct > 0);
            Assert.IsTrue(s.ResolveCorrect(m));
        }
    }
}
