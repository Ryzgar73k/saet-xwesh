using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>
    /// Modulates ambient desert wind volume and pitch with layered low-frequency gusts
    /// so outdoor pre-dawn ambience feels alive instead of a flat loop.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class DryWindGustModulator : MonoBehaviour
    {
        private AudioSource _source;
        private AudioVolumeBinder _binder;

        public float CurrentGust01 { get; private set; } = 0.5f;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _binder = GetComponent<AudioVolumeBinder>();
        }

        private void Update()
        {
            if (!_source || Time.timeScale <= 0.01f)
                return;

            float t = Time.time;
            float gust = Mathf.Clamp01(0.5f + 0.30f * Mathf.Sin(t * 0.43f) + 0.20f * Mathf.Sin(t * 0.27f + 1.4f));
            CurrentGust01 = gust;

            float baseVol = _binder ? _binder.BaseVolume : 0.18f;
            float setting = (_binder && _binder.UseMusicVolume) ? AudioSettings.MusicVolume : AudioSettings.SfxVolume;
            _source.volume = baseVol * setting * Mathf.Lerp(0.75f, 1.28f, gust);
            _source.pitch = Mathf.Lerp(0.94f, 1.07f, gust);
        }
    }
}
