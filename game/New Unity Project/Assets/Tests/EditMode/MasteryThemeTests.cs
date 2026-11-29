using System;
using System.IO;
using System.Linq;
using MP1.Game;
using MP1.Library;
using MP1.UI;
using NUnit.Framework;

namespace MP1.Tests
{
    public class MasteryThemeTests
    {
        string path;

        [SetUp] public void Setup()
        {
            path = Path.Combine(Path.GetTempPath(), "word-orbit-mastery-" + Guid.NewGuid().ToString("N"), "mastery_v1.json");
            MasteryStore.PathOverride = path;
        }

        [TearDown] public void Cleanup()
        {
            MasteryStore.PathOverride = null;
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path));
        }

        [Test] public void MasteryPersistsAndSeparatesPackItemMode()
        {
            Assert.IsFalse(MasteryStore.IsKnown("p", "a", "EN"));
            MasteryStore.Mark("p", "a", "EN", true);
            Assert.IsTrue(MasteryStore.IsKnown("p", "a", "EN"));
            Assert.IsFalse(MasteryStore.IsKnown("p", "a", "JA"));
            Assert.IsFalse(MasteryStore.IsKnown("other", "a", "EN"));
            MasteryStore.Mark("p", "a", "EN", false);
            Assert.IsFalse(MasteryStore.IsKnown("p", "a", "EN"));
            Assert.AreEqual(1, MasteryStore.Read().entries.Count);
        }

        [Test] public void WeightedCycleCoversEveryWordAndAvoidsImmediateRepeat()
        {
            var deck = new VocabularyDeck(new[] { "a", "b", "c" }, 7, 3, 5, new[] { "a", "b" });
            var draws = Enumerable.Range(0, 5).Select(_ => deck.Next(null)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "a", "a", "b", "b", "c" }, draws);
            Assert.AreEqual("c", draws[2], "an unmarked word follows the first weak pass, before repeat practice");
            for (int i = 1; i < draws.Length; i++) Assert.AreNotEqual(draws[i - 1], draws[i]);
        }

        [Test] public void ThemeHasReadableBodyAndDistinctActions()
        {
            Assert.GreaterOrEqual(UiTheme.BodySize, 18);
            Assert.AreNotEqual(UiTheme.Primary, UiTheme.Glass);
            Assert.AreEqual(204, (int)Math.Round(UiTheme.Glass.a * 255));
        }

        [Test] public void PlanetChoiceIsStableForPackId()
        {
            int first = VocabularyLibraryController.PlanetIndex("pack-alpha", 15);
            Assert.That(first, Is.InRange(0, 14));
            Assert.AreEqual(first, VocabularyLibraryController.PlanetIndex("pack-alpha", 15));
            Assert.AreEqual(-1, VocabularyLibraryController.PlanetIndex("pack-alpha", 0));
        }
    }
}
