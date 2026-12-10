using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Mobile-friendly Level Select Main Menu controller (uGUI + InputSystemUIInputModule).
    /// Binds level cards (Level 1 to Level 8) cleanly to build scenes.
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

        [SerializeField] private LevelButtonBinding[] levelButtons;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (levelButtons == null)
                return;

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

        public void LoadLevel(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
                return;

            SceneManager.LoadScene(sceneName);
        }
    }
}
