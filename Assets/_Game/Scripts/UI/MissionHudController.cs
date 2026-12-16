using MobileTacticalFPS.Mission;
using MobileTacticalFPS.Weapons;
using TMPro;
using UnityEngine;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Pure uGUI mission status bar + end-of-mission result panel (Restart / Next Level),
    /// with an optional capture-zone progress bar.
    /// </summary>
    [DisallowMultipleComponent]
    public class MissionHudController : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private MissionManager missionManager;
        [SerializeField] private MinePlantingController mineController;
        [SerializeField] private WeaponController weaponController;

        [Header("Top Objective Bar")]
        [SerializeField] private TMP_Text missionTitleText;
        [SerializeField] private TMP_Text objectiveProgressText;
        [SerializeField] private TMP_Text resourceText;

        [Header("Result Panel")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultReasonText;
        [SerializeField] private UnityEngine.UI.Button restartButton;
        [SerializeField] private UnityEngine.UI.Button nextLevelButton;
        [SerializeField] private UnityEngine.UI.Button mainMenuButton;
        [SerializeField] private UnityEngine.UI.Button topMenuButton;

        [Header("Emplacement Bar (Optional)")]
        [SerializeField] private GameObject heatBarRoot;
        [SerializeField] private UnityEngine.UI.Image heatBarFill;
        [SerializeField] private TMP_Text interactionPromptText;

        [Header("Capture Zone (Optional)")]
        [SerializeField] private GameObject captureBarRoot;
        [SerializeField] private UnityEngine.UI.Image captureBarFill;
        [SerializeField] private TMP_Text captureStatusText;

        private bool _wasMounted;
        private EmplacementWeapon[] _emplacements;

        private void Awake()
        {
            if (!missionManager) missionManager = FindAnyObjectByType<MissionManager>();
            if (!mineController) mineController = FindAnyObjectByType<MinePlantingController>();
            if (!weaponController) weaponController = FindAnyObjectByType<WeaponController>();

            if (resultPanel)
                resultPanel.SetActive(false);
            if (heatBarRoot)
                heatBarRoot.SetActive(false);
            if (interactionPromptText)
                interactionPromptText.gameObject.SetActive(false);
            if (captureBarRoot)
                captureBarRoot.SetActive(false);

            if (restartButton)
                restartButton.onClick.AddListener(OnRestartClicked);
            if (nextLevelButton)
                nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            if (mainMenuButton)
                mainMenuButton.onClick.AddListener(OnMainMenuClicked);
            if (topMenuButton)
                topMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        private void OnEnable()
        {
            if (missionManager)
            {
                missionManager.MissionStateChanged += HandleMissionStateChanged;
                missionManager.ProgressChanged += HandleProgressChanged;
            }

            if (mineController)
                mineController.MineStateChanged += RefreshResourceText;
            if (weaponController)
                weaponController.WeaponStateChanged += HandleWeaponChanged;
        }

        private void OnDisable()
        {
            if (missionManager)
            {
                missionManager.MissionStateChanged -= HandleMissionStateChanged;
                missionManager.ProgressChanged -= HandleProgressChanged;
            }

            if (mineController)
                mineController.MineStateChanged -= RefreshResourceText;
            if (weaponController)
                weaponController.WeaponStateChanged -= HandleWeaponChanged;
        }

        private void Start()
        {
            _emplacements = FindObjectsByType<EmplacementWeapon>(FindObjectsInactive.Exclude);

            if (missionManager)
            {
                if (missionTitleText && missionManager.Config)
                {
                    missionTitleText.text = missionManager.Config.displayTitle.ToUpperInvariant();
                    // Long level titles shrink to fit on one line instead of wrapping and
                    // squeezing the objective summary underneath in the top mission strip.
                    if (missionTitleText.text.Length > 22)
                    {
                        missionTitleText.textWrappingMode = TextWrappingModes.NoWrap;
                        missionTitleText.enableAutoSizing = true;
                        missionTitleText.fontSizeMax = missionTitleText.fontSize > 1f ? missionTitleText.fontSize : 20f;
                        missionTitleText.fontSizeMin = 11f;
                    }
                }

                HandleProgressChanged(missionManager.DefeatedTargets, missionManager.TotalTargets);
                if (missionManager.State != MissionState.InProgress)
                    HandleMissionStateChanged(missionManager.State, missionManager.FailureReason);
            }

            RefreshResourceText();
        }

        private void Update()
        {
            RefreshEmplacementStatus();
        }

        // ── Capture zone public API ───────────────────────────────────────────

        /// <summary>
        /// Updates the optional capture-zone progress bar.
        /// </summary>
        /// <param name="visible">Whether to show the bar at all.</param>
        /// <param name="progress01">Fill amount in [0, 1].</param>
        /// <param name="label">Status label displayed next to the bar.</param>
        public void SetCaptureProgress(bool visible, float progress01, string label)
        {
            if (captureBarRoot)
                captureBarRoot.SetActive(visible);

            if (!visible)
                return;

            if (captureBarFill)
            {
                float clamped = Mathf.Clamp01(progress01);
                RectTransform rt = captureBarFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(clamped, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                captureBarFill.color = Color.Lerp(
                    new Color(0.24f, 0.65f, 1f, 1f),
                    new Color(0.18f, 0.95f, 0.45f, 1f),
                    clamped);
            }

            if (captureStatusText)
                captureStatusText.text = label ?? string.Empty;
        }

        // ── Emplacement status ────────────────────────────────────────────────

        private void RefreshEmplacementStatus()
        {
            EmplacementWeapon mounted = EmplacementWeapon.ActiveMounted;

            // Mission over: the result panel owns the screen, so the mount prompt / heat bar
            // must not draw on top of the result buttons.
            if (missionManager && missionManager.State != MissionState.InProgress)
            {
                if (heatBarRoot && heatBarRoot.activeSelf) heatBarRoot.SetActive(false);
                if (interactionPromptText && interactionPromptText.gameObject.activeSelf)
                    interactionPromptText.gameObject.SetActive(false);
                _wasMounted = false;
                return;
            }

            if (heatBarRoot)
                heatBarRoot.SetActive(mounted != null);

            if (mounted)
            {
                _wasMounted = true;
                if (heatBarFill)
                {
                    RectTransform fillRt = heatBarFill.rectTransform;
                    fillRt.anchorMin = Vector2.zero;
                    fillRt.anchorMax = new Vector2(Mathf.Clamp01(mounted.HeatNormalized), 1f);
                    fillRt.offsetMin = Vector2.zero;
                    fillRt.offsetMax = Vector2.zero;
                    heatBarFill.color = mounted.IsOverheated
                        ? new Color(1f, 0.22f, 0.15f, 1f)
                        : Color.Lerp(new Color(0.95f, 0.78f, 0.18f, 1f), new Color(1f, 0.3f, 0.1f, 1f), mounted.HeatNormalized);
                }

                if (resourceText)
                {
                    int pct = Mathf.RoundToInt(mounted.HeatNormalized * 100f);
                    resourceText.text = mounted.IsOverheated
                        ? $"BIXI A\u015eIRI ISINDI! ({pct}%)"
                        : $"BIXI MEVZ\u0130 | ISI: {pct}%";
                }

                if (interactionPromptText)
                {
                    interactionPromptText.gameObject.SetActive(true);
                    interactionPromptText.text = TouchHudActive() ? "MEVZ\u0130DEN \u00c7IK" : "[E] MEVZ\u0130DEN \u00c7IK";
                }
                return;
            }

            if (_wasMounted)
            {
                _wasMounted = false;
                RefreshResourceText();
            }

            if (interactionPromptText)
            {
                EmplacementWeapon nearby = null;
                if (_emplacements != null)
                {
                    for (int i = 0; i < _emplacements.Length; i++)
                    {
                        EmplacementWeapon emp = _emplacements[i];
                        if (emp && emp.IsPlayerInRange)
                        {
                            nearby = emp;
                            break;
                        }
                    }
                }

                interactionPromptText.gameObject.SetActive(nearby != null);
                if (nearby != null)
                    interactionPromptText.text = TouchHudActive() ? "BIXI MEVZ\u0130YE GE\u00c7" : "[E] BIXI MEVZ\u0130YE GE\u00c7";
            }
        }

        // ── Mission event handlers ────────────────────────────────────────────

        private static bool TouchHudActive()
        {
            MobileTacticalFPS.Input.CombinedPlayerInputSource combined =
                FindAnyObjectByType<MobileTacticalFPS.Input.CombinedPlayerInputSource>();
            if (combined != null)
                return combined.IsTouchHudActive;
            return Application.isMobilePlatform;
        }

        private void HandleProgressChanged(int defeated, int total)
        {
            if (objectiveProgressText)
                objectiveProgressText.text = $"HEDEFLER: {defeated} / {total}";
        }

        private void HandleWeaponChanged(FpsGame.Weapons.WeaponItem item, int ammo, int mag, bool reloading)
        {
            RefreshResourceText();
        }

        private void RefreshResourceText()
        {
            if (!resourceText)
                return;

            if (mineController && mineController.IsMineEquipped)
            {
                resourceText.text = $"MAYIN: {mineController.RemainingMines} (KURULU: {mineController.PlantedMineCount})";
                return;
            }

            if (mineController && mineController.PlantedMineCount > 0)
            {
                resourceText.text = TouchHudActive() ? $"KURULU MAYIN: {mineController.PlantedMineCount}  [PATLAT]" : $"KURULU MAYIN: {mineController.PlantedMineCount}  [F / PATLAT]";
                return;
            }

            if (weaponController)
            {
                int rockets = weaponController.GetTotalLimitedAntiArmorAmmo();
                if (rockets > 0 || (missionManager && missionManager.Config && missionManager.Config.levelId == "level_02"))
                {
                    resourceText.text = $"ROKET: {rockets}";
                    return;
                }
            }

            resourceText.text = missionManager && missionManager.Config
                ? missionManager.Config.objectiveSummary
                : string.Empty;
        }

        private void HandleMissionStateChanged(MissionState state, string reason)
        {
            if (!resultPanel)
                return;

            if (state == MissionState.InProgress)
            {
                resultPanel.SetActive(false);
                return;
            }

            resultPanel.SetActive(true);
            bool won = state == MissionState.Completed;

            if (resultTitleText)
            {
                resultTitleText.text = won ? "GÖREV TAMAMLANDI" : "GÖREV BAŞARISIZ";
                resultTitleText.color = won
                    ? new Color(0.3f, 0.95f, 0.45f, 1f)
                    : new Color(1f, 0.35f, 0.3f, 1f);
            }

            if (resultReasonText)
                resultReasonText.text = reason;

            if (nextLevelButton)
            {
                bool hasNext = won && missionManager && missionManager.Config &&
                               !string.IsNullOrEmpty(missionManager.Config.nextSceneName) &&
                               Application.CanStreamedLevelBeLoaded(missionManager.Config.nextSceneName);
                nextLevelButton.gameObject.SetActive(hasNext);
            }
        }

        // ── Button handlers ───────────────────────────────────────────────────

        private void OnRestartClicked()
        {
            Time.timeScale = 1f;
            missionManager?.RestartLevel();
        }

        private void OnNextLevelClicked()
        {
            Time.timeScale = 1f;
            missionManager?.LoadNextLevel();
        }

        private void OnMainMenuClicked()
        {
            Time.timeScale = 1f;
            missionManager?.LoadMainMenu();
        }
    }
}
