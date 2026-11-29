using MP1.Core;
using UnityEngine;

namespace MP1.UI
{
    /// <summary>Turns a UI element at a constant speed (degrees per second). Stops under F2 reduced motion.</summary>
    public class Spinner : MonoBehaviour
    {
        [SerializeField] float speed = 6f;

        void Update()
        {
            if (!MotionSettings.Reduced) transform.Rotate(0, 0, speed * Time.unscaledDeltaTime);
        }
    }
}
