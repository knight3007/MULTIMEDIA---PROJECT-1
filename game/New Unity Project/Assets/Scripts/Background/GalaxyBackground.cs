using MP1.Core;
using UnityEngine;

namespace MP1.Background
{
    /// <summary>
    /// Unity adaptation of game/background/background_idea.md: navy/teal gradient (layer 0), three depth layers of
    /// falling stars with spring-damped pointer parallax, subtle twinkle and rare four-point sparkle stars.
    /// Reusable: drop on an empty GameObject in any scene with an orthographic main camera.
    /// </summary>
    public class GalaxyBackground : MonoBehaviour
    {
        [SerializeField] Sprite sparkleSprite;           // Kenney Particle Pack star_07 (§7 four-point star)
        [SerializeField] Sprite glowSprite;              // Kenney Particle Pack circle_05: soft halo behind bright stars
        [SerializeField] Sprite trailSprite;             // Kenney Particle Pack trace_01: shooting-star streak
        [SerializeField] Material glowMaterial;
        [SerializeField] Vector2 shootingInterval = new Vector2(1.8f, 4.5f); // owner R6: more frequent shooting stars          // additive blend, so halos brighten the sky instead of greying it
        [SerializeField] int starCount = 480;            // G-003-R1: was 160 (owner asked for a denser sky)
        [SerializeField] StarLayer[] layers = StarLayers.Defaults();
        [SerializeField, Range(0f, 0.05f)] float sparkleRatio = 0.02f; // §7: 1-3%
        [SerializeField] Vector2 sparkleSize = new Vector2(0.24f, 0.32f); // was 0.16-0.22
        [SerializeField] float pointerInfluence = 1f;    // lower during gameplay (UX spec: very small effect in play)
        [SerializeField] int sortingOrder = -100;

        // Owner reference image (background_idea.md): deep navy at the top, teal light rising from the bottom centre.
        static readonly Color Navy = new Color32(6, 12, 28, 255);
        static readonly Color DeepNavy = new Color32(13, 38, 66, 255);
        static readonly Color Teal = new Color32(16, 150, 140, 255);
        static readonly Color NightBlue = new Color32(18, 36, 92, 255);
        static readonly Color StarBlue = new Color32(184, 249, 255, 255);
        static readonly Color StarGold = new Color32(248, 231, 175, 255);

        Camera cam;
        Star[] stars;
        SpriteRenderer[] renderers;
        Color[] baseColors;
        Vector3[] baseScales;
        SpriteRenderer[] trail; // [2k] streak, [2k+1] head, for each pooled shooting star
        const int ShootingPool = 3;
        readonly float[] shotStart = new float[ShootingPool], shotLife = new float[ShootingPool], shotSpeed = new float[ShootingPool], shotAngle = new float[ShootingPool];
        readonly Vector2[] shotOrigin = new Vector2[ShootingPool];
        SpriteRenderer[] glows;
        float[] glowAlpha;
        float nextShootingStar;
        Transform gradient;
        float top, bottom, left, right, pulseUntil;
        int lastW, lastH;
        Sprite dot;

        public int StarCount => stars?.Length ?? 0;
        public StarLayer[] Layers => layers;
        /// <summary>Number of created stars per layer index, for tests and the R1 report.</summary>
        public int[] CountPerLayer()
        {
            var c = new int[layers.Length];
            for (int i = 0; i < (stars?.Length ?? 0); i++) c[Mathf.Max(0, StarLayers.Pick(i, stars.Length, layers))]++;
            return c;
        }

        void Start()
        {
            cam = Camera.main;
            starCount = Mathf.Clamp(Mathf.RoundToInt(DevArgs.GetFloat(Dev.DevCommandLine.Args, "-g003Stars", starCount)), 1, 2000); // perf comparison only
            dot = CreateDotSprite();
            gradient = CreateGradient().transform;
            CreateStars();
            Fit(true);
            CreateShootingStar();
            nextShootingStar = Time.time + Random.Range(0.8f, 2.5f);
        }

        /// <summary>§13: brief, gentle brightening after a correct answer. No full-screen flash.</summary>
        public void Pulse(float seconds = 0.6f) => pulseUntil = Time.time + seconds;

        void Update()
        {
            Fit(false);
            bool moving = !MotionSettings.Reduced;
            float pointer = moving ? StarField.NormalizedPointerX(Input.mousePosition.x, Screen.width) * pointerInfluence : 0f;
            float dt = Time.deltaTime, t = Time.time;
            float boost = Time.time < pulseUntil ? 0.25f : 0f;
            for (int i = 0; i < stars.Length; i++)
            {
                if (moving) StarField.Step(ref stars[i], dt, pointer, top, bottom);
                var c = baseColors[i];
                c.a = Mathf.Clamp01((moving ? StarField.Opacity(stars[i], t) : stars[i].BaseOpacity) + (i % 5 == 0 ? boost : 0f));
                renderers[i].color = c;
                renderers[i].transform.localPosition = new Vector3(stars[i].X, stars[i].Y, 0f);
                if (glows[i] != null)
                {
                    var g = baseColors[i];
                    g.a = c.a * glowAlpha[i]; // the halo breathes with its star: visible twinkle, not only a dot
                    glows[i].color = g;
                }
                if (stars[i].IsSparkle && moving)
                {
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * stars[i].TwinkleSpeed * 2.4f + stars[i].TwinkleOffset);
                    renderers[i].transform.localScale = baseScales[i] * (0.55f + 0.6f * tw * tw);
                    renderers[i].transform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 0.3f + stars[i].TwinkleOffset));
                }
                else if (stars[i].Depth >= 0.8f)
                {
                    renderers[i].transform.localScale = baseScales[i] * (moving ? StarField.LargePulse(stars[i], t) : 1f);
                    renderers[i].transform.localRotation = Quaternion.Euler(0f, 0f, moving ? t * 2f + stars[i].TwinkleOffset * Mathf.Rad2Deg : 0f);
                }
            }
            UpdateShootingStar(moving, t);
        }

        void Fit(bool force)
        {
            if (cam == null) return;
            if (!force && Screen.width == lastW && Screen.height == lastH) return;
            lastW = Screen.width; lastH = Screen.height;
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            Vector3 c = cam.transform.position;
            top = c.y + h / 2f + 0.2f; bottom = c.y - h / 2f - 0.2f; left = c.x - w / 2f; right = c.x + w / 2f;
            transform.position = new Vector3(0f, 0f, 10f);
            gradient.localPosition = new Vector3(c.x, c.y, 1f);
            gradient.localScale = new Vector3(w / 2.56f * 1.02f, h / 1.44f * 1.02f, 1f); // gradient sprite is 256x144 px at 100 ppu
            if (!force) return;
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].X = stars[i].BaseX = Random.Range(left, right);
                stars[i].Y = Random.Range(bottom, top);
            }
        }

        void CreateStars()
        {
            stars = new Star[starCount];
            renderers = new SpriteRenderer[starCount];
            baseColors = new Color[starCount];
            baseScales = new Vector3[starCount];
            glows = new SpriteRenderer[starCount];
            glowAlpha = new float[starCount];
            for (int i = 0; i < starCount; i++)
            {
                // §4: far / mid / near bands with clearly different size, brightness, speed and parallax.
                var layer = layers[Mathf.Max(0, StarLayers.Pick(i, starCount, layers))];
                bool sparkle = sparkleSprite != null && Random.value < sparkleRatio && layer.Depth.x >= 0.45f; // sparkles never in the far band
                stars[i] = new Star
                {
                    Depth = Random.Range(layer.Depth.x, layer.Depth.y),
                    FallSpeed = Random.Range(layer.FallSpeed.x, layer.FallSpeed.y),
                    Size = sparkle ? Random.Range(sparkleSize.x, sparkleSize.y) : Random.Range(layer.Size.x, layer.Size.y),
                    BaseOpacity = sparkle ? 0.8f : Random.Range(layer.Opacity.x, layer.Opacity.y),
                    TwinkleSpeed = sparkle ? Random.Range(0.4f, 0.8f) : Random.Range(layer.TwinkleSpeed.x, layer.TwinkleSpeed.y),
                    TwinkleOffset = Random.Range(0f, Mathf.PI * 2f),
                    IsSparkle = sparkle
                };
                float depth = stars[i].Depth;
                var go = new GameObject(sparkle ? "Sparkle" : "Star");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sparkle ? sparkleSprite : dot;
                sr.sortingOrder = sortingOrder + 1 + Mathf.RoundToInt(depth * 3);
                float size = sr.sprite.bounds.size.x;
                go.transform.localScale = Vector3.one * (stars[i].Size / Mathf.Max(size, 0.0001f));
                baseScales[i] = go.transform.localScale;
                baseColors[i] = sparkle || Random.value < 0.08f ? StarGold : StarBlue; // §8: a little pale yellow
                renderers[i] = sr;
                // All sparkles and about half of the near stars get a soft additive halo.
                if (glowSprite != null && (sparkle || (depth >= 0.8f && Random.value < 0.3f)))
                {
                    var halo = new GameObject("Glow").AddComponent<SpriteRenderer>();
                    halo.transform.SetParent(go.transform, false);
                    halo.sprite = glowSprite;
                    if (glowMaterial != null) halo.sharedMaterial = glowMaterial;
                    halo.sortingOrder = sr.sortingOrder - 1;
                    float k = sparkle ? 1.2f : Random.Range(2.6f, 3.6f);
                    halo.transform.localScale = Vector3.one * (k * size / Mathf.Max(glowSprite.bounds.size.x, 0.0001f));
                    glows[i] = halo;
                    glowAlpha[i] = sparkle ? 0.45f : Random.Range(0.22f, 0.38f);
                }
            }
        }

        void CreateShootingStar()
        {
            trail = new SpriteRenderer[ShootingPool * 2];
            for (int i = 0; i < trail.Length; i++)
            {
                bool head = i % 2 == 1;
                var go = new GameObject(head ? "ShootingStarHead" : "ShootingStarTrail");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = head ? (glowSprite != null ? glowSprite : dot) : (trailSprite != null ? trailSprite : dot);
                if (glowMaterial != null) sr.sharedMaterial = glowMaterial;
                sr.sortingOrder = sortingOrder + 5 + (head ? 1 : 0);
                var b = sr.sprite.bounds.size;
                // trace_01 is a vertical streak: stretch it to about 2.4 units; the head is a 0.5-unit glow
                go.transform.localScale = head ? Vector3.one * (0.5f / Mathf.Max(b.x, 0.0001f)) : new Vector3(0.35f / Mathf.Max(b.x, 0.0001f), 2.4f / Mathf.Max(b.y, 0.0001f), 1f);
                go.SetActive(false);
                trail[i] = sr;
            }
            for (int k = 0; k < ShootingPool; k++) shotStart[k] = -100f;
        }

        void UpdateShootingStar(bool moving, float now)
        {
            if (!moving)
            {
                for (int i = 0; i < trail.Length; i++) trail[i].gameObject.SetActive(false);
                nextShootingStar = now + 2f;
                return;
            }
            if (now >= nextShootingStar)
            {
                for (int k = 0; k < ShootingPool; k++)
                {
                    if (now - shotStart[k] < shotLife[k]) continue; // busy
                    shotStart[k] = now;
                    shotLife[k] = Random.Range(0.7f, 1.2f);
                    shotSpeed[k] = Random.Range(8f, 12f);
                    shotAngle[k] = Random.Range(-34f, -14f);
                    shotOrigin[k] = new Vector2(Random.Range(left, left + (right - left) * 0.7f), Random.Range(bottom + (top - bottom) * 0.35f, top - 0.3f));
                    break;
                }
                nextShootingStar = now + Random.Range(shootingInterval.x, shootingInterval.y);
            }
            for (int k = 0; k < ShootingPool; k++)
            {
                float age = now - shotStart[k];
                bool visible = age >= 0f && age < shotLife[k];
                float a = shotAngle[k] * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var head = shotOrigin[k] + dir * (age * shotSpeed[k]);
                float fade = Mathf.Sin(Mathf.Clamp01(age / Mathf.Max(shotLife[k], 0.01f)) * Mathf.PI); // ease in and out, no pop
                for (int j = 0; j < 2; j++)
                {
                    var sr = trail[k * 2 + j];
                    sr.gameObject.SetActive(visible);
                    if (!visible) continue;
                    bool isHead = j == 1;
                    var pos = isHead ? head : head - dir * 1.2f;
                    sr.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                    sr.transform.localRotation = Quaternion.Euler(0f, 0f, shotAngle[k] + (isHead ? 0f : 90f));
                    var color = StarBlue; color.a = fade * (isHead ? 0.9f : 0.65f);
                    sr.color = color;
                }
            }
        }

        GameObject CreateGradient()
        {
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "GalaxyGradient" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1), v = y / (float)(h - 1); // v = 0 at the bottom
                Color c = Color.Lerp(DeepNavy, Navy, Mathf.SmoothStep(0f, 1f, v));
                float side = Mathf.Clamp01(Mathf.Abs(u - 0.5f) * 2f);
                c = Color.Lerp(c, NightBlue, side * side * (1f - v) * 0.55f);
                // elliptical teal glow centred just under the bottom edge
                float d = Mathf.Sqrt(Mathf.Pow((u - 0.5f) / 0.62f, 2f) + Mathf.Pow((v + 0.08f) / 0.75f, 2f));
                float teal = Mathf.Clamp01(1f - d);
                c = Color.Lerp(c, Teal, teal * teal * 0.75f);
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            var go = new GameObject("Layer0_Gradient");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sr.sortingOrder = sortingOrder;
            return go;
        }

        static Sprite CreateDotSprite()
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "StarDot" };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
