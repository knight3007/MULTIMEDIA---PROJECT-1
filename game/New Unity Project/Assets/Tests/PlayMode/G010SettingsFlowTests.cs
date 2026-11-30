using System.Collections;
using System.IO;
using System.Linq;
using MP1.Content;
using MP1.Game;
using MP1.Library;
using MP1.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MP1.Tests
{
    /// <summary>R-004 S6 settings in the generated menu and their effect on gameplay.</summary>
    public class G010SettingsFlowTests
    {
        const string V47 = "reports/EXCEL_15_SMOKE/run-bc2d5460-d9d6-4cef-8cae-1a9601ae7291/content_pack_v47_reviewed/content_pack.json";
        int oldFlash;
        bool oldSlow, hadFlash, hadSlow;

        [SetUp]
        public void SavePrefs()
        {
            hadFlash = PlayerPrefs.HasKey("mp1.flash_level");
            hadSlow = PlayerPrefs.HasKey("mp1.slow_vocabulary");
            oldFlash = GameSettings.FlashLevel;
            oldSlow = GameSettings.SlowVocabulary;
        }

        [TearDown]
        public void RestorePrefs()
        {
            if (hadFlash) GameSettings.FlashLevel = oldFlash; else PlayerPrefs.DeleteKey("mp1.flash_level");
            if (hadSlow) GameSettings.SlowVocabulary = oldSlow; else PlayerPrefs.DeleteKey("mp1.slow_vocabulary");
            PlayerPrefs.Save();
            MeteorDefenseController.ConfigOverride = null;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator MenuButtonsCycleAndPersist()
        {
            GameSettings.FlashLevel = 2;
            GameSettings.SlowVocabulary = false;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Button Find(string name) => buttons.Single(b => b.name == name);
            var view = Object.FindFirstObjectByType<SettingsView>(FindObjectsInactive.Include);
            Find("Settings").onClick.Invoke();
            Assert.IsTrue(view.IsOpen);
            var flash = Find("FlashLevel");
            foreach (var step in new[] { (1, "GIẢM"), (0, "TẮT"), (2, "BÌNH THƯỜNG") })
            {
                flash.onClick.Invoke();
                Assert.AreEqual(step.Item1, GameSettings.FlashLevel);
                StringAssert.Contains(step.Item2, flash.GetComponentInChildren<TMP_Text>().text);
            }
            var slow = Find("SlowVocabulary");
            slow.onClick.Invoke();
            Assert.IsTrue(GameSettings.SlowVocabulary);
            StringAssert.Contains("BẬT", slow.GetComponentInChildren<TMP_Text>().text);
            Find("CloseSettings").onClick.Invoke();
            Assert.IsFalse(view.IsOpen);
        }

        [UnityTest]
        public IEnumerator SlowVocabularyReducesFirstMeteorSpeed()
        {
            var repo = VocabularyLibraryController.RepoRoot;
            if (repo == null) Assert.Ignore("repository not reachable");
            var r = ContentPackReader.Load(Path.Combine(repo, V47));
            if (!r.Ok) Assert.Ignore("pack missing");
            LearningSession.Select(PackEligibility.Evaluate(r.Pack), LearningMode.EnglishToVietnamese);
            var cfg = new GameConfig { FirstSpawnDelay = 0.05f, BaseFallSeconds = 40f, MinSpawnInterval = 0.3f };
            GameSettings.SlowVocabulary = true;
            MeteorDefenseController.ConfigOverride = cfg;
            yield return SceneManager.LoadSceneAsync(GameEntry.SceneName);
            Camera.main.aspect = 16f / 9f;
            float end = Time.realtimeSinceStartup + 8f;
            MeteorDefenseController g = null;
            while ((g = Object.FindFirstObjectByType<MeteorDefenseController>()) == null || g.Active.Count == 0)
            {
                if (Time.realtimeSinceStartup >= end) Assert.Fail("first meteor did not spawn");
                yield return null;
            }
            var m = g.Active[0];
            float expected = (m.transform.position.y - (-3.3f) - m.Radius) / (cfg.FallSeconds(m.Item.SourceText, 0) * 1.3f);
            Assert.AreEqual(expected, m.FallSpeed, expected * 0.02f);
            Assert.AreEqual(cfg.BaseFallSeconds * 1.3f, g.Config.BaseFallSeconds, 1e-4f);
        }
    }
}
