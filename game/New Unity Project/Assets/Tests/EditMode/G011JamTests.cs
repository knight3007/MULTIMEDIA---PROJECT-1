using System.Collections.Generic;
using System.IO;
using MP1.Game;
using NUnit.Framework;
using UnityEngine;

namespace MP1.Tests
{
    public class G011JamTests
    {
        [Test]
        public void DelaysAndTravelScaleWithDifficultyAndSlowVocabulary()
        {
            float[] fire = { 5f, 3.8f, 3.5f, 3.2f };   // D-087: Expert takes the old Hard rate
            float[] travel = { 5f, 4.1f, 3.9f, 3.6f };
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(fire[i], JamShots.NextFireDelay((Difficulty)i, false), 0.001f);
                Assert.AreEqual(fire[i] * 1.3f, JamShots.NextFireDelay((Difficulty)i, true), 0.001f);
                Assert.AreEqual(travel[i], JamShots.TravelSeconds((Difficulty)i, false), 0.001f);
                Assert.AreEqual(travel[i] * 1.3f, JamShots.TravelSeconds((Difficulty)i, true), 0.001f);
            }
            Assert.AreEqual(3, JamShots.MaxOnScreen);
            Assert.AreEqual(1.5f, JamShots.JamSeconds);
        }

        [Test]
        public void CharacterChoiceAvoidsShotsAndEnglishWordInitials()
        {
            var shots = new HashSet<char> { 'a', 'あ' };
            var initials = new HashSet<char> { 'b', 'c' };
            for (int i = 0; i < 100; i++)
            {
                char en = JamShots.PickChar(i, false, shots, initials);
                char ja = JamShots.PickChar(i, true, shots);
                Assert.IsTrue(en >= 'a' && en <= 'z');
                Assert.IsFalse(shots.Contains(en) || initials.Contains(en));
                Assert.IsTrue("あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん".Contains(ja.ToString()));
                Assert.IsFalse(shots.Contains(ja));
            }
        }

        [Test]
        public void TargetIdsAndFinalWaveRules()
        {
            Assert.Greater(JamShots.TargetId(1), 999999);
            Assert.IsTrue(JamShots.IsShot(JamShots.TargetId(1)));
            Assert.IsFalse(JamShots.IsShot(1));
            Assert.IsTrue(JamShots.IsFinalWave(5, 5));
            Assert.IsFalse(JamShots.IsFinalWave(4, 5));
            Assert.AreEqual(0.8f, GameConfig.FinalWaveSpawnFactor);
            Assert.AreEqual(1, GameConfig.FinalWaveCapBonus);
            Assert.AreEqual(1.5f, GameConfig.FinalWaveKindBoost);
        }

        [Test]
        public void TargetLineShowsMeteorShotHintAndJam()
        {
            Assert.AreEqual("MỤC TIÊU · <noparse>con mèo</noparse> · 2/4 chữ", JamShots.TargetLine("con mèo", 2, 4, '\0', false, false, false, false));
            Assert.AreEqual("<color=#FF4FD8>ĐẠN NHIỄU · gõ <b>k</b> để phá</color>", JamShots.TargetLine(null, 0, 0, 'k', false, false, false, false));
            StringAssert.Contains("mỗi chữ đúng = 1 phát bắn", JamShots.TargetLine(null, 0, 0, '\0', false, false, true, false));
            StringAssert.Contains("NHIỄU</color>", JamShots.TargetLine("mèo", 0, 3, '\0', false, false, false, true));
            StringAssert.DoesNotContain("mèo", JamShots.TargetLine("mèo", 0, 3, '\0', false, false, false, true));
        }

        [Test]
        public void HistoryCountersRoundTrip()
        {
            string dir = Path.Combine(Path.GetTempPath(), "g011_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "history.jsonl");
            try
            {
                var record = new SessionRecord { pack_id = "test", jam_shots_fired = 4, jam_shots_killed = 2, jams = 1 };
                Assert.IsNull(LearningHistory.Append(record, path));
                var read = LearningHistory.Read(path)[0];
                Assert.AreEqual((4, 2, 1), (read.jam_shots_fired, read.jam_shots_killed, read.jams));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
