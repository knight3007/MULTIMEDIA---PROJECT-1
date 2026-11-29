using MP1.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>
    /// Pill button feel: grows a little on hover/keyboard focus, dips on press, and a soft glow behind it fades in.
    /// The primary button's glow also breathes slowly while idle so the eye finds it first. F2 keeps sizes static.
    /// </summary>
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] Image glow, lockOn, sheen;
        [SerializeField] AudioClip hoverSound;
        AudioSource audioSource;
        [SerializeField] bool primary;
        [SerializeField] float hoverScale = 1.04f, pressScale = 0.97f;
        Button button;
        bool hover, focus, down;
        float scale = 1f, glowA, lockA, sweep = 1f;

        public float CurrentScale => scale;
        /// <summary>Starts another sheen sweep once the current one ends (used as an in-button loading shimmer).</summary>
        public void Pulse() { if (sweep >= 1f) sweep = 0f; }

        void Awake() => button = GetComponent<Button>();
        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            sweep = 0f;   // a light sheen crosses the button once per hover
            Tick();
        }

        void Tick()
        {
            if (hoverSound == null || (button != null && !button.interactable)) return;
            if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.volume = 0.35f; }
            audioSource.PlayOneShot(hoverSound);
        }
        public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        public void OnSelect(BaseEventData e)
        {
            focus = true; sweep = 0f;
            // Keyboard focus ticks like a hover; skip the scene's initial focus and mouse clicks (the hover already ticked).
            if (!hover && !Input.GetMouseButton(0) && Time.timeSinceLevelLoad > 0.3f) Tick();
        }
        public void OnDeselect(BaseEventData e) => focus = false;

        void Update()
        {
            bool live = button == null || button.interactable;
            bool lit = live && (hover || focus);
            float dt = Time.unscaledDeltaTime;
            float want = !live || MotionSettings.Reduced ? 1f : down ? pressScale : lit ? hoverScale : 1f;
            scale = Mathf.Lerp(scale, want, 1f - Mathf.Exp(-18f * dt)); // quick but not instant
            transform.localScale = Vector3.one * scale;
            // Owner R7b: a rounded outline settles around the hovered/focused pill, then a sheen sweeps across it.
            lockA = Mathf.Lerp(lockA, lit ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
            if (lockOn != null)
            {
                var lc = lockOn.color; lc.a = lockA * 0.9f; lockOn.color = lc;
                lockOn.rectTransform.localScale = new Vector3(MotionSettings.Reduced ? 1f : 1.05f - 0.05f * lockA, MotionSettings.Reduced ? 1f : 1.25f - 0.25f * lockA, 1f);
            }
            if (sheen != null)
            {
                sweep = Mathf.Min(1f, sweep + dt / 0.55f);
                bool show = live && sweep < 1f && !MotionSettings.Reduced;
                sheen.enabled = show;
                if (show)
                {
                    var box = ((RectTransform)sheen.transform.parent).rect;
                    float e = 1f - Mathf.Pow(1f - sweep, 3f);   // ease-out
                    sheen.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-box.width * 0.6f, box.width * 0.6f, e), 0f);
                    var sc = sheen.color; sc.a = (primary ? 0.55f : 0.22f) * Mathf.Sin(sweep * Mathf.PI); sheen.color = sc;
                }
            }
            if (glow == null) return;
            float idle = primary && live ? 0.28f + (MotionSettings.Reduced ? 0f : 0.14f * Mathf.Sin(Time.unscaledTime * 2.1f)) : 0f;
            float target = lit ? (primary ? 0.5f : 0.35f) : idle;
            glowA = Mathf.Lerp(glowA, target, 1f - Mathf.Exp(-10f * dt));
            var c = glow.color; c.a = glowA; glow.color = c;
        }
    }
}
