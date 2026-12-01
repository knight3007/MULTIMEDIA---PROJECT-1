using System.Collections;
using System.IO;
using System.Linq;
using MP1.Content;
using MP1.Core;
using MP1.Game;
using MP1.Library;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MP1.Tests
{
    /// <summary>R-004 S5 bosses in the real scene with the reviewed v47 pack.</summary>
    public class G010BossFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";
        static MeteorDefenseController G => Object.FindFirstObjectByType<MeteorDefenseController>();

        static GameConfig Cfg() => new GameConfig
        {
            FirstSpawnDelay = 0.5f, MinSpawnInterval = 0.2f, SessionSpawns = 2, ItemsPerWave = 2,
            MaxConcurrent = 2, StartingHp = 3, Bosses = true, Events = false, BossSeconds = 75f
        };

        static IEnumerator Start(GameConfig config)
        {
            var repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository not reachable");
            var r = ContentPackReader.Load(Path.Combine(repo, V47));
            if (!r.Ok) Assert.Ignore("pack missing");
            LearningSession.Select(PackEligibility.Evaluate(r.Pack), LearningMode.EnglishToVietnamese);
            MeteorDefenseController.ConfigOverride = config;
            yield return SceneManager.LoadSceneAsync(GameEntry.SceneName);
            Camera.main.aspect = 16f / 9f;
            yield return null;
        }

        static IEnumerator Until(System.Func<bool> ok, float seconds = 8f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ok() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(ok(), "condition not reached in time");
        }

        static void Answer(MeteorView m)
        {
            G.SelectTarget(m.Id);
            Assert.IsTrue(G.Submit(m.Item.SourceText));
        }

        [TearDown]
        public void Reset()
        {
            MeteorDefenseController.ConfigOverride = null;
            MeteorDefenseController.ForceWaveEvent = null;
            MeteorDefenseController.ForceBoss = null;
            GameConfig.Selected = new GameConfig();
            Time.timeScale = 1f;
            MotionSettings.Reduced = false;
        }

        [UnityTest]
        public IEnumerator WardenFourAnswersWinAndAwardBonus()
        {
            yield return Start(Cfg());
            G.StartBoss(BossKind.CometWarden);
            int score = G.Session.Score;
            for (int i = 0; i < 4; i++)
            {
                yield return Until(() => G.BossParts.Count == 1);
                Assert.IsTrue(G.BossParts[0].BossPart);
                Answer(G.BossParts[0]);
            }
            Assert.IsTrue(G.Boss.Won);
            Assert.AreEqual(1, G.Session.BossesDefeated);
            Assert.GreaterOrEqual(G.Session.Score - score, 400);
        }

        [UnityTest]
        public IEnumerator WardenEscapeMissesWithoutHpLoss()
        {
            yield return Start(Cfg());
            G.StartBoss(BossKind.CometWarden);
            yield return Until(() => G.BossParts.Count == 1);
            int hp = G.Session.Hp, missed = G.Session.Missed;
            G.BossParts[0].transform.position = new Vector3(40f, 0.6f, 0f);
            yield return Until(() => G.Boss.PassesMissed == 1);
            Assert.AreEqual(hp, G.Session.Hp);
            Assert.AreEqual(missed + 1, G.Session.Missed);
            Assert.IsTrue(G.JamActive, "an escaped UFO jams the screen (owner, 2026-12-01)");
        }

        [UnityTest]
        public IEnumerator LeviathanPhasesHoldVictoryUntilFinalCoreAndSupportResolve()
        {
            yield return Start(Cfg());
            G.StartBoss(BossKind.Leviathan);
            Assert.IsTrue(G.Session.HoldVictory);
            for (int i = 0; i < 3; i++) Answer(G.BossParts.First(m => m.Tag.StartsWith("GIÁP")));
            Assert.AreEqual(BossPhase.Core, G.Boss.Phase);
            for (int i = 0; i < 3; i++) Answer(G.BossParts.Single());
            Assert.AreEqual(BossPhase.Support, G.Boss.Phase);
            Assert.AreEqual(SessionState.Playing, G.Session.State);
            Answer(G.BossParts.Single());
            Assert.AreEqual((BossPhase.Defeated, 1), (G.Boss.Phase, G.Session.BossesDefeated));
            float end = Time.realtimeSinceStartup + 8f;
            while (G.Session.State == SessionState.Playing && Time.realtimeSinceStartup < end)
            {
                foreach (var m in G.Active.ToList()) if (G.Session.State == SessionState.Playing) Answer(m);
                yield return null;
            }
            Assert.AreEqual(SessionState.Victory, G.Session.State);
        }

        [UnityTest]
        public IEnumerator LeviathanBodyHitCostsHpAndPushesBack()
        {
            yield return Start(Cfg());
            G.StartBoss(BossKind.Leviathan);
            int hp = G.Session.Hp;
            G.BossBody.transform.position = new Vector3(0f, -2f, 0f);
            yield return Until(() => G.Session.Hp == hp - 1);
            Assert.Greater(G.BossBody.BottomY, -3.3f);
            G.Grant(PowerUp.ShieldCell);
            G.BossBody.transform.position = new Vector3(0f, -2f, 0f);
            yield return Until(() => G.Session.ShieldBlocks == 1);
            Assert.AreEqual(hp - 1, G.Session.Hp);
        }

        [UnityTest]
        public IEnumerator WrongCoreEnterClosesForTwoScaledSeconds()
        {
            yield return Start(Cfg());
            G.StartBoss(BossKind.Leviathan);
            for (int i = 0; i < 3; i++) Answer(G.BossParts.First(m => m.Tag.StartsWith("GIÁP")));
            var core = G.BossParts.Single();
            G.SelectTarget(core.Id);
            Assert.IsFalse(G.Submit("wrong answer"));
            Assert.IsFalse(G.Submit(core.Item.SourceText));
            Assert.AreEqual(3, G.Boss.CoreWordsLeft);
            Time.timeScale = 10f;
            yield return Until(() => G.Boss.CoreOpen(Time.time), 3f);
            Assert.IsTrue(G.Submit(core.Item.SourceText));
        }
    }
}
