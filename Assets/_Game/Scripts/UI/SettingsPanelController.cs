using System.Globalization;
using MobileTacticalFPS.Input;
using MobileTacticalFPS.Mission;
using GameAudioSettings = MobileTacticalFPS.Audio.AudioSettings;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Small mobile-friendly settings overlay used both in the main menu and
    /// in-game. Currently exposes the persistent look sensitivity slider,
    /// aim assist toggle, and optional mission navigation buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsPanelController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValueText;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button sfxButton;
        [SerializeField] private TMP_Text sfxValueText;
        [SerializeField] private Button musicButton;
        [SerializeField] private TMP_Text musicValueText;

        [Header("Aim Assist")]
        [SerializeField] private Button aimAssistButton;
        [SerializeField] private TMP_Text aimAssistValueText;

        [Header("Mission Navigation")]
        [SerializeField] private Button restartMissionButton;
        [SerializeField] private Button mainMenuNavButton;

        [Header("Behaviour")]
        [SerializeField] private bool startOpen;
        [SerializeField] private bool pauseTimeWhenOpen = true;

        private bool _pausedByThisController;

        private void Awake()
        {
            if (sensitivitySlider)
            {
                sensitivitySlider.minValue = LookSensitivitySettings.MinValue;
                sensitivitySlider.maxValue = LookSensitivitySettings.MaxValue;
                sensitivitySlider.wholeNumbers = false;
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.Value);
                sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            }

            if (openButton)
                openButton.onClick.AddListener(Toggle);

            if (closeButton)
                closeButton.onClick.AddListener(Close);

            if (resetButton)
                resetButton.onClick.AddListener(OnResetClicked);

            if (sfxButton)
                sfxButton.onClick.AddListener(GameAudioSettings.CycleSfx);

            if (musicButton)
                musicButton.onClick.AddListener(GameAudioSettings.CycleMusic);

            if (aimAssistButton)
                aimAssistButton.onClick.AddListener(OnAimAssistClicked);

            if (restartMissionButton)
                restartMissionButton.onClick.AddListener(OnRestartMissionClicked);

            if (mainMenuNavButton)
                mainMenuNavButton.onClick.AddListener(OnMainMenuNavClicked);

            GameAudioSettings.Changed += RefreshAudioLabels;
            RefreshAudioLabels();

            LookSensitivitySettings.Changed += OnSensitivityChanged;
            LookSensitivitySettings.AimAssistChanged += OnAimAssistChanged;
            RefreshLabel(LookSensitivitySettings.Value);
            RefreshAimAssistLabel(LookSensitivitySettings.AimAssistEnabled);

            if (panelRoot)
                panelRoot.SetActive(startOpen);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && MissionManagerExists())
            {
                MissionManager mgr = FindAnyObjectByType<MissionManager>();
                if (mgr != null && mgr.State == MissionState.InProgress)
                    Toggle();
            }
        }

        private void OnDestroy()
        {
            LookSensitivitySettings.Changed -= OnSensitivityChanged;
            LookSensitivitySettings.AimAssistChanged -= OnAimAssistChanged;
            GameAudioSettings.Changed -= RefreshAudioLabels;

            if (sensitivitySlider)
                sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);

            RestoreTimeScale();
        }

        public void Toggle()
        {
            if (!panelRoot)
                return;

            if (panelRoot.activeSelf)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (!panelRoot)
                return;

            panelRoot.SetActive(true);
            RefreshLabel(LookSensitivitySettings.Value);
            RefreshAimAssistLabel(LookSensitivitySettings.AimAssistEnabled);

            bool inGameplay = MissionManagerExists();
            if (pauseTimeWhenOpen && !_pausedByThisController && inGameplay)
            {
                Time.timeScale = 0f;
                _pausedByThisController = true;
            }

            if (inGameplay)
                SetGameplayCursorLocked(false);
        }

        public void Close()
        {
            if (panelRoot)
                panelRoot.SetActive(false);

            RestoreTimeScale();

            if (!Application.isMobilePlatform)
            {
                MissionManager mgr = FindAnyObjectByType<MissionManager>();
                if (mgr != null && mgr.State == MissionState.InProgress)
                    SetGameplayCursorLocked(true);
            }
        }

        private void OnSensitivityChanged(float value)
        {
            if (!Mathf.Approximately(value, LookSensitivitySettings.Value))
                LookSensitivitySettings.SetValue(value);
            RefreshLabel(LookSensitivitySettings.Value);
        }

        private void OnAimAssistChanged(bool enabled)
        {
            RefreshAimAssistLabel(enabled);
        }

        private void OnAimAssistClicked()
        {
            LookSensitivitySettings.SetAimAssistEnabled(!LookSensitivitySettings.AimAssistEnabled);
        }

        private void OnResetClicked()
        {
            LookSensitivitySettings.ResetToDefault();
            GameAudioSettings.ResetToDefaults();
            if (sensitivitySlider)
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.DefaultValue);
            RefreshLabel(LookSensitivitySettings.DefaultValue);
            RefreshAimAssistLabel(LookSensitivitySettings.AimAssistEnabled);
        }

        private void OnRestartMissionClicked()
        {
            RestoreTimeScale();
            Close();
            MissionManager mgr = FindAnyObjectByType<MissionManager>();
            mgr?.RestartLevel();
        }

        private void OnMainMenuNavClicked()
        {
            RestoreTimeScale();
            if (panelRoot)
                panelRoot.SetActive(false);
            SetGameplayCursorLocked(false);
            MissionManager mgr = FindAnyObjectByType<MissionManager>();
            mgr?.LoadMainMenu();
        }

        private void RefreshAudioLabels()
        {
            if (sfxValueText)
                sfxValueText.text = "SES  " + GameAudioSettings.Format(GameAudioSettings.SfxVolume);
            if (musicValueText)
                musicValueText.text = "M\u00DCZ\u0130K  " + GameAudioSettings.Format(GameAudioSettings.MusicVolume);
        }

        private void RefreshLabel(float value)
        {
            if (sensitivityValueText)
                sensitivityValueText.text = value.ToString("0.00", CultureInfo.InvariantCulture) + "x";
        }

        private void RefreshAimAssistLabel(bool enabled)
        {
            if (aimAssistValueText)
                aimAssistValueText.text = enabled ? "N\u0130\u015eAN DESTE\u011e\u0130  AÇIK" : "N\u0130\u015eAN DESTE\u011e\u0130  KAPALI";
        }

        private void RestoreTimeScale()
        {
            if (_pausedByThisController)
            {
                Time.timeScale = 1f;
                _pausedByThisController = false;
            }
        }

        private static void SetGameplayCursorLocked(bool locked)
        {
            CombinedPlayerInputSource combined = FindAnyObjectByType<CombinedPlayerInputSource>();
            if (combined != null)
            {
                combined.SetCursorLocked(locked);
                return;
            }

            DesktopInputSource desktop = FindAnyObjectByType<DesktopInputSource>();
            if (desktop != null)
            {
                desktop.SetCursorLocked(locked);
                return;
            }

            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static bool MissionManagerExists()
        {
            return FindAnyObjectByType<MissionManager>() != null;
        }
    }

    /// <summary>
    /// Keeps the dimmer layer in sync with the settings panel so the dialog is
    /// modal without an extra controller wiring step.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsDimmerBinder : MonoBehaviour
    {
        public GameObject Panel;
        public Image Dimmer;

        private void Update()
        {
            if (!Panel || !Dimmer)
                return;

            bool panelOpen = Panel.activeSelf;
            Dimmer.enabled = panelOpen;
            Dimmer.raycastTarget = panelOpen;
        }
    }
}
