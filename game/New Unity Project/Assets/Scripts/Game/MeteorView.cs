using MP1.Content;
using MP1.Core;
using TMPro;
using UnityEngine;

namespace MP1.Game
{
    /// <summary>
    /// One production meteor (G-006/G-007). Its sprite rotates; the Vietnamese clue (with optional first-unit hint) above
    /// and the answer label below (Layout A / D-029) are siblings of the sprite, so text stays upright. Movement uses
    /// scaled time, so pausing (timeScale 0) freezes it. Outcome logic lives in <see cref="MeteorDefenseSession"/>.
    /// </summary>
    public class MeteorView : MonoBehaviour
    {
        public Transform SpriteRoot;
        public SpriteRenderer Sprite, Reticle, ClueBg, AnswerBg, BarBg, BarFill;
        public SpriteRenderer ClueEdge, AnswerEdge, LockOn;   // R8 console look: chip outlines and lock-on brackets (optional)
        float lockT;
        [System.NonSerialized] public TypingCombat Combat; // G-007-R2 damage progress, owned by this meteor
        public TextMeshPro Clue, Answer;
        public int Id, SpawnOrder;
        [System.NonSerialized] public LearningItem Item; // runtime data from LearningSession, never saved in the scene
        [System.NonSerialized] public BlankPuzzle Puzzle; // Fill-in-the-Blank only; fixed for the meteor's lifetime
        [System.NonSerialized] public GameConfig Config;
        // R-004 S2: Core is the meteor's own word; Item is the word to type now (the shield word while a shield stands).
        [System.NonSerialized] public LearningItem Core;
        [System.NonSerialized] public BlankPuzzle CorePuzzle;
        [System.NonSerialized] public string Tag;          // short kind label in front of the clue (KHIÊN, TÁCH ĐÔI, MẢNH)
        public bool Splitter, Fragment, Pod, Cue, BossPart;   // S3: Pod = rescue/supply target; Cue = Memory Echo hint (first unit, JA reading)
        public float DriftX;                       // S3 pods cross the screen sideways
        public float SpeedScale = 1f;              // S4 Time Bubble slows every meteor and pod
        public SpriteRenderer ShieldRing;
        public float FallSpeed, Spin, ReticleBase = 2.6f, Radius = 0.55f;
        public float SpawnedAt;

        public const float ClueY = 1.05f;
        static readonly Color LabelBg = new Color(0.03f, 0.09f, 0.17f, 0.88f);
        static readonly Color LabelBgSelected = new Color(0.04f, 0.2f, 0.3f, 0.95f);
        static readonly Color WrongBg = new Color(0.36f, 0.09f, 0.12f, 0.97f);
        static readonly Color EdgeIdle = new Color(0.35f, 0.85f, 1f, 0.3f), EdgeLit = new Color(0.45f, 0.92f, 1f, 1f), EdgeWrong = new Color(1f, 0.45f, 0.45f, 1f);
        float wrongUntil;
        bool selected;
        string clueText;
        public bool ClueJammed { get; private set; }

        public float BottomY => transform.position.y - Radius;
        public float LabelWidth => Mathf.Max(ClueBg.size.x, AnswerBg.size.x);

        /// <summary>Height of the clue label's top above the meteor centre, for the safe spawn area.</summary>
        public float StackTop => ClueY + ClueBg.size.y / 2f;

        public void Bind(LearningItem item, GameConfig config, BlankPuzzle puzzle, string draft)
        {
            Item = item; Config = config; Puzzle = puzzle;
            string first = config.ShowsFirstUnit || Cue ? System.Globalization.StringInfo.GetNextTextElement(item.SourceText ?? "", 0) : null;
            Clue.text = (string.IsNullOrEmpty(Tag) ? "" : $"<color=#FFC46B><size=70%>{Tag}</size></color>  ") + "<noparse>" + config.ClueFor(item) + "</noparse>" + (first != null ? $"<color=#59D8FF>  ·  <noparse>{first}</noparse>…</color>" : "");
            if (Cue && !string.IsNullOrEmpty(item.Reading) && item.Reading != item.SourceText) Clue.text += $"<color=#59D8FF><size=80%>  ({item.Reading})</size></color>";
            clueText = Clue.text;
            if (ClueJammed) Clue.text = ScrambledClue();
            Fit(Clue, ClueBg, ClueEdge);
            SetDraft(draft);
        }

        public void SetJammed(bool jammed)
        {
            if (ClueJammed == jammed || clueText == null) return;
            ClueJammed = jammed;
            Clue.text = jammed ? ScrambledClue() : clueText;
            Fit(Clue, ClueBg, ClueEdge);   // the chip follows the noise width, then the real clue again
        }

        public void GlitchClue()
        {
            if (!ClueJammed) return;
            Clue.text = ScrambledClue();
        }

        string ScrambledClue()
        {
            Clue.ForceMeshUpdate();
            // ASCII noise: every label font has these glyphs (block characters are not guaranteed)
            const string noise = "#%&@*?";
            int n = Mathf.Clamp(Clue.GetParsedText().Length, 4, 12);   // short noise: a long bar would cover neighbouring labels
            var chars = new char[n];
            for (int i = 0; i < n; i++) chars[i] = noise[Random.Range(0, noise.Length)];
            return "<color=#FF4FD8>" + new string(chars) + "</color>";
        }

        /// <summary>Shows this meteor's own draft: full word as typed, or the puzzle with typed units in its blanks.</summary>
        public void SetDraft(string draft)
        {
            if (Puzzle != null) Answer.text = "<color=#83E2B1><noparse>" + Puzzle.Display(draft) + "</noparse></color>";
            else Answer.text = string.IsNullOrEmpty(draft) ? "…" : "<color=#83E2B1><noparse>" + draft + "</noparse></color>▏";
            Fit(Answer, AnswerBg, AnswerEdge);
            Paint();
        }

        public const float BarWidth = 1.3f, BarHeight = 0.1f, BarY = 0.68f;
        float shakeUntil;
        public Color BaseTint = Color.white;   // R8b cosmetic variant tint (ice, molten, crystal); gameplay is identical
        public SpriteRenderer Aura, RecallGlow;
        public bool BubbleTinted;

        /// <summary>Places a plain (non-sliced) bar sprite of this width; a left-anchored bar grows from the track's left edge.</summary>
        public void SetBar(SpriteRenderer bar, float width, bool leftAnchored)
        {
            var s = bar.sprite.bounds.size;
            bar.transform.localScale = new Vector3(Mathf.Max(0.001f, width) / s.x, BarHeight / s.y, 1f);
            bar.transform.localPosition = new Vector3(leftAnchored ? -BarWidth / 2f + width / 2f : 0f, BarY, 0);
        }

        /// <summary>Damage bar (left to right) plus a light reddening of the rock as hits land; no new sprites needed.</summary>
        public void SetProgress(float fraction)
        {
            if (BarFill) SetBar(BarFill, BarWidth * Mathf.Clamp01(fraction), true);
            if (Sprite)
            {
                var color = Color.Lerp(BaseTint, new Color(1f, 0.55f, 0.45f), Mathf.Clamp01(fraction) * 0.8f);
                Sprite.color = BubbleTinted ? Color.Lerp(color, new Color(0.56f, 0.72f, 1f), 0.25f) : color;
            }
        }

        public void Shake(float seconds = 0.12f)
        {
            if (!MotionSettings.Reduced) shakeUntil = Time.time + seconds;
        }

        public void SetSelected(bool on)
        {
            selected = on;
            Reticle.enabled = on;
            if (LockOn != null) { if (on && !LockOn.enabled) lockT = 0f; LockOn.enabled = on; }
            Answer.fontStyle = on ? FontStyles.Bold : FontStyles.Normal; // target change readable without colour
            Paint();
        }

        public void FlashWrong(float seconds = 0.6f)
        {
            wrongUntil = Time.unscaledTime + seconds;
            Paint();
        }

        void Paint()
        {
            bool wrong = Time.unscaledTime < wrongUntil;
            AnswerBg.color = wrong ? WrongBg : selected ? LabelBgSelected : LabelBg;
            ClueBg.color = Tag == "ĐÈN NHỚ" ? new Color(0.32f, 0.24f, 0.08f, 0.86f) : LabelBg;
            if (AnswerEdge != null) AnswerEdge.color = wrong ? EdgeWrong : selected ? EdgeLit : EdgeIdle;
            if (ClueEdge != null) ClueEdge.color = Tag == "ĐÈN NHỚ" ? new Color(1f, 0.83f, 0.42f, selected ? 1f : 0.75f) : selected ? new Color(0.45f, 0.92f, 1f, 0.6f) : EdgeIdle;
        }

        static void Fit(TextMeshPro text, SpriteRenderer bg, SpriteRenderer edge)
        {
            Vector2 size = text.GetPreferredValues(text.text, 8f, 2f);
            bg.size = new Vector2(Mathf.Max(1.4f, size.x + 0.45f), size.y + 0.22f);
            if (edge != null) edge.size = bg.size;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            transform.position += (Vector3.down * FallSpeed + Vector3.right * DriftX) * (SpeedScale * dt);
            if (wrongUntil > 0 && Time.unscaledTime >= wrongUntil) { wrongUntil = 0; Paint(); }
            if (MotionSettings.Reduced) return;
            SpriteRoot.localPosition = Time.time < shakeUntil ? (Vector3)(Random.insideUnitCircle * 0.06f) : Vector3.zero;
            SpriteRoot.Rotate(0f, 0f, Spin * dt);
            if (Reticle.enabled)
            {
                Reticle.transform.localScale = Vector3.one * (ReticleBase * (1f + Mathf.Sin(Time.time * 4f) * 0.04f));
                Reticle.transform.Rotate(0f, 0f, 35f * dt);   // the tick ring turns slowly around the target
            }
            if (LockOn != null && LockOn.enabled)
            {
                lockT = Mathf.Min(1f, lockT + Time.unscaledDeltaTime / 0.18f);   // brackets close in when the target changes
                float k = 1f - Mathf.Pow(1f - lockT, 3f);
                LockOn.size = Vector2.one * (1.6f * Mathf.Lerp(1.5f, 1f, k));
                LockOn.color = new Color(0.55f, 0.92f, 1f, k);
            }
        }
    }
}
