using UnityEngine;

namespace MP1.UI
{
    public class DevOverlay : MonoBehaviour
    {
        public static bool Visible;
        [SerializeField] GameObject panel;

        void Start() => Refresh();
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F12)) return;
            Visible = !Visible;
            Refresh();
        }
        public void Refresh() { if (panel != null) panel.SetActive(Visible); }
    }
}
