using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Mobile-friendly Main Menu controller (uGUI + InputSystemUIInputModule).
    /// Handles the front page, level select, skin store, other-games page,
    /// short fade transitions and level loading.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuController : MonoBehaviour
    {
        [Serializable]
        public struct LevelButtonBinding
        {
            public string sceneName;
            public Button button;
        }

        [Header("Level Select")]
        [SerializeField] private LevelButtonBinding[] levelButtons;

        [Header("Pages")]
        [SerializeField] private GameObject mainPagePanel;
        [SerializeField] private GameObject levelSelectPanel;
        [SerializeField] private GameObject otherGamesPanel;
        [SerializeField] private GameObject skinShopPanel;

        [Header("Transitions")]
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float fadeInDuration = 0.22f;

        private Coroutine _transition;
        private bool _bound;
        private bool _isLoading;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (fadeGroup)
            {
                fadeGroup.alpha = 0f;
                fadeGroup.blocksRaycasts = false;
                fadeGroup.interactable = false;
            }

            SetPages(mainPagePanel);
            BindLevelButtons();
        }

        private void BindLevelButtons()
        {
            if (_bound || levelButtons == null)
                return;

            _bound = true;
            for (int i = 0; i < levelButtons.Length; i++)
            {
                string targetScene = levelButtons[i].sceneName;
                Button btn = levelButtons[i].button;
                if (!btn || string.IsNullOrEmpty(targetScene))
                    continue;

                btn.interactable = Application.CanStreamedLevelBeLoaded(targetScene);
                btn.onClick.AddListener(() => LoadLevel(targetScene));
            }
        }

        public void ShowMainPage() => TransitionTo(mainPagePanel);

        public void ShowLevelSelect() => TransitionTo(levelSelectPanel);

        public void ShowOtherGames() => TransitionTo(otherGamesPanel);

        public void ShowSkins() => TransitionTo(skinShopPanel);

        private void SetPages(GameObject active)
        {
            SetPage(mainPagePanel, active == mainPagePanel);
            SetPage(levelSelectPanel, active == levelSelectPanel);
            SetPage(otherGamesPanel, active == otherGamesPanel);
            SetPage(skinShopPanel, active == skinShopPanel);
        }

        private void TransitionTo(GameObject page)
        {
            if (!fadeGroup)
            {
                SetPages(page);
                return;
            }

            if (_transition != null)
                StopCoroutine(_transition);
            _transition = StartCoroutine(FadeToPage(page));
        }

        private IEnumerator FadeToPage(GameObject page)
        {
            fadeGroup.blocksRaycasts = true;
            yield return Fade(0f, 1f, fadeOutDuration);
            SetPages(page);
            yield return Fade(1f, 0f, fadeInDuration);
            fadeGroup.blocksRaycasts = false;
            _transition = null;
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            fadeGroup.alpha = to;
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void LoadLevel(string sceneName)
        {
            if (_isLoading || string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
                return;

            _isLoading = true;
            if (_transition != null)
            {
                StopCoroutine(_transition);
                _transition = null;
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (fadeGroup && gameObject.activeInHierarchy)
                StartCoroutine(LoadWithFade(sceneName));
            else
                SceneManager.LoadScene(sceneName);
        }

        private IEnumerator LoadWithFade(string sceneName)
        {
            fadeGroup.blocksRaycasts = true;
            yield return Fade(fadeGroup.alpha, 1f, fadeOutDuration);
            SceneManager.LoadScene(sceneName);
        }

        private static void SetPage(GameObject page, bool visible)
        {
            if (page)
                page.SetActive(visible);
        }
    }
}
