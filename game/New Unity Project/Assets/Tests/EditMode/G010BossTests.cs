using MP1.Game;
using NUnit.Framework;

namespace MP1.Tests
{
    /// <summary>R-004 S5: boss phases, session gates, and preset timing.</summary>
    public class G010BossTests
    {
        [Test]
        public void WardenConsumesFourPassesAndMissesSlowTheNext()
        {
            var b = new BossFight(BossKind.CometWarden);
            Assert.AreEqual(BossPhase.Passes, b.Phase);
            b.NodeKilled(); b.CoreWordAnswered(); b.FinalWordAnswered();
            Assert.AreEqual(4, b.PassesLeft);
            b.PassAnswered(); b.PassMissed();
            Assert.AreEqual(6.6f, b.NextPassSeconds(6f), 0.001f);
            b.PassAnswered();
            Assert.AreEqual(BossPhase.Passes, b.Phase);
            b.PassAnswered();
            Assert.AreEqual((BossPhase.Defeated, false, 3, 1), (b.Phase, b.Won, b.PassesHit, b.PassesMissed));
            b.PassAnswered();
            Assert.AreEqual(0, b.PassesLeft);
            var perfect = new BossFight(BossKind.CometWarden);
            perfect.PassAnswered(); perfect.PassAnswered(); perfect.PassAnswered(); perfect.PassAnswered();
            Assert.IsTrue(perfect.Won);
        }

        [Test]
        public void LeviathanPhasesAndCoreLock()
        {
            var b = new BossFight(BossKind.Leviathan);
            b.PassAnswered(); b.CoreWordAnswered(); b.FinalWordAnswered();
            Assert.AreEqual((BossPhase.Nodes, 3), (b.Phase, b.NodesLeft));
            b.NodeKilled(); b.NodeKilled(); b.NodeKilled();
            Assert.AreEqual(BossPhase.Core, b.Phase);
            b.CloseCore(5);
            Assert.IsFalse(b.CoreOpen(6.99));
            Assert.IsTrue(b.CoreOpen(7));
            b.CoreWordAnswered(); b.CoreWordAnswered(); b.CoreWordAnswered();
            Assert.AreEqual((BossPhase.Support, 0), (b.Phase, b.CoreWordsLeft));
            b.NodeKilled(); b.CoreWordAnswered();
            Assert.AreEqual(BossPhase.Support, b.Phase);
            b.FinalWordAnswered();
            Assert.AreEqual((BossPhase.Defeated, true), (b.Phase, b.Won));
        }

        [Test]
        public void HoldVictoryWaitsForRelease()
        {
            var s = new MeteorDefenseSession(new GameConfig { SessionSpawns = 1, ItemsPerWave = 1 });
            s.HoldVictory = true; s.Start();
            s.ResolveCorrect(s.Spawn("a"));
            Assert.AreEqual(SessionState.Playing, s.State);
            s.ReleaseVictory();
            Assert.AreEqual(SessionState.Victory, s.State);
        }

        [Test]
        public void BossHitSpendsShieldThenHpAndEndsAtZero()
        {
            var s = new MeteorDefenseSession(new GameConfig { StartingHp = 2 });
            s.Start(); s.GrantShieldCell();
            Assert.IsFalse(s.BossHit());
            Assert.AreEqual((2, 0, 1), (s.Hp, s.ShieldCells, s.ShieldBlocks));
            Assert.IsTrue(s.BossHit());
            Assert.AreEqual(1, s.Hp);
            Assert.IsTrue(s.BossHit());
            Assert.AreEqual(SessionState.GameOver, s.State);
            Assert.IsFalse(s.BossHit());
            Assert.AreEqual(0, s.Hp);
        }

        [Test]
        public void BossBoundaryNeverPlansEclipse()
        {
            for (int seed = 0; seed < 400; seed++)
            {
                var d = new EventDirector(seed, 5);
                d.PlanWave(0); d.PlanWave(1);
                Assert.AreNotEqual(RunEvent.Eclipse, d.PlanWave(2, bossBoundary: true));
            }
        }

        [Test]
        public void PresetsEnableBossesAndSetDescentTimes()
        {
            Assert.IsFalse(new GameConfig().Bosses);
            Assert.AreEqual(1.3f, GameConfig.JapaneseBossFactor);
            float[] seconds = { 90f, 72f, 68f, 65f };   // D-087
            for (int i = 0; i < seconds.Length; i++)
            {
                var c = new GameConfig().WithDifficulty((Difficulty)i);
                Assert.IsTrue(c.Bosses);
                Assert.AreEqual(seconds[i], c.BossSeconds);
            }
        }
    }
}
