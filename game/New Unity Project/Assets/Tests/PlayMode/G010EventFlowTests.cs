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
    /// <summary>R-004 S3 (D-079): forced wave events in the real scene with the reviewed v47 pack (read-only).</summary>
    public class G010EventFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";

        static MeteorDefenseController G => Object.FindFirstObjectByType<MeteorDefenseController>();

        // Two waves of two spawns: wave 2 gets the forced event.
        static GameConfig Cfg() => new GameConfig
        {
            FirstSpawnDelay = 0.05f, MinSpawnInterval = 0.2f, MaxConcurrent = 2, SessionSpawns = 6, ItemsPerWave = 3, WavePauseSeconds = 0.1f,
            StartingHp = 3, Events = true
        };

        static IEnumerator Start(GameConfig config, RunEvent forced)
        {
            var repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository not reachable");
            var r = ContentPackReader.Load(Path.Combine(repo, V47));
            if (!r.Ok) Assert.Ignore("pack missing");
            LearningSession.Select(PackEligibility.Evaluate(r.Pack), LearningMode.EnglishToVietnamese);
            MeteorDefenseController.ConfigOverride = config;
            MeteorDefenseController.ForceWaveEvent = forced;
            yield return SceneManager.LoadSceneAsync(GameEntry.SceneName);
            Camera.main.aspect = 16f / 9f;
            yield return null;
        }

        static IEnumerator Until(System.Func<bool> ok, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ok() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(ok(), "condition not reached in time");
        }

        static void KillAllMain() { foreach (var m in G.Active.Where(a => !a.Pod).ToList()) { G.SelectTarget(m.Id); G.Submit(m.Item.SourceText); } }

        IEnumerator ClearFirstWave(int perWave = 3)
        {
            while (G.Session.Spawned < perWave || G.Session.ActiveCount > 0)
            {
                KillAllMain();
                yield return null;
                if (G.Session.IsOver) yield break;
            }
        }

        [TearDown]
        public void Reset()
        {
            MeteorDefenseController.ConfigOverride = null;
            MeteorDefenseController.ForceWaveEvent = null;
            GameConfig.Selected = new GameConfig();
            Time.timeScale = 1f;
            MotionSettings.Reduced = false;
        }

        [UnityTest]
        public IEnumerator RescueBeaconPodHealsAfterTwoWords()
        {
            yield return Start(Cfg(), RunEvent.RescueBeacon);
            yield return Until(() => G.Session.Spawned >= 1);
            var first = G.Active[0];
            G.ForceToLine(first);
            yield return Until(() => G.Session.Hp == 2);
            yield return ClearFirstWave();
            yield return Until(() => G.Active.Any(m => m.Pod));
            var pod = G.Active.Single(m => m.Pod);
            Assert.IsTrue(G.Session.IsShielded(pod.Id), "a beacon has two words");
            StringAssert.Contains("CỨU HỘ", pod.Clue.text);
            Assert.Greater(pod.DriftX, 0f);
            G.SelectTarget(pod.Id);
            Assert.IsTrue(G.Submit(pod.Item.SourceText));
            Assert.IsTrue(G.Submit(pod.Item.SourceText));
            Assert.AreEqual((3, 1, 1), (G.Session.Hp, G.Session.Heals, G.Session.PodsRescued));
        }

        [UnityTest]
        public IEnumerator PodThatLeavesCostsNothing()
        {
            yield return Start(Cfg(), RunEvent.RescueBeacon);
            yield return ClearFirstWave();
            yield return Until(() => G.Active.Any(m => m.Pod));
            var pod = G.Active.Single(m => m.Pod);
            int hp = G.Session.Hp, missed = G.Session.Missed;
            pod.transform.position = new Vector3(40f, pod.transform.position.y, 0f);
            yield return null; yield return null;
            Assert.IsFalse(G.Active.Contains(pod));
            Assert.AreEqual((hp, missed), (G.Session.Hp, G.Session.Missed));
        }

        [UnityTest]
        public IEnumerator MeteorShowerSpeedsUpThenGivesQuietOrbitAndSupply()
        {
            var cfg = Cfg(); cfg.SessionSpawns = 20; cfg.ItemsPerWave = 10; cfg.MinSpawnInterval = 0.6f;
            yield return Start(cfg, RunEvent.MeteorShower);
            yield return ClearFirstWave(10);
            float wait = Time.realtimeSinceStartup + 10f;
            while (G.ActiveEvent != RunEvent.MeteorShower && Time.realtimeSinceStartup < wait) { KillAllMain(); yield return null; }
            Assert.AreEqual(RunEvent.MeteorShower, G.ActiveEvent);
            // Keep clearing until the shower ends; then a Quiet Orbit and a Supply Cache follow.
            float end = Time.realtimeSinceStartup + 25f;
            while (G.ActiveEvent == RunEvent.MeteorShower && !G.Session.IsOver && Time.realtimeSinceStartup < end) { KillAllMain(); yield return null; }
            Assert.IsTrue(G.Session.IsOver || G.ActiveEvent == RunEvent.QuietOrbit, $"after the shower: {G.ActiveEvent}");
            if (!G.Session.IsOver)
            {
                Assert.IsTrue(G.Active.Any(m => m.Pod && m.Clue.text.Contains("TIẾP TẾ")), "supply cache pod");
                Assert.IsTrue(G.Session.ProtectCombo);
                Assert.Greater(G.Session.BonusPoints, 0, "shower cleared: bonus");
            }
        }

        [UnityTest]
        public IEnumerator EclipseWaitsForTheChoiceAndDarkSideScoresMore()
        {
            yield return Start(Cfg(), RunEvent.Eclipse);
            yield return ClearFirstWave();
            yield return Until(() => G.Choosing);
            int spawned = G.Session.Spawned;
            float end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(spawned, G.Session.Spawned, "no spawns while choosing");
            Assert.IsTrue(G.ChoiceOverlayVisible, "the choice cards stay visible while choosing");
            StringAssert.Contains("NHẬT THỰC", G.BannerText);
            G.Grant(PowerUp.TimeBubble); G.Grant(PowerUp.RecallBeacon);
            Assert.IsFalse(G.PressPowerKeyForTests(1)); Assert.IsFalse(G.PressPowerKeyForTests(2));
            Assert.AreEqual(1, G.Stored(PowerUp.TimeBubble)); Assert.AreEqual(1, G.Stored(PowerUp.RecallBeacon));
            Assert.IsTrue(G.ChoiceOverlayVisible);
            Assert.AreEqual(MeteorDefenseController.EclipseSlow, Time.timeScale, 1e-3, "the game slows while the choice is open");
            Assert.IsNotNull(G.SafeChoiceButton);
            Assert.IsNotNull(G.DarkChoiceButton);
            G.DarkChoiceButton.onClick.Invoke();
            Assert.AreEqual(1.5, G.Session.ScoreFactor);
            yield return Until(() => !G.ChoiceOverlayVisible, 1f);
            yield return Until(() => Mathf.Approximately(Time.timeScale, 1f), 1f);
            yield return Until(() => G.Session.Spawned > spawned);
        }
    }
}
