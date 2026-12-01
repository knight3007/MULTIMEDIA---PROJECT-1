using System.Collections;
using System.IO;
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
    public class G011JamFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";
        static MeteorDefenseController G => Object.FindFirstObjectByType<MeteorDefenseController>();

        static IEnumerator StartBoss()
        {
            var repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository not reachable");
            var r = ContentPackReader.Load(Path.Combine(repo, V47));
            if (!r.Ok) Assert.Ignore("pack missing");
            LearningSession.Select(PackEligibility.Evaluate(r.Pack), LearningMode.EnglishToVietnamese);
            MeteorDefenseController.ConfigOverride = new GameConfig
            {
                FirstSpawnDelay = 30f, SessionSpawns = 2, ItemsPerWave = 2,
                MaxConcurrent = 2, StartingHp = 3, Bosses = true, Events = false, BossSeconds = 75f
            };
            yield return SceneManager.LoadSceneAsync(GameEntry.SceneName);
            Camera.main.aspect = 16f / 9f;
            yield return null;
            G.StartBoss(BossKind.CometWarden);
            Assert.AreEqual(1, G.BossParts.Count);
            G.BossParts[0].transform.position = new Vector3(0f, 0.6f, 0f);
            float end = Time.realtimeSinceStartup + 3f;
            while (G.JamShotsOnScreen.Count == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(1, G.JamShotsOnScreen.Count);
        }

        [TearDown]
        public void Reset()
        {
            MeteorDefenseController.ConfigOverride = null;
            MeteorDefenseController.ForceBoss = null;
            Time.timeScale = 1f;
            MotionSettings.Reduced = false;
        }

        [UnityTest]
        public IEnumerator OneLetterKillsShotAndAddsOnlyBonus()
        {
            yield return StartBoss();
            var shot = G.JamShotsOnScreen[0];
            int score = G.Session.Score, correct = G.Session.Correct, hits = G.Session.HitUnits;
            G.SelectTarget(G.BossParts[0].Id);
            G.TypeDraft(shot.Character.ToString());
            Assert.AreEqual(0, G.JamShotsOnScreen.Count);
            Assert.AreEqual("", G.CurrentInput);
            Assert.AreEqual(score + Mathf.RoundToInt(10f * G.Config.ScoreMultiplier), G.Session.Score);
            Assert.AreEqual((correct, hits), (G.Session.Correct, G.Session.HitUnits));
        }

        [UnityTest]
        public IEnumerator HitJamsCluesThenRestoresWithoutHpLoss()
        {
            yield return StartBoss();
            var target = G.BossParts[0];
            string clue = target.Clue.text;
            int hp = G.Session.Hp;
            G.JamShotsOnScreen[0].transform.position = new Vector3(0f, -3.4f, 0f);
            yield return null;
            Assert.IsTrue(G.JamActive);
            Assert.IsTrue(target.ClueJammed); Assert.AreNotEqual(clue, target.Clue.text);
            Assert.AreEqual(hp, G.Session.Hp);
            Time.timeScale = 5f;
            float end = Time.realtimeSinceStartup + JamShots.JamSeconds + 1f;
            while (G.JamActive && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(G.JamActive);
            Assert.AreEqual(clue, target.Clue.text);
            Assert.AreEqual(hp, G.Session.Hp);
        }

        [UnityTest]
        public IEnumerator TabTargetsShotAndTypingDestroysIt()
        {
            yield return StartBoss();
            int shotId = JamShots.TargetId(G.JamShotsOnScreen[0].Id);
            for (int i = 0; i < 4 && G.Target != shotId; i++) G.TabForTests();
            Assert.AreEqual(shotId, G.Target);
            char c = G.JamShotsOnScreen[0].Character;
            G.TypeDraft(c.ToString());
            Assert.AreEqual(0, G.JamShotsOnScreen.Count);
            Assert.AreNotEqual(shotId, G.Target);
        }

        [UnityTest]
        public IEnumerator FragmentBreachJamsWithoutHpLoss()
        {
            yield return StartBoss();
            var m = G.BossParts[0];
            m.Pod = false; m.BossPart = false;
            int fragment = G.Session.SpawnFragment(m.Core.ItemId);
            m.Id = fragment; m.Fragment = true;
            int hp = G.Session.Hp;
            G.ForceToLine(m);
            yield return null;
            Assert.IsTrue(G.JamActive);
            Assert.AreEqual(hp, G.Session.Hp);
        }

        [UnityTest]
        public IEnumerator SingleWaveStartsFinalBanner()
        {
            var repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository not reachable");
            var r = ContentPackReader.Load(Path.Combine(repo, V47));
            if (!r.Ok) Assert.Ignore("pack missing");
            LearningSession.Select(PackEligibility.Evaluate(r.Pack), LearningMode.EnglishToVietnamese);
            MeteorDefenseController.ConfigOverride = new GameConfig { WaveCount = 1, SessionSpawns = 2, ItemsPerWave = 2, FirstSpawnDelay = 30f, Bosses = false };
            yield return SceneManager.LoadSceneAsync(GameEntry.SceneName);
            yield return null;
            Assert.IsTrue(G.FinalWave);
            StringAssert.Contains("ĐỢT CUỐI", G.BannerText);
        }

        [UnityTest]
        public IEnumerator UnmatchedFirstLetterStillTypesWord()
        {
            yield return StartBoss();
            var target = G.BossParts[0];
            G.SelectTarget(target.Id);
            char first = char.ToLowerInvariant(target.Item.SourceText[0]);
            Assert.AreNotEqual(first, G.JamShotsOnScreen[0].Character);
            G.TypeDraft(first.ToString());
            Assert.AreEqual(first.ToString(), G.CurrentInput);
            Assert.AreEqual(1, G.JamShotsOnScreen.Count);
        }
    }
}
