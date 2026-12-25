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

        [Header("Modal Dimmer")]
        [Tooltip("Optional full-screen Image behind the panel. Kept enabled only while the panel is open.")]
        [SerializeField] private Image dimmerImage;

        [Header("Behaviour")]
        [SerializeField] private bool startOpen;
        [SerializeField] private bool pauseTimeWhenOpen = true;

        private bool _pausedByThisController;
        private int _openedFrame = -1;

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
            if (sensitivitySlider && !Mathf.Approximately(sensitivitySlider.value, LookSensitivitySettings.Value))
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.Value);
            RefreshLabel(LookSensitivitySettings.Value);
            RefreshAimAssistLabel(LookSensitivitySettings.AimAssistEnabled);

            if (startOpen && panelRoot)
            {
                Open();
            }
            else
            {
                if (panelRoot)
                    panelRoot.SetActive(false);
                IsOpen = false;
            }
            SyncDimmer();
        }

        /// <summary>True while any settings panel is open (drives ESC ownership and input gating).</summary>
        public static bool IsOpen { get; private set; }

        public static bool AnyModalOpen => IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsOpen = false;
            AudioListener.pause = false;
        }

        private void Update()
        {
            // ESC always closes an open settings panel (in levels AND the main menu),
            // and never opens one from gameplay. DesktopInputSource yields ESC while
            // a panel is open so the two never fight over the same key press.
            bool escDown = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (escDown && panelRoot && panelRoot.activeSelf && Time.frameCount > _openedFrame)
                Close();

            SyncDimmer();
        }

        private void SyncDimmer()
        {
            if (!dimmerImage)
                return;

            bool open = panelRoot && panelRoot.activeSelf;
            if (dimmerImage.enabled != open)
                dimmerImage.enabled = open;
            if (dimmerImage.raycastTarget != open)
                dimmerImage.raycastTarget = open;
        }

        private void OnDestroy()
        {
            FlushPendingSettings();
            if (_pausedByThisController || (panelRoot && panelRoot.activeSelf))
                IsOpen = false;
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
            IsOpen = true;
            _openedFrame = Time.frameCount;
            if (sensitivitySlider && !Mathf.Approximately(sensitivitySlider.value, LookSensitivitySettings.Value))
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.Value);
            RefreshLabel(LookSensitivitySettings.Value);
            RefreshAimAssistLabel(LookSensitivitySettings.AimAssistEnabled);

            MissionManager mgr = FindAnyObjectByType<MissionManager>();
            bool missionInProgress = mgr != null && mgr.State == MissionState.InProgress;

            if (pauseTimeWhenOpen && !_pausedByThisController && missionInProgress)
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
                _pausedByThisController = true;
            }

            // In gameplay (or main menu) opening settings releases the cursor so the UI is usable.
            if (missionInProgress || mgr == null)
                SetGameplayCursorLocked(false);
        }

        public void Close()
        {
            if (panelRoot)
                panelRoot.SetActive(false);
            IsOpen = false;
            FlushPendingSettings();

            RestoreTimeScale();

            if (!Application.isMobilePlatform)
            {
                MissionManager mgr = FindAnyObjectByType<MissionManager>();
                if (mgr != null && mgr.State == MissionState.InProgress)
                    SetGameplayCursorLocked(true);
            }
        }

        private bool _sensitivityDirty;

        private void OnSensitivityChanged(float value)
        {
            if (!Mathf.Approximately(value, LookSensitivitySettings.Value))
            {
                // Dragging the slider notifies every frame; keep the value live in memory but
                // defer the disk write until the panel closes / the app pauses.
                LookSensitivitySettings.SetValue(value, persist: false);
                _sensitivityDirty = true;
            }
            if (sensitivitySlider && !Mathf.Approximately(sensitivitySlider.value, LookSensitivitySettings.Value))
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.Value);
            RefreshLabel(LookSensitivitySettings.Value);
        }

        private void FlushPendingSettings()
        {
            if (!_sensitivityDirty)
                return;
            _sensitivityDirty = false;
            LookSensitivitySettings.Flush();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                FlushPendingSettings();
        }

        private void OnApplicationQuit()
        {
            FlushPendingSettings();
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
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _pausedByThisController = false;
            Close();
            MissionManager mgr = FindAnyObjectByType<MissionManager>();
            if (mgr)
                mgr.RestartLevel();
        }

        private void OnMainMenuNavClicked()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _pausedByThisController = false;
            if (panelRoot)
                panelRoot.SetActive(false);
            IsOpen = false;
            SetGameplayCursorLocked(false);
            MissionManager mgr = FindAnyObjectByType<MissionManager>();
            if (mgr)
                mgr.LoadMainMenu();
            else if (Application.CanStreamedLevelBeLoaded("MainMenu"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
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
                AudioListener.pause = false;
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
}
