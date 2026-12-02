using System.IO;
using System.IO.Compression;
using MP1.Library;
using NUnit.Framework;

namespace MP1.Tests
{
    public class StarterPackTests
    {
        string root, source, target;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "starter_" + System.Guid.NewGuid().ToString("N"));
            source = Path.Combine(root, "src");
            target = Path.Combine(root, "ContentPacks");
            string pack = Path.Combine(root, "build", "Từ cơ bản 1");
            Directory.CreateDirectory(Path.Combine(pack, "assets"));
            File.WriteAllText(Path.Combine(pack, "content_pack.json"), "{}");
            File.WriteAllText(Path.Combine(pack, "assets", "a.mp3"), "x");
            Directory.CreateDirectory(source);
            ZipFile.CreateFromDirectory(Path.Combine(root, "build"), Path.Combine(source, "starter_1.zip"));
        }

        [TearDown] public void TearDown() => Directory.Delete(root, true);

        [Test]
        public void FirstLaunchUnpacksOnceAndADeletedPackStaysDeleted()
        {
            Assert.AreEqual(1, StarterPacks.Install(source, target));
            string pack = Path.Combine(target, "Từ cơ bản 1");
            Assert.IsTrue(File.Exists(Path.Combine(pack, "content_pack.json")));
            Assert.IsTrue(File.Exists(Path.Combine(pack, "assets", "a.mp3")));
            Assert.IsFalse(Directory.Exists(Path.Combine(target, ".starter_tmp")));
            Assert.AreEqual(0, StarterPacks.Install(source, target), "second launch does nothing");
            Directory.Delete(pack, true);
            Assert.AreEqual(0, StarterPacks.Install(source, target));
            Assert.IsFalse(Directory.Exists(pack), "a pack the player deleted is not restored");
        }

        [Test]
        public void ExistingFolderIsNeverOverwrittenAndMissingSourceIsFine()
        {
            string mine = Path.Combine(target, "Từ cơ bản 1");
            Directory.CreateDirectory(mine);
            File.WriteAllText(Path.Combine(mine, "content_pack.json"), "mine");
            StarterPacks.Install(source, target);
            Assert.AreEqual("mine", File.ReadAllText(Path.Combine(mine, "content_pack.json")));
            Assert.AreEqual(0, StarterPacks.Install(Path.Combine(root, "none"), target));
        }
    }
}
