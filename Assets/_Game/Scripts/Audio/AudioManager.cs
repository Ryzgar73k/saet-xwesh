using System;
using System.Collections.Generic;
using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>
    /// Lightweight pooled AudioSource manager for mobile FPS/TPS SFX.
    /// Zero runtime allocations during firefights and explosions.
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        [Header("Pool")]
        [SerializeField, Min(4)] private int poolSize = 10;

        [Header("Default SFX Library")]
        [SerializeField] private AudioClip rifleShotClip;
        [SerializeField] private AudioClip pistolShotClip;
        [SerializeField] private AudioClip rpgLaunchClip;
        [SerializeField] private AudioClip explosionClip;
        [SerializeField] private AudioClip minePlantClip;
        [SerializeField] private AudioClip mineBeepClip;
        [SerializeField] private AudioClip hmgShotClip;
        [SerializeField] private AudioClip playerHitClip;

        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private readonly List<float> _poolBaseVolumes = new List<float>();
        private int _nextIndex;
        private AudioSource _musicSource;

        public static AudioManager Instance { get; private set; }

        public AudioClip RifleShotClip => rifleShotClip;
        public AudioClip PistolShotClip => pistolShotClip;
        public AudioClip RpgLaunchClip => rpgLaunchClip;
        public AudioClip ExplosionClip => explosionClip;
        public AudioClip MinePlantClip => minePlantClip;
        public AudioClip MineBeepClip => mineBeepClip;
        public AudioClip HmgShotClip => hmgShotClip;
        public AudioClip PlayerHitClip => playerHitClip;

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                // Only the duplicate component is removed; other components on the same
                // GameObject (if any) must survive.
                Destroy(this);
                return;
            }

            Instance = this;
            BuildPool();
            BuildMusicSource();
        }

        private void OnEnable()
        {
            AudioSettings.Changed -= RefreshVolumes;
            AudioSettings.Changed += RefreshVolumes;
            if (Instance == this)
                RefreshVolumes();
        }

        private void OnDisable()
        {
            AudioSettings.Changed -= RefreshVolumes;
        }

        private void BuildMusicSource()
        {
            GameObject go = new GameObject("Music_Voice");
            go.transform.SetParent(transform, false);
            _musicSource = go.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            RefreshVolumes();
        }

        private void RefreshVolumes()
        {
            if (_musicSource)
                _musicSource.volume = AudioSettings.MusicVolume * 0.7f;

            float sfx = AudioSettings.SfxVolume;
            int count = Mathf.Min(_pool.Count, _poolBaseVolumes.Count);
            for (int i = 0; i < count; i++)
            {
                if (_pool[i] && _pool[i].isPlaying)
                    _pool[i].volume = _poolBaseVolumes[i] * sfx;
            }
        }

        public void PlayMusic(AudioClip clip)
        {
            if (!_musicSource)
                return;

            if (!clip)
            {
                _musicSource.Stop();
                return;
            }

            if (_musicSource.clip == clip && _musicSource.isPlaying)
                return;

            _musicSource.clip = clip;
            _musicSource.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildPool()
        {
            _pool.Clear();
            _poolBaseVolumes.Clear();
            for (int i = 0; i < poolSize; i++)
            {
                GameObject go = new GameObject($"SFX_Voice_{i:00}");
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 4f;
                src.maxDistance = 120f;
                _pool.Add(src);
                _poolBaseVolumes.Add(0f);
            }
        }

        public void PlayAt(AudioClip clip, Vector3 worldPos, float volume = 0.85f, float pitchJitter = 0.05f, float spatialBlend = 0.85f)
        {
            if (!clip || _pool.Count == 0)
                return;

            int idx = NextSourceIndex();
            AudioSource src = _pool[idx];
            float clampedVol = Mathf.Clamp01(volume);
            _poolBaseVolumes[idx] = clampedVol;
            src.transform.position = worldPos;
            src.clip = clip;
            src.volume = clampedVol * AudioSettings.SfxVolume;
            src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            src.spatialBlend = Mathf.Clamp01(spatialBlend);
            src.Play();
        }

        public void PlayUi(AudioClip clip, float volume = 0.75f)
        {
            if (!clip || _pool.Count == 0)
                return;

            int idx = NextSourceIndex();
            AudioSource src = _pool[idx];
            float clampedVol = Mathf.Clamp01(volume);
            _poolBaseVolumes[idx] = clampedVol;
            src.transform.position = transform.position;
            src.clip = clip;
            src.volume = clampedVol * AudioSettings.SfxVolume;
            src.pitch = 1f;
            src.spatialBlend = 0f;
            src.Play();
        }

        private int NextSourceIndex()
        {
            // Prefer an idle voice first; fallback to round-robin.
            for (int i = 0; i < _pool.Count; i++)
            {
                int idx = (_nextIndex + i) % _pool.Count;
                if (!_pool[idx].isPlaying)
                {
                    _nextIndex = (idx + 1) % _pool.Count;
                    return idx;
                }
            }

            int fallback = _nextIndex;
            _nextIndex = (_nextIndex + 1) % _pool.Count;
            return fallback;
        }
    }
}
