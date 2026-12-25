using System.Collections.Generic;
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
        [SerializeField] private UnityEngine.UI.Image objectiveProgressFill;

        [Header("Result Panel Isolation")]
        [SerializeField] private GameObject resultDimmer;
        [SerializeField] private CanvasGroup gameplayHudGroup;
        [SerializeField] private CanvasGroup[] hudIsolationGroups;
        [SerializeField] private CanvasGroup[] hudFadeGroups;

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
        private MissionSequenceController _sequence;
        private EmplacementWeapon[] _emplacements;
        private float _nextEmplacementRefreshAt;
        private MobileTacticalFPS.Input.CombinedPlayerInputSource _combinedInput;
        private bool _combinedInputLookupDone;
        private string _lastObjectiveLabel;
        private Coroutine _objectivePulseRoutine;
        private Color _objectiveBaseColor = Color.white;
        private bool _objectiveBaseColorCaptured;

        private const float ResultButtonWidth = 252f;
        private const float ResultButtonHeight = 72f;
        private const float ResultButtonGap = 28f;
        private const float ResultButtonBottomY = 76f;

        private void Awake()
        {
            if (!missionManager) missionManager = FindAnyObjectByType<MissionManager>();
            if (!mineController) mineController = FindAnyObjectByType<MinePlantingController>();
            if (!weaponController) weaponController = FindAnyObjectByType<WeaponController>();
            _sequence = missionManager ? missionManager.GetComponent<MissionSequenceController>() : null;

            if (resultPanel)
                resultPanel.SetActive(false);
            if (resultDimmer)
                resultDimmer.SetActive(false);
            ApplyResultIsolation(false);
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
            if (_objectivePulseRoutine != null)
            {
                StopCoroutine(_objectivePulseRoutine);
                _objectivePulseRoutine = null;
            }
            if (objectiveProgressText)
            {
                objectiveProgressText.rectTransform.localScale = Vector3.one;
                if (_objectiveBaseColorCaptured)
                    objectiveProgressText.color = _objectiveBaseColor;
            }
        }

        private void Start()
        {
            _emplacements = FindObjectsByType<EmplacementWeapon>(FindObjectsInactive.Exclude);
            _nextEmplacementRefreshAt = Time.unscaledTime + 1f;
            ResolveCombinedInput();

            if (missionManager)
            {
                if (missionTitleText && missionManager.Config)
                {
                    missionTitleText.text = (missionManager.Config.displayTitle ?? string.Empty).ToUpperInvariant();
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

        /// <summary>
        /// Updates the top objective strip with a staged mission label and progress.
        /// </summary>
        public void SetObjectivePhase(string label, float progress01)
        {
            if (objectiveProgressText)
            {
                if (!_objectiveBaseColorCaptured)
                {
                    _objectiveBaseColor = objectiveProgressText.color;
                    _objectiveBaseColorCaptured = true;
                }
                bool changed = !string.IsNullOrEmpty(label)
                    && !string.IsNullOrEmpty(_lastObjectiveLabel)
                    && !string.Equals(_lastObjectiveLabel, label, System.StringComparison.Ordinal);
                objectiveProgressText.text = label ?? string.Empty;
                if (changed && isActiveAndEnabled)
                {
                    if (_objectivePulseRoutine != null)
                        StopCoroutine(_objectivePulseRoutine);
                    _objectivePulseRoutine = StartCoroutine(ObjectivePulseRoutine());
                }
                _lastObjectiveLabel = label;
            }

            if (objectiveProgressFill)
            {
                float clamped = Mathf.Clamp01(progress01);
                RectTransform rt = objectiveProgressFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(clamped, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                objectiveProgressFill.color = Color.Lerp(
                    new Color(0.95f, 0.72f, 0.20f, 1f),
                    new Color(0.24f, 0.90f, 0.52f, 1f),
                    clamped);
            }
        }

        private System.Collections.IEnumerator ObjectivePulseRoutine()
        {
            const float duration = 0.28f;
            Color flashColor = new Color(1f, 0.88f, 0.38f, 1f);
            float elapsed = 0f;
            while (elapsed < duration && objectiveProgressText)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - (1f - t) * (1f - t);
                objectiveProgressText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, ease);
                objectiveProgressText.color = Color.Lerp(flashColor, _objectiveBaseColor, ease);
                yield return null;
            }
            if (objectiveProgressText)
            {
                objectiveProgressText.rectTransform.localScale = Vector3.one;
                objectiveProgressText.color = _objectiveBaseColor;
            }
            _objectivePulseRoutine = null;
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
                if ((_emplacements == null || _emplacements.Length == 0) && Time.unscaledTime >= _nextEmplacementRefreshAt)
                {
                    _emplacements = FindObjectsByType<EmplacementWeapon>(FindObjectsInactive.Exclude);
                    _nextEmplacementRefreshAt = Time.unscaledTime + 1f;
                }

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

        private void ResolveCombinedInput()
        {
            if (_combinedInput || _combinedInputLookupDone)
                return;
            _combinedInputLookupDone = true;
            _combinedInput = FindAnyObjectByType<MobileTacticalFPS.Input.CombinedPlayerInputSource>();
        }

        private bool TouchHudActive()
        {
            ResolveCombinedInput();
            if (_combinedInput)
                return _combinedInput.IsTouchHudActive;
            return Application.isMobilePlatform;
        }

        private void HandleProgressChanged(int defeated, int total)
        {
            if (_sequence && _sequence.IsRunning) return;
            if (objectiveProgressText)
                objectiveProgressText.text = $"HEDEFLER  {defeated}/{total}";

            if (objectiveProgressFill)
            {
                float progress = total > 0 ? Mathf.Clamp01((float)defeated / total) : 0f;
                RectTransform rt = objectiveProgressFill.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(progress, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                objectiveProgressFill.color = Color.Lerp(
                    new Color(0.95f, 0.72f, 0.20f, 1f),
                    new Color(0.24f, 0.90f, 0.52f, 1f),
                    progress);
            }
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
                if (mineController.RemainingMines == 0 && mineController.PlantedMineCount > 0)
                {
                    resourceText.text = !mineController.DetonationEnabled
                        ? $"KURULU: {mineController.PlantedMineCount}  (KONVOYU BEKLE)"
                        : TouchHudActive()
                            ? $"KURULU: {mineController.PlantedMineCount}  [PATLAT]"
                            : $"KURULU: {mineController.PlantedMineCount}  [F / SOL TIK: PATLAT]";
                    return;
                }
                resourceText.text = $"MAYIN: {mineController.RemainingMines} (KURULU: {mineController.PlantedMineCount})";
                return;
            }

            if (mineController && mineController.PlantedMineCount > 0)
            {
                if (!mineController.DetonationEnabled)
                {
                    resourceText.text = $"KURULU MAYIN: {mineController.PlantedMineCount}  (KONVOYU BEKLE)";
                    return;
                }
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
                ApplyResultIsolation(false);
                return;
            }

            // Result screen owns the display: hide the whole gameplay HUD / touch controls first
            // (CanvasGroup alpha 0, non-interactable, no raycasts) and dim the background behind
            // the result card so no HUD element can draw on top of the result buttons.
            ApplyResultIsolation(true);
            resultPanel.SetActive(true);
            resultPanel.transform.SetAsLastSibling();

            bool won = state == MissionState.Completed;

            if (resultTitleText)
            {
                resultTitleText.text = won ? "GÖREV TAMAMLANDI" : "GÖREV BAŞARISIZ";
                resultTitleText.color = won
                    ? new Color(0.32f, 0.95f, 0.55f, 1f)
                    : new Color(1f, 0.38f, 0.34f, 1f);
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

            LayoutResultButtons();
        }

        // ── Result isolation / layout ─────────────────────────────────────────

        private void ApplyResultIsolation(bool isolated)
        {
            bool visible = !isolated;
            SetGroupState(gameplayHudGroup, visible);

            if (hudIsolationGroups != null)
            {
                for (int i = 0; i < hudIsolationGroups.Length; i++)
                {
                    CanvasGroup group = hudIsolationGroups[i];
                    if (group != null && group != gameplayHudGroup)
                        SetGroupState(group, visible);
                }
            }

            if (hudFadeGroups != null)
            {
                for (int i = 0; i < hudFadeGroups.Length; i++)
                {
                    if (hudFadeGroups[i] != null)
                        hudFadeGroups[i].alpha = visible ? 1f : 0f;
                }
            }

            if (resultDimmer)
                resultDimmer.SetActive(isolated);
        }

        private static void SetGroupState(CanvasGroup group, bool visible)
        {
            if (!group)
                return;

            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        /// <summary>
        /// Centers the visible result buttons in a single row with equal spacing. When the
        /// "next level" button is hidden (failure or last level) the remaining buttons re-center.
        /// </summary>
        private void LayoutResultButtons()
        {
            if (!resultPanel)
                return;

            var ordered = new List<UnityEngine.UI.Button>(3);
            if (restartButton && restartButton.gameObject.activeSelf) ordered.Add(restartButton);
            if (mainMenuButton && mainMenuButton.gameObject.activeSelf) ordered.Add(mainMenuButton);
            if (nextLevelButton && nextLevelButton.gameObject.activeSelf) ordered.Add(nextLevelButton);

            int count = ordered.Count;
            if (count == 0)
                return;

            float totalWidth = count * ResultButtonWidth + (count - 1) * ResultButtonGap;
            float startX = -totalWidth * 0.5f + ResultButtonWidth * 0.5f;

            for (int i = 0; i < count; i++)
            {
                RectTransform rt = ordered[i].GetComponent<RectTransform>();
                if (!rt)
                    continue;

                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(ResultButtonWidth, ResultButtonHeight);
                rt.anchoredPosition = new Vector2(startX + i * (ResultButtonWidth + ResultButtonGap), ResultButtonBottomY);
            }
        }

        // ── Button handlers ───────────────────────────────────────────────────

        private void OnRestartClicked()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (missionManager)
                missionManager.RestartLevel();
        }

        private void OnNextLevelClicked()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (missionManager)
                missionManager.LoadNextLevel();
        }

        private void OnMainMenuClicked()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (missionManager)
                missionManager.LoadMainMenu();
        }
    }
}
