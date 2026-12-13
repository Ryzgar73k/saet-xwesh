using System.Globalization;
using MobileTacticalFPS.Input;
using GameAudioSettings = MobileTacticalFPS.Audio.AudioSettings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileTacticalFPS.UI
{
    /// <summary>
    /// Small mobile-friendly settings overlay used both in the main menu and
    /// in-game. Currently exposes the persistent look sensitivity slider.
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

        [Header("Behaviour")]
        [SerializeField] private bool startOpen;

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

            GameAudioSettings.Changed += RefreshAudioLabels;
            RefreshAudioLabels();

            LookSensitivitySettings.Changed += OnSensitivityChanged;
            RefreshLabel(LookSensitivitySettings.Value);

            if (panelRoot)
                panelRoot.SetActive(startOpen);
        }

        private void OnDestroy()
        {
            LookSensitivitySettings.Changed -= OnSensitivityChanged;
            GameAudioSettings.Changed -= RefreshAudioLabels;

            if (sensitivitySlider)
                sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
        }

        public void Toggle()
        {
            if (!panelRoot)
                return;

            panelRoot.SetActive(!panelRoot.activeSelf);
            if (panelRoot.activeSelf)
                RefreshLabel(LookSensitivitySettings.Value);
        }

        public void Open()
        {
            if (panelRoot)
                panelRoot.SetActive(true);
            RefreshLabel(LookSensitivitySettings.Value);
        }

        public void Close()
        {
            if (panelRoot)
                panelRoot.SetActive(false);
        }

        private void OnSensitivityChanged(float value)
        {
            if (!Mathf.Approximately(value, LookSensitivitySettings.Value))
                LookSensitivitySettings.SetValue(value);
            RefreshLabel(LookSensitivitySettings.Value);
        }

        private void OnResetClicked()
        {
            LookSensitivitySettings.ResetToDefault();
            GameAudioSettings.ResetToDefaults();
            if (sensitivitySlider)
                sensitivitySlider.SetValueWithoutNotify(LookSensitivitySettings.DefaultValue);
            RefreshLabel(LookSensitivitySettings.DefaultValue);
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
