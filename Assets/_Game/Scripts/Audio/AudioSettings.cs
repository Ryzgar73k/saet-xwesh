using System;
using UnityEngine;

namespace MobileTacticalFPS.Audio
{
    /// <summary>
    /// Persistent user audio preferences shared by the settings UI and the
    /// pooled AudioManager. Values are stored in PlayerPrefs so they survive
    /// scene loads and app restarts.
    /// </summary>
    public static class AudioSettings
    {
        private const string SfxKey = "audio.sfx.volume";
        private const string MusicKey = "audio.music.volume";

        public const float DefaultSfx = 0.85f;
        public const float DefaultMusic = 0.6f;

        private static readonly float[] Steps = { 0f, 0.25f, 0.5f, 0.75f, 1f };

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Changed = null;
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfx));
            set
            {
                PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic));
            set
            {
                PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static void CycleSfx()
        {
            SfxVolume = NextStep(SfxVolume);
        }

        public static void CycleMusic()
        {
            MusicVolume = NextStep(MusicVolume);
        }

        public static void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(SfxKey);
            PlayerPrefs.DeleteKey(MusicKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static string Format(float value)
        {
            return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
        }

        private static float NextStep(float value)
        {
            for (int i = 0; i < Steps.Length; i++)
            {
                if (value < Steps[i] - 0.01f)
                    return Steps[i];
            }
            return Steps[0];
        }
    }
}
