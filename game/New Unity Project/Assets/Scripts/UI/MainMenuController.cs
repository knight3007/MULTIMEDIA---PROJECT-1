using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.UI
{
    /// <summary>S01 shell: Vocabulary Library (G-004), Exit and the technical test entries work; the other product entries are visibly unavailable.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] Button playButton, libraryButton, continueButton, typographyButton, sandboxButton, mediaButton, exitButton;

        void Start()
        {
            playButton.onClick.AddListener(() => SceneNav.Load("VocabularyLibrary"));
            libraryButton.onClick.AddListener(() => SceneNav.Load("ImportExcel"));
            string manifest = PlayerPrefs.GetString("LastPackManifest", "");
            string name = PlayerPrefs.GetString("LastPackName", "");
            continueButton.gameObject.SetActive(!string.IsNullOrEmpty(manifest) && !string.IsNullOrEmpty(name));
            if (continueButton.gameObject.activeSelf)
            {
                continueButton.GetComponentInChildren<TMPro.TMP_Text>().text = "Tiếp tục: " + name;
                continueButton.onClick.AddListener(() =>
                {
                    var load = MP1.Content.ContentPackReader.Load(manifest);
                    if (!load.Ok) { continueButton.interactable = false; return; }
                    var mode = PlayerPrefs.GetInt("LastPackMode", 0) == 1 ? MP1.Content.LearningMode.JapaneseToVietnamese : MP1.Content.LearningMode.EnglishToVietnamese;
                    MP1.Content.LearningSession.Select(MP1.Content.PackEligibility.Evaluate(load.Pack), mode);
                    SceneNav.Load("VocabularyPreview");
                });
            }
            typographyButton.onClick.AddListener(() => SceneNav.Load("TypographyInput"));
            sandboxButton.onClick.AddListener(() => SceneNav.Load("GameplaySandbox"));
            mediaButton.onClick.AddListener(() => SceneNav.Load("MediaProbe"));
            exitButton.onClick.AddListener(Quit);
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
        }

        void Update()
        {
            // Keep keyboard navigation alive after a mouse click on empty space clears the selection.
            if (EventSystem.current.currentSelectedGameObject == null && (Input.GetAxisRaw("Vertical") != 0 || Input.GetKeyDown(KeyCode.Tab)))
                EventSystem.current.SetSelectedGameObject(playButton.gameObject);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
