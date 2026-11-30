using System;
using System.Collections;
using System.Collections.Generic;
using MP1.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.Game
{
    /// <summary>R8b results screen: animated accuracy rings, count-up stat tiles, an outcome bar and a per-word error chart.
    /// Built at runtime from one snapshot of the finished session; F2 reduced motion shows the final state at once.</summary>
    public class ResultsView : MonoBehaviour
    {
        public struct WordRow { public string Label; public int Missed, WrongEnter, Typos; public int Total => Missed + WrongEnter + Typos; }

        public class Data
        {
            public bool Win;
            public int Score, MaxCombo, Hp, HpMax, Correct, Missed, WrongEnter, Typos, Seen, Total, Spawns;
            public double? WordAccuracy, TypingAccuracy, Coverage;
            public float Seconds;
            public string Summary = "";
            public List<WordRow> Words = new List<WordRow>();
        }

        [SerializeField] RectTransform root;
        [SerializeField] Sprite ringSprite, plateSprite, barSprite, badgeSprite;
        [SerializeField] TMP_FontAsset display, body;

        static readonly Color Cyan = new Color32(89, 216, 255, 255), Good = new Color32(131, 226, 177, 255), Bad = new Color32(255, 128, 128, 255),
            Amber = new Color32(242, 179, 107, 255), Yellow = new Color32(240, 220, 120, 255), Muted = new Color32(150, 172, 190, 255),
            Ink = new Color32(236, 242, 246, 255), Idle = new Color32(110, 130, 148, 255);

        const int MaxWordRows = 6;
        RectTransform content;
        public string Grade { get; private set; }
        public int WordRowsShown { get; private set; }

        /// <summary>S needs a won, miss-free game at 95%+; a lost defense caps the grade at C.</summary>
        public static string GradeFor(double? wordAccuracy, bool win, int missed)
        {
            double a = wordAccuracy ?? 0;
            string g = a >= 0.95 && win && missed == 0 ? "S" : a >= 0.85 ? "A" : a >= 0.7 ? "B" : a >= 0.5 ? "C" : "D";
            return !win && (g == "S" || g == "A" || g == "B") ? "C" : g;
        }

        public void Show(Data d)
        {
            StopAllCoroutines();
            if (content != null) Destroy(content.gameObject);
            content = new GameObject("Charts", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(root, false);
            content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one; content.sizeDelta = Vector2.zero;

            Text(d.Summary, 40, -92, 1420, 30, 19, Muted, body, TextAlignmentOptions.Center);
            Badge(d);

            Ring(0, "CHÍNH XÁC THEO TỪ", d.WordAccuracy, $"{d.Correct} đúng · {d.Missed} bỏ lỡ");
            Ring(1, "CHÍNH XÁC KHI GÕ", d.TypingAccuracy, $"{d.Typos} chữ gõ sai");
            Ring(2, "ĐỘ PHỦ TỪ VỰNG", d.Coverage, $"gặp {d.Seen} / {d.Total} từ");

            var t = TimeSpan.FromSeconds(d.Seconds);
            Tile(0, "ĐIỂM", d.Score, v => v.ToString("N0"), Cyan);
            Tile(1, "COMBO CAO NHẤT", d.MaxCombo, v => "×" + v, Cyan);
            Tile(2, "THỜI GIAN", (int)t.TotalSeconds, v => $"{v / 60:00}:{v % 60:00}", Cyan);
            Tile(3, "KHIÊN CÒN", d.Hp, v => $"{v} / {d.HpMax}", d.Hp > 0 ? Good : Bad);
            Tile(4, "TỪ ĐÚNG", d.Correct, v => v.ToString(), Good);
            Tile(5, "BỎ LỠ", d.Missed, v => v.ToString(), Bad);
            Tile(6, "ENTER SAI", d.WrongEnter, v => v.ToString(), Amber);
            Tile(7, "GÕ SAI CHỮ", d.Typos, v => v.ToString(), Yellow);

            Outcome(d);
            WordChart(d.Words);
        }

        // ---------- sections ----------

        void Badge(Data d)
        {
            Grade = GradeFor(d.WordAccuracy, d.Win, d.Missed);
            Color c = Grade == "S" ? Yellow : Grade == "A" ? Good : Grade == "B" ? Cyan : Grade == "C" ? Amber : Bad;
            var holder = Box("Grade", content, 1328, -16, 130, 130);
            var ring = Img("Ring", holder, badgeSprite, new Color(c.r, c.g, c.b, 0.9f)); Fill(ring.rectTransform);
            var letter = Text(Grade, 0, -10, 130, 90, 72, c, display, TextAlignmentOptions.Center, holder);
            Text("XẾP HẠNG", 0, -88, 130, 24, 13, Muted, display, TextAlignmentOptions.Center, holder).characterSpacing = 4;
            var g = holder.gameObject.AddComponent<CanvasGroup>();
            Run(1.5f, 0.45f, e =>
            {
                g.alpha = Mathf.Clamp01(e * 2f);
                holder.localScale = Vector3.one * Mathf.LerpUnclamped(1.7f, 1f, BackOut(e));
                ring.rectTransform.localEulerAngles = new Vector3(0, 0, -90f * (1f - e));
            });
            letter.raycastTarget = false;
        }

        void Ring(int i, string label, double? value, string caption)
        {
            float x = 40 + i * 225, size = 176;
            var holder = Box("Ring" + i, content, x + 12, -140, size, size);
            var track = Img("Track", holder, ringSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.14f)); Fill(track.rectTransform);
            float v = value.HasValue ? Mathf.Clamp01((float)value.Value) : 0f;
            Color c = !value.HasValue ? Idle : v >= 0.85f ? Good : v >= 0.6f ? Cyan : Amber;
            var fill = Img("Fill", holder, ringSprite, c); Fill(fill.rectTransform);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360; fill.fillOrigin = (int)Image.Origin360.Top; fill.fillClockwise = true;
            var pct = Text("", 0, -size / 2 + 26, size, 52, 40, Ink, display, TextAlignmentOptions.Center, holder);
            Text(label, x - 10, -326, 220, 24, 15, Cyan, display, TextAlignmentOptions.Center).characterSpacing = 3;
            Text(caption, x - 10, -352, 220, 24, 17, Muted, body, TextAlignmentOptions.Center);
            Run(0.15f + i * 0.15f, 0.9f, e =>
            {
                fill.fillAmount = v * e;
                pct.text = value.HasValue ? $"{Mathf.RoundToInt(v * 100 * e)}%" : "—";
            });
        }

        void Tile(int i, string label, int value, Func<int, string> format, Color accent)
        {
            float x = 740 + (i % 4) * 184, y = -140 - (i / 4) * 116;
            var tile = Box("Tile" + i, content, x, y, 168, 102);
            var plate = Img("Plate", tile, plateSprite, new Color32(8, 24, 44, 235)); plate.type = Image.Type.Sliced; Fill(plate.rectTransform);
            var strip = Img("Accent", tile, barSprite, accent);
            Place(strip.rectTransform, 0, 0, 4, 102);
            var num = Text("", 18, -12, 146, 50, 38, Ink, display, TextAlignmentOptions.Left, tile);
            num.enableAutoSizing = true; num.fontSizeMin = 22; num.fontSizeMax = 38;
            Text(label, 18, -66, 146, 24, 13, Muted, display, TextAlignmentOptions.Left, tile).characterSpacing = 3;
            var g = tile.gameObject.AddComponent<CanvasGroup>();
            Run(0.1f + i * 0.06f, 0.35f, e => { g.alpha = e; tile.anchoredPosition = new Vector2(x, y - 14f * (1f - e)); });
            Run(0.25f + i * 0.06f, 0.9f, e => num.text = format(Mathf.RoundToInt(value * e)));
        }

        void Outcome(Data d)
        {
            int unresolved = Mathf.Max(0, d.Spawns - d.Correct - d.Missed);
            float total = Mathf.Max(1, d.Correct + d.Missed + unresolved);
            Text($"KẾT QUẢ {d.Spawns} LƯỢT", 40, -394, 600, 26, 16, Cyan, display, TextAlignmentOptions.Left).characterSpacing = 4;
            Text($"<color=#83E2B1>Đúng {d.Correct}</color>     <color=#FF8080>Bỏ lỡ {d.Missed}</color>     <color=#8EA0B0>Chưa xử lý {unresolved}</color>",
                760, -394, 700, 26, 18, Ink, body, TextAlignmentOptions.Right).richText = true;
            const float w = 1420;
            var track = Img("OutcomeTrack", content, barSprite, new Color(1, 1, 1, 0.06f)); Place(track.rectTransform, 40, -426, w, 30);
            float x = 40, delay = 0.5f;
            foreach (var (n, c) in new[] { (d.Correct, Good), (d.Missed, Bad), (unresolved, Idle) })
            {
                if (n == 0) continue;
                float segW = w * n / total, sx = x;
                var seg = Img("Segment", content, barSprite, c); Place(seg.rectTransform, sx, -426, 0, 30);
                var lbl = Text(n.ToString(), sx, -426, segW, 30, 18, new Color32(6, 18, 30, 255), display, TextAlignmentOptions.Center);
                lbl.gameObject.SetActive(segW >= 40);
                float dur = 0.25f + 0.5f * n / total;
                Run(delay, dur, e => { seg.rectTransform.sizeDelta = new Vector2(segW * e, 30); lbl.alpha = e; });
                x += segW; delay += dur;
            }
        }

        void WordChart(List<WordRow> words)
        {
            var rows = new List<WordRow>(words);
            rows.Sort((a, b) => b.Missed != a.Missed ? b.Missed.CompareTo(a.Missed) : b.Total.CompareTo(a.Total));
            WordRowsShown = Mathf.Min(MaxWordRows, rows.Count);
            string more = rows.Count > MaxWordRows ? $" · {MaxWordRows} từ nặng nhất, +{rows.Count - MaxWordRows} từ khác" : "";
            Text($"TỪ CẦN ÔN ({rows.Count}){more}", 40, -490, 900, 26, 16, Cyan, display, TextAlignmentOptions.Left).characterSpacing = 4;
            if (rows.Count == 0)
            {
                var ok = Text("KHÔNG CÓ TỪ CẦN ÔN — PHÒNG TUYẾN HOÀN HẢO!", 40, -580, 1420, 90, 34, Good, display, TextAlignmentOptions.Center);
                ok.characterSpacing = 4;
                Run(0.9f, 0.5f, e => { ok.alpha = e; ok.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e); });
                return;
            }
            Text("<color=#FF8080>Bỏ lỡ</color>   <color=#F2B36B>Enter sai</color>   <color=#F0DC78>Gõ sai chữ</color>", 960, -490, 500, 26, 17, Ink, body, TextAlignmentOptions.Right).richText = true;
            const float barX = 520, barW = 720;
            int max = 4;
            for (int i = 0; i < WordRowsShown; i++) max = Mathf.Max(max, rows[i].Total);
            float unit = barW / max;
            for (int i = 0; i < WordRowsShown; i++)
            {
                var r = rows[i]; float y = -528 - i * 40;
                var name = Text(r.Label, 40, y, 460, 32, 20, Ink, body, TextAlignmentOptions.MidlineLeft);
                name.richText = false; name.textWrappingMode = TextWrappingModes.NoWrap; name.overflowMode = TextOverflowModes.Ellipsis;
                var track = Img("RowTrack", content, barSprite, new Color(1, 1, 1, 0.05f)); Place(track.rectTransform, barX, y - 6, barW, 20);
                var why = new List<string>();
                if (r.Missed > 0) why.Add($"lỡ {r.Missed}");
                if (r.WrongEnter > 0) why.Add($"Enter {r.WrongEnter}");
                if (r.Typos > 0) why.Add($"gõ {r.Typos}");
                var count = Text(string.Join(" · ", why), barX + barW + 16, y, 1460 - barX - barW - 16, 32, 17, Muted, body, TextAlignmentOptions.MidlineLeft);
                float x = barX, delay = 1.0f + i * 0.08f;
                foreach (var (n, c) in new[] { (r.Missed, Bad), (r.WrongEnter, Amber), (r.Typos, Yellow) })
                {
                    if (n == 0) continue;
                    float segW = unit * n, sx = x;
                    var seg = Img("Seg", content, barSprite, c); Place(seg.rectTransform, sx, y - 6, 0, 20);
                    Run(delay, 0.45f, e => seg.rectTransform.sizeDelta = new Vector2(segW * e, 20));
                    x += segW;
                }
                Run(delay, 0.3f, e => { name.alpha = e; count.alpha = e; });
            }
        }

        // ---------- helpers ----------

        void Run(float delay, float duration, Action<float> step) => StartCoroutine(Tween(delay, duration, step));

        static IEnumerator Tween(float delay, float duration, Action<float> step)
        {
            if (MotionSettings.Reduced) { step(1f); yield break; }
            step(0f);
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float x = Mathf.Clamp01(t / duration);
                step(1f - (1f - x) * (1f - x) * (1f - x));   // ease-out cubic
                yield return null;
            }
            step(1f);
        }

        static float BackOut(float t) { const float s = 1.70158f; t -= 1f; return t * t * ((s + 1f) * t + s) + 1f; }

        static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false); Place(rt, x, y, w, h);
            return rt;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        }

        static void Fill(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero; rt.anchoredPosition = Vector2.zero; }

        Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

        TextMeshProUGUI Text(string text, float x, float y, float w, float h, float size, Color color, TMP_FontAsset font, TextAlignmentOptions align, Transform parent = null)
        {
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent != null ? parent : content, false);
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }
    }
}
