using System;
using System.Collections.Generic;
using System.IO;
using MP1.Content;

namespace MP1.Pipeline
{
    public sealed class ReviewForm
    {
        readonly Dictionary<string, object> root;
        public List<object> Items => (List<object>)root["items"];
        ReviewForm(Dictionary<string, object> root) { this.root = root; }
        public static ReviewForm Load(string path)
        {
            var root = (Dictionary<string, object>)StrictJson.Parse(File.ReadAllText(path));
            if ((string)root["schema"] != "mp1_owner_pack_review_v1" || !(root["items"] is List<object>))
                throw new InvalidDataException("Mẫu duyệt không hợp lệ.");
            return new ReviewForm(root);
        }
        public void Set(string itemId, string decision, string semantic, string relevance, string visual, string pronunciation, string note)
        {
            if (decision != "approved" && decision != "rejected" && decision != "pending") throw new ArgumentException("Quyết định không hợp lệ.");
            foreach (string dimension in new[] { semantic, relevance, visual, pronunciation })
                if (dimension != "pass" && dimension != "fail" && dimension != "pending") throw new ArgumentException("Đánh giá không hợp lệ.");
            if (decision == "approved" && (semantic != "pass" || relevance != "pass" || visual != "pass" || pronunciation != "pass"))
                throw new InvalidOperationException("Cần đạt cả bốn tiêu chí trước khi duyệt.");
            foreach (var raw in Items)
            {
                if (!(raw is Dictionary<string, object> item) || (item["item_id"] as string) != itemId) continue;
                item["decision"] = decision;
                item["semantic_correctness"] = semantic;
                item["image_relevance"] = relevance;
                item["image_visual_quality"] = visual;
                item["audio_pronunciation"] = pronunciation;
                item["note"] = note ?? "";
                return;
            }
            throw new ArgumentException("Không tìm thấy mục duyệt.");
        }
        public void Save(string path)
        {
            root["basis"] = "Word Orbit G-009 in-game review: image viewed, English and Japanese audio played";
            JobStore.WriteAtomic(path, JsonText.Write(root));
        }
        public static string NextFreeName(string dir, string stem)
        {
            if (!DockerBridge.ValidName(stem)) throw new ArgumentException("Tên không hợp lệ.");
            string extension = Path.GetExtension(stem), basis = Path.GetFileNameWithoutExtension(stem);
            for (int n = 1; ; n++)
            {
                string name = basis + (n == 1 ? "" : "_" + n) + extension;
                if (!File.Exists(Path.Combine(dir, name)) && !Directory.Exists(Path.Combine(dir, name))) return name;
            }
        }
    }
}
