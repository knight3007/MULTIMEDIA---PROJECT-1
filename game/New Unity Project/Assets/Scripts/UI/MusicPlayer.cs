using UnityEngine;
using UnityEngine.SceneManagement;

namespace MP1.UI
{
    /// <summary>R10 background music: one persistent player, a calm track for menus and a faster one for Meteor Defense,
    /// crossfading when the track changes. Volumes live in <see cref="GameSettings"/>. Tracks are CC0 (see ASSET_SOURCES).</summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        public static MusicPlayer Instance { get; private set; }
        AudioSource a, b;
        public void SetPitch(float pitch) { if (a) a.pitch = pitch; if (b) b.pitch = pitch; }   // sources may already be gone on quit
        string current;
        float fade = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode || Instance != null) return;   // headless tests and builds stay silent
            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            a = NewSource(); b = NewSource();
            SceneManager.sceneLoaded += (scene, _) => PlayFor(scene.name);
            GameSettings.Apply();
            PlayFor(SceneManager.GetActiveScene().name);
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.ignoreListenerPause = true;   // the pause menu pauses effects and speech, not the music
            return s;
        }

        public static string TrackFor(string scene) => scene == "MeteorDefense" ? "Music/music_game" : "Music/music_menu";

        void PlayFor(string scene)
        {
            SetPitch(1f);
            string track = TrackFor(scene);
            if (track == current) return;
            current = track;
            var clip = Resources.Load<AudioClip>(track);
            if (clip == null) return;
            (a, b) = (b, a);          // a is the new track, b fades out
            a.clip = clip; a.volume = 0f; a.Play();
            fade = 0f;
        }

        void Update()
        {
            float target = GameSettings.MusicVolume * 0.6f;   // music sits under speech and effects
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / 1.2f);
            a.volume = target * fade;
            b.volume = target * (1f - fade);
            if (fade >= 1f && b.isPlaying) b.Stop();
        }
    }
}
