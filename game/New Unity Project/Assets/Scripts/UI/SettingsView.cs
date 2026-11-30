using MP1.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>R10 settings console on the main menu: master and music volume in 10 steps, reduced motion and fullscreen.</summary>
    public sealed class SettingsView : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button openButton, closeButton, masterDown, masterUp, musicDown, musicUp, motionButton, fullscreenButton, flashButton, slowButton;
        [SerializeField] Image[] masterBars, musicBars;
        [SerializeField] AudioClip tick;
        AudioSource sfx;
        static readonly Color BarOn = new Color32(89, 216, 255, 255), BarOff = new Color32(89, 216, 255, 40);

        public bool IsOpen => panel != null && panel.activeSelf;

        void Start()
        {
            sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            masterDown.onClick.AddListener(() => { GameSettings.MasterStep--; Changed(); });
            masterUp.onClick.AddListener(() => { GameSettings.MasterStep++; Changed(); });
            musicDown.onClick.AddListener(() => { GameSettings.MusicStep--; Changed(); });
            musicUp.onClick.AddListener(() => { GameSettings.MusicStep++; Changed(); });
            motionButton.onClick.AddListener(() => { GameSettings.ReducedMotion = !MotionSettings.Reduced; MotionSettings.Reduced = GameSettings.ReducedMotion; Changed(); });
            fullscreenButton.onClick.AddListener(() => { GameSettings.Fullscreen = !GameSettings.Fullscreen; Invoke(nameof(Refresh), 0.1f); Changed(); });
            flashButton.onClick.AddListener(() => { GameSettings.FlashLevel = (GameSettings.FlashLevel + 2) % 3; Changed(); });
            slowButton.onClick.AddListener(() => { GameSettings.SlowVocabulary = !GameSettings.SlowVocabulary; Changed(); });
            panel.SetActive(false);
            Refresh();
        }

        public void Open()
        {
            panel.SetActive(true);
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(masterUp.gameObject);
        }

        public void Close()
        {
            panel.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(openButton.gameObject);
        }

        void Update()
        {
            if (!IsOpen) return;
            SceneNav.BlockEscapeFrame = Time.frameCount + 1;
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        void Changed()
        {
            if (tick != null) sfx.PlayOneShot(tick, 0.5f);
            Refresh();
        }

        void Refresh()
        {
            Bars(masterBars, GameSettings.MasterStep);
            Bars(musicBars, GameSettings.MusicStep);
            Label(motionButton, "Giảm chuyển động: " + (MotionSettings.Reduced ? "BẬT" : "TẮT"));
            Label(flashButton, "Chớp sáng: " + (GameSettings.FlashLevel == 2 ? "BÌNH THƯỜNG" : GameSettings.FlashLevel == 1 ? "GIẢM" : "TẮT"));
            Label(slowButton, "Chậm từ vựng: " + (GameSettings.SlowVocabulary ? "BẬT" : "TẮT"));
            Label(fullscreenButton, "Toàn màn hình: " + (GameSettings.Fullscreen ? "BẬT" : "TẮT"));
        }

        static void Bars(Image[] bars, int step)
        {
            if (bars == null) return;
            for (int i = 0; i < bars.Length; i++) bars[i].color = i < step ? BarOn : BarOff;
        }

        static void Label(Button b, string text) => b.GetComponentInChildren<TMP_Text>().text = text;
    }
}
