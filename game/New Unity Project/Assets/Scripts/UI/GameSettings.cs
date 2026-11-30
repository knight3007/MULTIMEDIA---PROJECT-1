using MP1.Core;
using UnityEngine;

namespace MP1.UI
{
    /// <summary>R10 player settings, kept in PlayerPrefs: master and music volume (0-10 steps), reduced motion, fullscreen.</summary>
    public static class GameSettings
    {
        const string MasterKey = "mp1.master_volume", MusicKey = "mp1.music_volume", MotionKey = "mp1.reduced_motion", FlashKey = "mp1.flash_level", SlowKey = "mp1.slow_vocabulary";

        public static int MasterStep { get => PlayerPrefs.GetInt(MasterKey, 8); set { PlayerPrefs.SetInt(MasterKey, Mathf.Clamp(value, 0, 10)); Apply(); } }
        public static int MusicStep { get => PlayerPrefs.GetInt(MusicKey, 5); set { PlayerPrefs.SetInt(MusicKey, Mathf.Clamp(value, 0, 10)); Apply(); } }
        public static float MusicVolume => MusicStep / 10f;

        public static bool ReducedMotion
        {
            get => PlayerPrefs.GetInt(MotionKey, 0) == 1;
            set { PlayerPrefs.SetInt(MotionKey, value ? 1 : 0); Apply(); }
        }

        public static int FlashLevel { get => PlayerPrefs.GetInt(FlashKey, 2); set { PlayerPrefs.SetInt(FlashKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); } }
        public static float FlashScale => FlashLevel == 2 ? 1f : FlashLevel == 1 ? 0.4f : 0f;
        public static bool SlowVocabulary { get => PlayerPrefs.GetInt(SlowKey, 0) == 1; set { PlayerPrefs.SetInt(SlowKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set => Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        /// <summary>Pushes the stored values into the engine; called on start and after each change.</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterStep / 10f;
            if (PlayerPrefs.HasKey(MotionKey)) MotionSettings.Reduced = ReducedMotion;
            PlayerPrefs.Save();
        }
    }
}
