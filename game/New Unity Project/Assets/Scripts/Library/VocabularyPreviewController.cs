using System.Collections.Generic;
using MP1.Content;
using MP1.Game;
using MP1.Core;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.Library
{
    /// <summary>
    /// G-004 owner verification preview, not the Flashcard feature: shows items from the shared
    /// <see cref="LearningSession"/>, the shared image and the selected language's audio, loaded on demand.
    /// Review mode also lists non-ready items, each clearly marked as not usable in gameplay.
    /// </summary>
    public class VocabularyPreviewController : MonoBehaviour
    {
        public static bool ShowReviewItems;
        /// <summary>G-008 review from Results: only these item IDs of the same pack and language; null = whole library.</summary>
        public static HashSet<string> ReviewItemIds;
        HashSet<string> review;
        public bool InReview => review != null;

        [SerializeField] RawImage image;
        [SerializeField] TMP_Text sourceText, meaningText, info, counter, itemTag, mediaStatus, emptyText;
        [SerializeField] Button prevButton, nextButton, playButton, englishButton, japaneseButton, gameButton, flipButton, knownButton, unknownButton;
        [SerializeField] RectTransform card;
        [SerializeField] GameObject backImageFrame;
        [SerializeField] TMP_Text gameHint;
        // Owner R7c console flashcard: progress dots, face tag, mark stamp, edge flash and UI sounds.
        [SerializeField] RectTransform progressDots;
        [SerializeField] Sprite dotSprite;
        [SerializeField] Image cardEdge;
        [SerializeField] TMP_Text stamp, faceTag;
        [SerializeField] AudioClip flipSound, moveSound, knownSound, unknownSound;
        readonly List<Image> dots = new List<Image>();
        AudioSource sfx;
        Coroutine markRoutine;
        static readonly Color EdgeIdle = new Color32(89, 216, 255, 120), KnownColor = new Color32(131, 226, 177, 255), WeakColor = new Color32(242, 179, 107, 255);

        readonly List<LearningItem> items = new List<LearningItem>();
        int index;
        bool flipped, flipping;
        Coroutine flipRoutine;
        Texture2D texture;
        AudioClip clip;
        AudioSource source;

        public int Count => items.Count;
        public int Index => index;
        public LearningItem Current => items.Count > 0 ? items[index] : null;
        public string MediaStatusText => mediaStatus.text;
        public AudioSource Source => source;

        void Start()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            review = ReviewItemIds;
            ReviewItemIds = null; // one review visit; the filter never leaks into a later Library visit
            if (review != null && FindAnyObjectByType<UI.SceneNav>() is UI.SceneNav nav) nav.SetBack(Game.GameEntry.SetupScene);
            prevButton.onClick.AddListener(() => Step(-1));
            nextButton.onClick.AddListener(() => Step(1));
            playButton.onClick.AddListener(Play);
            englishButton.onClick.AddListener(() => SwitchMode(LearningMode.EnglishToVietnamese));
            japaneseButton.onClick.AddListener(() => SwitchMode(LearningMode.JapaneseToVietnamese));
            gameButton.onClick.AddListener(() => UI.SceneNav.Load(GameEntry.SetupScene));
            flipButton.onClick.AddListener(Flip);
            knownButton.onClick.AddListener(() => Mark(true));
            unknownButton.onClick.AddListener(() => Mark(false));
            // Owner R7d: the card is driven by keys (← → ↑ ↓ Space 1 2 Enter), so buttons never keep keyboard focus:
            // otherwise Enter or an arrow would act twice (once on the focused button, once on the card).
            foreach (var b in new[] { prevButton, nextButton, playButton, englishButton, japaneseButton, gameButton, flipButton, knownButton, unknownButton })
            {
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => { if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); });
            }
            Rebuild();
            if (Core.DevArgs.Has(Dev.DevCommandLine.Args, "-g004Play")) Invoke(nameof(Play), 1f); // build verification only
            if (Core.DevArgs.Has(Dev.DevCommandLine.Args, "-g004Flip")) Invoke(nameof(Flip), 1f); // build verification only: capture the back face
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Step(1);
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)) Flip();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Play();
            if (Input.GetKeyDown(KeyCode.Alpha1)) Mark(true);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Mark(false);
            CheckGrowth();
        }

        float nextGrowCheck;
        System.DateTime packStamp;

        /// <summary>R10: while the import job runs, the early pack is rebuilt with more ready words; new words join the
        /// end of the deck without moving the learner off the current card.</summary>
        void CheckGrowth()
        {
            if (!LearningSession.IsPartial || review != null || Time.unscaledTime < nextGrowCheck) return;
            nextGrowCheck = Time.unscaledTime + 3f;
            string path = LearningSession.Pack?.ManifestPath;
            if (path == null || !System.IO.File.Exists(path)) return;
            var stamp = System.IO.File.GetLastWriteTimeUtc(path);
            if (packStamp == default) { packStamp = stamp; return; }
            if (stamp == packStamp) return;
            var loaded = ContentPackReader.Load(path);
            if (!loaded.Ok) return;   // the job may be swapping folders; the next check tries again
            packStamp = stamp;
            GrowFrom(PackEligibility.Evaluate(loaded.Pack));
        }

        public int GrowFrom(PackReport report)
        {
            var mode = LearningSession.Mode;
            LearningSession.Select(report, mode, true);
            var known = new HashSet<string>();
            foreach (var it in items) known.Add(it.ItemId);
            int added = 0;
            foreach (var it in LearningSession.EligibleItems) if (known.Add(it.ItemId)) { items.Add(it); added++; }
            if (added == 0) return 0;
            BuildDots(); UpdateProgress();
            gameButton.interactable = review == null && LearningSession.EligibleItems.Count >= GameConfig.PartialMinEligibleItems;
            gameHint.gameObject.SetActive(true);
            gameHint.text = $"+{added} từ mới vừa được nạp · bộ thẻ đang có {items.Count} từ";
            return added;
        }

        void Step(int delta)
        {
            if (items.Count < 2) return;
            Sfx(moveSound);
            Show(index + delta);
        }

        void Sfx(AudioClip c)
        {
            if (c == null) return;
            if (sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.volume = 0.4f; }
            sfx.PlayOneShot(c);
        }

        public void Flip()
        {
            if (Current == null || flipping) return;
            Sfx(flipSound);
            if (MotionSettings.Reduced) { flipped = !flipped; UpdateFace(); }
            else flipRoutine = StartCoroutine(FlipAnimated());
        }

        IEnumerator FlipAnimated()
        {
            flipping = true;
            for (float t = 0; t < 0.09f && !MotionSettings.Reduced; t += Time.unscaledDeltaTime) { card.localScale = new Vector3(Mathf.Max(0, 1 - t / 0.09f), 1, 1); yield return null; }
            flipped = !flipped; UpdateFace();
            for (float t = 0; t < 0.09f && !MotionSettings.Reduced; t += Time.unscaledDeltaTime) { card.localScale = new Vector3(Mathf.Min(1, t / 0.09f), 1, 1); yield return null; }
            card.localScale = Vector3.one;
            flipping = false;
            flipRoutine = null;
        }

        void UpdateFace()
        {
            sourceText.gameObject.SetActive(!flipped);
            meaningText.gameObject.SetActive(flipped);
            backImageFrame.SetActive(flipped);
            if (faceTag != null) faceTag.text = flipped ? "MẶT SAU · TIẾNG VIỆT" : $"MẶT TRƯỚC · {LearningModes.Label(LearningSession.Mode).Split(' ')[0].ToUpperInvariant()}";
        }

        public void Mark(bool known)
        {
            if (Current == null || !Current.GameplayEligible) return;
            try { MasteryStore.Mark(Current.PackId, Current.ItemId, LearningModes.Id(LearningSession.Mode), known); }
            catch (System.Exception e)
            {
                Debug.LogWarning("Mastery write: " + e.Message);
                gameHint.text = "Chưa lưu được tiến độ học.";
                return;
            }
            UpdateProgress();
            Sfx(known ? knownSound : unknownSound);
            if (markRoutine != null) StopCoroutine(markRoutine);
            markRoutine = StartCoroutine(MarkFeedback(known, Current));
        }

        /// <summary>Stamp + edge flash, then move on to the next card (the mark itself is already saved).</summary>
        IEnumerator MarkFeedback(bool known, LearningItem marked)
        {
            var color = known ? KnownColor : WeakColor;
            if (stamp != null) { stamp.text = known ? "ĐÃ THUỘC" : "CHƯA THUỘC"; stamp.color = color; stamp.gameObject.SetActive(true); }
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.6f;
                if (stamp != null) stamp.transform.localScale = Vector3.one * (MotionSettings.Reduced ? 1f : Mathf.Lerp(1.5f, 1f, Mathf.Min(1f, k * 4f)));
                if (cardEdge != null) cardEdge.color = Color.Lerp(color, EdgeIdle, k);
                yield return null;
            }
            if (stamp != null) stamp.gameObject.SetActive(false);
            if (cardEdge != null) cardEdge.color = EdgeIdle;
            markRoutine = null;
            if (Current == marked && items.Count > 1) Show(index + 1);
        }

        void BuildDots()
        {
            foreach (var d in dots) if (d != null) Destroy(d.gameObject);
            dots.Clear();
            if (progressDots == null) return;
            float size = Mathf.Clamp(900f / Mathf.Max(1, items.Count) - 6f, 6f, 18f);   // long packs get smaller dots so the strip still fits
            foreach (var _ in items)
            {
                var img = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.transform.SetParent(progressDots, false);
                img.sprite = dotSprite; img.raycastTarget = false;
                img.rectTransform.sizeDelta = Vector2.one * size;
                dots.Add(img);
            }
        }

        void UpdateDots()
        {
            if (Current == null) return;
            string mode = LearningModes.Id(LearningSession.Mode);
            for (int i = 0; i < dots.Count && i < items.Count; i++)
            {
                var it = items[i];
                var c = MasteryStore.IsKnown(it.PackId, it.ItemId, mode) ? KnownColor : MasteryStore.IsWeak(it.PackId, it.ItemId, mode) ? WeakColor : new Color(0.55f, 0.7f, 0.8f, 0.35f);
                if (i == index) c = Color.white;
                dots[i].color = c;
                dots[i].transform.localScale = Vector3.one * (i == index ? 1.5f : 1f);
            }
        }

        void UpdateProgress()
        {
            if (Current == null) return;
            int mastered = MasteryStore.KnownCount(Current.PackId, LearningModes.Id(LearningSession.Mode), items.ConvertAll(it => it.ItemId));
            counter.text = (review != null ? "ÔN TẬP · " : "") + $"{index + 1} / {items.Count} · {mastered}/{items.Count} từ đã thuộc · {LearningModes.Label(LearningSession.Mode)}";
            UpdateDots();
        }

        public void SwitchMode(LearningMode mode)
        {
            if (!LearningSession.HasSelection) return;
            LearningSession.Select(LearningSession.Report, mode, LearningSession.IsPartial);
            Rebuild();
        }

        void Rebuild()
        {
            items.Clear();
            if (LearningSession.HasSelection)
            {
                items.AddRange(LearningSession.EligibleItems);
                if (ShowReviewItems && review == null) items.AddRange(LearningSession.PreviewOnlyItems);
                if (review != null) items.RemoveAll(it => !review.Contains(it.ItemId));
            }
            var rep = LearningSession.Report;
            englishButton.interactable = rep != null && (ShowReviewItems || rep.EligibleEnglish > 0) && LearningSession.Mode != LearningMode.EnglishToVietnamese;
            japaneseButton.interactable = rep != null && (ShowReviewItems || rep.EligibleJapanese > 0) && LearningSession.Mode != LearningMode.JapaneseToVietnamese;
            if (review != null) englishButton.interactable = japaneseButton.interactable = false; // review keeps the played language
            foreach (var (b, m) in new[] { (englishButton, LearningMode.EnglishToVietnamese), (japaneseButton, LearningMode.JapaneseToVietnamese) })
            {
                bool on = LearningSession.Mode == m;   // the current language reads as switched on, not as a greyed-out button
                b.image.color = on ? (Color)new Color32(22, 98, 122, 255) : (Color)new Color32(16, 30, 52, 215);
                var cb = b.colors; cb.disabledColor = on ? Color.white : new Color32(120, 136, 150, 150); b.colors = cb;
                b.GetComponentInChildren<TMP_Text>().color = on ? new Color32(89, 216, 255, 255) : new Color32(243, 247, 255, 255);
            }
            gameButton.gameObject.SetActive(review == null);
            gameHint.gameObject.SetActive(review == null);
            int min = LearningSession.IsPartial ? GameConfig.PartialMinEligibleItems : GameConfig.Selected.MinEligibleItems;
            gameButton.interactable = review == null && LearningSession.EligibleItems.Count >= min;
            gameHint.text = gameButton.interactable ? (LearningSession.IsPartial ? "Bộ từ vẫn đang được nạp · từ mới sẽ tự thêm vào cuối bộ thẻ" : "") : $"Cần ít nhất {min} từ dùng được để chơi.";
            BuildDots();
            emptyText.gameObject.SetActive(items.Count == 0);
            emptyText.text = rep == null ? "Chưa chọn pack. Quay lại Thư viện để chọn." : "Không có mục nào cho chế độ này.";
            Show(0);
        }

        public void Show(int i)
        {
            if (flipRoutine != null) StopCoroutine(flipRoutine);
            flipRoutine = null;
            if (markRoutine != null) { StopCoroutine(markRoutine); markRoutine = null; if (stamp != null) stamp.gameObject.SetActive(false); if (cardEdge != null) cardEdge.color = EdgeIdle; }
            flipping = false;
            if (items.Count == 0)
            {
                sourceText.text = meaningText.text = info.text = counter.text = itemTag.text = mediaStatus.text = "";
                SetTexture(null);
                prevButton.interactable = nextButton.interactable = playButton.interactable = false;
                return;
            }
            index = (i % items.Count + items.Count) % items.Count;
            flipped = false;
            if (card != null) card.localScale = Vector3.one;
            UpdateFace();
            var it = items[index];
            prevButton.interactable = nextButton.interactable = items.Count > 1;
            playButton.interactable = it.Audio != null;
            // Furigana: the kana reading sits small above a kanji word (JA mode only, new packs only).
            sourceText.text = (it.Reading != null ? $"<size=42%><color=#9FD8E8><noparse>{it.Reading}</noparse></color></size>\n" : "") + $"<noparse>{it.SourceText}</noparse>";
            meaningText.text = $"<size=45%><color=#8FB3C8><noparse>{it.SourceText}</noparse></color></size>\n<noparse>{it.Meaning}</noparse>";   // back face: the word again, small, above its meaning
            UpdateProgress();
            itemTag.text = it.GameplayEligible
                ? "<color=#83E2B1>DÙNG ĐƯỢC CHO GAME · ready, media đã kiểm tra</color>"
                : $"<color=#F2D4A7>CHỈ XEM ĐỂ KIỂM TRA · status {it.Status} · không đưa vào game</color>";
            info.text = $"<noparse>{it.ItemId}</noparse>\npack v{it.PackVersion} · {LearningModes.Id(LearningSession.Mode)}";
            SetTexture(null);
            if (it.Image == null) { mediaStatus.text = "<color=#F2D4A7>Chưa có ảnh cho từ này</color>"; return; }   // D-092: the word stays, the card shows text only
            mediaStatus.text = "Đang tải ảnh…";
            StartCoroutine(PackMediaLoader.LoadTexture(LearningSession.Pack, it.Image, (tex, err, ms) =>
            {
                if (Current != it) { if (tex) Destroy(tex); return; } // user already moved on
                SetTexture(tex);
                mediaStatus.text = tex ? $"Ảnh {tex.width}×{tex.height} ({ms:F0} ms)" : $"<color=#FF9B9B>Ảnh: {err}</color>";
                Debug.Log($"G004_MEDIA image item={it.ItemId} result={(tex ? $"{tex.width}x{tex.height}" : err)} ms={ms:F1}");
            }));
        }

        void SetTexture(Texture2D tex)
        {
            if (texture != null && texture != tex) Destroy(texture); // release the replaced image
            texture = tex;
            image.texture = tex;
            image.enabled = tex != null;
            var fit = image.GetComponent<AspectRatioFitter>();
            if (fit != null && tex != null) fit.aspectRatio = tex.width / (float)tex.height;
        }

        public void Play()
        {
            var it = Current;
            if (it?.Audio == null) return;
            StartCoroutine(PackMediaLoader.LoadClip(LearningSession.Pack, it.Audio, (c, err, ms) =>
            {
                if (c == null) { mediaStatus.text = $"<color=#FF9B9B>Âm thanh: {err}</color>"; Debug.Log($"G004_MEDIA audio item={it.ItemId} result={err}"); return; }
                source.Stop();
                if (clip != null && clip != c) Destroy(clip); // release the replaced clip
                clip = c;
                source.clip = c;
                source.Play();
                mediaStatus.text = $"Đang phát {LearningModes.Label(LearningSession.Mode).Split(' ')[0]} · {c.length:F2}s ({ms:F0} ms)";
                Debug.Log($"G004_MEDIA audio item={it.ItemId} mode={LearningModes.Id(LearningSession.Mode)} length={c.length:F2}s isPlaying={source.isPlaying} ms={ms:F1}");
            }));
        }

        void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (clip != null) Destroy(clip);
        }
    }
}
