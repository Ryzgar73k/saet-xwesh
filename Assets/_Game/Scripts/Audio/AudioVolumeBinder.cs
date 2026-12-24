using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>Keeps standalone scene AudioSources (ambience, radio) synced with AudioSettings.SfxVolume.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioVolumeBinder : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float baseVolume = 1f;
        [SerializeField] private bool useMusicVolume;

        private AudioSource _source;

        public float BaseVolume => baseVolume;
        public bool UseMusicVolume => useMusicVolume;

        public void Configure(float volume, bool music = false)
        {
            baseVolume = Mathf.Clamp01(volume);
            useMusicVolume = music;
            Apply();
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            Apply();
        }

        private void OnEnable()
        {
            AudioSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            AudioSettings.Changed -= Apply;
        }

        private void Apply()
        {
            if (!_source) _source = GetComponent<AudioSource>();
            if (!_source) return;
            float setting = useMusicVolume ? AudioSettings.MusicVolume : AudioSettings.SfxVolume;
            _source.volume = baseVolume * setting;
        }
    }
}
