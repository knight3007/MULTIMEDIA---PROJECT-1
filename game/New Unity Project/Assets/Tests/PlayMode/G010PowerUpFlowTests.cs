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
    /// <summary>R-004 S4 (D-080): power-ups in the real scene with the reviewed v47 pack (read-only).</summary>
    public class G010PowerUpFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";

        static MeteorDefenseController G => Object.FindFirstObjectByType<MeteorDefenseController>();

        static GameConfig Cfg() => new GameConfig
        {
            FirstSpawnDelay = 0.05f, MinSpawnInterval = 0.3f, MaxConcurrent = 2, SessionSpawns = 10, StartingHp = 3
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

        [TearDown]
        public void Reset()
        {
            MeteorDefenseController.ConfigOverride = null;
            GameConfig.Selected = new GameConfig();
            Time.timeScale = 1f;
            MotionSettings.Reduced = false;
        }

        [UnityTest]
        public IEnumerator TimeBubbleSlowsEveryMeteorThenWearsOff()
        {
            yield return Start(Cfg());
            yield return Until(() => G.Active.Count >= 1);
            G.Grant(PowerUp.TimeBubble);
            Assert.AreEqual(1, G.Stored(PowerUp.TimeBubble));
            Assert.IsFalse(G.BubbleActive);
            Assert.IsTrue(G.PressPowerKeyForTests(1));
            Assert.AreEqual(0, G.Stored(PowerUp.TimeBubble));
            yield return null;
            Assert.IsTrue(G.BubbleActive);
            Assert.IsTrue(G.BubbleOverlayVisible);
            Assert.Greater(G.ActivePowerChips, 0);
            Assert.IsTrue(G.Active.All(m => Mathf.Approximately(m.SpeedScale, MeteorDefenseController.BubbleScale)));
            Time.timeScale = 8f;
            yield return Until(() => !G.BubbleActive, 4f);
            yield return null;
            Time.timeScale = 1f;
            Assert.IsTrue(G.Active.All(m => Mathf.Approximately(m.SpeedScale, 1f)));
            Assert.IsFalse(G.BubbleOverlayVisible);
            Assert.AreEqual(0, G.ActivePowerChips);
        }

        [UnityTest]
        public IEnumerator SlotsCapAtTwoAndGuardRefusesWhileArmed()
        {
            yield return Start(Cfg());
            G.Grant(PowerUp.ComboGuard); G.Grant(PowerUp.ComboGuard); G.Grant(PowerUp.ComboGuard);
            Assert.AreEqual(2, G.Stored(PowerUp.ComboGuard));
            Assert.IsTrue(G.PressPowerKeyForTests(3));
            Assert.AreEqual(1, G.Stored(PowerUp.ComboGuard));
            Assert.IsFalse(G.PressPowerKeyForTests(3));
            Assert.AreEqual(1, G.Stored(PowerUp.ComboGuard));
        }

        [UnityTest]
        public IEnumerator ShieldCellBlocksABreach()
        {
            yield return Start(Cfg());
            yield return Until(() => G.Active.Count >= 1);
            G.Grant(PowerUp.ShieldCell);
            Assert.IsTrue(G.ShieldBarrierVisible);
            Assert.Greater(G.ActivePowerChips, 0);
            G.ForceToLine(G.Active[0]);
            yield return Until(() => G.Session.Missed == 1);
            Assert.AreEqual((3, 0, 1), (G.Session.Hp, G.Session.ShieldCells, G.Session.ShieldBlocks));
            Assert.IsFalse(G.ShieldBarrierVisible);
        }

        [UnityTest]
        public IEnumerator ChainSparkBreaksTheNearestShield()
        {
            var cfg = Cfg(); cfg.ShieldChance = 1f; cfg.ShieldFromWave = 0;
            yield return Start(cfg);
            yield return Until(() => G.Active.Count(m => G.Session.IsShielded(m.Id)) >= 2);
            G.Grant(PowerUp.ChainSpark);
            Assert.IsTrue(G.UsePower(PowerUp.ChainSpark));
            var a = G.Active.First(m => G.Session.IsShielded(m.Id));
            var b = G.Active.First(m => m != a && G.Session.IsShielded(m.Id));
            G.SelectTarget(a.Id);
            Assert.IsTrue(G.Submit(a.Item.SourceText));   // shield word
            Assert.IsTrue(G.Submit(a.Item.SourceText));   // core word: kill sparks
            Assert.IsFalse(G.Session.IsShielded(b.Id), "the other meteor's shield is gone");
            Assert.AreSame(b.Core, b.Item);
            Assert.AreEqual(1, G.Session.ShieldBreaks, "only the typed shield counts as recalled");
        }

        [UnityTest]
        public IEnumerator RecallBeaconCuesWeakWordsForSeventyFivePercent()
        {
            yield return Start(Cfg());
            yield return Until(() => G.Active.Count >= 1);
            var first = G.Active[0];
            string weakId = first.Item.ItemId;
            G.ForceToLine(first);
            yield return Until(() => G.Session.Missed == 1);   // now weak in this run, and it echoes back
            G.Grant(PowerUp.RecallBeacon);
            Assert.IsTrue(G.UsePower(PowerUp.RecallBeacon));
            Assert.AreEqual(MeteorDefenseController.RecallCharges, G.RecallLeft);
            float end = Time.realtimeSinceStartup + 15f;
            while (!G.Active.Any(m => m.Core.ItemId == weakId) && Time.realtimeSinceStartup < end)
            {
                foreach (var o in G.Active.Where(m => m.Core.ItemId != weakId).ToList()) { G.SelectTarget(o.Id); G.Submit(o.Item.SourceText); }
                yield return null;
            }
            Assert.IsTrue(G.Active.Any(m => m.Core.ItemId == weakId), "the missed word came back");
            var cued = G.Active.First(m => m.Core.ItemId == weakId);
            Assert.IsTrue(cued.Cue);
            Assert.IsTrue(G.Session.IsAssisted(cued.Id));
            StringAssert.Contains("ĐÈN NHỚ", cued.Clue.text);
            Assert.Less(G.RecallLeft, MeteorDefenseController.RecallCharges, "a charge was used (words marked Chưa thuộc by other tests may use one too)");
            int before = G.Session.Score, full = G.Config.PointsFor(G.Session.Combo);
            G.SelectTarget(cued.Id);
            Assert.IsTrue(G.Submit(cued.Item.SourceText));
            Assert.AreEqual(full * 75 / 100, G.Session.Score - before, "75% of the normal points");
        }
    }
}
