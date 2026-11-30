using MP1.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>R9 import loader: a dim planet spins while its lit copy fills from the bottom with progress; an outer ring
    /// shows the same value. While the system boots (Docker + AI warm-up) a scan arc sweeps instead of filling.</summary>
    public sealed class PlanetLoader : MonoBehaviour
    {
        [SerializeField] RectTransform dimPlanet, fillMask, litPlanet, surface, scanArc;
        [SerializeField] Image dimImage, litImage, ring, surfaceGlow;
        [SerializeField] TMP_Text percent, caption;
        [SerializeField] float size = 420f;

        public float Progress { get; set; }
        public bool Booting { get; set; }
        public bool HidePercent { get; set; }
        public float Shown { get; private set; }
        string captionText = "";
        float angle;

        public string Caption { get => captionText; set { captionText = value ?? ""; if (caption != null) caption.text = captionText; } }

        public void SetPlanet(Sprite sprite)
        {
            if (sprite == null) return;
            if (dimImage != null) dimImage.sprite = sprite;
            if (litImage != null) litImage.sprite = sprite;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool still = MotionSettings.Reduced;
            float target = Booting ? 0f : Mathf.Clamp01(Progress);
            Shown = still || Mathf.Abs(Shown - target) < 0.001f ? target : Mathf.Lerp(Shown, target, 1f - Mathf.Exp(-4f * dt));   // eases toward real progress, never ahead of it
            if (!still) angle -= (Booting ? 40f : 14f) * dt;
            var rot = Quaternion.Euler(0, 0, angle);
            if (dimPlanet != null) dimPlanet.localRotation = rot;
            if (litPlanet != null) litPlanet.localRotation = rot;
            if (fillMask != null) fillMask.sizeDelta = new Vector2(size, size * Shown);
            if (surface != null)
            {
                surface.anchoredPosition = new Vector2(0, size * Shown);
                surface.gameObject.SetActive(Shown > 0.01f && Shown < 0.995f);
                // the lit edge is a chord of the circle: as wide as the planet at this height
                float h = Shown * 2f - 1f;
                surface.sizeDelta = new Vector2(size * 1.05f * Mathf.Sqrt(Mathf.Max(0f, 1f - h * h)) + 20f, surface.sizeDelta.y);
            }
            if (surfaceGlow != null) { var c = surfaceGlow.color; c.a = still ? 0.8f : 0.6f + 0.3f * Mathf.Sin(Time.unscaledTime * 5f); surfaceGlow.color = c; }
            if (ring != null) ring.fillAmount = Shown;
            if (scanArc != null)
            {
                scanArc.gameObject.SetActive(Booting);
                if (!still) scanArc.Rotate(0, 0, -220f * dt);
            }
            if (dimImage != null) dimImage.color = new Color(0.2f, 0.27f, 0.38f, Booting ? 0.5f + (still ? 0f : 0.15f * Mathf.Sin(Time.unscaledTime * 3f)) : 0.7f);
            if (percent != null) percent.text = Booting || HidePercent ? "" : $"{Mathf.RoundToInt(Shown * 100)}%";
        }
    }
}
