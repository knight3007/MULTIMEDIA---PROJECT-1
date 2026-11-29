using MP1.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.Library
{
    /// <summary>
    /// Owner R7: one pack on the Library star chart. The planet spins slowly under a fixed light; on hover or keyboard
    /// focus it speeds up, grows a little, its halo brightens and targeting brackets lock on. The selected pack keeps
    /// the brackets. F2 (reduced motion) keeps the highlight but stops spinning and scaling.
    /// </summary>
    public class PlanetNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] RectTransform planet, shade, ring, arc;
        [SerializeField] Image halo, reticle, ringImage, ringBack, ringFront;
        [SerializeField] AudioClip hoverSound;
        bool hover, focus;
        float lit, spinSpeed = 6f;
        AudioSource audioSource;

        public bool Selected { get; set; }
        public float Lit => lit;

        public void Setup(float size, int seed, bool ringed)
        {
            planet.sizeDelta = shade.sizeDelta = Vector2.one * size;
            ring.sizeDelta = Vector2.one * size * 1.36f;
            arc.sizeDelta = Vector2.one * size * 1.14f;
            halo.rectTransform.sizeDelta = Vector2.one * size * 2.2f;
            reticle.rectTransform.sizeDelta = Vector2.one * size * 1.6f;
            spinSpeed = 4f + (seed & 7);                      // each planet turns at its own pace
            planet.localRotation = Quaternion.Euler(0, 0, seed % 360);
            foreach (var r in new[] { ringBack, ringFront })   // gas-giant rings stay still while the planet spins under them
            {
                if (r == null) continue;
                r.gameObject.SetActive(ringed);
                r.rectTransform.sizeDelta = Vector2.one * size * 1.75f;
                r.rectTransform.localRotation = Quaternion.Euler(0, 0, -14f);
                r.color = Color.HSVToRGB((seed % 100) / 100f, 0.22f, 1f) * new Color(1, 1, 1, 0.8f);
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            if (hoverSound == null) return;
            if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.volume = 0.35f; }
            audioSource.PlayOneShot(hoverSound);
        }

        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnSelect(BaseEventData e) => focus = true;
        public void OnDeselect(BaseEventData e) => focus = false;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool hot = hover || focus;
            float target = hot ? 1f : Selected ? 0.75f : 0f;
            lit = Mathf.Lerp(lit, target, 1f - Mathf.Exp(-12f * dt));
            bool moving = !MotionSettings.Reduced;
            if (moving)
            {
                planet.Rotate(0, 0, -spinSpeed * (hot ? 4f : 1f) * dt);
                ring.Rotate(0, 0, (hot ? 24f : 5f) * dt);
            }
            float grow = moving ? 1f + 0.1f * lit : 1f;
            planet.localScale = shade.localScale = arc.localScale = Vector3.one * grow;
            if (ringBack != null) ringBack.rectTransform.localScale = ringFront.rectTransform.localScale = Vector3.one * grow;
            SetAlpha(halo, 0.06f + 0.42f * lit);
            SetAlpha(ringImage, 0.22f + 0.5f * lit);
            SetAlpha(reticle, lit);
            reticle.rectTransform.localScale = Vector3.one * (moving ? 1.3f - 0.3f * lit : 1f);   // brackets close in on the target
            reticle.rectTransform.localRotation = Quaternion.Euler(0, 0, moving ? (1f - lit) * 45f : 0f);
        }

        static void SetAlpha(Graphic g, float a) { if (g == null) return; var c = g.color; c.a = a; g.color = c; }
    }
}
