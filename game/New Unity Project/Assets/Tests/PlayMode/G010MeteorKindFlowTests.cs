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
    /// <summary>R-004 S2 (D-078): Shielded and Splitter meteors in the real scene with the reviewed v47 pack (read-only).</summary>
    public class G010MeteorKindFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";

        static MeteorDefenseController G => Object.FindFirstObjectByType<MeteorDefenseController>();

        static GameConfig Cfg(float shield, float split, int spawns = 3) => new GameConfig
        {
            FirstSpawnDelay = 0.05f, MinSpawnInterval = 0.3f, MaxConcurrent = 1, SessionSpawns = spawns, StartingHp = 4,
            ShieldChance = shield, SplitChance = split, ShieldFromWave = 0, SplitFromWave = 0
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

        static IEnumerator WaitFor(System.Func<bool> ok, float seconds = 8f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!ok() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(ok(), "condition not reached in time");
        }

        [TearDown]
        public void Reset()
        {
            MeteorDefenseController.ConfigOverride = null;
            GameConfig.Selected = new GameConfig();
            Time.timeScale = 1f;
            MotionSettings.Reduced = false;
        }

        [UnityTest]
        public IEnumerator ShieldWordFirstThenCoreWord()
        {
            yield return Start(Cfg(1f, 0f));
            yield return WaitFor(() => G.Active.Count == 1);
            var m = G.Active[0];
            Assert.IsTrue(G.Session.IsShielded(m.Id));
            Assert.AreNotEqual(m.Core.ItemId, m.Item.ItemId, "the shield carries another word");
            Assert.IsNotNull(m.ShieldRing);
            StringAssert.Contains("KHIÊN", m.Clue.text);
            G.SelectTarget(m.Id);
            Assert.IsFalse(G.Submit(m.Core.SourceText), "the core word does not pass the shield");
            Assert.IsTrue(G.Submit(m.Item.SourceText));
            Assert.IsFalse(G.Session.IsShielded(m.Id));
            Assert.AreSame(m.Core, m.Item, "now the meteor's own word");
            Assert.IsNull(m.ShieldRing);
            Assert.AreEqual((1, 0), (G.Session.ShieldBreaks, G.Session.Correct));
            Assert.IsTrue(G.Submit(m.Item.SourceText));
            Assert.AreEqual(1, G.Session.Correct);
        }

        [UnityTest]
        public IEnumerator SplitterLeavesTwoSlowerFragmentsWithOtherWords()
        {
            yield return Start(Cfg(0f, 1f, spawns: 1));
            yield return WaitFor(() => G.Active.Count == 1);
            var m = G.Active[0];
            Assert.IsTrue(m.Splitter);
            float speed = m.FallSpeed;
            G.SelectTarget(m.Id);
            Assert.IsTrue(G.Submit(m.Item.SourceText));
            Assert.AreEqual(SessionState.Playing, G.Session.State, "the session waits for the fragments");
            Assert.AreEqual(2, G.Active.Count);
            Assert.IsTrue(G.Active.All(f => f.Fragment && G.Session.IsFragment(f.Id)));
            Assert.IsTrue(G.Active.All(f => f.Item.ItemId != m.Item.ItemId), "fragments carry other words");
            Assert.AreEqual(2, G.Active.Select(f => f.Item.ItemId).Distinct().Count());
            Assert.IsTrue(G.Active.All(f => Mathf.Approximately(f.FallSpeed, speed * GameConfig.FragmentSpeedFactor)));
            var f0 = G.Active[0];
            G.ForceToLine(f0);
            yield return null;
            yield return null;
            Assert.AreEqual((4, 1), (G.Session.Hp, G.Session.Missed), "a fragment breach costs no HP");
            var f1 = G.Active.Single();
            G.SelectTarget(f1.Id);
            Assert.IsTrue(G.Submit(f1.Item.SourceText));
            Assert.AreEqual(SessionState.Victory, G.Session.State);
            StringAssert.Contains("đã xử lý 1 / 1", G.ResultsText());
        }
    }
}
