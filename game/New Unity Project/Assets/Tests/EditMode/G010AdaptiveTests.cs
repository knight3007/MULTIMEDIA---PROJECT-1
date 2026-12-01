using System;
using System.IO;
using MP1.Game;
using MP1.UI;
using NUnit.Framework;
using UnityEngine;

namespace MP1.Tests
{
    /// <summary>R-004 S6 pressure, settings and history compatibility.</summary>
    public class G010AdaptiveTests
    {
        int flash, slow;
        bool hadFlash, hadSlow;

        [SetUp]
        public void SavePrefs()
        {
            hadFlash = PlayerPrefs.HasKey("mp1.flash_level");
            hadSlow = PlayerPrefs.HasKey("mp1.slow_vocabulary");
            flash = GameSettings.FlashLevel;
            slow = GameSettings.SlowVocabulary ? 1 : 0;
        }

        [TearDown]
        public void RestorePrefs()
        {
            if (hadFlash) GameSettings.FlashLevel = flash; else PlayerPrefs.DeleteKey("mp1.flash_level");
            if (hadSlow) GameSettings.SlowVocabulary = slow == 1; else PlayerPrefs.DeleteKey("mp1.slow_vocabulary");
            PlayerPrefs.Save();
        }

        static void Fast(AdaptivePressure p, double at)
        {
            for (int i = 0; i < 5; i++) p.Record(at - 4 + i, true, 1);
        }

        [Test]
        public void FastWindowsRaiseToCapAndSparseWindowsDoNot()
        {
            var p = new AdaptivePressure(1.2);
            Fast(p, 29);
            Assert.IsFalse(p.Tick(29.9));
            Assert.AreEqual(1, p.Factor);
            for (int t = 30; t <= 180; t += 30)
            {
                if (t > 30) Fast(p, t - 1);
                Assert.IsFalse(p.Tick(t));
            }
            Assert.AreEqual(1.25, p.Factor, 1e-6);
            Assert.AreEqual(5, p.Steps);
            var sparse = new AdaptivePressure(1.2);
            for (int i = 0; i < 4; i++) sparse.Record(20 + i, true, 0.5);
            sparse.Tick(30);
            Assert.AreEqual(1, sparse.Factor);
        }

        [Test]
        public void HighComboRaisesPressureSlowly()
        {
            var p = new AdaptivePressure(1.2);
            for (int i = 0; i < 6; i++) p.Record(20 + i, true, 3.0);   // slow but accurate: no speed raise
            p.Tick(30, 5);
            Assert.AreEqual(1, p.Factor, 1e-6, "combo below 10 does nothing");
            for (int i = 0; i < 6; i++) p.Record(50 + i, true, 3.0);
            p.Tick(60, 12);
            Assert.AreEqual(1.05, p.Factor, 1e-6);
            for (int i = 0; i < 6; i++) p.Record(80 + i, true, 3.0);
            p.Tick(90, 25);
            Assert.AreEqual(1.15, p.Factor, 1e-6);
            for (int i = 0; i < 6; i++) p.Record(110 + i, true, 3.0);
            p.Tick(120, 30);
            Assert.AreEqual(1.25, p.Factor, 1e-6, "capped");
        }

        [Test]
        public void MissesLowerToFloorAndRequestRelief()
        {
            var p = new AdaptivePressure(1.2);
            for (int t = 30; t <= 120; t += 30)
            {
                for (int i = 0; i < 3; i++) p.Record(t - 3 + i, false, 0);
                Assert.IsTrue(p.Tick(t));
            }
            Assert.AreEqual(0.8, p.Factor, 1e-6);
            Assert.AreEqual(2, p.Steps);
            Assert.AreEqual(0.8, p.MinFactorSeen, 1e-6);
        }

        [Test]
        public void JapaneseThresholdAndStatistics()
        {
            var en = new AdaptivePressure(1.2);
            var ja = new AdaptivePressure(1.9);
            for (int i = 0; i < 5; i++) { en.Record(20 + i, true, 1.5); ja.Record(20 + i, true, 1.5); }
            en.Tick(30); ja.Tick(30);
            Assert.AreEqual(1, en.Factor);
            Assert.AreEqual(1.05, ja.Factor, 1e-6);
            Assert.AreEqual(2.5, AdaptivePressure.Median(new double[] { 4, 1, 3, 2 }));
            Assert.AreEqual(3.7, AdaptivePressure.Percentile(new double[] { 4, 1, 3, 2 }, 0.9), 1e-6);
            Assert.AreEqual(0, AdaptivePressure.Median(Array.Empty<double>()));
        }

        [Test]
        public void PresetsAndSettings()
        {
            Assert.IsFalse(new GameConfig().Adaptive);
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
                Assert.AreEqual(d != Difficulty.Easy, new GameConfig().WithDifficulty(d).Adaptive);   // D-087: Expert is the old Hard, adaptive too
            for (int i = 0; i <= 2; i++)
            {
                GameSettings.FlashLevel = i;
                Assert.AreEqual(i, GameSettings.FlashLevel);
                Assert.AreEqual(i == 0 ? 0f : i == 1 ? 0.4f : 1f, GameSettings.FlashScale);
            }
            GameSettings.SlowVocabulary = true;
            Assert.IsTrue(GameSettings.SlowVocabulary);
            GameSettings.SlowVocabulary = false;
            Assert.IsFalse(GameSettings.SlowVocabulary);
        }

        [Test]
        public void HistoryNewFieldsRoundTripAndOldLineParses()
        {
            string path = Path.Combine(Path.GetTempPath(), "mp1_adapt_" + Guid.NewGuid().ToString("N") + ".jsonl");
            try
            {
                var r = new SessionRecord { pack_id = "pack", response_median_ms = 1200, response_p90_ms = 1700,
                    breaches = 2, assisted = 1, shield_breaks = 3, fragments = 4, pods_rescued = 5,
                    shield_blocks = 6, bosses_defeated = 1, events = new[] { "QuietOrbit", "Eclipse" },
                    power_ups = new[] { "ShieldCell" }, power_ups_used = new[] { "TimeBubble" }, power_ups_unused = 2,
                    pressure_min = 0.8f, pressure_max = 1.15f,
                    pressure_end = 1.05f, slow_vocabulary = true, flash_level = 1 };
                Assert.IsNull(LearningHistory.Append(r, path));
                var read = LearningHistory.Read(path)[0];
                Assert.AreEqual((1200, 1700, 2, 1, 3, 4, 5, 6, 1),
                    (read.response_median_ms, read.response_p90_ms, read.breaches, read.assisted,
                    read.shield_breaks, read.fragments, read.pods_rescued, read.shield_blocks, read.bosses_defeated));
                CollectionAssert.AreEqual(r.events, read.events);
                CollectionAssert.AreEqual(r.power_ups, read.power_ups);
                CollectionAssert.AreEqual(r.power_ups_used, read.power_ups_used);
                Assert.AreEqual(2, read.power_ups_unused);
                Assert.AreEqual((0.8f, 1.15f, 1.05f, true, 1),
                    (read.pressure_min, read.pressure_max, read.pressure_end, read.slow_vocabulary, read.flash_level));
                File.AppendAllText(path, "{\"schema\":1,\"pack_id\":\"old\",\"correct\":2}\n");
                Assert.AreEqual(2, LearningHistory.Read(path).Count);
                Assert.AreEqual(2, LearningHistory.Read(path)[1].correct);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
