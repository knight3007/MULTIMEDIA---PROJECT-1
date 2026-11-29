using UnityEngine;

namespace MP1.UI
{
    /// <summary>
    /// Owner R6: the pointer is a cyan aiming reticle in every scene and turns red while the left button is held,
    /// matching the red laser the menu ship fires.
    /// </summary>
    public class GameCursor : MonoBehaviour
    {
        Texture2D idle, firing;
        bool red;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("GameCursor");
            DontDestroyOnLoad(go);
            go.AddComponent<GameCursor>();
        }

        void Awake()
        {
            idle = Resources.Load<Texture2D>("UI/cursor_pointer");
            firing = Resources.Load<Texture2D>("UI/cursor_firing");
            Apply(false);
        }

        void Update()
        {
            bool held = Input.GetMouseButton(0);
            if (held != red) Apply(held);
        }

        void Apply(bool fire)
        {
            red = fire;
            var tex = fire && firing != null ? firing : idle;
            if (tex != null) Cursor.SetCursor(tex, new Vector2(tex.width / 2f, tex.height / 2f), CursorMode.Auto); // hotspot = reticle centre
        }
    }
}
