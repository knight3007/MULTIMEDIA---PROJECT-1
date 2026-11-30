using System.Collections.Generic;
using System.Linq;
using MP1.Game;
using NUnit.Framework;

namespace MP1.Tests
{
    /// <summary>R-004 S2 (D-078): Shielded and Splitter meteors at the session and deck level.</summary>
    public class G010MeteorKindTests
    {
        static MeteorDefenseSession Playing(int hp = 3, int spawns = 10)
        {
            var s = new MeteorDefenseSession(new GameConfig { StartingHp = hp, SessionSpawns = spawns, ScoreMultiplier = 1f });
            s.Start();
            return s;
        }

        [Test]
        public void ShieldMustBreakFirstForHalfPointsWithoutComboChange()
        {
            var s = Playing();
            int m = s.Spawn("core");
            s.SetShield(m, "shield");
            Assert.AreEqual("shield", s.CurrentItem(m));
            Assert.IsFalse(s.ResolveCorrect(m), "core is locked behind the shield");
            s.RegisterTypo(m);
            Assert.AreEqual(1, s.Items["shield"].Typos, "a typo belongs to the word being typed");
            Assert.IsTrue(s.BreakShield(m));
            Assert.IsFalse(s.BreakShield(m), "once");
            Assert.AreEqual((50, 0, 1, 1), (s.Score, s.Combo, s.ShieldBreaks, s.Items["shield"].Correct));
            Assert.AreEqual("core", s.CurrentItem(m));
            Assert.IsTrue(s.ResolveCorrect(m));
            Assert.AreEqual((150, 1, 1), (s.Score, s.Combo, s.Correct), "the meteor itself counts once");
            Assert.AreEqual(2, s.UniqueSeen, "the shield word was encountered");
        }

        [Test]
        public void ShieldedBreachCostsOneHpAndCountsTheCoreWord()
        {
            var s = Playing();
            int m = s.Spawn("core");
            s.SetShield(m, "shield");
            s.RegisterBreach(m);
            Assert.AreEqual((2, 1, 1), (s.Hp, s.Missed, s.Items["core"].Missed));
            Assert.IsFalse(s.Items.ContainsKey("shield") && s.Items["shield"].Missed > 0);
        }

        [Test]
        public void FragmentsAreExtraCostNoHpAndDelayVictory()
        {
            var s = Playing(hp: 2, spawns: 1);
            int m = s.Spawn("root");
            s.MarkSplitter(m);
            s.ResolveCorrect(m);
            Assert.AreEqual(SessionState.Playing, s.State, "a splitter waits for its fragments");
            int f1 = s.SpawnFragment("a"), f2 = s.SpawnFragment("b");
            s.Settle();
            Assert.AreEqual((SessionState.Playing, 1, 2, 2), (s.State, s.Spawned, s.Fragments, s.ActiveCount));
            s.RegisterBreach(f1);
            Assert.AreEqual((2, 0), (s.Hp, s.Combo), "fragment breach: no HP, but the combo drops (here to 0)");
            Assert.AreEqual(SessionState.Playing, s.State);
            s.ResolveCorrect(f2);
            Assert.AreEqual(SessionState.Victory, s.State, "victory when every meteor, fragments included, has left");
            Assert.AreEqual((1, 2, 1), (s.MainResolved, s.Correct, s.Missed));
        }

        [Test]
        public void SplitterWithoutFragmentsWinsOnSettle()
        {
            var s = Playing(spawns: 1);
            int m = s.Spawn("root");
            s.MarkSplitter(m);
            s.ResolveCorrect(m);
            s.Settle();
            Assert.AreEqual(SessionState.Victory, s.State);
        }

        [Test]
        public void WaveGateWaitsForFragments()
        {
            var s = new MeteorDefenseSession(new GameConfig { SessionSpawns = 4, ItemsPerWave = 2 });
            s.Start();
            int a = s.Spawn("a"); s.ResolveCorrect(a);
            int b = s.Spawn("b"); s.MarkSplitter(b); s.ResolveCorrect(b);
            int f = s.SpawnFragment("c"); s.Settle();
            Assert.IsFalse(s.CanSpawn, "next wave waits for the fragment");
            s.ResolveCorrect(f);
            Assert.IsTrue(s.CanSpawn);
            Assert.IsTrue(s.AtWaveBoundary);
        }

        [Test]
        public void KindRollFollowsChancesAndFirstWaves()
        {
            var c = new GameConfig().WithDifficulty(Difficulty.Normal);
            Assert.AreEqual((0.22f, 0.17f), (c.ShieldChance, c.SplitChance));
            Assert.AreEqual(0, c.KindFor(0, 0.05), "no shields in the first wave");
            Assert.AreEqual(1, c.KindFor(1, 0.05));
            Assert.AreEqual(0, c.KindFor(1, 0.25), "no splitters before the third wave");
            Assert.AreEqual(2, c.KindFor(2, 0.25));
            Assert.AreEqual(0, c.KindFor(4, 0.9));
            Assert.AreEqual(0, new GameConfig().KindFor(4, 0.0), "plain configs (tests, sandbox) only spawn drifters");
        }

        [Test]
        public void ExtraWordsAvoidScreenAndPreferCalmWordsWithoutTouchingTheCycle()
        {
            var ids = new[] { "a", "b", "c", "d", "e" };
            var deck = new VocabularyDeck(ids, 5, 5, 10, new[] { "e" });
            string first = deck.Next(null);
            for (int i = 0; i < 50; i++)
            {
                string x = deck.Extra(new HashSet<string> { "a", "b" });
                Assert.IsTrue(x != "a" && x != "b" && x != first && x != "e", x);
            }
            Assert.IsNull(deck.Extra(new HashSet<string>(ids)), "nothing fits");
            var fresh = new VocabularyDeck(ids, 5, 5, 10, new[] { "e" });
            Assert.AreEqual("e", fresh.Extra(new HashSet<string> { "a", "b", "c", "d" }), "weak words only when nothing else fits");
            Assert.IsNull(deck.Extra(null, id => id.Length > 3));
            var rest = new List<string>();
            while (!deck.Exhausted) rest.Add(deck.Next(null));
            Assert.AreEqual(9, rest.Count, "extras never count as spawns");
        }
    }
}
