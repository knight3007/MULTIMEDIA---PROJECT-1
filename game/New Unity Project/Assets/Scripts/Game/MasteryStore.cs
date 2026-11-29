using System;
using System.Collections.Generic;
using System.IO;
using MP1.Pipeline;
using UnityEngine;

namespace MP1.Game
{
    [Serializable]
    public class MasteryEntry
    {
        public string pack_id, item_id, mode;
        public bool known;
    }

    [Serializable]
    public class MasteryData
    {
        public int schema = 1;
        public List<MasteryEntry> entries = new List<MasteryEntry>();
    }

    public static class MasteryStore
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "Mastery", "mastery_v1.json");
        public static string PathOverride;
        static string PathName => PathOverride ?? DefaultPath;

        static MasteryData Load(bool strict)
        {
            try
            {
                if (!File.Exists(PathName)) return new MasteryData();
                var data = JsonUtility.FromJson<MasteryData>(File.ReadAllText(PathName));
                if (data == null || data.schema != 1 || data.entries == null) throw new InvalidDataException("Unsupported mastery file.");
                return data;
            }
            catch (Exception e)
            {
                if (strict) throw;
                Debug.LogWarning("Mastery read: " + e.Message);
                return new MasteryData();
            }
        }

        public static MasteryData Read() => Load(false);

        /// <summary>Explicitly marked "Chưa thuộc" (an entry with known = false); unmarked words are not weak.</summary>
        public static bool IsWeak(string packId, string itemId, string mode)
        {
            return Read().entries.Exists(e => e.pack_id == packId && e.item_id == itemId && e.mode == mode && !e.known);
        }

        public static bool IsKnown(string packId, string itemId, string mode)
        {
            return Read().entries.Exists(e => e.pack_id == packId && e.item_id == itemId && e.mode == mode && e.known);
        }

        public static void Mark(string packId, string itemId, string mode, bool known)
        {
            if (string.IsNullOrEmpty(packId) || string.IsNullOrEmpty(itemId) || string.IsNullOrEmpty(mode)) throw new ArgumentException("Mastery key is empty.");
            var data = Load(true);
            var entry = data.entries.Find(e => e.pack_id == packId && e.item_id == itemId && e.mode == mode);
            if (entry == null) { entry = new MasteryEntry { pack_id = packId, item_id = itemId, mode = mode }; data.entries.Add(entry); }
            entry.known = known;
            JobStore.WriteAtomic(PathName, JsonUtility.ToJson(data, true));
        }

        public static int KnownCount(string packId, string mode, IEnumerable<string> ids)
        {
            var data = Read();
            int count = 0;
            foreach (var id in ids) if (data.entries.Exists(e => e.pack_id == packId && e.item_id == id && e.mode == mode && e.known)) count++;
            return count;
        }
    }
}
