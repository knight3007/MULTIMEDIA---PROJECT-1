using MP1.Core;
using UnityEngine;

namespace MP1.Game
{
    public class JamShotView : MonoBehaviour
    {
        public char Character;
        public int Id;
        public float Speed, SpeedScale = 1f;
        public SpriteRenderer Orb, Glow, Spark, Reticle;
        public float GlowBase = 1f;
        float flickerAt, wrongUntil;

        public void SetSelected(bool selected) { if (Reticle != null) Reticle.enabled = selected; }
        public void FlashWrong() { wrongUntil = Time.time + 0.15f; }

        void Update()
        {
            transform.position += Vector3.down * (Speed * SpeedScale * Time.deltaTime);
            if (Orb != null) Orb.color = Time.time < wrongUntil ? new Color32(255, 70, 70, 255) : new Color32(255, 79, 216, 255);
            if (MotionSettings.Reduced) return;
            if (Orb != null) Orb.transform.Rotate(0f, 0f, 180f * Time.deltaTime);
            if (Glow != null) Glow.transform.localScale = Vector3.one * GlowBase * (1f + 0.1f * Mathf.Sin(Time.time * 9f));
            if (Spark != null && Time.time >= flickerAt)
            {
                flickerAt = Time.time + 0.08f;
                Spark.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                Spark.color = new Color(1f, 0.3f, 0.85f, Random.Range(0.3f, 0.9f));
            }
        }
    }
}
