using MP1.Core;
using UnityEngine;

namespace MP1.Background
{
    /// <summary>
    /// Owner R6 (menu screens): a ship that turns toward the mouse and follows it with some lag, keeping a short
    /// distance so it never sits on the pointer. A left click fires a laser bolt at the pointer. Purely decorative:
    /// it draws behind the UI and never blocks clicks. F2 (reduced motion) parks it and disables shooting effects.
    /// </summary>
    public class CursorShip : MonoBehaviour
    {
        [SerializeField] Sprite shipSprite, laserSprite, glowSprite, sparkSprite;
        [SerializeField] Material glowMaterial;
        [SerializeField] AudioClip laserSound;
        [SerializeField] float shipWidth = 1.05f;      // world units (≈ 105 px at 1080p)
        [SerializeField] float followLag = 0.45f;      // SmoothDamp time: the "delay" behind the pointer
        [SerializeField] float keepDistance = 1.3f;    // stays this far behind the pointer
        [SerializeField] float turnSpeed = 6f;         // higher = turns faster toward the pointer
        [SerializeField] int sortingOrder = -90;       // above the stars, below every UI canvas

        const int Pool = 10;
        const float BoltSpeed = 24f;
        Camera cam;
        SpriteRenderer ship, flame, flameCore;
        readonly TrailRenderer[] wingTrails = new TrailRenderer[2];
        public bool TrailsEmitting => wingTrails[0] != null && wingTrails[0].emitting;
        readonly SpriteRenderer[] bolts = new SpriteRenderer[Pool];
        readonly Vector2[] boltTarget = new Vector2[Pool], boltDir = new Vector2[Pool];
        readonly SpriteRenderer[] sparks = new SpriteRenderer[Pool];
        readonly float[] sparkStart = new float[Pool];
        int nextBolt;
        Vector2 velocity;
        float angle, flameBase, boltScale, sparkScale;
        AudioSource audioSource;

        public Vector2 Position => ship != null ? (Vector2)ship.transform.position : Vector2.zero;
        public float Angle => angle;
        public int ActiveBolts { get { int n = 0; foreach (var b in bolts) if (b != null && b.gameObject.activeSelf) n++; return n; } }

        void Start()
        {
            cam = Camera.main;
            if (shipSprite == null || cam == null) { enabled = false; return; }
            ship = MakeRenderer("CursorShip", shipSprite, sortingOrder, null);
            ship.transform.localScale = Vector3.one * (shipWidth / shipSprite.bounds.size.x);
            ship.transform.position = new Vector3(cam.transform.position.x - 3f, cam.transform.position.y - 1.5f, 0f);
            if (glowSprite != null)
            {
                flame = MakeRenderer("Engine", glowSprite, sortingOrder - 1, glowMaterial);
                flame.transform.SetParent(ship.transform, false);
                flame.transform.localPosition = new Vector3(0f, -shipSprite.bounds.size.y * 0.52f, 0f);
                flameBase = 0.8f / (glowSprite.bounds.size.x * ship.transform.localScale.x);   // owner R7c: bigger, clearer exhaust
                flameCore = MakeRenderer("EngineCore", glowSprite, sortingOrder + 1, glowMaterial);   // hot white-yellow centre over the orange glow
                flameCore.transform.SetParent(ship.transform, false);
                flameCore.transform.localPosition = flame.transform.localPosition + new Vector3(0f, 0.06f, 0f);
            }
            // Owner R7c: the two yellow wing stripes leave fading light streaks when the ship moves fast.
            foreach (var (i, x) in new[] { (0, -0.324f), (1, 0.324f) })
            {
                var t = new GameObject("WingTrail").AddComponent<TrailRenderer>();
                t.transform.SetParent(ship.transform, false);
                t.transform.localPosition = new Vector3(x, -0.238f, 0f);   // centre of each yellow stripe in sprite units (112×75 px sprite)
                t.time = 0.45f; t.minVertexDistance = 0.03f; t.emitting = false;
                t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 1f) },
                          new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                t.colorGradient = g;
                if (glowMaterial != null) t.sharedMaterial = glowMaterial;
                t.sortingOrder = sortingOrder - 2;
                t.numCapVertices = 2;
                wingTrails[i] = t;
            }
            boltScale = laserSprite != null ? 0.55f / laserSprite.bounds.size.y : 1f;   // bolt ≈ 0.55 units long
            sparkScale = sparkSprite != null ? 0.9f / sparkSprite.bounds.size.x : 1f;
            for (int i = 0; i < Pool; i++)
            {
                if (laserSprite != null) { bolts[i] = MakeRenderer("Laser", laserSprite, sortingOrder + 1, glowMaterial); bolts[i].gameObject.SetActive(false); }
                if (sparkSprite != null) { sparks[i] = MakeRenderer("Hit", sparkSprite, sortingOrder + 2, glowMaterial); sparks[i].gameObject.SetActive(false); sparkStart[i] = -10f; }
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.volume = 0.25f;
        }

        SpriteRenderer MakeRenderer(string name, Sprite sprite, int order, Material mat)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        Vector2 Pointer()
        {
            var p = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, -cam.transform.position.z));
            return p;
        }

        void Update()
        {
            if (ship == null) return;
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            bool moving = !MotionSettings.Reduced;
            Vector2 pos = ship.transform.position, target = Pointer();
            Vector2 toPointer = target - pos;
            // Follow a point keepDistance short of the pointer, with SmoothDamp lag.
            Vector2 goal = toPointer.magnitude > keepDistance ? target - toPointer.normalized * keepDistance : pos;
            pos = moving ? Vector2.SmoothDamp(pos, goal, ref velocity, followLag, 40f, dt) : goal;
            ship.transform.position = new Vector3(pos.x, pos.y, 0f);

            // Turn toward the pointer (the sprite's nose points up, hence -90).
            if (toPointer.sqrMagnitude > 0.0001f)
            {
                float want = Mathf.Atan2(toPointer.y, toPointer.x) * Mathf.Rad2Deg - 90f;
                angle = moving ? Mathf.LerpAngle(angle, want, 1f - Mathf.Exp(-turnSpeed * dt)) : want;
                ship.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            if (flame != null)
            {
                float thrust = Mathf.Clamp01(velocity.magnitude / 6f);
                float flicker = moving ? 0.1f * Mathf.Sin(now * 31f) + 0.06f * Mathf.Sin(now * 53f) : 0f;
                flame.transform.localScale = new Vector3(1f, 1.25f + 0.6f * thrust, 1f) * flameBase * (0.85f + 0.5f * thrust + flicker);   // stretched backwards with thrust
                flame.color = new Color(1f, 0.5f, 0.2f, 0.85f + 0.15f * thrust); // warm engine to match the red hull
                if (flameCore != null)
                {
                    flameCore.transform.localScale = new Vector3(1f, 1.3f + 0.5f * thrust, 1f) * flameBase * (0.38f + 0.18f * thrust + flicker * 0.6f);
                    flameCore.color = new Color(1f, 0.95f, 0.7f, 1f);
                }
            }
            bool fast = moving && velocity.magnitude > 3.5f;
            foreach (var t in wingTrails) if (t != null) t.emitting = fast;

            if (Input.GetMouseButtonDown(0)) Fire(target);
            UpdateBolts(dt, now, moving);
        }

        public void Fire(Vector2 target)
        {
            if (bolts[nextBolt] == null) return;
            var b = bolts[nextBolt];
            Vector2 nose = ship.transform.position + ship.transform.up * (shipSprite.bounds.size.y * ship.transform.localScale.y * 0.5f);
            var dir = target - nose;
            if (dir.sqrMagnitude < 0.01f) dir = ship.transform.up;
            boltDir[nextBolt] = dir.normalized;
            boltTarget[nextBolt] = target;
            b.transform.position = new Vector3(nose.x, nose.y, 0f);
            b.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            b.transform.localScale = Vector3.one * boltScale;
            b.color = Color.white;
            b.gameObject.SetActive(true);
            nextBolt = (nextBolt + 1) % Pool;
            if (laserSound != null) audioSource.PlayOneShot(laserSound);
        }

        void UpdateBolts(float dt, float now, bool moving)
        {
            for (int i = 0; i < Pool; i++)
            {
                var b = bolts[i];
                if (b != null && b.gameObject.activeSelf)
                {
                    Vector2 p = b.transform.position;
                    Vector2 step = boltDir[i] * BoltSpeed * dt;
                    // Arrived at the pointer: the bolt ends in a small spark where the player clicked.
                    if (Vector2.Dot(boltTarget[i] - p, boltDir[i]) <= step.magnitude)
                    {
                        b.gameObject.SetActive(false);
                        if (sparks[i] != null && moving)
                        {
                            sparks[i].transform.position = new Vector3(boltTarget[i].x, boltTarget[i].y, 0f);
                            sparks[i].transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
                            sparkStart[i] = now;
                            sparks[i].gameObject.SetActive(true);
                        }
                    }
                    else b.transform.position = new Vector3(p.x + step.x, p.y + step.y, 0f);
                }
                var s = sparks[i];
                if (s == null || !s.gameObject.activeSelf) continue;
                float age = (now - sparkStart[i]) / 0.28f;
                if (age >= 1f) { s.gameObject.SetActive(false); continue; }
                s.transform.localScale = Vector3.one * sparkScale * (0.4f + 0.8f * age);
                s.color = new Color(1f, 0.75f, 0.6f, 1f - age);
            }
        }
    }
}
