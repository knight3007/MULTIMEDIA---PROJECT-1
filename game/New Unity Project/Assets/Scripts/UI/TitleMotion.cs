using MP1.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>Logo life: a thin orbit arc around "ORBIT" with a small comet riding it, and a slowly breathing glow.</summary>
    public class TitleMotion : MonoBehaviour
    {
        [SerializeField] TMP_Text title;
        [SerializeField] RawImage arc;
        [SerializeField] Sprite cometSprite;
        [SerializeField] Material cometMaterial;
        Texture2D arcTexture;
        RectTransform comet;
        Material titleMat;
        float baseUnderlay;

        void Start()
        {
            if (arc != null)
            {
                arcTexture = PlanetMotion.RingTexture(1024, 200);
                arc.texture = arcTexture;
                if (cometSprite != null)
                {
                    var img = new GameObject("Comet", typeof(RectTransform)).AddComponent<Image>();
                    img.transform.SetParent(arc.transform, false);
                    img.sprite = cometSprite; img.material = cometMaterial; img.raycastTarget = false;
                    img.color = new Color(0.75f, 0.95f, 1f, 0.95f);
                    comet = img.rectTransform; comet.sizeDelta = new Vector2(46, 46);
                }
            }
            if (title != null) { titleMat = title.fontMaterial; baseUnderlay = titleMat.GetColor("_UnderlayColor").a; }
        }

        void OnDestroy() { if (arcTexture != null) Destroy(arcTexture); }

        void Update()
        {
            bool moving = !MotionSettings.Reduced;
            float t = Time.unscaledTime;
            if (comet != null)
            {
                float a = moving ? t * 0.55f : 0.9f;
                var half = arc.rectTransform.sizeDelta * 0.5f;
                comet.anchoredPosition = new Vector2(Mathf.Cos(a) * (half.x - 4f), Mathf.Sin(a) * (half.y - 4f));
                comet.gameObject.SetActive(Mathf.Sin(a) < 0.15f); // hidden on the far side, as if passing behind the word
            }
            if (titleMat != null && moving)
            {
                var c = titleMat.GetColor("_UnderlayColor");
                c.a = baseUnderlay * (0.75f + 0.25f * Mathf.Sin(t * 1.3f));
                titleMat.SetColor("_UnderlayColor", c);
            }
        }
    }
}
