using MP1.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>
    /// Main menu hero planet: slow bob, breathing halo, a tilted orbit whose far half sits behind the planet,
    /// a moon that passes behind and in front, and an occasional glint on the lit rim. F2 freezes it all.
    /// </summary>
    public class PlanetMotion : MonoBehaviour
    {
        [SerializeField] RectTransform system, planet, moon;
        [SerializeField] RawImage ringBack, ringFront;
        [SerializeField] Image halo, glint;
        [SerializeField] Vector2 orbit = new Vector2(400, 92); // ellipse radii in canvas px
        [SerializeField] float orbitTilt = -12f;               // degrees; the ring images and the moon share it
        [SerializeField] RectTransform[] spinRings;            // concentric HUD rings behind the planet
        [SerializeField] float[] spinSpeeds;                   // degrees per second, alternate signs
        Texture2D ringTexture;
        Vector2 origin;
        Color haloColor;
        float nextGlint, glintStart = -10f, glintAngle;
        bool placed;

        public float MoonAngle { get; private set; }
        public bool MoonBehind { get; private set; }

        void Start()
        {
            if (system != null) origin = system.anchoredPosition;
            if (halo != null) haloColor = halo.color;
            ringTexture = RingTexture(1024, 256);
            if (ringBack != null) { ringBack.texture = ringTexture; ringBack.uvRect = new Rect(0, 0.5f, 1, 0.5f); }
            if (ringFront != null) { ringFront.texture = ringTexture; ringFront.uvRect = new Rect(0, 0, 1, 0.5f); }
            // Halves pivot on the system centre, so rotating them tilts the whole ellipse the moon follows.
            foreach (var half in new Graphic[] { ringBack, ringFront })
                if (half != null) half.rectTransform.localRotation = Quaternion.Euler(0f, 0f, orbitTilt);
            nextGlint = Time.unscaledTime + 2f;
            Update();
        }

        /// <summary>Anti-aliased ellipse stroke, white, fading toward the far side so the orbit reads as depth.</summary>
        public static Texture2D RingTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "OrbitRing" };
            var px = new Color32[w * h];
            float rx = w / 2f - 4f, ry = h / 2f - 4f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / rx, dy = (y + 0.5f - h / 2f) / ry;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // distance to the ellipse in px, approximated along the gradient
                float gx = dx / rx, gy = dy / ry, grad = Mathf.Sqrt(gx * gx + gy * gy) * r;
                float dist = Mathf.Abs(r - 1f) / Mathf.Max(grad, 1e-5f) * r;
                float a = Mathf.Clamp01(1.6f - dist);                 // ~1.6 px core with soft edge
                a += Mathf.Clamp01(1f - dist / 7f) * 0.18f;            // faint glow around the line
                float far = Mathf.Clamp01((y + 0.5f) / h);             // top half = far side
                a *= Mathf.Lerp(1f, 0.45f, far);
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void OnDestroy() { if (ringTexture != null) Destroy(ringTexture); }

        void Update()
        {
            if (planet == null || moon == null || system == null) return;
            bool moving = !MotionSettings.Reduced;
            float t = Time.unscaledTime;
            system.anchoredPosition = origin + Vector2.up * (moving ? 9f * Mathf.Sin(t * 0.4f) : 0f);

            MoonAngle = moving ? t * 0.25f : -0.6f;
            float c = Mathf.Cos(MoonAngle), s = Mathf.Sin(MoonAngle);
            var p = new Vector2(orbit.x * c, orbit.y * s);
            float tilt = orbitTilt * Mathf.Deg2Rad;
            moon.anchoredPosition = new Vector2(p.x * Mathf.Cos(tilt) - p.y * Mathf.Sin(tilt), p.x * Mathf.Sin(tilt) + p.y * Mathf.Cos(tilt));
            bool behind = s > 0f; // upper half of the ellipse is the far side
            moon.localScale = Vector3.one * (1f - 0.12f * s);
            if (behind != MoonBehind || !placed)
            {
                MoonBehind = behind; placed = true;
                // Draw order: halo, far ring, [moon behind], planet, rim, near ring, [moon in front], glint.
                if (behind) moon.SetSiblingIndex(planet.GetSiblingIndex());
                else moon.SetSiblingIndex((ringFront != null ? ringFront.transform : planet).GetSiblingIndex());
            }

            if (halo != null)
            {
                var h = haloColor; h.a = haloColor.a * (moving ? 0.85f + 0.15f * Mathf.Sin(t * 0.7f) : 1f);
                halo.color = h;
            }
            UpdateGlint(moving, t);
            if (spinRings != null && moving)
                for (int i = 0; i < spinRings.Length; i++)
                    if (spinRings[i] != null) spinRings[i].localRotation = Quaternion.Euler(0f, 0f, t * (spinSpeeds != null && i < spinSpeeds.Length ? spinSpeeds[i] : 3f));
        }

        void UpdateGlint(bool moving, float t)
        {
            if (glint == null) return;
            if (!moving) { glint.enabled = false; return; }
            if (t >= nextGlint)
            {
                glintStart = t;
                glintAngle = Random.Range(105f, 165f) * Mathf.Deg2Rad; // upper-left rim, where Kenney planets are lit
                nextGlint = t + Random.Range(3f, 7f);
            }
            float age = (t - glintStart) / 0.65f;
            glint.enabled = age >= 0f && age <= 1f;
            if (!glint.enabled) return;
            float r = planet.sizeDelta.x * 0.47f;
            glint.rectTransform.anchoredPosition = planet.anchoredPosition + new Vector2(Mathf.Cos(glintAngle), Mathf.Sin(glintAngle)) * r;
            float k = Mathf.Sin(age * Mathf.PI);
            glint.rectTransform.localScale = Vector3.one * k;
            glint.rectTransform.localRotation = Quaternion.Euler(0, 0, 15f * age);
            var col = glint.color; col.a = k; glint.color = col;
        }
    }
}
